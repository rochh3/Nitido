<#
.SYNOPSIS
    Compila Nitido con el compilador de C# que ya trae Windows (.NET Framework 4.x).
    No necesitas Visual Studio ni instalar nada.

.EXAMPLE
    .\build.ps1              # compila en .\dist
    .\build.ps1 -Install     # compila e instala en tu usuario
#>
param([switch]$Install)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'No encuentro csc.exe de .NET Framework 4.x. Activa ".NET Framework 4.8" en "Caracteristicas de Windows".' }

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
$icon = Join-Path $root 'assets\nitido.ico'
$refs = @('System.Windows.Forms.dll', 'System.Drawing.dll', 'System.Core.dll', 'System.Management.dll',
          'Microsoft.VisualBasic.dll', 'Microsoft.CSharp.dll', 'System.Web.Extensions.dll', 'System.Security.dll') | ForEach-Object { "/r:$_" }

Write-Host ''
Write-Host '  Nitido - compilando' -ForegroundColor Green
Write-Host ''

$app = Get-ChildItem (Join-Path $root 'src\Nitido') -Filter *.cs | ForEach-Object { $_.FullName }
& $csc /nologo /target:winexe /optimize+ /platform:anycpu "/win32icon:$icon" "/out:$dist\Nitido.exe" $refs $app
if ($LASTEXITCODE -ne 0) { throw 'Error compilando Nitido.exe' }
Write-Host '  OK  dist\Nitido.exe' -ForegroundColor Green

& $csc /nologo /target:exe /optimize+ /platform:anycpu "/win32icon:$icon" "/out:$dist\NitidoMcp.exe" /r:System.Core.dll /r:System.Web.Extensions.dll `
    (Join-Path $root 'src\Nitido\Shared.cs') (Join-Path $root 'src\NitidoMcp\McpBridge.cs')
if ($LASTEXITCODE -ne 0) { throw 'Error compilando NitidoMcp.exe' }
Write-Host '  OK  dist\NitidoMcp.exe' -ForegroundColor Green

Copy-Item (Join-Path $root 'install.ps1'), (Join-Path $root 'uninstall.ps1') $dist -Force
Write-Host ''

if ($Install) { & (Join-Path $root 'install.ps1') -Source $dist }
else { Write-Host '  Para instalarlo:  .\install.ps1   (o doble clic en Instalar.cmd)' -ForegroundColor DarkGray; Write-Host '' }
