# Arquitetura — Projeto-Tela (Dois Modos em Um App)

O **Projeto-Tela** integra dois modos complementares em um único fluxo de uso para tablets Android (como Android 11) e smartphones antigos conectados a um PC Windows/Linux/macOS:

```mermaid
flowchart LR
    PC["PC Windows / Linux / macOS"]
    Agent["Agente Projeto-Tela (.NET 10)\n127.0.0.1:8765"]
    Spacedesk["Spacedesk Driver (Externo)\nou Deskreen (WebRTC AGPL-3.0)"]
    Tablet["Tablet / Celular Android\nLauncher Unificado"]
    Painel["Modo Painel\n(Widgets, IA, Mídia, Control Deck)"]
    Tela["Modo Tela\n(Segunda Tela Touch: Espelhar/Estender)"]

    PC --> Agent
    PC --> Spacedesk
    Agent <-->|"USB (ADB) ou Wi-Fi (TLS + QR)"| Tablet
    Spacedesk <-->|"Wi-Fi / USB Tethering"| Tablet
    Tablet -->|"Botão fixo na borda"| Painel
    Tablet -->|"Botão fixo na borda"| Tela
```

## 1. Modo Painel (Base PhoneBox v0.10.20)
- **Agente Desktop (`agent/PhoneBox.Agent`)**: ASP.NET Core / .NET 10 em C#.
  - Coleta telemetria do PC (CPU, GPU, RAM, discos, rede, ping), sessão de mídia (Spotify, YouTube Music), Control Deck (OBS, áudio, macros) e cotas de IA (**Claude, Gemini, Antigravity**, além de outros provedores opcionais).
  - Editor visual acessível em `http://127.0.0.1:8765` (restrito ao loopback, com login opcional via BCrypt e auditoria completa).
- **App Android (`android/app`)**: Kotlin (Android 5.0+), renderiza o painel web (`assets/www`) em tela cheia.

## 2. Modo Tela (Segunda Tela — `android-modo-tela/`)
- Transforma o tablet em uma segunda tela real do Windows (espelhar ou estender) com suporte completo a touchscreen.
- **Opção A — Spacedesk (Instalador Externo):** O instalador [`installer/install.ps1`](../installer/install.ps1) baixa o driver diretamente do site oficial `spacedesk.net` mediante confirmação do usuário. **Nenhum código proprietário do Spacedesk faz parte deste repositório.**
- **Opção B — Deskreen Open Source (WebRTC / AGPL-3.0):** Módulo isolado em [`android-modo-tela/`](../android-modo-tela/) que permite transmitir a tela do PC via WebRTC diretamente para o navegador/WebView do tablet, mantendo a licença AGPL-3.0 separada.
- **Alternância Instantânea:** Um botão fixo e discreto na borda lateral permite alternar entre **Modo Painel** e **Modo Tela** sem fechar o aplicativo.

## 3. Segurança e Privacidade
- A porta `127.0.0.1:8765` permanece estritamente local.
- Conexões Wi-Fi do Modo Painel usam pareamento por QR Code com TLS autenticado e *pinning*.
- Cotas de IA leem apenas fontes oficiais locais/CLI; nunca exibem valores fictícios.
