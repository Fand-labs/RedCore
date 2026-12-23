# Instalador do RedCore (por usuario, sem precisar de admin).
# Uso: clique em Instalar.cmd, ou:
#   powershell -ExecutionPolicy Bypass -File install.ps1
param([string]$Source = $PSScriptRoot)
$ErrorActionPreference = "Stop"

$appDir = Join-Path $env:LOCALAPPDATA "Programs\RedCore"
$exeSrc = Join-Path $Source "RedCore.exe"
if (-not (Test-Path $exeSrc)) { throw "RedCore.exe nao encontrado em $Source" }

New-Item -ItemType Directory $appDir -Force | Out-Null
Copy-Item $exeSrc (Join-Path $appDir "RedCore.exe") -Force
Copy-Item (Join-Path $Source "uninstall.ps1") $appDir -Force

$exe = Join-Path $appDir "RedCore.exe"

# atalho no Menu Iniciar
$startMenu = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs"
$shell = New-Object -ComObject WScript.Shell
$lnk = $shell.CreateShortcut((Join-Path $startMenu "RedCore.lnk"))
$lnk.TargetPath = $exe
$lnk.WorkingDirectory = $appDir
$lnk.IconLocation = "$exe,0"
$lnk.Save()

# entrada em "Aplicativos instalados"
$uninst = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\RedCore"
New-Item $uninst -Force | Out-Null
Set-ItemProperty $uninst DisplayName "RedCore"
Set-ItemProperty $uninst DisplayVersion "1.0.0"
Set-ItemProperty $uninst Publisher "Fand-labs"
Set-ItemProperty $uninst DisplayIcon "$exe,0"
Set-ItemProperty $uninst InstallLocation $appDir
Set-ItemProperty $uninst UninstallString "powershell -ExecutionPolicy Bypass -File `"$appDir\uninstall.ps1`""
Set-ItemProperty $uninst NoModify 1 -Type DWord
Set-ItemProperty $uninst NoRepair 1 -Type DWord

Write-Host ""
Write-Host "RedCore instalado em: $appDir" -ForegroundColor Green
Write-Host "Atalho criado no Menu Iniciar." -ForegroundColor Green
Write-Host "Para leituras avancadas (MSR/temperaturas), instale o driver PawnIO: https://pawnio.eu" -ForegroundColor DarkGray
Write-Host "Para desinstalar: Configuracoes > Aplicativos > RedCore (ou uninstall.ps1)." -ForegroundColor DarkGray
