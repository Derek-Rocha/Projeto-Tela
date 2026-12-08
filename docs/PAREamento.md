# Guia de Pareamento — Projeto-Tela (Modo Painel e Modo Tela)

Este guia explica passo a passo como parear o seu tablet ou celular Android nos dois modos do **Projeto-Tela**.

---

## 1. Pareamento no Modo Painel

### Opção A — Via USB (Menor latência, recomendado na mesa)
1. No tablet/celular Android, abra **Configurações → Sobre o dispositivo** e toque 7 vezes em **Número da versão** para ativar as **Opções do desenvolvedor**.
2. Em **Opções do desenvolvedor**, ative **Depuração USB**.
3. Conecte o cabo de dados USB ao PC e aceite o aviso **"Permitir depuração USB?"** na tela do Android.
4. No PC, inicie o agente **Projeto-Tela** (`PhoneBoxAgent.exe`). Ele detectará o dispositivo via `adb` e abrirá o painel automaticamente.

### Opção B — Via Wi-Fi (Sem cabo, com QR Code)
1. Certifique-se de que o PC e o tablet estejam na **mesma rede Wi-Fi** (ou conectados via Tailscale).
2. No PC, abra o editor do Projeto-Tela em `http://127.0.0.1:8765`.
3. Acesse **Settings → General → Wi-Fi & Tailscale**.
4. Ative a opção **Let the phone connect without the USB cable**, clique em **Save** e depois em **Restart to apply**.
5. Clique em **Pair a phone over Wi-Fi** para exibir o **QR Code** e o código de verificação.
6. No aplicativo **Projeto-Tela** no Android, escaneie o QR Code e confirme que o código de verificação é idêntico nos dois dispositivos.

---

## 2. Pareamento no Modo Tela (Segunda Tela)

### Opção A — Com Spacedesk (Instalado externamente via `installer/install.ps1`)
1. No PC Windows, execute [`installer/install.ps1`](../installer/install.ps1) e confirme a instalação do **Spacedesk Driver** (baixado do site oficial).
2. No tablet Android, instale o app **spacedesk (multi monitor display)** da Google Play Store (ou abra o cliente web HTML5 no navegador do tablet).
3. Conecte o PC e o tablet na **mesma rede Wi-Fi** (ou ative **Vínculo USB / USB Tethering** no Android).
4. O Spacedesk detectará automaticamente o endereço IP do PC Windows. Toque no nome do PC para conectar.
5. No Windows, pressione `Win + P` e escolha **Estender** (segunda tela independente) ou **Duplicar** (espelhar).

### Opção B — Com Deskreen Open Source (WebRTC — `android-modo-tela/`)
1. No PC, inicie o **Deskreen** (open-source AGPL-3.0).
2. O Deskreen exibirá um **QR Code** e um endereço local `http://<IP-DO-PC>:<PORTA>`.
3. No tablet Android, abra o **Launcher Unificado** (`android-modo-tela/launcher.html`), toque no botão da borda para ir ao **Modo Tela** e insira o endereço/escaneie o QR Code do Deskreen.
4. No PC, clique em **Allow** para autorizar o tablet e escolha compartilhar a tela inteira ou uma janela específica.
