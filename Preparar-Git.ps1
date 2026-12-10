<#
.SYNOPSIS
    Crea el repositorio git de Nitido (primer commit + etiqueta v3.0.0) y, si quieres,
    lo sube a GitHub con la CLI "gh".
#>
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

Write-Host ''
Write-Host '  Nitido - preparar repositorio git' -ForegroundColor Green
Write-Host ''

if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    Write-Host '  No tienes git instalado. Instalalo con:  winget install Git.Git' -ForegroundColor Yellow
    exit 1
}

# El flujo de GitHub Actions se guarda en ci/ y se coloca en su sitio aqui
if ((Test-Path 'ci\release.yml') -and -not (Test-Path '.github\workflows\release.yml')) {
    New-Item -ItemType Directory -Force -Path '.github\workflows' | Out-Null
    Copy-Item 'ci\release.yml' '.github\workflows\release.yml'
    Write-Host '  OK  GitHub Actions preparado (.github\workflows\release.yml)' -ForegroundColor Green
}

if (Test-Path .git) {
    Write-Host '  Ya existe un repositorio git en esta carpeta. No toco nada.' -ForegroundColor Yellow
} else {
    git init -b main | Out-Null
    if (-not (git config user.name)) { git config user.name 'Alberto Rocha Sanchez' }
    if (-not (git config user.email)) { git config user.email 'rochh3@users.noreply.github.com' }
    git add -A
    git commit -q -m "Nitido 3.0.0: limpieza, espacio y seguridad para Windows con Claude"
    git tag -a v3.0.0 -m 'Nitido 3.0.0'
    Write-Host '  OK  Repositorio creado: rama main, etiqueta v3.0.0' -ForegroundColor Green
}

Write-Host ''
$url = 'https://github.com/rochh3/Nitido.git'
if (-not (git remote 2>$null | Select-String -Quiet '^origin$')) { git remote add origin $url }
$r = Read-Host "  Subirlo ahora a $url ? (s/n)"
if ($r -match '^[sS]') {
    git push -u origin main
    if ($LASTEXITCODE -eq 0) {
        git push origin v3.0.0
        Write-Host ''
        Write-Host '  Subido. GitHub Actions compilara la version v3.0.0 y la publicara en Releases.' -ForegroundColor Green
        Write-Host '  https://github.com/rochh3/Nitido' -ForegroundColor Green
    } else {
        Write-Host ''
        Write-Host '  No se pudo subir. Si el repositorio de GitHub ya tiene commits (por ejemplo un README creado al crearlo),' -ForegroundColor Yellow
        Write-Host '  ejecuta:  git pull origin main --allow-unrelated-histories   y despues vuelve a ejecutar este script.' -ForegroundColor Yellow
    }
} else {
    Write-Host '  Cuando quieras:  git push -u origin main --tags' -ForegroundColor DarkGray
}
Write-Host ''
