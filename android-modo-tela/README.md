# Modo Tela — Projeto-Tela (`android-modo-tela/`)

Módulo isolado que adiciona o **Modo Tela (Segunda Tela)** ao **Projeto-Tela**, permitindo usar um tablet Android (como Android 11) como segunda tela com touchscreen do PC Windows, alternando instantaneamente com o **Modo Painel** por meio de um botão fixo discreto na borda lateral.

## Opções de Transmissão de Tela

1. **Deskreen (Open Source — AGPL-3.0, WebRTC)**
   - Sem drivers proprietários. Transmite a tela inteira ou uma janela específica do PC via WebRTC para o navegador/WebView do tablet.
   - Baixe o Deskreen oficial em: https://deskreen.com/
   - Abra `launcher.html` no tablet, clique no botão lateral **Modo Tela** e informe a URL gerada pelo Deskreen (ex.: `http://192.168.0.10:3131`).
2. **Spacedesk (Driver Externo Proprietário)**
   - Permite estender a área de trabalho do Windows nativamente com baixa latência e suporte completo a gestos touch.
   - Instalado apenas via instalador oficial externo (`installer/install.ps1` → `https://www.spacedesk.net/`). Nenhum código proprietário do Spacedesk existe neste repositório.

## Launcher Unificado (`launcher.html`)
- Mantém o **Modo Painel** e o **Modo Tela** carregados em `iframe` independentes.
- Um botão fixo ancorado na borda direita (`Painel ⇄ Tela`) alterna entre os dois modos sem fechar o app e sem bloquear o centro da tela.

## Licença
Este módulo (`android-modo-tela/`) é mantido isolado sob **AGPL-3.0** (ver `LICENSE.AGPL-3.0`) para preservar total compatibilidade com o Deskreen.
