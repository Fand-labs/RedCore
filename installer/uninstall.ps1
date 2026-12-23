# Desinstalador do RedCore.
$ErrorActionPreference = "SilentlyContinue"
$appDir = Join-Path $env:LOCALAPPDATA "Programs\RedCore"

Get-Process RedCore -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400

Remove-Item (Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\RedCore.lnk") -Force
Remove-Item "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\RedCore" -Recurse -Force
Remove-Item $appDir -Recurse -Force

Write-Host "RedCore removido." -ForegroundColor Green
