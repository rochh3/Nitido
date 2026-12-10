<#
.SYNOPSIS
    Desinstala Nitido de tu usuario.

.EXAMPLE
    .\uninstall.ps1            # quita el programa y sus accesos directos
    .\uninstall.ps1 -Purge     # ademas borra su configuracion y registros (%APPDATA%\Nitido)
#>
param([switch]$Purge)

$ErrorActionPreference = 'Continue'
$AppName = 'N' + [char]0xED + 'tido'
$dest = Join-Path $env:LOCALAPPDATA 'Programs\Nitido'

Write-Host ''
Write-Host '  Nitido - desinstalador' -ForegroundColor Green
Write-Host ''

Get-Process -Name Nitido, NitidoMcp -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 600

foreach ($lnk in @((Join-Path ([Environment]::GetFolderPath('Programs')) ($AppName + '.lnk')), (Join-Path ([Environment]::GetFolderPath('Desktop')) ($AppName + '.lnk')))) {
    if (Test-Path $lnk) { Remove-Item $lnk -Force }
}
Remove-Item 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Nitido' -Recurse -Force -ErrorAction SilentlyContinue

# Quitar Nitido de Claude Desktop si se anadio
foreach ($cfg in @((Join-Path $env:APPDATA 'Claude\claude_desktop_config.json'))) {
    if (Test-Path $cfg) {
        try {
            $j = Get-Content $cfg -Raw | ConvertFrom-Json
            if ($j.mcpServers -and $j.mcpServers.PSObject.Properties['nitido']) {
                $j.mcpServers.PSObject.Properties.Remove('nitido')
                $j | ConvertTo-Json -Depth 20 | Set-Content $cfg -Encoding UTF8
                Write-Host '  Quitado de Claude Desktop' -ForegroundColor DarkGray
            }
        } catch { }
    }
}

if ($Purge) { Remove-Item (Join-Path $env:APPDATA 'Nitido') -Recurse -Force -ErrorAction SilentlyContinue; Write-Host '  Configuracion borrada' -ForegroundColor DarkGray }

# El propio script vive en la carpeta: se borra al final
Set-Location $env:TEMP
Remove-Item $dest -Recurse -Force -ErrorAction SilentlyContinue
Write-Host '  Nitido se ha desinstalado.' -ForegroundColor Green
Write-Host ''
