<#
.SYNOPSIS
  Instalador unificado do Projeto-Tela para Windows (Modo Painel + Modo Tela).
.DESCRIPTION
  1. Instala o Agente Projeto-Tela a partir da release oficial do fork Derek-Rocha/Projeto-Tela.
  2. Opcionalmente baixa e abre o instalador oficial do Spacedesk Driver diretamente de spacedesk.net
     (nenhum código proprietário do Spacedesk é incluído neste repositório).
  3. Solicita confirmação do usuário antes de cada instalação.

  Uso:
    .\installer\install.ps1
    .\installer\install.ps1 -DryRun
#>
[CmdletBinding()]
param(
    [switch]$DryRun,
    [switch]$SkipAgent,
    [switch]$SkipSpacedesk
)

$ErrorActionPreference = 'Stop'
$Repo = 'Derek-Rocha/Projeto-Tela'
$SetupUrl = "https://raw.githubusercontent.com/$Repo/main/setup.ps1"
$SpacedeskUrl = 'https://www.spacedesk.net/'

Write-Host "==================================================" -ForegroundColor Cyan
Write-Host "  Projeto-Tela — Instalador Unificado (Windows)   " -ForegroundColor Cyan
Write-Host "  Repositório: $Repo" -ForegroundColor Cyan
Write-Host "==================================================" -ForegroundColor Cyan
if ($DryRun) {
    Write-Host "[DRY-RUN] Modo de simulação ativo. Nenhuma alteração será feita." -ForegroundColor Yellow
}

# Etapa 1: Agente Projeto-Tela (Modo Painel)
if (-not $SkipAgent) {
    $ans = if ($DryRun) { 'S' } else { Read-Host "`n[1/2] Deseja instalar/atualizar o Agente Projeto-Tela ($Repo)? (S/N)" }
    if ($ans -match '^[SsYy]') {
        if ($DryRun) {
            Write-Host "[DRY-RUN] Executaria setup.ps1 de $SetupUrl com -DryRun" -ForegroundColor Yellow
        } else {
            Write-Host "Baixando instalador oficial do fork $Repo..." -ForegroundColor Green
            $script = Invoke-RestMethod -Uri $SetupUrl
            & ([scriptblock]::Create($script))
        }
    } else {
        Write-Host "Instalação do Agente Projeto-Tela pulada pelo usuário." -ForegroundColor DarkGray
    }
}

# Etapa 2: Spacedesk Driver (Instalador Externo Oficial para Modo Tela)
if (-not $SkipSpacedesk) {
    Write-Host "`n[2/2] Modo Tela (Segunda Tela Windows):" -ForegroundColor Cyan
    Write-Host "  O Spacedesk Driver é um software proprietário externo (não incluído neste repositório)."
    Write-Host "  Alternativa 100% open-source (AGPL-3.0): Deskreen via WebRTC (veja android-modo-tela/README.md)."
    $ans2 = if ($DryRun) { 'S' } else { Read-Host "Deseja abrir o site oficial do Spacedesk ($SpacedeskUrl) para baixar o driver? (S/N)" }
    if ($ans2 -match '^[SsYy]') {
        if ($DryRun) {
            Write-Host "[DRY-RUN] Abriria $SpacedeskUrl no navegador padrão para download oficial." -ForegroundColor Yellow
        } else {
            Start-Process $SpacedeskUrl
            Write-Host "Site oficial do Spacedesk aberto. Baixe e execute o instalador Windows (64-bit)." -ForegroundColor Green
        }
    } else {
        Write-Host "Download do Spacedesk pulado pelo usuário." -ForegroundColor DarkGray
    }
}

Write-Host "`nConcluído! Consulte docs/PAREamento.md para parear seu tablet/celular." -ForegroundColor Cyan
