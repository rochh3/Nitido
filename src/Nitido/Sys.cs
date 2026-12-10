using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

namespace Nitido
{
    // =============================================================
    //  Motor del sistema: todo lo que la app y Claude pueden hacer
    // =============================================================

    public static class Env
    {
        public static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        public static string Roaming { get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }
        public static string Win { get { return Environment.GetFolderPath(Environment.SpecialFolder.Windows); } }
        public static string User { get { return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }
        public static string ProgramData { get { return Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData); } }
        public static string Temp { get { return Path.GetTempPath(); } }
    }

    // ---------------- Tamaños de carpetas ----------------
    public static class Fs
    {
        public static long DirSize(string path, DateTime? deadline = null)
        {
            long total = 0;
            var stack = new Stack<string>();
            stack.Push(path);
            while (stack.Count > 0)
            {
                if (deadline.HasValue && DateTime.Now > deadline.Value) break;
                string d = stack.Pop();
                try
                {
                    var di = new DirectoryInfo(d);
                    foreach (var f in di.EnumerateFiles()) { try { total += f.Length; } catch { } }
                    foreach (var s in di.EnumerateDirectories())
                    {
                        try { if ((s.Attributes & FileAttributes.ReparsePoint) == 0) stack.Push(s.FullName); } catch { }
                    }
                }
                catch { }
            }
            return total;
        }

        public static IEnumerable<FileInfo> AllFiles(string path, DateTime? deadline = null)
        {
            var stack = new Stack<string>();
            stack.Push(path);
            while (stack.Count > 0)
            {
                if (deadline.HasValue && DateTime.Now > deadline.Value) yield break;
                string d = stack.Pop();
                FileInfo[] files = null; DirectoryInfo[] dirs = null;
                try { var di = new DirectoryInfo(d); files = di.GetFiles(); dirs = di.GetDirectories(); } catch { }
                if (files != null) foreach (var f in files) yield return f;
                if (dirs != null) foreach (var s in dirs) { try { if ((s.Attributes & FileAttributes.ReparsePoint) == 0) stack.Push(s.FullName); } catch { } }
            }
        }

        // Borra el contenido de una carpeta (no la carpeta). Devuelve bytes liberados.
        public static long DeleteContents(string path)
        {
            long freed = 0;
            if (!Directory.Exists(path)) return 0;
            foreach (var f in AllFiles(path).ToList())
            {
                try
                {
                    long len = f.Length;
                    if ((f.Attributes & FileAttributes.ReadOnly) != 0) f.Attributes = FileAttributes.Normal;
                    f.Delete(); freed += len;
                }
                catch { }
            }
            try
            {
                foreach (var d in Directory.GetDirectories(path, "*", SearchOption.AllDirectories).OrderByDescending(x => x.Length))
                    try { Directory.Delete(d, false); } catch { }
            }
            catch { }
            return freed;
        }

        public class Folder { public string Path, Name; public long Size; public bool IsFile; }

        public static List<Folder> SubfolderSizes(string path, Action<string> progress = null, int seconds = 90)
        {
            var list = new List<Folder>();
            var deadline = DateTime.Now.AddSeconds(seconds);
            var di = new DirectoryInfo(path);
            long loose = 0; int looseCount = 0;
            try { foreach (var f in di.EnumerateFiles()) { try { loose += f.Length; looseCount++; } catch { } } } catch { }
            DirectoryInfo[] subs = new DirectoryInfo[0];
            try { subs = di.GetDirectories(); } catch { }
            foreach (var s in subs)
            {
                try { if ((s.Attributes & FileAttributes.ReparsePoint) != 0) continue; } catch { continue; }
                if (progress != null) progress(s.Name);
                list.Add(new Folder { Path = s.FullName, Name = s.Name, Size = DirSize(s.FullName, deadline) });
            }
            if (looseCount > 0) list.Add(new Folder { Path = path, Name = "(" + looseCount + " archivos sueltos)", Size = loose, IsFile = true });
            return list.OrderByDescending(x => x.Size).ToList();
        }

        public static List<FileInfo> LargeFiles(string path, long minBytes, int max, int seconds = 90)
        {
            var deadline = DateTime.Now.AddSeconds(seconds);
            var top = new List<FileInfo>();
            foreach (var f in AllFiles(path, deadline))
            {
                long len; try { len = f.Length; } catch { continue; }
                if (len < minBytes) continue;
                top.Add(f);
                if (top.Count > max * 4) top = top.OrderByDescending(x => x.Length).Take(max).ToList();
            }
            return top.OrderByDescending(x => x.Length).Take(max).ToList();
        }

