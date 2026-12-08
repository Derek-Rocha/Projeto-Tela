package net.oxog.phonebox.deskpanel

import android.annotation.SuppressLint
import android.content.Context
import android.graphics.Color
import android.graphics.drawable.GradientDrawable
import android.os.Handler
import android.os.Looper
import android.text.InputType
import android.util.TypedValue
import android.view.Gravity
import android.view.MotionEvent
import android.view.View
import android.view.ViewConfiguration
import android.view.ViewGroup
import android.webkit.WebChromeClient
import android.webkit.WebSettings
import android.webkit.WebView
import android.webkit.WebViewClient
import android.widget.Button
import android.widget.EditText
import android.widget.FrameLayout
import android.widget.LinearLayout
import android.widget.TextView
import kotlin.math.abs
import kotlin.math.hypot

/**
 * Controla o Modo Tela (segunda tela via Deskreen WebRTC ou cliente HTML5 do Spacedesk)
 * e o botão discreto de borda PAINEL ⇄ TELA, sem alterar o WebView do Modo Painel.
 */
class ModoTelaController(
    private val context: Context,
    private val rootContainer: FrameLayout,
    private val panelWebView: WebView
) {
    private val prefs = context.getSharedPreferences("projeto_tela_modo_tela", Context.MODE_PRIVATE)
    private val telaContainer = FrameLayout(context).apply {
        layoutParams = FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MATCH_PARENT,
            ViewGroup.LayoutParams.MATCH_PARENT
        )
        setBackgroundColor(Color.parseColor("#0b1120"))
        visibility = View.GONE
    }

    private var telaWebView: WebView? = null
    private val setupOverlay = buildSetupOverlay()
    private val toggleButton = buildToggleButton()
    private val settingsButton = buildSettingsButton()
    private var inTelaMode = false

    init {
        telaContainer.addView(setupOverlay)
        telaContainer.addView(settingsButton)
        rootContainer.addView(telaContainer)
        rootContainer.addView(toggleButton)
    }

    fun toggleMode() {
        inTelaMode = !inTelaMode
        if (inTelaMode) {
            panelWebView.visibility = View.GONE
            telaContainer.visibility = View.VISIBLE
            toggleButton.text = "PAINEL ⇄ TELA"
            val savedUrl = prefs.getString(KEY_TELA_URL, "")?.trim().orEmpty()
            if (savedUrl.isNotEmpty() && telaWebView == null) {
                connectToUrl(savedUrl)
            } else if (telaWebView == null) {
                setupOverlay.visibility = View.VISIBLE
                settingsButton.visibility = View.GONE
            }
        } else {
            telaContainer.visibility = View.GONE
            panelWebView.visibility = View.VISIBLE
            toggleButton.text = "PAINEL ⇄ TELA"
        }
    }

    fun destroy() {
        telaWebView?.let { wv ->
            (wv.parent as? ViewGroup)?.removeView(wv)
            wv.destroy()
        }
        telaWebView = null
    }

    @SuppressLint("SetJavaScriptEnabled")
    private fun connectToUrl(url: String) {
        val normalized = if (url.startsWith("http://") || url.startsWith("https://")) url else "http://$url"
        prefs.edit().putString(KEY_TELA_URL, normalized).apply()

        val wv = telaWebView ?: WebView(context).apply {
            layoutParams = FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.MATCH_PARENT
            )
            settings.javaScriptEnabled = true
            settings.domStorageEnabled = true
            settings.mediaPlaybackRequiresUserGesture = false
            settings.useWideViewPort = true
            settings.loadWithOverviewMode = true
            settings.cacheMode = WebSettings.LOAD_DEFAULT
            webViewClient = WebViewClient()
            webChromeClient = WebChromeClient()
            attachTouchToMouseMapper(this)
        }.also {
            telaWebView = it
            telaContainer.addView(it, 0)
        }

        setupOverlay.visibility = View.GONE
        settingsButton.visibility = View.VISIBLE
        wv.loadUrl(normalized)
    }

    /**
     * Mapa de toque do tablet no Modo Tela:
     * - Toque curto -> clique esquerdo
     * - Toque longo -> clique direito
     * - Arrastar (1 dedo) -> arrastar com o mouse
     * - Dois dedos -> rolagem (wheel)
     */
    @SuppressLint("ClickableViewAccessibility")
    private fun attachTouchToMouseMapper(webView: WebView) {
        val handler = Handler(Looper.getMainLooper())
        val touchSlop = ViewConfiguration.get(context).scaledTouchSlop.toFloat()
        val longPressTimeout = ViewConfiguration.getLongPressTimeout().toLong()

        var downX = 0f
        var downY = 0f
        var lastX = 0f
        var lastY = 0f
        var isDragging = false
        var isLongPressed = false
        var isTwoFingerScroll = false
        var lastTwoFingerY = 0f
        var lastTwoFingerX = 0f

        val longPressRunnable = Runnable {
            isLongPressed = true
            dispatchMouseJs(webView, "rightclick", downX, downY, 0f, 0f)
        }

        webView.setOnTouchListener { v, event ->
            when (event.actionMasked) {
                MotionEvent.ACTION_DOWN -> {
                    downX = event.x
                    downY = event.y
                    lastX = event.x
                    lastY = event.y
                    isDragging = false
                    isLongPressed = false
                    isTwoFingerScroll = false
                    handler.postDelayed(longPressRunnable, longPressTimeout)
                    true
                }
                MotionEvent.ACTION_POINTER_DOWN -> {
                    handler.removeCallbacks(longPressRunnable)
                    if (event.pointerCount >= 2) {
                        isTwoFingerScroll = true
                        isDragging = false
                        lastTwoFingerX = (event.getX(0) + event.getX(1)) / 2f
                        lastTwoFingerY = (event.getY(0) + event.getY(1)) / 2f
                    }
                    true
                }
                MotionEvent.ACTION_MOVE -> {
                    if (isTwoFingerScroll && event.pointerCount >= 2) {
                        val midX = (event.getX(0) + event.getX(1)) / 2f
                        val midY = (event.getY(0) + event.getY(1)) / 2f
                        val dx = (lastTwoFingerX - midX) * 1.5f
                        val dy = (lastTwoFingerY - midY) * 1.5f
                        lastTwoFingerX = midX
                        lastTwoFingerY = midY
                        if (abs(dx) > 0.5f || abs(dy) > 0.5f) {
                            dispatchMouseJs(webView, "wheel", midX, midY, dx, dy)
                        }
                        return@setOnTouchListener true
                    }
                    if (!isLongPressed && event.pointerCount == 1) {
                        val dist = hypot((event.x - downX).toDouble(), (event.y - downY).toDouble()).toFloat()
                        if (!isDragging && dist > touchSlop) {
                            handler.removeCallbacks(longPressRunnable)
                            isDragging = true
                            dispatchMouseJs(webView, "mousedown", downX, downY, 0f, 0f)
                        }
                        if (isDragging) {
                            lastX = event.x
                            lastY = event.y
                            dispatchMouseJs(webView, "mousemove", lastX, lastY, 0f, 0f)
                        }
                    }
                    true
                }
                MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                    handler.removeCallbacks(longPressRunnable)
                    if (isTwoFingerScroll) {
                        isTwoFingerScroll = false
                    } else if (isDragging) {
                        dispatchMouseJs(webView, "mouseup", event.x, event.y, 0f, 0f)
                        isDragging = false
                    } else if (!isLongPressed && event.actionMasked == MotionEvent.ACTION_UP) {
                        dispatchMouseJs(webView, "click", event.x, event.y, 0f, 0f)
                        v.performClick()
                    }
                    true
                }
                else -> false
            }
        }
    }

    private fun dispatchMouseJs(
        webView: WebView,
        action: String,
        px: Float,
        py: Float,
        dx: Float,
        dy: Float
    ) {
        val density = context.resources.displayMetrics.density
        val cssX = px / density
        val cssY = py / density
        val cssDx = dx / density
        val cssDy = dy / density
        val js = """
            (function() {
              var x = $cssX, y = $cssY;
              var el = document.elementFromPoint(x, y) || document.body || document.documentElement;
              if (!el) return;
              var opts = { bubbles: true, cancelable: true, view: window, clientX: x, clientY: y };
              if ('$action' === 'click') {
                el.dispatchEvent(new MouseEvent('mousedown', Object.assign({}, opts, { button: 0, buttons: 1 })));
                el.dispatchEvent(new MouseEvent('mouseup', Object.assign({}, opts, { button: 0, buttons: 0 })));
                el.dispatchEvent(new MouseEvent('click', Object.assign({}, opts, { button: 0 })));
              } else if ('$action' === 'rightclick') {
                el.dispatchEvent(new MouseEvent('mousedown', Object.assign({}, opts, { button: 2, buttons: 2 })));
                el.dispatchEvent(new MouseEvent('mouseup', Object.assign({}, opts, { button: 2, buttons: 0 })));
                el.dispatchEvent(new MouseEvent('contextmenu', Object.assign({}, opts, { button: 2 })));
              } else if ('$action' === 'mousedown') {
                el.dispatchEvent(new MouseEvent('mousedown', Object.assign({}, opts, { button: 0, buttons: 1 })));
              } else if ('$action' === 'mousemove') {
                el.dispatchEvent(new MouseEvent('mousemove', Object.assign({}, opts, { button: 0, buttons: 1 })));
              } else if ('$action' === 'mouseup') {
                el.dispatchEvent(new MouseEvent('mouseup', Object.assign({}, opts, { button: 0, buttons: 0 })));
              } else if ('$action' === 'wheel') {
                el.dispatchEvent(new WheelEvent('wheel', Object.assign({}, opts, { deltaX: $cssDx, deltaY: $cssDy })));
              }
            })();
        """.trimIndent()
        webView.evaluateJavascript(js, null)
    }

    private fun buildToggleButton(): Button {
        val dp = { v: Int -> TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_DIP, v.toFloat(), context.resources.displayMetrics).toInt() }
        val bg = GradientDrawable().apply {
            setColor(Color.argb(210, 15, 23, 42))
            setStroke(dp(1), Color.argb(140, 56, 189, 248))
            cornerRadii = floatArrayOf(dp(10).toFloat(), dp(10).toFloat(), 0f, 0f, 0f, 0f, dp(10).toFloat(), dp(10).toFloat())
        }
        return Button(context).apply {
            text = "PAINEL ⇄ TELA"
            setTextColor(Color.parseColor("#38bdf8"))
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 11f)
            background = bg
            setPadding(dp(10), dp(8), dp(8), dp(8))
            minHeight = 0
            minimumHeight = 0
            minWidth = 0
            minimumWidth = 0
            layoutParams = FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.WRAP_CONTENT,
                ViewGroup.LayoutParams.WRAP_CONTENT,
                Gravity.END or Gravity.CENTER_VERTICAL
            )
            setOnClickListener { toggleMode() }
        }
    }

    private fun buildSettingsButton(): Button {
        val dp = { v: Int -> TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_DIP, v.toFloat(), context.resources.displayMetrics).toInt() }
        val bg = GradientDrawable().apply {
            setColor(Color.argb(190, 15, 23, 42))
            cornerRadius = dp(8).toFloat()
        }
        return Button(context).apply {
            text = "URL"
            setTextColor(Color.parseColor("#cbd5e1"))
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 11f)
            background = bg
            setPadding(dp(10), dp(6), dp(10), dp(6))
            minHeight = 0
            minimumHeight = 0
            visibility = View.GONE
            layoutParams = FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.WRAP_CONTENT,
                ViewGroup.LayoutParams.WRAP_CONTENT,
                Gravity.TOP or Gravity.END
            ).apply {
                topMargin = dp(12)
                rightMargin = dp(12)
            }
            setOnClickListener {
                setupOverlay.visibility = View.VISIBLE
                visibility = View.GONE
            }
        }
    }

    private fun buildSetupOverlay(): FrameLayout {
        val dp = { v: Int -> TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_DIP, v.toFloat(), context.resources.displayMetrics).toInt() }
        val overlay = FrameLayout(context).apply {
            layoutParams = FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.MATCH_PARENT
            )
            setBackgroundColor(Color.parseColor("#0f172a"))
            setPadding(dp(24), dp(24), dp(24), dp(24))
        }

        val card = LinearLayout(context).apply {
            orientation = LinearLayout.VERTICAL
            background = GradientDrawable().apply {
                setColor(Color.parseColor("#1e293b"))
                cornerRadius = dp(14).toFloat()
            }
            setPadding(dp(24), dp(24), dp(24), dp(24))
            layoutParams = FrameLayout.LayoutParams(dp(420), ViewGroup.LayoutParams.WRAP_CONTENT, Gravity.CENTER)
        }

        val title = TextView(context).apply {
            text = "Modo Tela — Segunda Tela"
            setTextColor(Color.WHITE)
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 18f)
            setPadding(0, 0, 0, dp(8))
        }

        val desc = TextView(context).apply {
            text = "Informe o endereço WebRTC do Deskreen ou do cliente HTML5 do Spacedesk na mesma rede Wi-Fi/USB:"
            setTextColor(Color.parseColor("#cbd5e1"))
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 14f)
            setPadding(0, 0, 0, dp(14))
        }

        val urlInput = EditText(context).apply {
            hint = "http://192.168.0.10:3131"
            setText(prefs.getString(KEY_TELA_URL, ""))
            setTextColor(Color.WHITE)
            setHintTextColor(Color.parseColor("#64748b"))
            inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_VARIATION_URI
            background = GradientDrawable().apply {
                setColor(Color.parseColor("#0b1120"))
                setStroke(dp(1), Color.parseColor("#334155"))
                cornerRadius = dp(8).toFloat()
            }
            setPadding(dp(12), dp(10), dp(12), dp(10))
        }

        val connectBtn = Button(context).apply {
            text = "Conectar Segunda Tela"
            setTextColor(Color.WHITE)
            background = GradientDrawable().apply {
                setColor(Color.parseColor("#0284c7"))
                cornerRadius = dp(8).toFloat()
            }
            layoutParams = LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.WRAP_CONTENT
            ).apply {
                topMargin = dp(12)
            }
            setOnClickListener {
                val target = urlInput.text.toString().trim()
                if (target.isNotEmpty()) {
                    connectToUrl(target)
                }
            }
        }

        card.addView(title)
        card.addView(desc)
        card.addView(urlInput)
        card.addView(connectBtn)
        overlay.addView(card)
        return overlay
    }

    companion object {
        private const val KEY_TELA_URL = "tela_url"
    }
}
