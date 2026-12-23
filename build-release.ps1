# Gera o pacote portatil do RedCore (exe unico, auto-contido).
#
# Politica de versoes:
#   dist\v<major>\              uma pasta por versao MAJOR (v0, v1, ...)
#     RedCore.exe               sempre a ultima minor publicada
#     RedCore-<versao>-portable.zip   idem (exe unico, sem instalar)
#     RedCore-<versao>-installer.zip  idem (exe + Instalar.cmd)
#     version.txt               qual versao esta ali
# Atualizacoes menores (0.8 -> 0.9) sobrescrevem a mesma pasta.
# Uma pasta nova so nasce numa transicao de MAJOR (v0 -> v1).
# Use -KeepOld para preservar as publicacoes antigas (ex.: antes de um release importante).
#
# Backup do executavel (dist\v<major>\RedCore.exe):
#   antes de publicar, o exe atual vira RedCore.exe.bak (apenas um .bak;
#   o backup antigo e removido antes). Se a compilacao falhar, o .bak fica intacto.
#   Apos publicar com sucesso, o novo exe ocupa o nome original.
#   Sem backup possivel, o exe anterior nunca e sobrescrito.
#
# Uso: powershell -ExecutionPolicy Bypass -File build-release.ps1 -Version 2.0
param([string]$Version = "2.0", [switch]$KeepOld)
$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$dist = Join-Path $root "dist"
$major = ($Version -split '\.')[0]
$out = Join-Path $dist "v$major"
$stage = Join-Path $dist ".stage"
New-Item -ItemType Directory $out -Force | Out-Null
Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue

if (-not $KeepOld) {
    Get-ChildItem $dist -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -match '^v\d+\.\d+$' } |
        ForEach-Object { Remove-Item $_.FullName -Recurse -Force -ErrorAction SilentlyContinue; Write-Host "removido (acumulo antigo): $($_.Name)" }
    Get-ChildItem $dist -File -Filter "RedCore-v$major.*-portable.zip" -ErrorAction SilentlyContinue |
        ForEach-Object { Remove-Item $_.FullName -Force -ErrorAction SilentlyContinue; Write-Host "removido (acumulo antigo): $($_.Name)" }
}

# --- Backup do executavel anterior (um unico .bak) ---
$exePath = Join-Path $out "RedCore.exe"
$bakPath = "$exePath.bak"
$backupMade = $false
if (Test-Path $exePath) {
    if (Test-Path $bakPath) {
        Remove-Item $bakPath -Force -ErrorAction SilentlyContinue
        Write-Host "backup antigo removido (mantendo apenas um .bak)"
    }
    try {
        Rename-Item -LiteralPath $exePath -NewName "RedCore.exe.bak" -ErrorAction Stop
        $backupMade = $true
        Write-Host "backup criado: RedCore.exe -> RedCore.exe.bak"
    } catch {
        try {
            Copy-Item -LiteralPath $exePath -Destination $bakPath -Force -ErrorAction Stop
            $backupMade = $true
            Write-Host "backup (copia) criado: RedCore.exe.bak (exe em uso nao pode ser renomeado)"
        } catch {
            Write-Host "AVISO: nao foi possivel criar backup do exe atual. O novo exe nao sobrescrevera o anterior." -ForegroundColor Yellow
        }
    }
} elseif (Test-Path $bakPath) {
    $backupMade = $true
    Write-Host "mantido backup existente: RedCore.exe.bak (sem exe atual para respaldar)"
}

Write-Host "Publicando RedCore v$Version (win-x64, auto-contido, arquivo unico)..."
dotnet publish (Join-Path $root "src") -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $stage --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falhou" }

Compress-Archive (Join-Path $stage "RedCore.exe") (Join-Path $out "RedCore-$Version-portable.zip") -Force

# pacote instalador (mesmo padrao do perfil: exe + Instalar.cmd)
$instStage = Join-Path $dist ".stage-installer"
Remove-Item $instStage -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory $instStage -Force | Out-Null
Copy-Item (Join-Path $stage "RedCore.exe") $instStage
Copy-Item (Join-Path $root "installer\install.ps1") $instStage
Copy-Item (Join-Path $root "installer\uninstall.ps1") $instStage
Copy-Item (Join-Path $root "installer\Instalar.cmd") $instStage
Compress-Archive (Join-Path $instStage "*") (Join-Path $out "RedCore-$Version-installer.zip") -Force
Remove-Item $instStage -Recurse -Force -ErrorAction SilentlyContinue

$copied = $false
$inUse = $false
$blocked = $false
if (-not $backupMade -and (Test-Path $exePath)) {
    # sem backup nao sobrescreve o executavel anterior
    $blocked = $true
} else {
    try
    {
        Copy-Item (Join-Path $stage "RedCore.exe") $out -Force -ErrorAction Stop
        $copied = $true
    }
    catch
    {
        $inUse = $true
    }

    # se o exe esta em uso, compara o hash: pode já ser a versão nova gravada antes de abrir o app
    if (-not $copied -and (Test-Path $exePath))
    {
        try
        {
            $hStage = (Get-FileHash (Join-Path $stage "RedCore.exe") -Algorithm MD5).Hash
            $hOut = (Get-FileHash $exePath -Algorithm MD5).Hash
            $copied = $hStage -eq $hOut
        }
        catch { }
    }
}

if (($inUse -or $blocked) -and -not $copied) {
    Write-Host "AVISO: RedCore.exe nao foi atualizado (em uso ou sem backup). O zip e o .bak estao preservados; feche o app e rode de novo." -ForegroundColor Yellow
}

@(
    "versao: $Version",
    "gerado: $(Get-Date -Format 'dd/MM/yyyy HH:mm')",
    ("exe na pasta: " + $(if ($copied) { "atualizado" } else { "NAO atualizado - rode de novo com o app fechado" })),
    ("backup: " + $(if ($backupMade) { "RedCore.exe.bak" } else { "nenhum (primeira publicacao)" }))
) | Set-Content (Join-Path $out "version.txt") -Encoding utf8

if ($copied) { Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue }

Write-Host ""
Get-ChildItem $out | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } }, LastWriteTime | Format-Table
Write-Host "Pronto: $out" -ForegroundColor Green
