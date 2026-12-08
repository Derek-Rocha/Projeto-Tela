<p align="center"><img src="agent/PhoneBox.Agent/phonebox.ico" width="72" alt="Ícone do Projeto-Tela"></p>

<h1 align="center">Projeto-Tela</h1>

<p align="center"><b>Um app só, dois modos: Painel de Mesa + Segunda Tela Touch para seu PC.</b><br>
Estatísticas do PC, cotas diárias/semanais de IA (Claude, Gemini, Antigravity), mídia, Control Deck e segunda tela Windows.<br>
Windows, Linux e macOS · Android 5.0+ (otimizado para tablet Android 11).</p>

<p align="center">
  <a href="INSTALL.md"><b>Instalação</b></a> ·
  <a href="docs/PAREamento.md"><b>Pareamento</b></a> ·
  <a href="docs/touchscreen.md"><b>Touchscreen</b></a> ·
  <a href="docs/arquitetura.md"><b>Arquitetura</b></a> ·
  <a href="CHANGELOG.md"><b>Changelog</b></a> ·
  <a href="LICENSE"><b>Licença MIT</b></a>
</p>

---

## Dois Modos em Um Só Aplicativo

### 1. Modo Painel (Base PhoneBox v0.10.20)
- **Monitoramento do PC:** Temperatura, CPU, GPU, RAM, discos, rede e ping.
- **Mídia:** Spotify e YouTube Music via sessão de mídia do sistema (capa, play/pause, pular).
- **Controles por Toque:** Botões de streamer, OBS, mute de microfone, atalhos, macros e Control Deck.
- **Editor Visual:** `http://127.0.0.1:8765` com 155 widgets e 31 templates.

### 2. Modo Tela (Segunda Tela — `android-modo-tela/`)
- Transforma o tablet Android em uma **segunda tela do Windows** (espelhar ou estender) com suporte completo a touchscreen.
- **Spacedesk (Instalador Externo):** Baixado diretamente do site oficial (`spacedesk.net`) pelo instalador [`installer/install.ps1`](installer/install.ps1), mediante confirmação do usuário. **Nenhum código proprietário do Spacedesk é copiado para este repositório.**
- **Deskreen (Open Source — AGPL-3.0):** Módulo isolado em [`android-modo-tela/`](android-modo-tela/) para transmissão via WebRTC.
- **Troca Instantânea:** Botão fixo discreto na borda lateral (`PAINEL ⇄ TELA`) para alternar entre os modos sem fechar o app.

---

## Cotas Diária e Semanal de IA

Em **Settings → General → AI quotas**, o Projeto-Tela vem configurado por padrão para:
- **Claude** — gasto mensal, diário e semanal, % restante (5h e semanal), reset e burn rate.
- **Gemini** — provedor nativo lendo uso oficial do Gemini CLI (`~/.gemini/usage.json` / conta Google).
- **Antigravity** — provedor nativo via CLI `agy` (`%USERPROFILE%\.gemini\bin` e credenciais do Windows).
- **Muse** — *manual / sem API oficial*: o Muse não disponibiliza endpoint oficial de cota/uso, portanto o cartão fica **desligado por padrão** e exibe `"sem dados"` (nunca inventa números).

Outros provedores (`codex`, `grok`, `vibe`, `ollama`) permanecem intactos no código e desmarcados por padrão.

---

## Instalação Rápida (Windows)

Execute no PowerShell (sem administrador):

```powershell
# Simulação segura (DryRun)
.\installer\install.ps1 -DryRun

# Instalação interativa (Agente Projeto-Tela + Spacedesk oficial opcional)
.\installer\install.ps1
```

Ou diretamente pelo instalador do agente:
```powershell
irm https://raw.githubusercontent.com/Derek-Rocha/Projeto-Tela/main/setup.ps1 | iex
```

Para Linux/macOS:
```sh
curl -fsSL https://raw.githubusercontent.com/Derek-Rocha/Projeto-Tela/main/setup.sh | bash
```

Consulte também:
- [Guia de Instalação completo (`INSTALL.md`)](INSTALL.md)
- [Guia de Pareamento USB e Wi-Fi (`docs/PAREamento.md`)](docs/PAREamento.md)
- [Mapa de Gestos Touchscreen (`docs/touchscreen.md`)](docs/touchscreen.md)
- [Arquitetura do Sistema (`docs/arquitetura.md`)](docs/arquitetura.md)

---

## Segurança e Privacidade
- A porta local `127.0.0.1:8765` nunca é exposta na rede; possui login administrativo opcional (BCrypt), proteção contra força bruta, timeout de sessão, auditoria completa (JSON/CSV), backup criptografado (AES-256-GCM) e verificação de integridade SHA-256.
- Wi-Fi do Modo Painel exige pareamento via QR Code com TLS autenticado.

## Créditos e Licença
Baseado no projeto open-source [PhoneBox](https://github.com/ersinkoc/phonebox) de **Ersin KOÇ** (**Licença MIT**, preservada em [`LICENSE`](LICENSE)).
O módulo isolado [`android-modo-tela/`](android-modo-tela/) mantém licença **AGPL-3.0** para compatibilidade com Deskreen.
