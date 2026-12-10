<#
.SYNOPSIS
    Instala Nitido en tu usuario de Windows (sin permisos de administrador).

    - Copia Nitido.exe y NitidoMcp.exe a %LOCALAPPDATA%\Programs\Nitido
    - Crea accesos directos en el menu Inicio y en el Escritorio
    - Lo registra en "Aplicaciones instaladas" para poder desinstalarlo

    Busca los programas en este orden: -Source, .\dist, la carpeta de este script,
    o descarga la ultima version publicada en GitHub.

.EXAMPLE
    irm https://raw.githubusercontent.com/rochh3/Nitido/main/install.ps1 | iex
#>
param(
    [string]$Source,
    [string]$Repo = 'rochh3/Nitido',
    [switch]$NoDesktopShortcut,
    [switch]$NoLaunch
)

$ErrorActionPreference = 'Stop'
$AppName = 'N' + [char]0xED + 'tido'
$dest = Join-Path $env:LOCALAPPDATA 'Programs\Nitido'
$here = if ($PSScriptRoot) { $PSScriptRoot } else { (Get-Location).Path }

function Find-Source {
    foreach ($c in @($Source, (Join-Path $here 'dist'), $here)) {
        if ($c -and (Test-Path (Join-Path $c 'Nitido.exe')) -and (Test-Path (Join-Path $c 'NitidoMcp.exe'))) { return $c }
    }
    return $null
}

Write-Host ''
Write-Host '  Nitido - instalador' -ForegroundColor Green
Write-Host ''

$src = Find-Source
if (-not $src) {
    Write-Host "  Descargando la ultima version de github.com/$Repo ..." -ForegroundColor DarkGray
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $rel = Invoke-RestMethod "https://api.github.com/repos/$Repo/releases/latest" -Headers @{ 'User-Agent' = 'nitido-installer' }
    $asset = $rel.assets | Where-Object { $_.name -like 'Nitido-*.zip' } | Select-Object -First 1
    if (-not $asset) { throw 'La ultima version publicada no tiene el archivo Nitido-*.zip.' }
    $tmp = Join-Path $env:TEMP ('nitido-' + [guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $tmp | Out-Null
    $zip = Join-Path $tmp $asset.name
    Invoke-WebRequest $asset.browser_download_url -OutFile $zip -UseBasicParsing
    Expand-Archive $zip -DestinationPath $tmp -Force
    $src = $tmp
    Write-Host "  Descargado $($rel.tag_name)" -ForegroundColor DarkGray
}

# Cerrar una version anterior si esta abierta
$running = Get-Process -Name Nitido, NitidoMcp -ErrorAction SilentlyContinue
if ($running) {
    Write-Host '  Cerrando la version abierta de Nitido...' -ForegroundColor DarkGray
    try { $running | Stop-Process -Force -ErrorAction Stop; Start-Sleep -Milliseconds 800 }
    catch { throw 'Nitido esta abierto como administrador. Cierralo (clic derecho en su icono > Cerrar ventana) y vuelve a ejecutar el instalador.' }
}

New-Item -ItemType Directory -Force -Path $dest | Out-Null
foreach ($f in 'Nitido.exe', 'NitidoMcp.exe', 'uninstall.ps1') {
    $p = Join-Path $src $f
    if (Test-Path $p) { Copy-Item $p $dest -Force }
}
# Quitar la marca de "descargado de internet" para que Windows no bloquee el puente MCP
Get-ChildItem $dest -File | Unblock-File -ErrorAction SilentlyContinue

# Accesos directos
$shell = New-Object -ComObject WScript.Shell
$exe = Join-Path $dest 'Nitido.exe'
$targets = @(Join-Path ([Environment]::GetFolderPath('Programs')) ($AppName + '.lnk'))
if (-not $NoDesktopShortcut) { $targets += Join-Path ([Environment]::GetFolderPath('Desktop')) ($AppName + '.lnk') }
foreach ($lnk in $targets) {
    $s = $shell.CreateShortcut($lnk)
    $s.TargetPath = $exe; $s.WorkingDirectory = $dest; $s.IconLocation = "$exe,0"
    $s.Description = 'Limpieza, espacio y seguridad con Claude'
    $s.Save()
}

# Registro en "Aplicaciones instaladas"
$version = (Get-Item $exe).VersionInfo.FileVersion
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Nitido'
New-Item -Path $key -Force | Out-Null
$props = @{
    DisplayName = $AppName; DisplayVersion = $version; Publisher = ('Alberto Rocha S' + [char]0xE1 + 'nchez')
    DisplayIcon = "$exe,0"; InstallLocation = $dest; NoModify = 1; NoRepair = 1
    UninstallString = "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$dest\uninstall.ps1`""
    InstallDate = (Get-Date -Format 'yyyyMMdd')
    EstimatedSize = [int]((Get-ChildItem $dest -File | Measure-Object Length -Sum).Sum / 1KB)
}
foreach ($k in $props.Keys) { New-ItemProperty -Path $key -Name $k -Value $props[$k] -Force | Out-Null }

Write-Host "  Instalado en $dest" -ForegroundColor Green
Write-Host ('  Accesos directos creados en el menu Inicio' + $(if (-not $NoDesktopShortcut) { ' y el Escritorio' } else { '' })) -ForegroundColor Green
Write-Host ''
if (-not (Test-Path (Join-Path $env:USERPROFILE '.local\bin\claude.exe')) -and -not (Get-Command claude -ErrorAction SilentlyContinue)) {
    Write-Host '  Para el chat con Claude necesitas Claude Code. Nitido te ofrecera instalarlo la primera vez.' -ForegroundColor DarkGray
    Write-Host ''
}
if (-not $NoLaunch) { Start-Process $exe }
