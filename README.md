<p align="center"><img src="agent/PhoneBox.Agent/phonebox.ico" width="72" alt="Ícone do Projeto-Tela"></p>

<h1 align="center">Projeto-Tela</h1>

<p align="center"><b>Transforme um smartphone Android antigo em um painel de mesa para o seu computador.</b><br>
Estatísticas do PC, sessões de IA, mídia e controles por toque via USB ou Wi-Fi.<br>
Windows, Linux e macOS. Sem necessidade de root, conta em nuvem ou serviços externos obrigatórios.</p>

<p align="center">
  <a href="INSTALL.md"><b>Guia de Instalação (PT-BR)</b></a> ·
  <a href="CHANGELOG.md"><b>Changelog</b></a> ·
  <a href="SECURITY.md"><b>Segurança</b></a> ·
  <a href="LICENSE"><b>Licença MIT</b></a>
</p>

---

## Sobre o Projeto

O **Projeto-Tela** é um fork independente baseado no projeto open-source [PhoneBox](https://github.com/ersinkoc/phonebox) (v0.10.20), preservando integralmente sua lógica e funcionalidades originais, reorganizado e preparado para uso próprio.

Ele combina um **aplicativo Android em tela cheia** com um **agente desktop leve (.NET 10)**. Você monta seu painel em um editor visual no navegador (`http://127.0.0.1:8765`), com **155 widgets**, **31 templates**, múltiplas páginas e pré-visualização em tempo real.

## Funcionalidades Principais

| Categoria | O que aparece no painel |
|---|---|
| **Monitoramento do PC** | CPU, GPU, RAM, discos, rede, ping, gráficos, detalhes da GPU e controle de processos |
| **Desenvolvimento com IA** | Cotas e sessões de Claude Code, Codex, OpenCode, Cursor, Grok, Antigravity, Mistral Vibe, Ollama e GitHub CI/PRs |
| **Controles por Toque** | Atalhos de aplicativos e URLs, combinações de teclas, macros, mixer de áudio por aplicativo, microfone, mídia, OBS e controles do sistema (Control Deck) |
| **Uso Diário** | Tocando Agora (Now Playing), rádio online, relógios, clima, calendários, menções do Slack, notas, listas, Pomodoro e temporizadores |
| **Automação** | Webhooks, MQTT, Home Assistant e regras que reagem à atividade no computador |

## Arquitetura

- **Agente Desktop (`agent/PhoneBox.Agent`)**: Aplicação ASP.NET Core / .NET 10 (C#) multiplataforma (Windows com WinForms/NAudio na bandeja do sistema; Linux e macOS via camada `Unix/` + Objective-C/Swift no macOS). Serve o editor visual em `127.0.0.1:8765` e se comunica com o celular via túnel USB (ADB) ou Wi-Fi/Tailscale com TLS autenticado.
- **Aplicativo Android (`android/app`)**: Aplicativo nativo em Kotlin (Android 5.0+ / API 21+) que hospeda o painel web (`assets/www`) em uma `WebView` otimizada em tela cheia, com suporte opcional a *Phone Bridge* (área de transferência e notificações).
- **Companheiro iOS Experimental (`ios/PhoneBox`)**: Projeto SwiftUI opcional (compilado a partir do código-fonte via Xcode).

## Instalação Rápida

Consulte o guia completo em português no arquivo [INSTALL.md](INSTALL.md).

## Créditos e Licença

Este projeto é distribuído sob a **Licença MIT** original. Consulte o arquivo [LICENSE](LICENSE) para mais detalhes.

Baseado no trabalho original de **Ersin KOÇ** ([ersinkoc/phonebox](https://github.com/ersinkoc/phonebox)).
