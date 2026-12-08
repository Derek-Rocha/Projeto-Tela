# Guia de Instalação — Projeto-Tela

Este guia explica como compilar, instalar e configurar o **Projeto-Tela** no seu computador (Windows, Linux ou macOS) e no seu dispositivo Android.

---

## Pré-requisitos

### Para compilar o Agente Desktop
- **.NET 10 SDK** (`dotnet --version` >= 10.0)
- **Git**
- *(Opcional, para conexão USB)* **Android Platform Tools (`adb`)**

### Para compilar o Aplicativo Android
- **JDK 17** (Java 17)
- **Android SDK** (API 35 / `compileSdk = 35`)
- **Gradle** (incluído via wrapper `./gradlew`)

---

## 1. Compilando e Executando o Agente Desktop

Clone o repositório:

```bash
git clone https://github.com/SEU-USUARIO/Projeto-Tela.git
cd Projeto-Tela
```

### Windows (x64)
```powershell
dotnet publish agent/PhoneBox.Agent/PhoneBox.Agent.csproj -c Release -f net10.0-windows10.0.19041.0 -r win-x64 --self-contained true -o dist/win-x64
```
Execute `dist/win-x64/PhoneBoxAgent.exe`. O ícone aparecerá na bandeja do sistema.

### Linux (x64)
```bash
dotnet publish agent/PhoneBox.Agent/PhoneBox.Agent.csproj -c Release -f net10.0 -r linux-x64 --self-contained true -o dist/linux-x64
./dist/linux-x64/PhoneBoxAgent
```

### macOS (Apple Silicon / Intel)
```bash
# Apple Silicon (arm64)
dotnet publish agent/PhoneBox.Agent/PhoneBox.Agent.csproj -c Release -f net10.0 -r osx-arm64 --self-contained true -o dist/osx-arm64

# Intel (x64)
dotnet publish agent/PhoneBox.Agent/PhoneBox.Agent.csproj -c Release -f net10.0 -r osx-x64 --self-contained true -o dist/osx-x64
```

Após iniciar o agente, abra o navegador em:
```
http://127.0.0.1:8765
```

---

## 2. Compilando e Instalando o Aplicativo Android

No diretório `android/`:

### Linux / macOS
```bash
cd android
./gradlew assembleRelease
```

### Windows
```powershell
cd android
.\gradlew.bat assembleRelease
```

O APK gerado ficará em:
`android/app/build/outputs/apk/release/app-release.apk`

> **Nota sobre assinatura:** Sem variáveis de ambiente de assinatura (`PHONEBOX_STORE_FILE`, etc.), o Gradle assina automaticamente o build com a chave de debug local para facilitar testes.

### Instalando no Celular via USB (ADB)
1. No Android, ative **Opções do desenvolvedor → Depuração USB**.
2. Conecte o cabo USB e autorize o computador.
3. Instale o APK:
   ```bash
   adb install -r android/app/build/outputs/apk/release/app-release.apk
   ```

---

## 3. Conectando o Celular ao Computador

### Modo USB (Recomendado para baixa latência)
- Mantenha a Depuração USB ativada e conecte o cabo de dados.
- O agente detectará o dispositivo automaticamente via `adb` e abrirá o painel.

### Modo Wi-Fi / Tailscale (Sem cabo)
1. Abra `http://127.0.0.1:8765` no computador.
2. Vá em **Settings → General → Wi-Fi & Tailscale**.
3. Ative **Let the phone connect without the USB cable**, salve e reinicie o agente.
4. Clique em **Pair a phone over Wi-Fi** e escaneie o QR Code no aplicativo **Projeto-Tela** no celular, confirmando o código de verificação.

---

## Segurança na Instalação

- **Nunca exponha a porta local `127.0.0.1:8765` na rede** através de proxy reverso (Nginx, Cloudflare Tunnel, etc.), pois ela não exige senha por ser restrita ao `localhost`.
- Utilize sempre o pareamento nativo via **Wi-Fi (TLS com pinning)** ou **Tailscale** para conexões remotas.
