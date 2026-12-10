<div align="center">

<img src="assets/logo.png" width="96" alt="Nítido" />

# Nítido

**Limpieza, espacio y seguridad para Windows — con Claude como técnico de confianza.**

Un limpiador al estilo CCleaner, pero en vez de reglas fijas tiene a Claude investigando tu PC:
mide, analiza, te explica lo que encuentra y **te pide permiso** antes de tocar nada.

[![Compilar y publicar](https://github.com/rochh3/Nitido/actions/workflows/release.yml/badge.svg)](https://github.com/rochh3/Nitido/actions/workflows/release.yml)
![Windows 10 · 11](https://img.shields.io/badge/Windows-10%20%C2%B7%2011-0A1208?logo=windows&logoColor=00D857)
![.NET Framework 4.8](https://img.shields.io/badge/.NET%20Framework-4.8-0A1208?logo=dotnet&logoColor=00D857)
![MCP](https://img.shields.io/badge/Claude-MCP-0A1208?logo=anthropic&logoColor=00D857)
![Licencia MIT](https://img.shields.io/badge/licencia-MIT-0A1208)

<br/>

<img src="docs/img/inicio.png" alt="Pantalla de inicio de Nítido con métricas en directo y el chat de Claude" width="100%" />

</div>

---

## Índice

- [Qué hace](#qué-hace)
- [Instalación](#instalación)
- [Primer uso](#primer-uso)
- [Cómo funciona](#cómo-funciona)
- [Lo que Claude puede hacer](#lo-que-claude-puede-hacer)
- [Seguridad y privacidad](#seguridad-y-privacidad)
- [Compilar desde el código](#compilar-desde-el-código)
- [Estructura del proyecto](#estructura-del-proyecto)
- [Solución de problemas](#solución-de-problemas)
- [Licencia](#licencia)

## Qué hace

| Sección | Para qué sirve |
| --- | --- |
| **Inicio** | Procesador, RAM, red y disco **en directo** con gráficas, lo que más consume ahora mismo y un resumen del mantenimiento pendiente. |
| **Limpieza** | Temporales, papelera, caché de navegadores (Chrome, Edge, Brave, Opera, Firefox) y de apps (Discord, Spotify, Teams…), descargas de Windows Update, informes de errores, caché de shaders. |
| **Espacio** | Qué carpetas llenan cada disco (doble clic para entrar) y los archivos más grandes. Lo que borras va a la papelera. |
| **Programas** | Todo lo instalado con su **icono real**, editor, versión, tamaño y fecha. Ordena y desinstala con el desinstalador oficial. |
| **Arranque** | Qué se abre al encender el PC. Activa o desactiva igual que el Administrador de tareas (reversible). |
| **Seguridad** | Estado de Microsoft Defender, análisis rápido o completo, historial de amenazas y procesos en marcha (marca en naranja los que se ejecutan desde carpetas raras sin editor conocido). |
| **Drivers** | Dispositivos con errores o sin driver, y drivers pendientes en Windows Update. |
| **Chat con Claude** | Pregúntale lo que quieras sobre tu PC. Ves en directo cada paso que da y apruebas o rechazas cada cambio. El panel se despliega y se recoge con un clic o con **Ctrl + K**. |

<table>
<tr>
<td width="62%"><img src="docs/img/limpieza.png" alt="Sección de limpieza" /></td>
<td width="38%"><img src="docs/img/chat.png" alt="Chat con Claude pidiendo permiso" /></td>
</tr>
</table>

## Instalación

### Opción 1 — Un comando (recomendada)

Abre **PowerShell** y pega:

```powershell
irm https://raw.githubusercontent.com/rochh3/Nitido/main/install.ps1 | iex
```

Descarga la última versión, la instala en tu usuario (`%LOCALAPPDATA%\Programs\Nitido`), crea accesos directos en el menú Inicio y el Escritorio, y la registra en *Aplicaciones instaladas* para poder quitarla cuando quieras. No necesita permisos de administrador para instalarse.

### Opción 2 — Descargar el zip

Ve a [**Releases**](https://github.com/rochh3/Nitido/releases/latest), descarga `Nitido-vX.Y.Z.zip`, descomprímelo y ejecuta `install.ps1` (clic derecho → *Ejecutar con PowerShell*). También puedes abrir `Nitido.exe` directamente sin instalar.

### Opción 3 — Desde el código

```powershell
git clone https://github.com/rochh3/Nitido.git
cd nitido
.\Instalar.cmd          # o:  .\build.ps1 -Install
```

> **Requisitos:** Windows 10 u 11 (con .NET Framework 4.8, que viene de serie). Para el chat, [Claude Code](https://code.claude.com/docs/en/setup) con una cuenta de Claude: Nítido te ofrece instalarlo la primera vez.

### Desinstalar

Desde *Configuración → Aplicaciones → Nítido → Desinstalar*, o con `uninstall.ps1` (añade `-Purge` para borrar también la configuración).

## Primer uso

1. Abre Nítido y acepta el aviso de administrador. Hace falta para limpiar carpetas del sistema, leer Defender e instalar drivers.
2. Si no tienes **Claude Code**, el chat te ofrece el instalador oficial de Anthropic.
3. La primera vez, pulsa **Iniciar sesión**: se abre una terminal donde escribes `/login` y sigues los pasos en el navegador. Solo se hace una vez.
4. Escribe en el chat, o pulsa cualquier botón con ✦ (*Revisar con Claude*, *¿Qué me sobra?*…).

## Cómo funciona

```mermaid
flowchart LR
    U([Tú]) -- escribes --> APP
    subgraph APP[Nítido.exe]
        UI[Interfaz<br/>páginas · chat · aprobaciones]
        HOST[Servidor local<br/>canal con nombre]
        TOOLS[25 herramientas<br/>disco · limpieza · arranque<br/>Defender · Windows Update]
    end
    APP -- lanza en segundo plano --> CC[Claude Code<br/>claude -p · stream-json]
    CC -- MCP stdio --> MCP[NitidoMcp.exe]
    MCP -- canal local + token --> HOST
    HOST --> TOOLS
    TOOLS -- acción que cambia algo --> UI
    UI -- Aprobar / Rechazar --> TOOLS
    CC -- respuesta en directo --> UI
```

1. Escribes en el chat. Nítido ejecuta **Claude Code** sin ventana (`claude -p --output-format stream-json`) y continúa la misma conversación en cada mensaje (`--resume`).
2. Claude Code arranca **`NitidoMcp.exe`**, un servidor [MCP](https://modelcontextprotocol.io) que le ofrece las herramientas de Nítido.
3. Cuando Claude usa una herramienta, el servidor MCP se la pasa a la app por un canal local protegido. La app la ejecuta y la muestra en el chat.
4. Si la herramienta **cambia algo** (borrar, limpiar, desinstalar, tocar el arranque, cerrar un proceso, instalar drivers), aparece una tarjeta **Aprobar / Rechazar** y Claude espera tu decisión.

También puedes usar Nítido desde **Claude Desktop** o desde la **terminal**: *Conexión* (abajo a la izquierda) lo configura con un clic.

## Lo que Claude puede hacer

<details>
<summary><b>Investigar</b> — sin pedir permiso, solo lectura</summary>

| Herramienta | Qué hace |
| --- | --- |
| `resumen_sistema` | Windows, procesador, RAM, discos, gráfica, tiempo encendido |
| `listar_carpeta` · `tamanos_subcarpetas` | Contenido y tamaño de carpetas |
| `buscar_archivos_grandes` · `buscar_archivos` | Archivos grandes o por nombre |
| `info_archivo` | Tamaño, editor, **firma digital** (WinVerifyTrust) y SHA-256 |
| `leer_archivo_texto` | Logs, scripts y configuraciones |
| `analizar_basura` | Cuánto ocupa cada categoría de basura |
| `listar_aplicaciones` · `listar_arranque` | Programas instalados y de arranque |
| `listar_procesos` · `listar_conexiones_red` | Procesos con ruta y editor; conexiones TCP por proceso |
| `listar_tareas_programadas` | Tareas programadas (por defecto, las que no son de Microsoft) |
| `estado_antivirus` · `amenazas_detectadas` | Microsoft Defender |
| `analizar_con_antivirus` · `actualizar_firmas_antivirus` | Análisis rápido, completo o de una carpeta |
| `dispositivos_con_problemas` · `buscar_actualizaciones_drivers` | Hardware y Windows Update |

</details>

<details>
<summary><b>Actuar</b> — siempre con tu aprobación</summary>

| Herramienta | Qué hace |
| --- | --- |
| `limpiar_basura` | Borra las categorías elegidas |
| `enviar_a_papelera` | Envía archivos o carpetas a la **papelera** (recuperables) |
| `desinstalar_aplicacion` | Abre el desinstalador oficial del programa |
| `cambiar_arranque` | Activa o desactiva programas del arranque (reversible) |
| `finalizar_proceso` | Cierra un proceso |
| `instalar_drivers` | Descarga e instala drivers de Windows Update |

</details>

## Seguridad y privacidad

- **Nada cambia sin tu permiso.** Cada acción que modifica el sistema espera a que pulses *Aprobar* en la app.
- **Rutas protegidas.** `enviar_a_papelera` rechaza siempre la carpeta de Windows, Program Files, la raíz de los discos, las carpetas principales de tu usuario y archivos como `pagefile.sys`, aunque Claude lo pida.
- **Recuperable.** Lo que se borra fuera de la limpieza de basura va a la papelera.
- **Claude, acotado.** En el chat solo tiene las herramientas de Nítido y la búsqueda web (`--tools "WebSearch,WebFetch"`, `--strict-mcp-config`): no tiene consola ni puede editar archivos por su cuenta.
- **Canal local protegido.** La app y `NitidoMcp.exe` se comunican por un *named pipe* local con un token aleatorio por sesión.
- **Qué sale de tu PC.** Solo lo que Claude lee con las herramientas (por ejemplo nombres de carpetas o la lista de procesos) viaja a Anthropic como parte de la conversación, igual que en cualquier chat con Claude. Nítido no tiene servidores propios ni telemetría.

## Compilar desde el código

No hace falta Visual Studio: Windows trae el compilador de C# de .NET Framework.

```powershell
.\build.ps1             # deja Nitido.exe y NitidoMcp.exe en .\dist
.\build.ps1 -Install    # compila e instala
```

En Linux o macOS, con Mono, puedes compilar y ver la interfaz con datos de ejemplo:

```bash
./build.sh
mono dist/Nitido.exe --demo
```

### Publicar en GitHub

Si la carpeta aún no es un repositorio, haz doble clic en **`Preparar-Git.cmd`**: crea el primer commit y la etiqueta `v3.0.0`, y si tienes la [CLI de GitHub](https://cli.github.com) (`gh`) lo sube por ti.

Cada `git push` compila en GitHub Actions. Al crear una etiqueta `vX.Y.Z`, publica automáticamente la versión con el zip listo para instalar:

```bash
git tag v3.0.1 && git push --tags
```

## Estructura del proyecto

```
nitido/
├── src/
│   ├── Nitido/                 # la aplicación (WinForms, C# 5, .NET Framework 4.8)
│   │   ├── MainForm.cs         # ventana, barra lateral, franja de estado
│   │   ├── Pages.cs            # Inicio, Limpieza, Espacio, Programas, Arranque, Seguridad, Drivers
│   │   ├── ClaudePanel.cs      # chat, actividad en directo, tarjetas de aprobación
│   │   ├── ClaudeSession.cs    # Claude Code en segundo plano (stream-json)
│   │   ├── Mcp.cs              # servidor local para NitidoMcp y lanzador de Claude
│   │   ├── Claude.cs           # ejecución de las herramientas (con aprobaciones)
│   │   ├── Shared.cs           # definición de herramientas e instrucciones (compartido)
│   │   ├── Sys.cs              # motor: limpieza, apps, arranque, Defender, drivers…
│   │   ├── Metrics.cs          # métricas en directo e iconos
│   │   ├── Backdrop.cs         # fondo artístico y efecto cristal
│   │   └── Controls.cs · Ui.cs · Widgets.cs   # tema y componentes visuales
│   └── NitidoMcp/
│       └── McpBridge.cs        # servidor MCP (stdio, JSON-RPC 2.0)
├── assets/                     # icono y logo
├── docs/img/                   # capturas
├── build.ps1 · build.sh        # compilación
├── install.ps1 · uninstall.ps1 · Instalar.cmd
├── Preparar-Git.cmd           # crea el repositorio y lo sube a GitHub
└── .github/workflows/release.yml
```

## Solución de problemas

<details>
<summary><b>El chat dice que no encuentra Claude Code</b></summary>

Pulsa *Instalar Claude Code* en el chat o ejecuta en PowerShell `irm https://claude.ai/install.ps1 | iex`. Después cierra y vuelve a abrir Nítido.
</details>

<details>
<summary><b>El chat pide iniciar sesión</b></summary>

Pulsa *Iniciar sesión*: se abre una terminal con Claude Code. Escribe `/login`, completa el proceso en el navegador y vuelve a Nítido.
</details>

<details>
<summary><b>Claude no usa las herramientas o aparece «Claude en espera»</b></summary>

Mira el registro en `%APPDATA%\Nitido\registro.txt`. Ahí se apunta cada conexión entre Claude, `NitidoMcp.exe` y la app. Comprueba también que `Nitido.exe` y `NitidoMcp.exe` están en la misma carpeta.
</details>

<details>
<summary><b>Quiero el fondo quieto</b></summary>

El fondo se mueve muy despacio y solo mientras Nítido es la ventana activa. Se queda quieto si desactivas *Configuración → Accesibilidad → Efectos visuales → Efectos de animación* en Windows, o si creas la variable de entorno `NITIDO_FONDO_QUIETO=1`.
</details>

<details>
<summary><b>Windows SmartScreen avisa al abrirlo</b></summary>

Los ejecutables no están firmados con un certificado de editor. Pulsa *Más información → Ejecutar de todas formas*, o compílalo tú mismo desde el código.
</details>

## Licencia

[MIT](LICENSE) © 2026 Alberto Rocha Sánchez.

Nítido es un proyecto personal y no está afiliado a Anthropic ni a Microsoft. *Claude* es una marca de Anthropic; *Windows* y *Microsoft Defender* son marcas de Microsoft.