        // Rutas que nunca se deben borrar
        public static string Unsafe(string path)
        {
            try
            {
                string full = Path.GetFullPath(path).TrimEnd('\\');
                string root = Path.GetPathRoot(full).TrimEnd('\\');
                if (string.Equals(full, root, StringComparison.OrdinalIgnoreCase)) return "es la raíz de un disco";
                var forbiddenTrees = new[] { Env.Win, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) };
                foreach (var f in forbiddenTrees)
                    if (!string.IsNullOrEmpty(f) && (full.Equals(f, StringComparison.OrdinalIgnoreCase) || full.StartsWith(f + "\\", StringComparison.OrdinalIgnoreCase)))
                        return "está dentro de una carpeta del sistema o de programas (" + f + "). Para quitar un programa, desinstálalo";
                var exact = new[] { Env.User, Env.Local, Env.Roaming, Env.ProgramData,
                    Environment.GetFolderPath(Environment.SpecialFolder.Desktop), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    Path.Combine(Env.User, "Downloads"), Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                    Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
                    Path.Combine(root, "Users") };
                foreach (var f in exact)
                    if (!string.IsNullOrEmpty(f) && full.Equals(f.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) return "es una carpeta principal del usuario o del sistema";
                string name = Path.GetFileName(full).ToLowerInvariant();
                if (name == "pagefile.sys" || name == "hiberfil.sys" || name == "swapfile.sys") return "es un archivo del sistema";
                return null;
            }
            catch (Exception ex) { return "ruta no válida (" + ex.Message + ")"; }
        }

