using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;

[assembly: System.Reflection.AssemblyTitle("Nítido MCP")]
[assembly: System.Reflection.AssemblyVersion("3.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("3.0.0.0")]

namespace Nitido
{
    // =============================================================
    //  NitidoMcp.exe: servidor MCP (stdio, JSON-RPC 2.0).
    //  Claude Code / Claude Desktop lo lanzan. Responde initialize y
    //  tools/list por sí mismo y reenvía tools/call a la app Nítido.
    // =============================================================
    static class Bridge
    {
        static StreamWriter stdout;
        static readonly object outLock = new object();
        static NamedPipeClientStream pipe;
        static StreamReader pipeIn;
        static StreamWriter pipeOut;
        static readonly object pipeLock = new object();

        static void Log(string s)
        {
            try { Console.Error.WriteLine("[nitido] " + s); } catch { }
            try { File.AppendAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Nitido", "registro.txt"), DateTime.Now.ToString("dd/MM HH:mm:ss") + " [mcp] " + s + Environment.NewLine); } catch { }
        }

        // Mantiene la conexión con la app abierta mientras Claude esté abierto (para que se vea «Conectado»)
        static void KeepAlive()
        {
            while (true)
            {
                lock (pipeLock)
                {
                    if (pipe == null || !pipe.IsConnected)
                    {
                        Close();
                        string err;
                        if (TryConnect(800)) { if (Hello(out err)) Log("conectado con Nítido"); else Log("saludo rechazado: " + err); }
                    }
                }
                Thread.Sleep(4000);
            }
        }

        static void Main()
        {
            var enc = new UTF8Encoding(false);
            var stdin = new StreamReader(Console.OpenStandardInput(), enc);
            stdout = new StreamWriter(Console.OpenStandardOutput(), enc) { AutoFlush = true, NewLine = "\n" };
            Log("servidor MCP iniciado");
            new Thread(KeepAlive) { IsBackground = true }.Start();
            string line;
            while ((line = stdin.ReadLine()) != null)
            {
                if (line.Trim().Length == 0) continue;
                Dictionary<string, object> msg;
                try { msg = Json.Obj(Json.Parse(line)); }
                catch { Send(Error(null, -32700, "JSON no válido")); continue; }
                if (!msg.ContainsKey("id")) continue; // notificación
                object id = msg["id"];
                string method = Json.Str(msg, "method");
                var prm = Json.Obj(msg.ContainsKey("params") ? msg["params"] : null);
                if (method == "tools/call")
                {
                    // Las herramientas pueden tardar (o esperar a que el usuario apruebe): en su propio hilo
                    var t = new Thread(() => Send(ToolCall(id, prm))) { IsBackground = true };
                    t.Start();
                    continue;
                }
                Send(Handle(id, method, prm));
            }
        }

        static Dictionary<string, object> Handle(object id, string method, Dictionary<string, object> prm)
        {
            switch (method)
            {
                case "initialize":
                    return Result(id, new Dictionary<string, object> {
                        { "protocolVersion", Json.Str(prm, "protocolVersion", "2025-06-18") },
                        { "capabilities", new Dictionary<string, object> { { "tools", new Dictionary<string, object> { { "listChanged", false } } } } },
                        { "serverInfo", new Dictionary<string, object> { { "name", "nitido" }, { "title", "Nítido" }, { "version", "3.0.0" } } },
                        { "instructions", ToolDefs.Instructions() } });
                case "ping":
                    return Result(id, new Dictionary<string, object>());
                case "tools/list":
                    var tools = new List<object>();
                    foreach (var o in ToolDefs.Definitions())
                    {
                        var d = (Dictionary<string, object>)o;
                        tools.Add(new Dictionary<string, object> { { "name", d["name"] }, { "description", d["description"] }, { "inputSchema", d["input_schema"] } });
                    }
                    return Result(id, new Dictionary<string, object> { { "tools", tools } });
                case "resources/list": return Result(id, new Dictionary<string, object> { { "resources", new List<object>() } });
                case "prompts/list": return Result(id, new Dictionary<string, object> { { "prompts", new List<object>() } });
                default:
                    return Error(id, -32601, "Método no soportado: " + method);
            }
        }

        static Dictionary<string, object> ToolCall(object id, Dictionary<string, object> prm)
        {
            string err;
            object res = Forward("tools/call", prm, out err);
            if (err != null)
                return Result(id, new Dictionary<string, object> {
                    { "content", new List<object> { new Dictionary<string, object> { { "type", "text" }, { "text", err } } } },
                    { "isError", true } });
            return Result(id, res);
        }

        // ---- Comunicación con la app ----
        static object Forward(string method, Dictionary<string, object> prm, out string error)
        {
            error = null;
            lock (pipeLock)
            {
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    if (!EnsureConnected(out error)) return null;
                    try
                    {
                        pipeOut.WriteLine(Json.Ser(new Dictionary<string, object> { { "token", Token() }, { "method", method }, { "params", prm } }));
                        string line = pipeIn.ReadLine();
                        if (line == null) throw new IOException("conexión cerrada");
                        var resp = Json.Obj(Json.Parse(line));
                        if (resp.ContainsKey("error")) { error = Json.Str(resp, "error"); return null; }
                        return resp["result"];
                    }
                    catch (Exception ex) { Log("pipe: " + ex.Message); Close(); error = "Se perdió la conexión con Nítido."; }
                }
                return null;
            }
        }

        static string Token()
        {
            try { return File.ReadAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Nitido", "mcp.token")).Trim(); }
            catch { return ""; }
        }

        static void Close()
        {
            try { if (pipe != null) pipe.Dispose(); } catch { }
            pipe = null; pipeIn = null; pipeOut = null;
        }

        static bool EnsureConnected(out string error)
        {
            error = null;
            if (pipe != null && pipe.IsConnected) return true;
            Close();
            if (TryConnect(1500)) return Hello(out error);
            // Nítido no está abierto: lo abrimos y esperamos (puede salir el aviso de administrador)
            try
            {
                string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Nitido.exe");
                if (File.Exists(exe)) { Log("abriendo Nítido"); Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true }); }
            }
            catch (Exception ex) { Log("no se pudo abrir Nítido: " + ex.Message); }
            var until = DateTime.Now.AddSeconds(90);
            while (DateTime.Now < until)
            {
                if (TryConnect(2000)) return Hello(out error);
                Thread.Sleep(1000);
            }
            error = "No puedo comunicarme con la app Nítido. Ábrela (y acepta el aviso de administrador) y vuelve a intentarlo.";
            return false;
        }

        static bool TryConnect(int ms)
        {
            try
            {
                var p = new NamedPipeClientStream(".", "NitidoMcp", PipeDirection.InOut);
                p.Connect(ms);
                var enc = new UTF8Encoding(false);
                pipe = p; pipeIn = new StreamReader(p, enc); pipeOut = new StreamWriter(p, enc) { AutoFlush = true };
                return true;
            }
            catch (UnauthorizedAccessException ex) { Log("sin permiso para conectar con Nítido: " + ex.Message); Close(); return false; }
            catch (TimeoutException) { Close(); return false; }
            catch (Exception ex) { Log("error al conectar: " + ex.Message); Close(); return false; }
        }

        static bool Hello(out string error)
        {
            error = null;
            try
            {
                pipeOut.WriteLine(Json.Ser(new Dictionary<string, object> { { "token", Token() }, { "method", "hello" }, { "params", new Dictionary<string, object>() } }));
                var resp = Json.Obj(Json.Parse(pipeIn.ReadLine()));
                if (resp.ContainsKey("error")) { error = Json.Str(resp, "error"); Close(); return false; }
                return true;
            }
            catch (Exception ex) { error = "Error conectando con Nítido: " + ex.Message; Close(); return false; }
        }

        // ---- JSON-RPC ----
        static Dictionary<string, object> Result(object id, object result) { return new Dictionary<string, object> { { "jsonrpc", "2.0" }, { "id", id }, { "result", result } }; }
        static Dictionary<string, object> Error(object id, int code, string message)
        {
            return new Dictionary<string, object> { { "jsonrpc", "2.0" }, { "id", id }, { "error", new Dictionary<string, object> { { "code", code }, { "message", message } } } };
        }
        static void Send(Dictionary<string, object> msg)
        {
            string s = Json.Ser(msg);
            lock (outLock) stdout.WriteLine(s);
        }
    }
}
