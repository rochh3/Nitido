using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace Nitido
{
    public interface IChatUi
    {
        void AddToolActivity(string glyph, string text);
        bool RequestApproval(string title, string reason, List<string> items);
        void ActionDone(string area);
    }

    public static class Tools
    {
        // ---------------- Ejecución ----------------
        static List<JunkCategory> lastJunk;
        static List<InstalledApp> lastApps;
        static List<StartupItem> lastStartup;
        static List<DriverUpdate> lastDrivers;

        public static string Execute(string name, Dictionary<string, object> a, IChatUi ui)
        {
            switch (name)
            {
                case "resumen_sistema":
                    ui.AddToolActivity(G.Activity, "Mirando el resumen del sistema");
                    return SysInfo.Overview();

                case "listar_carpeta":
                    {
                        string path = Json.Str(a, "ruta");
                        ui.AddToolActivity(G.Folder, "Abriendo " + path);
                        if (!Directory.Exists(path)) return "La carpeta no existe.";
                        var sb = new StringBuilder();
                        var di = new DirectoryInfo(path);
                        int n = 0;
                        try { foreach (var d in di.GetDirectories()) { sb.AppendLine("[carpeta] " + d.Name + "  (mod. " + d.LastWriteTime.ToString("dd/MM/yyyy") + ")"); if (++n > 300) break; } } catch (Exception ex) { sb.AppendLine("No se pudieron leer subcarpetas: " + ex.Message); }
                        try { foreach (var f in di.GetFiles().OrderByDescending(x => x.Length)) { sb.AppendLine(f.Name + "  " + Fmt.Size(f.Length) + "  (mod. " + f.LastWriteTime.ToString("dd/MM/yyyy") + ")"); if (++n > 400) break; } } catch { }
                        return sb.Length == 0 ? "(vacía)" : sb.ToString();
                    }

                case "tamanos_subcarpetas":
                    {
                        string path = Json.Str(a, "ruta");
                        ui.AddToolActivity(G.Disk, "Midiendo carpetas en " + path);
                        if (!Directory.Exists(path)) return "La carpeta no existe.";
                        var list = Fs.SubfolderSizes(path);
                        int max = Json.Int(a, "max_resultados", 25);
                        var sb = new StringBuilder("Total: " + Fmt.Size(list.Sum(x => x.Size)) + "\n");
                        foreach (var f in list.Take(max)) sb.AppendLine(Fmt.Size(f.Size).PadLeft(9) + "  " + (f.IsFile ? f.Name : f.Path));
                        return sb.ToString();
                    }

                case "buscar_archivos_grandes":
                    {
                        string path = Json.Str(a, "ruta");
                        ui.AddToolActivity(G.Search, "Buscando archivos grandes en " + path);
                        if (!Directory.Exists(path)) return "La carpeta no existe.";
                        var files = Fs.LargeFiles(path, (long)Json.Int(a, "tamano_min_mb", 200) * 1024 * 1024, Json.Int(a, "max_resultados", 30));
                        if (files.Count == 0) return "No hay archivos tan grandes ahí.";
                        return string.Join("\n", files.Select(f => Fmt.Size(f.Length).PadLeft(9) + "  " + f.FullName + "  (último uso/mod. " + f.LastWriteTime.ToString("dd/MM/yyyy") + ")"));
                    }

                case "buscar_archivos":
                    {
                        string path = Json.Str(a, "ruta"), pat = Json.Str(a, "patron", "*");
                        ui.AddToolActivity(G.Search, "Buscando «" + pat + "» en " + path);
                        if (!Directory.Exists(path)) return "La carpeta no existe.";
                        int max = Json.Int(a, "max_resultados", 100);
                        var rx = new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape(pat).Replace("\\*", ".*").Replace("\\?", ".") + "$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        var found = Fs.AllFiles(path, DateTime.Now.AddSeconds(60)).Where(f => rx.IsMatch(f.Name)).Take(max).ToList();
                        if (found.Count == 0) return "Nada encontrado.";
                        return string.Join("\n", found.Select(f => { long l = 0; try { l = f.Length; } catch { } return f.FullName + "  " + Fmt.Size(l) + "  " + f.LastWriteTime.ToString("dd/MM/yyyy"); }));
                    }

                case "info_archivo":
                    {
                        string path = Json.Str(a, "ruta");
                        ui.AddToolActivity(G.File, "Examinando " + Path.GetFileName(path));
                        if (!File.Exists(path)) return "El archivo no existe.";
                        var fi = new FileInfo(path);
                        var sb = new StringBuilder();
                        sb.AppendLine("Ruta: " + fi.FullName);
                        sb.AppendLine("Tamaño: " + Fmt.Size(fi.Length));
                        sb.AppendLine("Creado: " + fi.CreationTime + " · Modificado: " + fi.LastWriteTime + " · Atributos: " + fi.Attributes);
                        try
                        {
                            var v = System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
                            if (!string.IsNullOrEmpty(v.CompanyName) || !string.IsNullOrEmpty(v.FileDescription))
                                sb.AppendLine("Editor: " + v.CompanyName + " · Producto: " + v.ProductName + " · Descripción: " + v.FileDescription + " · Versión: " + v.FileVersion + " · Nombre original: " + v.OriginalFilename);
                        }
                        catch { }
                        string ext = fi.Extension.ToLowerInvariant();
                        if (new[] { ".exe", ".dll", ".sys", ".msi", ".ps1", ".scr", ".cab", ".cat", ".ocx" }.Contains(ext)) sb.AppendLine("Firma digital: " + Signature.Check(path));
                        if (fi.Length < 1024L * 1024 * 1024) sb.AppendLine("SHA-256: " + Signature.Sha256(path));
                        return sb.ToString();
                    }

                case "leer_archivo_texto":
                    {
                        string path = Json.Str(a, "ruta");
                        ui.AddToolActivity(G.File, "Leyendo " + Path.GetFileName(path));
                        if (!File.Exists(path)) return "El archivo no existe.";
                        int max = Math.Min(20000, Json.Int(a, "max_caracteres", 8000));
                        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        using (var sr = new StreamReader(fs, true))
                        {
                            var buf = new char[max]; int n = sr.Read(buf, 0, max);
                            string s = new string(buf, 0, n);
                            if (s.Count(c => c == '\0') > n / 10) return "Parece un archivo binario, no de texto.";
                            return s + (fs.Length > n ? "\n…(archivo más largo, " + Fmt.Size(fs.Length) + ")" : "");
                        }
                    }

                case "analizar_basura":
                    {
                        ui.AddToolActivity(G.Broom, "Midiendo archivos basura");
                        lastJunk = Junk.Categories();
                        var sb = new StringBuilder();
                        long total = 0;
                        foreach (var c in lastJunk)
                        {
                            c.Size = Junk.Measure(c); total += c.Size;
                            sb.AppendLine(c.Id + " | " + c.Name + " | " + Fmt.Size(c.Size) + " | " + c.Description);
                        }
                        sb.AppendLine("TOTAL: " + Fmt.Size(total));
                        return sb.ToString();
                    }

                case "listar_aplicaciones":
                    {
                        ui.AddToolActivity(G.Folder, "Revisando programas instalados");
                        lastApps = Apps.List();
                        string f = Json.Str(a, "filtro", "");
                        var list = lastApps.Where(x => f == "" || x.Name.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0 || (x.Publisher ?? "").IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                        var sb = new StringBuilder(list.Count + " programas\n");
                        foreach (var x in list) sb.AppendLine(x.Name + " | v" + x.Version + " | " + x.Publisher + " | instalado " + x.InstallDate + " | " + (x.SizeBytes > 0 ? Fmt.Size(x.SizeBytes) : "tamaño ?") + " | id=" + x.Id);
                        return sb.ToString();
                    }

                case "listar_arranque":
                    {
                        ui.AddToolActivity(G.Bolt, "Revisando programas de arranque");
                        lastStartup = Startup.List();
                        if (lastStartup.Count == 0) return "No hay programas en el arranque.";
                        return string.Join("\n", lastStartup.Select(x => (x.Enabled ? "[ACTIVADO] " : "[desactivado] ") + x.Name + " | " + x.Publisher + " | " + x.Source + " | comando: " + x.Command + " | id=" + x.Id));
                    }

                case "listar_procesos":
                    {
                        ui.AddToolActivity(G.Activity, "Revisando procesos en ejecución");
                        var list = Procs.List();
                        var sb = new StringBuilder(list.Count + " procesos (pid | nombre | RAM | editor | ruta)\n");
                        foreach (var p in list) sb.AppendLine(p.Pid + " | " + p.Name + " | " + Fmt.Size(p.Memory) + " | " + (p.Company ?? "-") + " | " + (p.Path ?? "-"));
                        return sb.ToString();
                    }

                case "listar_conexiones_red":
                    ui.AddToolActivity(G.Globe, "Revisando conexiones de red");
                    return Procs.Connections();

                case "listar_tareas_programadas":
                    ui.AddToolActivity(G.Clock, "Revisando tareas programadas");
                    return Procs.ScheduledTasks(!Json.Bool(a, "incluir_microsoft", false));

                case "estado_antivirus":
                    {
                        ui.AddToolActivity(Theme.GShield, "Consultando Microsoft Defender");
                        var s = Defender.Status();
                        if (!s.Available) return "No se pudo leer el estado de Defender" + (s.Error != null ? ": " + s.Error : "") + (s.OtherAv != null ? ". Antivirus instalado: " + s.OtherAv : "");
                        return "Antivirus activo: " + (s.AntivirusEnabled ? "sí" : "NO") + "\nProtección en tiempo real: " + (s.RealTime ? "sí" : "NO") +
                               "\nFirmas actualizadas: " + s.SignatureDate + "\nÚltimo análisis rápido: " + s.LastQuickScan + "\nÚltimo análisis completo: " + s.LastFullScan +
                               (s.OtherAv != null ? "\nOtros antivirus: " + s.OtherAv : "");
                    }

                case "amenazas_detectadas":
                    {
                        ui.AddToolActivity(G.Bug, "Consultando amenazas detectadas");
                        var t = Defender.Threats();
                        if (t.Count == 0) return "Defender no tiene amenazas registradas.";
                        return string.Join("\n", t.Select(x => x.Detected + " | " + x.Name + " | gravedad " + x.Severity + " | " + x.Status + " | " + x.Resources));
                    }

                case "analizar_con_antivirus":
                    {
                        string tipo = Json.Str(a, "tipo", "rapido");
                        if (tipo == "completo")
                        {
                            ui.AddToolActivity(G.Bug, "Lanzando análisis completo de Defender (en segundo plano)");
                            var th = new Thread(() => Defender.Scan(2, null, 4 * 3600 * 1000)) { IsBackground = true };
                            th.Start();
                            return "Análisis completo lanzado en segundo plano. Puede tardar más de una hora; Windows avisará si encuentra algo. Luego se puede consultar con amenazas_detectadas.";
                        }
                        if (tipo == "carpeta")
                        {
                            string path = Json.Str(a, "ruta");
                            ui.AddToolActivity(G.Bug, "Analizando con Defender: " + path);
                            return Defender.Scan(3, path, 30 * 60 * 1000);
                        }
                        ui.AddToolActivity(G.Bug, "Análisis rápido con Defender (unos minutos)");
                        return Defender.Scan(1, null, 30 * 60 * 1000);
                    }

                case "actualizar_firmas_antivirus":
                    ui.AddToolActivity(G.Refresh, "Actualizando firmas de Defender");
                    return Defender.UpdateSignatures();

                case "dispositivos_con_problemas":
                    {
                        ui.AddToolActivity(G.Chip, "Revisando dispositivos");
                        var d = Drivers.ProblemDevices();
                        if (d.Count == 0) return "Todos los dispositivos funcionan correctamente.";
                        return string.Join("\n", d.Select(x => x.Name + " | " + x.Class + " | " + x.Problem + " | " + x.DeviceId));
                    }

                case "buscar_actualizaciones_drivers":
                    {
                        ui.AddToolActivity(G.Chip, "Buscando drivers en Windows Update (1-3 min)");
                        lastDrivers = Drivers.SearchUpdates();
                        if (lastDrivers.Count == 0) return "No hay drivers pendientes en Windows Update.";
                        return string.Join("\n", lastDrivers.Select(x => x.Title + " | " + x.Manufacturer + " | " + x.Class + " | fecha " + x.Date + " | " + Fmt.Size(x.Size) + " | id=" + x.Id));
                    }

                // ---------------- Acciones ----------------
                case "limpiar_basura":
                    {
                        var ids = Json.Strs(a, "categorias");
                        if (lastJunk == null) { lastJunk = Junk.Categories(); foreach (var c in lastJunk) c.Size = Junk.Measure(c); }
                        var cats = lastJunk.Where(c => ids.Contains(c.Id)).ToList();
                        if (cats.Count == 0) return "Ninguna categoría válida. Usa ids de analizar_basura.";
                        long est = cats.Sum(c => Math.Max(0, c.Size));
                        if (!ui.RequestApproval("Limpiar " + cats.Count + " categorías (~" + Fmt.Size(est) + ")", Json.Str(a, "motivo"), cats.Select(c => c.Name + " · " + Fmt.Size(c.Size)).ToList()))
                            return "El usuario NO ha aprobado la limpieza.";
                        ui.AddToolActivity(G.Broom, "Limpiando…");
                        long freed = 0;
                        foreach (var c in cats) freed += Junk.Clean(c);
                        ui.ActionDone("limpieza");
                        return "Limpieza hecha. Liberado: " + Fmt.Size(freed) + " (los archivos en uso por programas abiertos se saltan).";
                    }

                case "enviar_a_papelera":
                    {
                        var paths = Json.Strs(a, "rutas");
                        var blocked = new List<string>(); var ok = new List<string>();
                        foreach (var p in paths)
                        {
                            string why = Fs.Unsafe(p);
                            if (why != null) blocked.Add(p + " → bloqueado: " + why);
                            else if (!File.Exists(p) && !Directory.Exists(p)) blocked.Add(p + " → no existe");
                            else ok.Add(p);
                        }
                        if (ok.Count == 0) return "No se ha borrado nada.\n" + string.Join("\n", blocked);
                        var items = ok.Select(p => { long s = File.Exists(p) ? new FileInfo(p).Length : Fs.DirSize(p, DateTime.Now.AddSeconds(10)); return p + " · " + Fmt.Size(s); }).ToList();
                        if (!ui.RequestApproval("Enviar " + ok.Count + " elementos a la papelera", Json.Str(a, "motivo"), items))
                            return "El usuario NO ha aprobado el borrado.";
                        var res = new StringBuilder();
                        foreach (var p in ok) { string e; res.AppendLine(Fs.ToRecycleBin(p, out e) ? "OK: " + p : "Fallo: " + p + " (" + e + ")"); }
                        foreach (var b in blocked) res.AppendLine(b);
                        ui.ActionDone("espacio");
                        return res.ToString();
                    }

                case "desinstalar_aplicacion":
                    {
                        string id = Json.Str(a, "id");
                        if (lastApps == null) lastApps = Apps.List();
                        var app = lastApps.FirstOrDefault(x => x.Id == id);
                        if (app == null) return "No encuentro ese id. Usa listar_aplicaciones.";
                        if (!ui.RequestApproval("Desinstalar " + app.Name, Json.Str(a, "motivo"), new List<string> { app.Name + " " + app.Version + " · " + app.Publisher }))
                            return "El usuario NO ha aprobado la desinstalación.";
                        string r = Apps.RunUninstaller(app);
                        ui.ActionDone("apps");
                        return r;
                    }

                case "cambiar_arranque":
                    {
                        var ids = Json.Strs(a, "ids");
                        bool on = Json.Bool(a, "activar", false);
                        if (lastStartup == null) lastStartup = Startup.List();
                        var items = lastStartup.Where(x => ids.Contains(x.Id)).ToList();
                        if (items.Count == 0) return "Ningún id válido. Usa listar_arranque.";
                        if (!ui.RequestApproval((on ? "Activar" : "Desactivar") + " " + items.Count + " programas del arranque", Json.Str(a, "motivo"), items.Select(x => x.Name + (x.Publisher != null ? " · " + x.Publisher : "")).ToList()))
                            return "El usuario NO ha aprobado el cambio.";
                        var res = items.Select(x => (Startup.SetEnabled(x, on) ? "OK: " : "Fallo: ") + x.Name);
                        ui.ActionDone("arranque");
                        return string.Join("\n", res);
                    }

                case "finalizar_proceso":
                    {
                        int pid = Json.Int(a, "pid", -1);
                        string pname = "?", ppath = null;
                        try { using (var p = System.Diagnostics.Process.GetProcessById(pid)) pname = p.ProcessName; ppath = Procs.PathOf(pid); } catch { return "No existe un proceso con ese pid."; }
                        if (!ui.RequestApproval("Cerrar el proceso " + pname, Json.Str(a, "motivo"), new List<string> { pname + " (pid " + pid + ")" + (ppath != null ? " · " + ppath : "") }))
                            return "El usuario NO ha aprobado cerrar el proceso.";
                        return Procs.Kill(pid);
                    }

                case "instalar_drivers":
                    {
                        var ids = Json.Strs(a, "ids");
                        if (lastDrivers == null) return "Primero hay que usar buscar_actualizaciones_drivers.";
                        var sel = lastDrivers.Where(x => ids.Contains(x.Id)).ToList();
                        if (sel.Count == 0) return "Ningún id válido.";
                        if (!ui.RequestApproval("Instalar " + sel.Count + " drivers", Json.Str(a, "motivo"), sel.Select(x => x.Title + " · " + Fmt.Size(x.Size)).ToList()))
                            return "El usuario NO ha aprobado la instalación.";
                        ui.AddToolActivity(G.Chip, "Descargando e instalando drivers (puede tardar)");
                        string r = Drivers.Install(ids);
                        ui.ActionDone("drivers");
                        return r;
                    }
            }
            return "Herramienta desconocida: " + name;
        }
    }


}
