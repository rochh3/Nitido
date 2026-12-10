using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace Nitido
{
    // =============================================================
    //  Servidor local: recibe las peticiones de NitidoMcp.exe (el
    //  servidor MCP que lanza Claude) y ejecuta las herramientas aquí,
    //  donde el usuario ve la actividad y aprueba las acciones.
    // =============================================================
    public static class McpHost
    {
        public const string PipeName = "NitidoMcp";
        public static IChatUi Ui;
        public static event Action<int> ClientsChanged;
        static int clients;
        static string token;

        public static string Dir { get { var d = Path.Combine(Env.Roaming, "Nitido"); Directory.CreateDirectory(d); return d; } }
        public static string TokenFile { get { return Path.Combine(Dir, "mcp.token"); } }

        public static void Log(string msg)
        {
            try { File.AppendAllText(Path.Combine(Dir, "registro.txt"), DateTime.Now.ToString("dd/MM HH:mm:ss") + " [app] " + msg + Environment.NewLine); } catch { }
        }

        public static void Start()
        {
            Log("Nítido iniciado (administrador: " + Program.IsAdmin + ")");
            token = Guid.NewGuid().ToString("N");
            try { File.WriteAllText(TokenFile, token); } catch { }
            var t = new Thread(AcceptLoop) { IsBackground = true, Name = "mcp-host" };
            t.Start();
        }

        static PipeSecurity Security()
        {
            var ps = new PipeSecurity();
            ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null), PipeAccessRights.ReadWrite | PipeAccessRights.Synchronize, AccessControlType.Allow));
            ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
            ps.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
            return ps;
        }

        static void AcceptLoop()
        {
            while (true)
            {
                NamedPipeServerStream server = null;
                try
                {
                    try { server = new NamedPipeServerStream(PipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte, PipeOptions.None, 65536, 65536, Security()); }
                    catch (Exception ex) { Log("pipe con permisos falló: " + ex.Message); server = new NamedPipeServerStream(PipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances); }
                    server.WaitForConnection();
                    var s = server;
                    var t = new Thread(() => Handle(s)) { IsBackground = true };
                    t.SetApartmentState(ApartmentState.STA); // COM (Windows Update, accesos directos)
                    t.Start();
                }
                catch { try { if (server != null) server.Dispose(); } catch { } Thread.Sleep(1000); }
            }
        }

        static void Handle(NamedPipeServerStream pipe)
        {
            var enc = new UTF8Encoding(false);
            bool counted = false;
            try
            {
                using (pipe)
                using (var reader = new StreamReader(pipe, enc))
                using (var writer = new StreamWriter(pipe, enc) { AutoFlush = true })
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        Dictionary<string, object> req;
                        try { req = Json.Obj(Json.Parse(line)); } catch { continue; }
                        object result = null; string error = null;
                        if (Json.Str(req, "token") != token) { error = "Token no válido. Reinicia Claude."; Log("token no válido"); }
                        else
                        {
                            if (!counted) { counted = true; SetClients(+1); Log("Claude conectado"); }
                            string method = Json.Str(req, "method");
                            var prm = Json.Obj(req.ContainsKey("params") ? req["params"] : null);
                            if (method == "hello") result = "ok";
                            else if (method == "tools/call") result = CallTool(prm);
                            else error = "Método desconocido";
                        }
                        var resp = new Dictionary<string, object>();
                        if (error != null) resp["error"] = error; else resp["result"] = result;
                        writer.WriteLine(Json.Ser(resp));
                    }
                }
            }
            catch { }
            finally { if (counted) SetClients(-1); }
        }

        static void SetClients(int delta)
        {
            int n = Interlocked.Add(ref clients, delta);
            var h = ClientsChanged; if (h != null) try { h(n); } catch { }
        }
        public static int Clients { get { return clients; } }

        static object CallTool(Dictionary<string, object> prm)
        {
            string name = Json.Str(prm, "name");
            var args = Json.Obj(prm.ContainsKey("arguments") ? prm["arguments"] : null);
            string text; bool isError = false;
            try { text = Tools.Execute(name, args, Ui); }
            catch (Exception ex) { text = "Error: " + ex.Message; isError = true; }
            if (text.Length > 30000) text = text.Substring(0, 30000) + "\n…(recortado; pide algo más concreto)";
            return new Dictionary<string, object> {
                { "content", new List<object> { new Dictionary<string, object> { { "type", "text" }, { "text", text } } } },
                { "isError", isError } };
        }
    }

    // =============================================================
    //  Abrir Claude (Claude Code en terminal, o Claude Desktop)
    // =============================================================
    public static class ClaudeLink
    {
        public static string AppDir { get { return Path.GetDirectoryName(System.Windows.Forms.Application.ExecutablePath); } }
        public static string BridgePath { get { return Path.Combine(AppDir, "NitidoMcp.exe"); } }

        public static string Mode
        {
            get { try { var f = Path.Combine(McpHost.Dir, "modo.txt"); if (File.Exists(f)) return File.ReadAllText(f).Trim(); } catch { } return FindClaude() != null ? "terminal" : "desktop"; }
            set { try { File.WriteAllText(Path.Combine(McpHost.Dir, "modo.txt"), value); } catch { } }
        }

        public static string OverridePath; // solo para pruebas
        public static string FindClaude()
        {
            if (OverridePath != null) return OverridePath;
            var cands = new List<string> {
                Path.Combine(Env.User, @".local\bin\claude.exe"),
                Path.Combine(Env.Local, @"Microsoft\WinGet\Links\claude.exe"),
                Path.Combine(Env.Roaming, @"npm\claude.cmd") };
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
            {
                if (string.IsNullOrWhiteSpace(dir)) continue;
                try { cands.Add(Path.Combine(dir.Trim(), "claude.exe")); cands.Add(Path.Combine(dir.Trim(), "claude.cmd")); } catch { }
            }
            // PATH del usuario (puede no estar en el de este proceso si se instaló después)
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey("Environment"))
                {
                    string up = k == null ? null : k.GetValue("Path") as string;
                    if (up != null) foreach (var dir in Environment.ExpandEnvironmentVariables(up).Split(';'))
                            if (!string.IsNullOrWhiteSpace(dir)) try { cands.Add(Path.Combine(dir.Trim(), "claude.exe")); } catch { }
                }
            }
            catch { }
            return cands.FirstOrDefault(File.Exists);
        }

        static string SessionDir { get { var d = Path.Combine(McpHost.Dir, "sesion"); Directory.CreateDirectory(d); return d; } }

        public static string WriteMcpConfig()
        {
            var cfg = new Dictionary<string, object> {
                { "mcpServers", new Dictionary<string, object> {
                    { "nitido", new Dictionary<string, object> { { "type", "stdio" }, { "command", BridgePath }, { "args", new List<object>() } } } } } };
            string path = Path.Combine(McpHost.Dir, "mcp.json");
            File.WriteAllText(path, Json.Ser(cfg), new UTF8Encoding(false));
            return path;
        }

        const string ExtraPrompt = "Estás abierto desde la app Nítido. Responde siempre en español de España. Para todo lo relacionado con el PC del usuario (espacio, limpieza, programas, arranque, procesos, antivirus, drivers) usa las herramientas del servidor MCP «nitido». Empieza las tareas investigando con ellas y explica lo que encuentres de forma clara.";

        // Abre Claude Code en una terminal nueva, ya conectado a Nítido
        public static string OpenTerminal(string initialPrompt)
        {
            string claude = FindClaude();
            if (claude == null) return "No encuentro Claude Code instalado.";
            if (!File.Exists(BridgePath)) return "Falta NitidoMcp.exe junto a Nitido.exe.";
            string mcp = WriteMcpConfig();
            string promptFile = Path.Combine(McpHost.Dir, "instrucciones.md");
            File.WriteAllText(promptFile, ExtraPrompt, new UTF8Encoding(false));
            var sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 >nul");
            sb.AppendLine("title Claude · Nítido");
            sb.AppendLine("cd /d \"" + SessionDir + "\"");
            string cmd = "\"" + claude + "\" --mcp-config \"" + mcp + "\" --allowedTools \"mcp__nitido\" --append-system-prompt-file \"" + promptFile + "\"";
            if (!string.IsNullOrWhiteSpace(initialPrompt))
                cmd += " \"" + initialPrompt.Replace("\"", "'").Replace("%", "%%").Replace("\r", " ").Replace("\n", " ") + "\"";
            sb.AppendLine(cmd);
            string launcher = Path.Combine(McpHost.Dir, "abrir-claude.cmd");
            File.WriteAllText(launcher, sb.ToString(), new UTF8Encoding(false));
            StartAsUser(launcher);
            return null;
        }

        public static void InstallClaudeCode()
        {
            string f = Path.Combine(McpHost.Dir, "instalar-claude.cmd");
            File.WriteAllText(f, "@echo off\r\ntitle Instalar Claude Code\r\necho Instalando Claude Code (instalador oficial de Anthropic)...\r\necho.\r\npowershell -NoProfile -ExecutionPolicy Bypass -Command \"irm https://claude.ai/install.ps1 | iex\"\r\necho.\r\necho Listo. Vuelve a Nitido y pulsa \"Abrir Claude\". La primera vez te pedira iniciar sesion.\r\npause\r\n", new UTF8Encoding(false));
            StartAsUser(f);
        }

        // Si Nítido corre como administrador, abrimos Claude como usuario normal (a través del Explorador)
        static void StartAsUser(string file)
        {
            if (Program.IsAdmin) Process.Start("explorer.exe", "\"" + file + "\"");
            else Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
        }

        // Añade Nítido a Claude Desktop (claude_desktop_config.json)
        public static string AddToDesktop()
        {
            var paths = new List<string> { Path.Combine(Env.Roaming, "Claude") };
            try
            {
                string pk = Path.Combine(Env.Local, "Packages");
                if (Directory.Exists(pk))
                    foreach (var d in Directory.GetDirectories(pk, "Claude_*"))
                        paths.Add(Path.Combine(d, @"LocalCache\Roaming\Claude"));
            }
            catch { }
            var written = new List<string>();
            foreach (var dir in paths)
            {
                if (!Directory.Exists(dir)) continue;
                string file = Path.Combine(dir, "claude_desktop_config.json");
                try
                {
                    Dictionary<string, object> root = File.Exists(file) ? Json.Obj(Json.Parse(File.ReadAllText(file))) : new Dictionary<string, object>();
                    if (File.Exists(file)) File.Copy(file, file + ".bak-nitido", true);
                    var servers = Json.Obj(root.ContainsKey("mcpServers") ? root["mcpServers"] : null);
                    servers["nitido"] = new Dictionary<string, object> { { "command", BridgePath }, { "args", new List<object>() } };
                    root["mcpServers"] = servers;
                    File.WriteAllText(file, Json.Ser(root), new UTF8Encoding(false));
                    written.Add(file);
                }
                catch (Exception ex) { return "No se pudo escribir la configuración de Claude Desktop: " + ex.Message; }
            }
            if (written.Count == 0) return "No encuentro Claude Desktop instalado en este usuario.";
            return null;
        }

        public static void OpenDesktop()
        {
            try
            {
                string exe = Path.Combine(Env.Local, @"AnthropicClaude\claude.exe");
                if (File.Exists(exe)) { Process.Start("explorer.exe", "\"" + exe + "\""); return; }
                Process.Start("explorer.exe", "claude://");
            }
            catch { }
        }
    }
}