        public static bool ToRecycleBin(string path, out string error)
        {
            error = null;
            try
            {
                if (File.Exists(path))
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                else if (Directory.Exists(path))
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                else { error = "no existe"; return false; }
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        public static void OpenInExplorer(string path)
        {
            try
            {
                if (File.Exists(path)) Process.Start("explorer.exe", "/select,\"" + path + "\"");
                else if (Directory.Exists(path)) Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch { }
        }
    }

    // ---------------- Limpieza ----------------
    public class JunkCategory
    {
        public string Id, Name, Description;
        public List<string> Paths = new List<string>();
        public bool Special;   // papelera
        public bool Default = true;
        public bool NeedsAdmin;
        public long Size = -1;
    }

    public static class Junk
    {
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct SHQUERYRBINFO { public int cbSize; public long i64Size; public long i64NumItems; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string root, ref SHQUERYRBINFO info);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr hwnd, string root, int flags);

        static IEnumerable<string> ChromiumCaches(string userData)
        {
            if (!Directory.Exists(userData)) yield break;
            foreach (var n in new[] { "ShaderCache", "GrShaderCache", "GraphiteDawnCache" }) yield return Path.Combine(userData, n);
            string[] profiles;
            try { profiles = Directory.GetDirectories(userData); } catch { yield break; }
            foreach (var p in profiles)
            {
                string n = Path.GetFileName(p);
                if (n != "Default" && !n.StartsWith("Profile ") && n != "Guest Profile") continue;
                yield return Path.Combine(p, "Cache");
                yield return Path.Combine(p, "Code Cache");
                yield return Path.Combine(p, "GPUCache");
                yield return Path.Combine(p, "DawnCache");
                yield return Path.Combine(p, "DawnGraphiteCache");
            }
        }

        public static List<JunkCategory> Categories()
        {
            var L = Env.Local; var R = Env.Roaming; var W = Env.Win;
            var list = new List<JunkCategory>();
            list.Add(new JunkCategory { Id = "temp_usuario", Name = "Archivos temporales", Description = "Temporales de programas (%TEMP%)", Paths = { Env.Temp } });
            list.Add(new JunkCategory { Id = "temp_windows", Name = "Temporales de Windows", Description = "C:\\Windows\\Temp", Paths = { Path.Combine(W, "Temp") }, NeedsAdmin = true });
            list.Add(new JunkCategory { Id = "papelera", Name = "Papelera de reciclaje", Description = "Archivos que ya has borrado", Special = true });
            var chrome = new JunkCategory { Id = "cache_navegadores", Name = "Caché de navegadores", Description = "Chrome, Edge, Brave, Opera, Firefox (no borra contraseñas ni historial)" };
            chrome.Paths.AddRange(ChromiumCaches(Path.Combine(L, @"Google\Chrome\User Data")));
            chrome.Paths.AddRange(ChromiumCaches(Path.Combine(L, @"Microsoft\Edge\User Data")));
            chrome.Paths.AddRange(ChromiumCaches(Path.Combine(L, @"BraveSoftware\Brave-Browser\User Data")));
            chrome.Paths.AddRange(ChromiumCaches(Path.Combine(L, @"Vivaldi\User Data")));
            foreach (var o in new[] { "Opera Stable", "Opera GX Stable" })
            {
                chrome.Paths.Add(Path.Combine(L, @"Opera Software\" + o + @"\Cache"));
                chrome.Paths.Add(Path.Combine(R, @"Opera Software\" + o + @"\Code Cache"));
                chrome.Paths.Add(Path.Combine(R, @"Opera Software\" + o + @"\GPUCache"));
            }
            try
            {
                string ff = Path.Combine(L, @"Mozilla\Firefox\Profiles");
                if (Directory.Exists(ff)) foreach (var p in Directory.GetDirectories(ff)) chrome.Paths.Add(Path.Combine(p, "cache2"));
            }
            catch { }
            list.Add(chrome);
            list.Add(new JunkCategory
            {
                Id = "cache_apps", Name = "Caché de apps", Description = "Discord, Spotify, Teams, Steam (web) y similares",
                Paths = { Path.Combine(R, @"discord\Cache"), Path.Combine(R, @"discord\Code Cache"), Path.Combine(R, @"discord\GPUCache"),
                    Path.Combine(L, @"Spotify\Data"), Path.Combine(R, @"Microsoft\Teams\Cache"), Path.Combine(L, @"Steam\htmlcache"),
                    Path.Combine(R, @"Code\Cache"), Path.Combine(R, @"Code\CachedData"), Path.Combine(R, @"Slack\Cache") }
            });
            list.Add(new JunkCategory
            {
                Id = "cache_graficos", Name = "Caché de gráficos (shaders)", Description = "DirectX, NVIDIA y AMD. Se regenera sola; los juegos pueden tardar un poco más la primera vez",
                Paths = { Path.Combine(L, "D3DSCache"), Path.Combine(L, @"NVIDIA\DXCache"), Path.Combine(L, @"NVIDIA\GLCache"), Path.Combine(L, @"AMD\DxCache"), Path.Combine(L, @"AMD\GLCache"), Path.Combine(L, @"AMD\DxcCache") },
                Default = false
            });
            list.Add(new JunkCategory { Id = "miniaturas", Name = "Miniaturas", Description = "Vistas previas de imágenes del Explorador (se regeneran)", Paths = { Path.Combine(L, @"Microsoft\Windows\Explorer") }, Default = false });
            list.Add(new JunkCategory { Id = "windows_update", Name = "Descargas de Windows Update", Description = "Instaladores de actualizaciones ya aplicadas", Paths = { Path.Combine(W, @"SoftwareDistribution\Download") }, NeedsAdmin = true });
            list.Add(new JunkCategory { Id = "optimizacion_entrega", Name = "Optimización de distribución", Description = "Caché de actualizaciones compartidas", Paths = { Path.Combine(W, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization\Cache") }, NeedsAdmin = true });
            list.Add(new JunkCategory
            {
                Id = "informes_errores", Name = "Informes de errores y volcados", Description = "Registros de fallos de programas y de Windows",
                Paths = { Path.Combine(L, @"Microsoft\Windows\WER"), Path.Combine(Env.ProgramData, @"Microsoft\Windows\WER"), Path.Combine(L, "CrashDumps"), Path.Combine(W, "Minidump"), Path.Combine(W, @"LiveKernelReports") }
            });
            list.Add(new JunkCategory { Id = "registros", Name = "Registros (logs) antiguos", Description = "Logs de Windows y de juegos como Roblox", Paths = { Path.Combine(W, @"Logs\CBS"), Path.Combine(L, @"Roblox\logs"), Path.Combine(W, @"Panther") }, NeedsAdmin = true, Default = false });
            return list;
        }

        public static long Measure(JunkCategory c)
        {
            if (c.Special)
            {
                var info = new SHQUERYRBINFO { cbSize = Marshal.SizeOf(typeof(SHQUERYRBINFO)) };
                try { if (SHQueryRecycleBin(null, ref info) == 0) return info.i64Size; } catch { }
                return 0;
            }
            long t = 0;
            foreach (var p in c.Paths)
            {
                if (!Directory.Exists(p)) continue;
                if (c.Id == "miniaturas") { try { foreach (var f in Directory.GetFiles(p, "thumbcache_*.db")) t += new FileInfo(f).Length; } catch { } }
                else t += Fs.DirSize(p);
            }
            return t;
        }

        public static long Clean(JunkCategory c)
        {
            if (c.Special)
            {
                long before = Measure(c);
                try { SHEmptyRecycleBin(IntPtr.Zero, null, 7); } catch { }
                return Math.Max(0, before - Measure(c));
            }
            long freed = 0;
            foreach (var p in c.Paths)
            {
                if (!Directory.Exists(p)) continue;
                if (c.Id == "miniaturas")
                {
                    try { foreach (var f in Directory.GetFiles(p, "thumbcache_*.db")) { try { long l = new FileInfo(f).Length; File.Delete(f); freed += l; } catch { } } } catch { }
                }
                else freed += Fs.DeleteContents(p);
            }
            return freed;
        }
    }

    // ---------------- Programas instalados ----------------
    public class InstalledApp
    {
        public string Id, Name, Version, Publisher, InstallDate, Location, Uninstall, QuietUninstall, Icon;
        public long SizeBytes;
        public override string ToString() { return Name; }
    }

    public static class Apps
    {
        const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

        public static List<InstalledApp> List()
        {
            var map = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);
            var sources = new[] {
                new { Hive = RegistryHive.LocalMachine, View = RegistryView.Registry64, Tag = "HKLM64" },
                new { Hive = RegistryHive.LocalMachine, View = RegistryView.Registry32, Tag = "HKLM32" },
                new { Hive = RegistryHive.CurrentUser, View = RegistryView.Registry64, Tag = "HKCU" } };
            foreach (var src in sources)
            {
                try
                {
                    using (var bk = RegistryKey.OpenBaseKey(src.Hive, src.View))
                    using (var k = bk.OpenSubKey(UninstallKey))
                    {
                        if (k == null) continue;
                        foreach (var sub in k.GetSubKeyNames())
                        {
                            try
                            {
                                using (var a = k.OpenSubKey(sub))
                                {
                                    string name = a.GetValue("DisplayName") as string;
                                    if (string.IsNullOrWhiteSpace(name)) continue;
                                    if (Convert.ToInt32(a.GetValue("SystemComponent") ?? 0) == 1) continue;
                                    if (a.GetValue("ParentKeyName") != null) continue;
                                    string rt = a.GetValue("ReleaseType") as string;
                                    if (rt != null && (rt.Contains("Update") || rt.Contains("Hotfix"))) continue;
                                    string un = a.GetValue("UninstallString") as string;
                                    if (string.IsNullOrWhiteSpace(un)) continue;
                                    var app = new InstalledApp
                                    {
                                        Id = src.Tag + "|" + sub, Name = name.Trim(),
                                        Version = a.GetValue("DisplayVersion") as string,
                                        Publisher = (a.GetValue("Publisher") as string ?? "").Trim(),
                                        InstallDate = FormatDate(a.GetValue("InstallDate") as string),
                                        Location = a.GetValue("InstallLocation") as string,
                                        Uninstall = un, QuietUninstall = a.GetValue("QuietUninstallString") as string,
                                        Icon = a.GetValue("DisplayIcon") as string
                                    };
                                    object es = a.GetValue("EstimatedSize");
                                    if (es is int) app.SizeBytes = (long)(int)es * 1024;
                                    string key = app.Name + "|" + app.Version;
                                    if (!map.ContainsKey(key)) map[key] = app;
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }
            return map.Values.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static string FormatDate(string d)
        {
            if (d != null && d.Length == 8) return d.Substring(6, 2) + "/" + d.Substring(4, 2) + "/" + d.Substring(0, 4);
            return d;
        }

        public static string RunUninstaller(InstalledApp a)
        {
            try
            {
                string cmd = a.Uninstall.Trim();
                string exe, args;
                if (cmd.StartsWith("\""))
                {
                    int e = cmd.IndexOf('"', 1);
                    exe = cmd.Substring(1, e - 1); args = cmd.Substring(e + 1).Trim();
                }
                else
                {
                    int e = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                    if (e > 0) { exe = cmd.Substring(0, e + 4); args = cmd.Substring(e + 4).Trim(); }
                    else { exe = cmd; args = ""; }
                }
                if (Path.GetFileName(exe).Equals("MsiExec.exe", StringComparison.OrdinalIgnoreCase))
                    args = System.Text.RegularExpressions.Regex.Replace(args, @"/I\s*\{", "/X{", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true });
                return "Se ha abierto el desinstalador de " + a.Name + ". El usuario tiene que completar los pasos en su ventana.";
            }
            catch (Exception ex) { return "No se pudo abrir el desinstalador: " + ex.Message; }
        }
    }

    // ---------------- Programas al arranque ----------------
    public class StartupItem
    {
        public string Id, Name, Command, Source, ApprovedKeyPath, ApprovedValueName, FilePath, Publisher;
        public RegistryHive ApprovedHive;
        public bool Enabled;
    }

    public static class Startup
    {
        const string Run = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        const string Approved = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

        public static List<StartupItem> List()
        {
            var list = new List<StartupItem>();
            AddRun(list, RegistryHive.CurrentUser, RegistryView.Registry64, Run, "Registro (usuario)", "Run");
            AddRun(list, RegistryHive.LocalMachine, RegistryView.Registry64, Run, "Registro (todos los usuarios)", "Run");
            AddRun(list, RegistryHive.LocalMachine, RegistryView.Registry32, Run, "Registro (todos, 32 bits)", "Run32");
            AddFolder(list, Path.Combine(Env.Roaming, @"Microsoft\Windows\Start Menu\Programs\Startup"), RegistryHive.CurrentUser, "Carpeta Inicio (usuario)");
            AddFolder(list, Path.Combine(Env.ProgramData, @"Microsoft\Windows\Start Menu\Programs\StartUp"), RegistryHive.LocalMachine, "Carpeta Inicio (todos)");
            foreach (var i in list)
            {
                i.FilePath = ExeFromCommand(i.Command);
                if (i.FilePath != null && File.Exists(i.FilePath))
                    try { i.Publisher = FileVersionInfo.GetVersionInfo(i.FilePath).CompanyName; } catch { }
            }
            return list.OrderBy(x => x.Name).ToList();
        }

        static void AddRun(List<StartupItem> list, RegistryHive hive, RegistryView view, string key, string source, string approvedSub)
        {
            try
            {
                using (var bk = RegistryKey.OpenBaseKey(hive, view))
                using (var k = bk.OpenSubKey(key))
                {
                    if (k == null) return;
                    foreach (var n in k.GetValueNames())
                    {
                        if (string.IsNullOrEmpty(n)) continue;
                        var it = new StartupItem
                        {
                            Name = n, Command = Convert.ToString(k.GetValue(n)), Source = source,
                            ApprovedHive = hive, ApprovedKeyPath = Approved + approvedSub, ApprovedValueName = n,
                            Id = (hive == RegistryHive.CurrentUser ? "HKCU" : "HKLM") + "|" + approvedSub + "|" + n
                        };
                        it.Enabled = IsEnabled(it);
                        list.Add(it);
                    }
                }
            }
            catch { }
        }

        static void AddFolder(List<StartupItem> list, string folder, RegistryHive hive, string source)
        {
            try
            {
                if (!Directory.Exists(folder)) return;
                foreach (var f in Directory.GetFiles(folder))
                {
                    string fn = Path.GetFileName(f);
                    if (fn.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    var it = new StartupItem
                    {
                        Name = Path.GetFileNameWithoutExtension(f), Command = f, Source = source,
                        ApprovedHive = hive, ApprovedKeyPath = Approved + "StartupFolder", ApprovedValueName = fn,
                        Id = (hive == RegistryHive.CurrentUser ? "HKCU" : "HKLM") + "|StartupFolder|" + fn
                    };
                    it.Enabled = IsEnabled(it);
                    if (f.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                    {
                        string target = ShortcutTarget(f);
                        if (target != null) it.Command = target;
                    }
                    list.Add(it);
                }
            }
            catch { }
        }

        static string ShortcutTarget(string lnk)
        {
            try
            {
                var t = Type.GetTypeFromProgID("WScript.Shell");
                dynamic sh = Activator.CreateInstance(t);
                dynamic sc = sh.CreateShortcut(lnk);
                string target = sc.TargetPath;
                string args = sc.Arguments;
                return string.IsNullOrEmpty(target) ? null : (string.IsNullOrEmpty(args) ? "\"" + target + "\"" : "\"" + target + "\" " + args);
            }
            catch { return null; }
        }

        static bool IsEnabled(StartupItem it)
        {
            try
            {
                using (var bk = RegistryKey.OpenBaseKey(it.ApprovedHive, RegistryView.Registry64))
                using (var k = bk.OpenSubKey(it.ApprovedKeyPath))
                {
                    var v = k == null ? null : k.GetValue(it.ApprovedValueName) as byte[];
                    if (v == null || v.Length == 0) return true;
                    return (v[0] & 1) == 0;
                }
            }
            catch { return true; }
        }

        public static bool SetEnabled(StartupItem it, bool enable)
        {
            try
            {
                using (var bk = RegistryKey.OpenBaseKey(it.ApprovedHive, RegistryView.Registry64))
                using (var k = bk.CreateSubKey(it.ApprovedKeyPath))
                {
                    var data = new byte[12];
                    data[0] = (byte)(enable ? 2 : 3);
                    if (!enable) BitConverter.GetBytes(DateTime.Now.ToFileTime()).CopyTo(data, 4);
                    k.SetValue(it.ApprovedValueName, data, RegistryValueKind.Binary);
                }
                it.Enabled = enable;
                return true;
            }
            catch { return false; }
        }

        public static string ExeFromCommand(string cmd)
        {
            if (string.IsNullOrWhiteSpace(cmd)) return null;
            cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
            if (cmd.StartsWith("\"")) { int e = cmd.IndexOf('"', 1); return e > 1 ? cmd.Substring(1, e - 1) : null; }
            int i = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (i > 0) return cmd.Substring(0, i + 4);
            return cmd.Split(' ')[0];
        }
    }

    // ---------------- Procesos, red, tareas ----------------
    public class ProcInfo { public int Pid; public string Name, Path, Company; public long Memory; public string Signature; }

    public static class Procs
    {
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder name, ref int size);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        static readonly Dictionary<string, string> companyCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static string PathOf(int pid)
        {
            IntPtr h = OpenProcess(0x1000, false, pid);
            if (h == IntPtr.Zero) return null;
            try { var sb = new StringBuilder(1024); int sz = sb.Capacity; return QueryFullProcessImageName(h, 0, sb, ref sz) ? sb.ToString() : null; }
            finally { CloseHandle(h); }
        }

        public static List<ProcInfo> List()
        {
            var list = new List<ProcInfo>();
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    var pi = new ProcInfo { Pid = p.Id, Name = p.ProcessName };
                    try { pi.Memory = p.WorkingSet64; } catch { }
                    pi.Path = PathOf(p.Id);
                    if (pi.Path != null)
                    {
                        string c;
                        if (!companyCache.TryGetValue(pi.Path, out c))
                        {
                            try { c = FileVersionInfo.GetVersionInfo(pi.Path).CompanyName; } catch { c = null; }
                            companyCache[pi.Path] = c;
                        }
                        pi.Company = c;
                    }
                    list.Add(pi);
                }
                catch { }
                finally { p.Dispose(); }
            }
            return list.OrderByDescending(x => x.Memory).ToList();
        }

        public static string Kill(int pid)
        {
            try
            {
                using (var p = Process.GetProcessById(pid)) { string n = p.ProcessName; p.Kill(); return "Proceso " + n + " (" + pid + ") finalizado."; }
            }
            catch (Exception ex) { return "No se pudo finalizar: " + ex.Message; }
        }

        public static string Connections()
        {
            var names = new Dictionary<int, string>();
            foreach (var p in Process.GetProcesses()) { try { names[p.Id] = p.ProcessName; } catch { } p.Dispose(); }
            string output = Run("netstat.exe", "-ano", 20000);
            var sb = new StringBuilder();
            sb.AppendLine("proto | local | remoto | estado | pid | proceso");
            int n = 0;
            foreach (var raw in output.Split('\n'))
            {
                var parts = raw.Trim().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 4 || (parts[0] != "TCP" && parts[0] != "UDP")) continue;
                string remote = parts[2];
                int pid; int.TryParse(parts[parts.Length - 1], out pid);
                string state = parts[0] == "TCP" && parts.Length >= 5 ? parts[3] : "";
                if (parts[0] == "UDP") continue; // UDP genera mucho ruido
                if (remote.StartsWith("127.") || remote.StartsWith("[::1]")) continue;
                string pname; names.TryGetValue(pid, out pname);
                sb.AppendLine(parts[0] + " | " + parts[1] + " | " + remote + " | " + state + " | " + pid + " | " + (pname ?? "?"));
                if (++n > 300) break;
            }
            return sb.ToString();
        }

        public static string Run(string exe, string args, int timeoutMs)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, StandardOutputEncoding = Encoding.GetEncoding(850) };
                using (var p = Process.Start(psi))
                {
                    var outTask = p.StandardOutput.ReadToEndAsync();
                    var errTask = p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } return outTask.IsCompleted ? outTask.Result + "\n(tiempo agotado)" : "(tiempo agotado)"; }
                    return outTask.Result + errTask.Result;
                }
            }
            catch (Exception ex) { return "Error: " + ex.Message; }
        }

        public static string ScheduledTasks(bool onlyThirdParty)
        {
            var sb = new StringBuilder();
            try
            {
                dynamic svc = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
                svc.Connect();
                int count = 0;
                WalkTasks(svc.GetFolder("\\"), onlyThirdParty, sb, ref count);
                if (count == 0) sb.AppendLine("(ninguna)");
            }
            catch (Exception ex) { sb.AppendLine("Error leyendo tareas: " + ex.Message); }
            return sb.ToString();
        }

        static void WalkTasks(dynamic folder, bool only3p, StringBuilder sb, ref int count)
        {
            string fpath = folder.Path;
            if (only3p && fpath.StartsWith("\\Microsoft", StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                foreach (dynamic t in folder.GetTasks(1))
                {
                    try
                    {
                        string actions = "";
                        foreach (dynamic a in t.Definition.Actions)
                        {
                            try { if ((int)a.Type == 0) actions += a.Path + " " + a.Arguments + "; "; } catch { }
                        }
                        string author = "";
                        try { author = t.Definition.RegistrationInfo.Author ?? ""; } catch { }
                        sb.AppendLine(t.Path + " | activa=" + (bool)t.Enabled + " | autor=" + author + " | ejecuta=" + actions);
                        if (++count > 250) return;
                    }
                    catch { }
                }
                foreach (dynamic sub in folder.GetFolders(0)) WalkTasks(sub, only3p, sb, ref count);
            }
            catch { }
        }
    }

    // ---------------- Firma digital (WinVerifyTrust) ----------------
    public static class Signature
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WINTRUST_FILE_INFO { public int cbStruct; public string pcwszFilePath; public IntPtr hFile; public IntPtr pgKnownSubject; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WINTRUST_DATA
        {
            public int cbStruct; public IntPtr pPolicyCallbackData; public IntPtr pSIPClientData; public int dwUIChoice; public int fdwRevocationChecks;
            public int dwUnionChoice; public IntPtr pFile; public int dwStateAction; public IntPtr hWVTStateData; public IntPtr pwszURLReference;
            public int dwProvFlags; public int dwUIContext; public IntPtr pSignatureSettings;
        }
        [DllImport("wintrust.dll", CharSet = CharSet.Unicode)] static extern int WinVerifyTrust(IntPtr hwnd, ref Guid action, ref WINTRUST_DATA data);

        public static string Check(string path)
        {
            if (!File.Exists(path)) return "archivo no encontrado";
            var fi = new WINTRUST_FILE_INFO { cbStruct = Marshal.SizeOf(typeof(WINTRUST_FILE_INFO)), pcwszFilePath = path };
            IntPtr pFile = Marshal.AllocHGlobal(fi.cbStruct);
            try
            {
                Marshal.StructureToPtr(fi, pFile, false);
                var wd = new WINTRUST_DATA { cbStruct = Marshal.SizeOf(typeof(WINTRUST_DATA)), dwUIChoice = 2, fdwRevocationChecks = 0, dwUnionChoice = 1, pFile = pFile, dwStateAction = 0, dwProvFlags = 0x80 };
                var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
                int r = WinVerifyTrust(IntPtr.Zero, ref action, ref wd);
                string signer = null;
                try { var cert = System.Security.Cryptography.X509Certificates.X509Certificate.CreateFromSignedFile(path); signer = cert.Subject; } catch { }
                string cn = signer;
                if (signer != null)
                {
                    int i = signer.IndexOf("CN="); if (i >= 0) { cn = signer.Substring(i + 3); int c = cn.IndexOf(','); if (c > 0) cn = cn.Substring(0, c); cn = cn.Trim('"'); }
                }
                if (r == 0) return "firma válida (" + (cn ?? "?") + ")";
                if ((uint)r == 0x800B0100) return "SIN FIRMA digital";
                return "firma NO válida o no confiable (código 0x" + r.ToString("X8") + (cn != null ? ", firmante: " + cn : "") + ")";
            }
            catch (Exception ex) { return "no se pudo comprobar: " + ex.Message; }
            finally { Marshal.FreeHGlobal(pFile); }
        }

        public static string Sha256(string path)
        {
            try
            {
                using (var s = File.OpenRead(path)) using (var h = SHA256.Create())
                    return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
            }
            catch (Exception ex) { return "error: " + ex.Message; }
        }
    }

    // ---------------- Antivirus (Microsoft Defender) ----------------
    public class DefenderStatus
    {
        public bool Available, AntivirusEnabled, RealTime;
        public string SignatureDate, LastQuickScan, LastFullScan, OtherAv, Error;
    }

    public class ThreatInfo { public string Name, Severity, Resources, Detected, Status; }

    public static class Defender
    {
        public static string MpCmdRun
        {
            get
            {
                string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Windows Defender\MpCmdRun.exe");
                if (File.Exists(p)) return p;
                try
                {
                    string plat = Path.Combine(Env.ProgramData, @"Microsoft\Windows Defender\Platform");
                    var latest = Directory.GetDirectories(plat).OrderByDescending(x => x).FirstOrDefault();
                    if (latest != null && File.Exists(Path.Combine(latest, "MpCmdRun.exe"))) return Path.Combine(latest, "MpCmdRun.exe");
                }
                catch { }
                return null;
            }
        }

        static string D(object o)
        {
            if (o == null) return "nunca";
            try { return ManagementDateTimeConverter.ToDateTime(o.ToString()).ToString("dd/MM/yyyy HH:mm"); } catch { return o.ToString(); }
        }

        public static DefenderStatus Status()
        {
            var s = new DefenderStatus();
            try
            {
                using (var q = new ManagementObjectSearcher(new ManagementScope(@"root\Microsoft\Windows\Defender"), new ObjectQuery("SELECT * FROM MSFT_MpComputerStatus")))
                    foreach (ManagementObject m in q.Get())
                    {
                        s.Available = true;
                        s.AntivirusEnabled = (bool)(m["AntivirusEnabled"] ?? false);
                        s.RealTime = (bool)(m["RealTimeProtectionEnabled"] ?? false);
                        s.SignatureDate = D(m["AntivirusSignatureLastUpdated"]);
                        s.LastQuickScan = D(m["QuickScanEndTime"]);
                        s.LastFullScan = D(m["FullScanEndTime"]);
                    }
            }
            catch (Exception ex) { s.Error = ex.Message; }
            try
            {
                var others = new List<string>();
                using (var q = new ManagementObjectSearcher(@"root\SecurityCenter2", "SELECT displayName FROM AntiVirusProduct"))
                    foreach (ManagementObject m in q.Get())
                    {
                        string n = Convert.ToString(m["displayName"]);
                        if (!n.Contains("Defender")) others.Add(n);
                    }
                if (others.Count > 0) s.OtherAv = string.Join(", ", others);
            }
            catch { }
            return s;
        }

        public static List<ThreatInfo> Threats()
        {
            var list = new List<ThreatInfo>();
            var names = new Dictionary<string, string[]>();
            try
            {
                var scope = new ManagementScope(@"root\Microsoft\Windows\Defender");
                using (var q = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM MSFT_MpThreat")))
                    foreach (ManagementObject m in q.Get())
                        names[Convert.ToString(m["ThreatID"])] = new[] { Convert.ToString(m["ThreatName"]), Convert.ToString(m["SeverityID"]), Convert.ToString(m["IsActive"]) };
                using (var q = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM MSFT_MpThreatDetection")))
                    foreach (ManagementObject m in q.Get())
                    {
                        string id = Convert.ToString(m["ThreatID"]);
                        string[] n; names.TryGetValue(id, out n);
                        var res = m["Resources"] as string[];
                        string sev = n != null ? n[1] : "";
                        list.Add(new ThreatInfo
                        {
                            Name = n != null ? n[0] : "Amenaza " + id,
                            Severity = sev == "5" ? "Grave" : sev == "4" ? "Alta" : sev == "2" ? "Media" : sev == "1" ? "Baja" : "Desconocida",
                            Resources = res != null ? string.Join("; ", res) : "",
                            Detected = D(m["InitialDetectionTime"]),
                            Status = n != null && n[2] == "True" ? "ACTIVA" : "Resuelta / en cuarentena"
                        });
                    }
            }
            catch { }
            return list.OrderByDescending(x => x.Detected).ToList();
        }

        // tipo: 1 rápido, 2 completo, 3 personalizado
        public static string Scan(int type, string path, int timeoutMs)
        {
            string exe = MpCmdRun;
            if (exe == null) return "No se encontró Microsoft Defender en este equipo.";
            string args = "-Scan -ScanType " + type + (type == 3 && path != null ? " -File \"" + path + "\"" : "");
            string output = Procs.Run(exe, args, timeoutMs);
            return output.Trim();
        }

        public static string UpdateSignatures()
        {
            string exe = MpCmdRun;
            if (exe == null) return "No se encontró Microsoft Defender.";
            return Procs.Run(exe, "-SignatureUpdate", 300000).Trim();
        }
    }

    // ---------------- Drivers ----------------
    public class DriverUpdate { public string Id, Title, Manufacturer, Class, Date; public long Size; public object Raw; }
    public class ProblemDevice { public string Name, Class, Problem, DeviceId; }

    public static class Drivers
    {
        static readonly Dictionary<string, DriverUpdate> lastSearch = new Dictionary<string, DriverUpdate>();

        public static List<ProblemDevice> ProblemDevices()
        {
            var list = new List<ProblemDevice>();
            try
            {
                using (var q = new ManagementObjectSearcher("SELECT Name, PNPClass, ConfigManagerErrorCode, DeviceID FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0"))
                    foreach (ManagementObject m in q.Get())
                    {
                        int code = Convert.ToInt32(m["ConfigManagerErrorCode"]);
                        if (code == 22) continue; // desactivado a propósito
                        list.Add(new ProblemDevice
                        {
                            Name = Convert.ToString(m["Name"] ?? "Dispositivo desconocido"),
                            Class = Convert.ToString(m["PNPClass"]),
                            DeviceId = Convert.ToString(m["DeviceID"]),
                            Problem = code == 28 ? "No tiene driver instalado" : code == 10 ? "No puede iniciarse" : code == 43 ? "Windows lo ha detenido por un fallo" : code == 31 ? "Driver no funciona correctamente" : code == 1 ? "No está bien configurado" : "Error código " + code
                        });
                    }
            }
            catch { }
            return list;
        }

        public static List<DriverUpdate> SearchUpdates()
        {
            var list = new List<DriverUpdate>();
            dynamic session = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.Session"));
            dynamic searcher = session.CreateUpdateSearcher();
            searcher.Online = true;
            dynamic result = searcher.Search("IsInstalled=0 and Type='Driver'");
            lock (lastSearch)
            {
                lastSearch.Clear();
                foreach (dynamic u in result.Updates)
                {
                    var d = new DriverUpdate { Raw = u };
                    try { d.Id = u.Identity.UpdateID; } catch { d.Id = Guid.NewGuid().ToString(); }
                    try { d.Title = u.Title; } catch { }
                    try { d.Manufacturer = u.DriverManufacturer; } catch { }
                    try { d.Class = u.DriverClass; } catch { }
                    try { d.Date = ((DateTime)u.DriverVerDate).ToString("dd/MM/yyyy"); } catch { }
                    try { d.Size = Convert.ToInt64(u.MaxDownloadSize); } catch { }
                    list.Add(d);
                    lastSearch[d.Id] = d;
                }
            }
            return list;
        }

        public static string Install(IEnumerable<string> ids)
        {
            try
            {
                dynamic session = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.Session"));
                dynamic coll = Activator.CreateInstance(Type.GetTypeFromProgID("Microsoft.Update.UpdateColl"));
                var names = new List<string>();
                lock (lastSearch)
                    foreach (var id in ids)
                    {
                        DriverUpdate d;
                        if (lastSearch.TryGetValue(id, out d)) { coll.Add(d.Raw); names.Add(d.Title); }
                    }
                if (names.Count == 0) return "No encontré esas actualizaciones. Hay que buscar actualizaciones de drivers primero.";
                dynamic dl = session.CreateUpdateDownloader();
                dl.Updates = coll;
                dl.Download();
                dynamic inst = session.CreateUpdateInstaller();
                inst.Updates = coll;
                dynamic res = inst.Install();
                int code = (int)res.ResultCode;
                bool reboot = false; try { reboot = (bool)res.RebootRequired; } catch { }
                string status = code == 2 ? "instalados correctamente" : code == 3 ? "instalados con algunos errores" : code == 4 ? "fallaron" : "resultado " + code;
                return "Drivers " + status + ": " + string.Join(", ", names) + (reboot ? ". Hay que REINICIAR el PC para terminar." : ".");
            }
            catch (Exception ex) { return "Error instalando drivers: " + ex.Message; }
        }
    }

    // ---------------- Resumen del sistema ----------------
    public static class SysInfo
    {
        [StructLayout(LayoutKind.Sequential)]
        struct MEMORYSTATUSEX { public uint dwLength, dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();

        public static void Memory(out long total, out long free)
        {
            var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
            total = free = 0;
            try { if (GlobalMemoryStatusEx(ref m)) { total = (long)m.ullTotalPhys; free = (long)m.ullAvailPhys; } } catch { }
        }

        public static string Reg(string key, string val)
        {
            try { using (var bk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) using (var k = bk.OpenSubKey(key)) return k == null ? null : Convert.ToString(k.GetValue(val)); }
            catch { return null; }
        }

        public static string WindowsName()
        {
            string nt = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            string name = Reg(nt, "ProductName") ?? "Windows";
            int build; int.TryParse(Reg(nt, "CurrentBuild"), out build);
            if (build >= 22000) name = name.Replace("Windows 10", "Windows 11");
            return name + " " + (Reg(nt, "DisplayVersion") ?? "") + " (compilación " + build + ")";
        }

        public static string Overview()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Equipo: " + Environment.MachineName + " · usuario: " + Environment.UserName);
            sb.AppendLine("Sistema: " + WindowsName());
            sb.AppendLine("Procesador: " + (Reg(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString") ?? "?").Trim() + " (" + Environment.ProcessorCount + " hilos)");
            long t, f; Memory(out t, out f);
            sb.AppendLine("RAM: " + Fmt.Size(t) + " en total, " + Fmt.Size(f) + " libre");
            try { sb.AppendLine("Encendido desde hace: " + TimeSpan.FromMilliseconds(GetTickCount64()).ToString(@"d\d\ hh\h\ mm\m")); } catch { }
            foreach (var d in DriveInfo.GetDrives())
            {
                try { if (d.IsReady && (d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable)) sb.AppendLine("Disco " + d.Name + " (" + d.VolumeLabel + "): " + Fmt.Size(d.TotalFreeSpace) + " libres de " + Fmt.Size(d.TotalSize)); } catch { }
            }
            try
            {
                using (var q = new ManagementObjectSearcher("SELECT Name, DriverVersion FROM Win32_VideoController"))
                    foreach (ManagementObject m in q.Get()) sb.AppendLine("Gráfica: " + m["Name"] + " (driver " + m["DriverVersion"] + ")");
            }
            catch { }
            return sb.ToString();
        }
    }
}
