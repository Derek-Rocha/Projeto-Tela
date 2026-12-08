package net.oxog.phonebox.deskpanel

import android.annotation.SuppressLint
import android.content.Context
import android.graphics.Color
import android.graphics.drawable.GradientDrawable
import android.os.Handler
import android.os.Looper
import android.util.TypedValue
import android.view.Gravity
import android.view.MotionEvent
import android.view.View
import android.view.ViewConfiguration
import android.view.ViewGroup
import android.webkit.WebChromeClient
import android.webkit.WebResourceError
import android.webkit.WebResourceRequest
import android.webkit.WebSettings
import android.webkit.WebView
import android.webkit.WebViewClient
import android.widget.Button
import android.widget.FrameLayout
import android.widget.LinearLayout
import android.widget.TextView
import kotlin.math.abs
import kotlin.math.hypot

/**
 * Controla o Modo Tela (segunda tela estendida via Spacedesk Driver oficial já instalado no PC)
 * com conexão automática em 1 toque pelo botão PAINEL ⇄ TELA, sem alterar o Modo Painel.
 */
class ModoTelaController(
    private val context: Context,
    private val rootContainer: FrameLayout,
    private val panelWebView: WebView
) {
    private val telaContainer = FrameLayout(context).apply {
        layoutParams = FrameLayout.LayoutParams(
            ViewGroup.LayoutParams.MATCH_PARENT,
            ViewGroup.LayoutParams.MATCH_PARENT
        )
        setBackgroundColor(Color.parseColor("#0b1120"))
        visibility = View.GONE
    }

    private var telaWebView: WebView? = null
    private lateinit var statusText: TextView
    private val statusOverlay = buildStatusOverlay()
    private val toggleButton = buildToggleButton()
    private var inTelaMode = false

    init {
        telaContainer.addView(statusOverlay)
        rootContainer.addView(telaContainer)
        rootContainer.addView(toggleButton)
    }

    fun toggleMode() {
        inTelaMode = !inTelaMode
        if (inTelaMode) {
            panelWebView.visibility = View.GONE
            telaContainer.visibility = View.VISIBLE
            toggleButton.text = "PAINEL ⇄ TELA"
            connectSpacedesk()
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
    private fun connectSpacedesk() {
        statusOverlay.visibility = View.GONE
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
            webViewClient = object : WebViewClient() {
                override fun onReceivedError(
                    view: WebView,
                    request: WebResourceRequest,
                    error: WebResourceError
                ) {
                    if (request.isForMainFrame) {
                        showConnectionError("Não foi possível conectar ao Spacedesk Driver no PC (${SPACEDESP_DEFAULT_URL}). Verifique se o spacedesk Driver Console está com Server ON e se o cabo USB/Wi-Fi está ativo.")
                    }
                }
            }
            webChromeClient = WebChromeClient()
            attachTouchToMouseMapper(this)
        }.also {
            telaWebView = it
            telaContainer.addView(it, 0)
        }

        wv.loadUrl(SPACEDESP_DEFAULT_URL)
    }

    private fun showConnectionError(message: String) {
        statusText.text = message
        statusOverlay.visibility = View.VISIBLE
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

    private fun buildStatusOverlay(): FrameLayout {
        val dp = { v: Int -> TypedValue.applyDimension(TypedValue.COMPLEX_UNIT_DIP, v.toFloat(), context.resources.displayMetrics).toInt() }
        val overlay = FrameLayout(context).apply {
            layoutParams = FrameLayout.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                ViewGroup.LayoutParams.MATCH_PARENT
            )
            setBackgroundColor(Color.parseColor("#0f172a"))
            setPadding(dp(24), dp(24), dp(24), dp(24))
            visibility = View.GONE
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
            text = "Modo Tela — Spacedesk"
            setTextColor(Color.WHITE)
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 18f)
            setPadding(0, 0, 0, dp(8))
        }

        statusText = TextView(context).apply {
            text = "Conectando ao Spacedesk Driver..."
            setTextColor(Color.parseColor("#cbd5e1"))
            setTextSize(TypedValue.COMPLEX_UNIT_SP, 14f)
            setPadding(0, 0, 0, dp(14))
        }

        val retryBtn = Button(context).apply {
            text = "Tentar novamente"
            setTextColor(Color.WHITE)
            background = GradientDrawable().apply {
                setColor(Color.parseColor("#0284c7"))
                cornerRadius = dp(8).toFloat()
            }
            setOnClickListener { connectSpacedesk() }
        }

        card.addView(title)
        card.addView(statusText)
        card.addView(retryBtn)
        overlay.addView(card)
        return overlay
    }

    companion object {
        private const val SPACEDESP_DEFAULT_URL = "http://127.0.0.1:28252"
    }
}
