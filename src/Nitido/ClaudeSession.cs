using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace Nitido
{
    // =============================================================
    //  Claude Code en segundo plano (sin terminal).
    //  Cada mensaje lanza «claude -p» con salida stream-json y
    //  --resume para continuar la misma conversación.
    // =============================================================
    public class ClaudeSession
    {
        public string SessionId;
        public volatile bool Busy;
        Process proc;
        bool gotDeltas;

        public event Action<string> TextStart;            // empieza un bloque de texto de Claude
        public event Action<string> TextDelta;            // llega más texto
        public event Action<string> FullText;             // texto completo (si no hubo streaming)
        public event Action<string, string> ToolUse;      // herramienta que no es de Nítido (p.ej. búsqueda web)
        public event Action<bool, string> Finished;       // fin del turno: error?, texto
        public event Action<string> Status;               // estado técnico (conectando, reintentando…)

        const string Extra = "Estás integrado en la app Nítido: el usuario te habla desde su chat y ve en directo cada herramienta que usas. Responde siempre en español de España, claro y sin jerga. Para todo lo relacionado con el PC usa las herramientas del servidor MCP «nitido». Formato: párrafos cortos y listas breves; nada de tablas grandes.";

        public void Send(string text)
        {
            if (Busy) return;
            Busy = true; gotDeltas = false;
            var t = new Thread(() =>
            {
                try { Run(text); }
                catch (Exception ex) { Fire(Finished, true, "No se pudo ejecutar Claude: " + ex.Message); }
                finally { Busy = false; }
            }) { IsBackground = true };
            t.Start();
        }

        public void Cancel()
        {
            try
            {
                if (proc != null && !proc.HasExited)
                    Process.Start(new ProcessStartInfo("taskkill", "/T /F /PID " + proc.Id) { CreateNoWindow = true, UseShellExecute = false }).WaitForExit(5000);
            }
            catch { }
        }

        public void Reset() { Cancel(); SessionId = null; }

        static string Q(string s) { return "\"" + s.Replace("\"", "\\\"") + "\""; }

        void Run(string text)
        {
            string claude = ClaudeLink.FindClaude();
            if (claude == null) { Fire(Finished, true, "NO_INSTALADO"); return; }
            string mcp = ClaudeLink.WriteMcpConfig();
            string promptFile = Path.Combine(McpHost.Dir, "instrucciones-chat.md");
            File.WriteAllText(promptFile, Extra, new UTF8Encoding(false));
            string session = Path.Combine(McpHost.Dir, "sesion"); Directory.CreateDirectory(session);

            var args = new StringBuilder();
            args.Append("-p --output-format stream-json --verbose --include-partial-messages");
            args.Append(" --mcp-config ").Append(Q(mcp)).Append(" --strict-mcp-config");
            args.Append(" --allowedTools ").Append(Q("mcp__nitido,WebSearch,WebFetch"));
            args.Append(" --tools ").Append(Q("WebSearch,WebFetch"));
            args.Append(" --append-system-prompt-file ").Append(Q(promptFile));
            if (!string.IsNullOrEmpty(SessionId)) args.Append(" --resume ").Append(Q(SessionId));

            var psi = new ProcessStartInfo
            {
                FileName = claude, Arguments = args.ToString(), WorkingDirectory = session,
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = new UTF8Encoding(false), StandardErrorEncoding = new UTF8Encoding(false)
            };
            if (claude.EndsWith(".cmd", StringComparison.OrdinalIgnoreCase)) { psi.FileName = "cmd.exe"; psi.Arguments = "/c \"" + Q(claude) + " " + args + "\""; }

            McpHost.Log("chat: lanzando Claude Code");
            Fire(Status, "Pensando…");
            proc = Process.Start(psi);
            var errText = new StringBuilder();
            proc.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (errText) errText.AppendLine(e.Data); };
            proc.BeginErrorReadLine();

            // El mensaje va por stdin (así no hay problemas con comillas ni acentos)
            var bytes = new UTF8Encoding(false).GetBytes(text);
            proc.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
            proc.StandardInput.BaseStream.Flush();
            proc.StandardInput.Close();

            bool gotResult = false;
            string line;
            while ((line = proc.StandardOutput.ReadLine()) != null)
            {
                if (line.Length == 0 || line[0] != '{') continue;
                Dictionary<string, object> ev;
                try { ev = Json.Obj(Json.Parse(line)); } catch { continue; }
                if (Handle(ev)) gotResult = true;
            }
            proc.WaitForExit(10000);
            if (!gotResult)
            {
                string err; lock (errText) err = errText.ToString().Trim();
                McpHost.Log("chat: Claude terminó sin resultado. " + err);
                Fire(Finished, true, string.IsNullOrEmpty(err) ? "Claude se detuvo sin responder." : err);
            }
        }

        // Devuelve true si es el evento final del turno
        bool Handle(Dictionary<string, object> ev)
        {
            string type = Json.Str(ev, "type");
            bool sub = ev.ContainsKey("parent_tool_use_id") && ev["parent_tool_use_id"] != null;
            switch (type)
            {
                case "system":
                    {
                        string st = Json.Str(ev, "subtype");
                        if (st == "init")
                        {
                            SessionId = Json.Str(ev, "session_id", SessionId);
                            foreach (var o in Json.List(ev.ContainsKey("mcp_servers") ? ev["mcp_servers"] : null))
                            {
                                var srv = Json.Obj(o);
                                if (Json.Str(srv, "name") == "nitido" && Json.Str(srv, "status") != "connected")
                                    McpHost.Log("chat: servidor nitido en estado " + Json.Str(srv, "status"));
                            }
                        }
                        else if (st == "api_retry") Fire(Status, "Reintentando la conexión con Claude…");
                        return false;
                    }
                case "stream_event":
                    {
                        if (sub) return false;
                        var e = Json.Obj(ev.ContainsKey("event") ? ev["event"] : null);
                        string et = Json.Str(e, "type");
                        if (et == "content_block_start")
                        {
                            var cb = Json.Obj(e.ContainsKey("content_block") ? e["content_block"] : null);
                            if (Json.Str(cb, "type") == "text") { gotDeltas = true; Fire(TextStart, Json.Str(cb, "text", "")); }
                        }
                        else if (et == "content_block_delta")
                        {
                            var d = Json.Obj(e.ContainsKey("delta") ? e["delta"] : null);
                            if (Json.Str(d, "type") == "text_delta") Fire(TextDelta, Json.Str(d, "text", ""));
                        }
                        return false;
                    }
                case "assistant":
                    {
                        if (sub) return false;
                        var msg = Json.Obj(ev.ContainsKey("message") ? ev["message"] : null);
                        foreach (var o in Json.List(msg.ContainsKey("content") ? msg["content"] : null))
                        {
                            var b = Json.Obj(o);
                            string bt = Json.Str(b, "type");
                            if (bt == "text" && !gotDeltas) Fire(FullText, Json.Str(b, "text", ""));
                            else if (bt == "tool_use")
                            {
                                string name = Json.Str(b, "name", "");
                                if (!name.StartsWith("mcp__nitido__"))
                                {
                                    var input = Json.Obj(b.ContainsKey("input") ? b["input"] : null);
                                    Fire(ToolUse, name, Json.Str(input, "query") ?? Json.Str(input, "url") ?? "");
                                }
                            }
                        }
                        return false;
                    }
                case "result":
                    {
                        SessionId = Json.Str(ev, "session_id", SessionId);
                        bool isError = Json.Bool(ev, "is_error", false) || (Json.Str(ev, "subtype") ?? "success") != "success";
                        string res = Json.Str(ev, "result", "");
                        Fire(Finished, isError, isError ? (string.IsNullOrEmpty(res) ? "Claude no pudo completar la respuesta (" + Json.Str(ev, "subtype") + ")." : res) : "");
                        return true;
                    }
            }
            return false;
        }

        void Fire(Action<string> a, string s) { var h = a; if (h != null) try { h(s); } catch { } }
        void Fire(Action<bool, string> a, bool b, string s) { var h = a; if (h != null) try { h(b, s); } catch { } }
        void Fire(Action<string, string> a, string x, string y) { var h = a; if (h != null) try { h(x, y); } catch { } }
    }
}
