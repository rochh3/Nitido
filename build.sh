#!/usr/bin/env bash
# Compila Nítido en Linux/macOS con Mono (útil para CI o para probar la interfaz con --demo).
# Requiere: mono-devel  (apt install mono-devel)
set -euo pipefail
cd "$(dirname "$0")"
mkdir -p dist
REFS="-r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Core.dll -r:System.Management.dll -r:Microsoft.VisualBasic.dll -r:Microsoft.CSharp.dll -r:System.Web.Extensions.dll -r:System.Security.dll"
mcs -langversion:5 -sdk:4.5 -target:winexe -optimize+ -win32icon:assets/nitido.ico -out:dist/Nitido.exe $REFS -nowarn:219,414 src/Nitido/*.cs
mcs -langversion:5 -sdk:4.5 -target:exe -optimize+ -win32icon:assets/nitido.ico -out:dist/NitidoMcp.exe -r:System.Core.dll -r:System.Web.Extensions.dll src/Nitido/Shared.cs src/NitidoMcp/McpBridge.cs
cp install.ps1 uninstall.ps1 dist/
echo "OK -> dist/Nitido.exe, dist/NitidoMcp.exe"
echo "Vista previa de la interfaz: mono dist/Nitido.exe --demo"
