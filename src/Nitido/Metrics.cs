using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Nitido
{
    // =============================================================
    //  Métricas en directo: CPU, RAM, red, disco, batería y procesos
    // =============================================================
    public class TopProc { public string Name, Path; public int Pid; public float Cpu; public long Memory; }

    public static class Metrics
    {
        [StructLayout(LayoutKind.Sequential)] struct FILETIME { public uint Low, High; public ulong V { get { return ((ulong)High << 32) | Low; } } }
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();

        public const int HistoryLen = 60;
        public static readonly List<float> Cpu = new List<float>(), Ram = new List<float>(), NetDown = new List<float>(), NetUp = new List<float>();
        public static float CpuNow, RamNow;
        public static long RamUsed, RamTotal;
        public static double DownBps, UpBps;
        public static List<TopProc> Top = new List<TopProc>();
        public static int ProcessCount;
        public static event Action Updated;

        static ulong lastIdle, lastKernel, lastUser;
        static long lastRx = -1, lastTx = -1;
        static DateTime lastNet;
        static readonly Dictionary<int, TimeSpan> lastCpuTime = new Dictionary<int, TimeSpan>();
        static DateTime lastProcSample;
        static Timer timer;
        static int tick;

        public static void Start()
        {
            if (timer != null) return;
            if (Demo) for (int i = 0; i < Metrics.HistoryLen; i++) SampleDemo();
            Sample();
            timer = new Timer { Interval = 1500 };
            timer.Tick += (s, e) => Sample();
            timer.Start();
        }

        static void Push(List<float> l, float v) { l.Add(v); if (l.Count > HistoryLen) l.RemoveAt(0); }

        public static bool Demo;
        static readonly Random rnd = new Random(7);

        // Datos de ejemplo para capturas (--demo)
        static void SampleDemo()
        {
            tick++;
            CpuNow = (float)(18 + 10 * Math.Sin(tick / 3.0) + rnd.Next(0, 8));
            RamTotal = 16L * 1024 * 1024 * 1024; RamNow = 47 + (float)(2 * Math.Sin(tick / 5.0)); RamUsed = (long)(RamTotal * RamNow / 100);
            DownBps = 1024 * (300 + 250 * Math.Abs(Math.Sin(tick / 2.0)) + rnd.Next(0, 200)); UpBps = 1024 * (40 + rnd.Next(0, 60));
            ProcessCount = 214;
            Push(Cpu, CpuNow); Push(Ram, RamNow); Push(NetDown, (float)DownBps); Push(NetUp, (float)UpBps);
            if (Top.Count == 0)
                Top = new List<TopProc> {
                    new TopProc { Name = "Google Chrome", Cpu = 6.2f, Memory = 1900L << 20 }, new TopProc { Name = "Discord", Cpu = 1.4f, Memory = 640L << 20 },
                    new TopProc { Name = "Roblox", Cpu = 9.8f, Memory = 1200L << 20 }, new TopProc { Name = "Spotify", Cpu = 0.6f, Memory = 310L << 20 },
                    new TopProc { Name = "Visual Studio Code", Cpu = 1.1f, Memory = 820L << 20 }, new TopProc { Name = "Explorador de Windows", Cpu = 0.3f, Memory = 140L << 20 },
                    new TopProc { Name = "Microsoft Defender", Cpu = 0.2f, Memory = 210L << 20 }, new TopProc { Name = "Nítido", Cpu = 0.4f, Memory = 64L << 20 } };
            var h = Updated; if (h != null) try { h(); } catch { }
        }

        static void Sample()
        {
            if (Demo) { SampleDemo(); return; }
            try
            {
                FILETIME i, k, u;
                if (GetSystemTimes(out i, out k, out u))
                {
                    ulong di = i.V - lastIdle, dk = k.V - lastKernel, du = u.V - lastUser;
                    if (lastKernel != 0 && dk + du > 0) CpuNow = Math.Max(0, Math.Min(100, 100f * (dk + du - di) / (dk + du)));
                    lastIdle = i.V; lastKernel = k.V; lastUser = u.V;
                }
            }
            catch { }
            try
            {
                long t, f; SysInfo.Memory(out t, out f);
                RamTotal = t; RamUsed = t - f; RamNow = t > 0 ? 100f * (t - f) / t : 0;
            }
            catch { }
            try
            {
                long rx = 0, tx = 0;
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    try { var st = ni.GetIPv4Statistics(); rx += st.BytesReceived; tx += st.BytesSent; } catch { }
                }
                var now = DateTime.Now;
                if (lastRx >= 0)
                {
                    double secs = Math.Max(0.2, (now - lastNet).TotalSeconds);
                    DownBps = Math.Max(0, (rx - lastRx) / secs); UpBps = Math.Max(0, (tx - lastTx) / secs);
                }
                lastRx = rx; lastTx = tx; lastNet = now;
            }
            catch { }
            Push(Cpu, CpuNow); Push(Ram, RamNow); Push(NetDown, (float)DownBps); Push(NetUp, (float)UpBps);
            if (tick++ % 2 == 0) SampleProcesses();
            var h = Updated; if (h != null) try { h(); } catch { }
        }

        static void SampleProcesses()
        {
            try
            {
                var now = DateTime.Now;
                double secs = lastProcSample == DateTime.MinValue ? 0 : (now - lastProcSample).TotalSeconds;
                lastProcSample = now;
                var list = new List<TopProc>();
                var seen = new HashSet<int>();
                var procs = Process.GetProcesses();
                ProcessCount = procs.Length;
                foreach (var p in procs)
                {
                    try
                    {
                        if (p.Id == 0 || p.Id == 4) continue;
                        seen.Add(p.Id);
                        var tp = new TopProc { Pid = p.Id, Name = p.ProcessName };
                        try { tp.Memory = p.WorkingSet64; } catch { }
                        try
                        {
                            var cpu = p.TotalProcessorTime;
                            TimeSpan prev;
                            if (secs > 0 && lastCpuTime.TryGetValue(p.Id, out prev))
                                tp.Cpu = (float)((cpu - prev).TotalSeconds / secs / Environment.ProcessorCount * 100);
                            lastCpuTime[p.Id] = cpu;
                        }
                        catch { }
                        list.Add(tp);
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
                foreach (var dead in lastCpuTime.Keys.Where(k => !seen.Contains(k)).ToList()) lastCpuTime.Remove(dead);
                // Agrupar por nombre (Chrome, Edge… abren muchos procesos)
                Top = list.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(gp => new TopProc { Name = gp.Key, Pid = gp.OrderByDescending(x => x.Memory).First().Pid, Cpu = gp.Sum(x => x.Cpu), Memory = gp.Sum(x => x.Memory) })
                    .Where(x => !string.Equals(x.Name, "Idle", StringComparison.OrdinalIgnoreCase) && !string.Equals(x.Name, "Memory Compression", StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(x => x.Cpu * 50 + x.Memory / (1024.0 * 1024 * 20))
                    .Take(8).ToList();
                foreach (var t in Top) { if (t.Path == null) t.Path = Procs.PathOf(t.Pid); }
            }
            catch { }
        }

        public static TimeSpan Uptime { get { if (Demo) return TimeSpan.FromHours(27.5); try { return TimeSpan.FromMilliseconds(GetTickCount64()); } catch { return TimeSpan.Zero; } } }

        public static string Speed(double bps)
        {
            if (bps < 1024) return bps.ToString("0") + " B/s";
            if (bps < 1024 * 1024) return (bps / 1024).ToString("0") + " KB/s";
            return (bps / 1024 / 1024).ToString("0.0") + " MB/s";
        }

        public static string UptimeText(TimeSpan t)
        {
            if (t.TotalDays >= 1) return (int)t.TotalDays + " d " + t.Hours + " h";
            if (t.TotalHours >= 1) return (int)t.TotalHours + " h " + t.Minutes + " min";
            return t.Minutes + " min";
        }
    }

    // =============================================================
    //  Iconos reales de programas y ejecutables (con caché)
    // =============================================================
    public static class IconCache
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern uint ExtractIconEx(string file, int index, IntPtr[] large, IntPtr[] small, uint n);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

        public static Bitmap Get(string spec)
        {
            if (string.IsNullOrWhiteSpace(spec)) return null;
            lock (cache)
            {
                Bitmap b;
                if (cache.TryGetValue(spec, out b)) return b;
            }
            Bitmap result = Load(spec);
            lock (cache) cache[spec] = result;
            return result;
        }

        public static bool Has(string spec) { lock (cache) return spec != null && cache.ContainsKey(spec); }

        static Bitmap Load(string spec)
        {
            try
            {
                string path = Environment.ExpandEnvironmentVariables(spec.Trim().Trim('"'));
                int index = 0;
                int comma = path.LastIndexOf(',');
                if (comma > 2 && !File.Exists(path))
                {
                    int.TryParse(path.Substring(comma + 1).Trim(), out index);
                    path = path.Substring(0, comma).Trim().Trim('"');
                }
                if (!File.Exists(path)) return null;
                if (path.EndsWith(".ico", StringComparison.OrdinalIgnoreCase))
                    using (var ico = new Icon(path, 32, 32)) return ico.ToBitmap();
                var large = new IntPtr[1];
                if (ExtractIconEx(path, index, large, null, 1) > 0 && large[0] != IntPtr.Zero)
                {
                    try { using (var ico = Icon.FromHandle(large[0])) return new Bitmap(ico.ToBitmap()); }
                    finally { DestroyIcon(large[0]); }
                }
                using (var ico = Icon.ExtractAssociatedIcon(path)) return ico == null ? null : ico.ToBitmap();
            }
            catch { return null; }
        }

        // Para programas instalados: DisplayIcon o, si no hay, el .exe principal de su carpeta
        public static string SpecFor(InstalledApp a)
        {
            if (!string.IsNullOrWhiteSpace(a.Icon)) return a.Icon;
            try
            {
                if (!string.IsNullOrWhiteSpace(a.Location) && Directory.Exists(a.Location))
                {
                    var exe = Directory.GetFiles(a.Location, "*.exe").OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault(f => !Path.GetFileName(f).ToLowerInvariant().Contains("unins"));
                    if (exe != null) return exe;
                }
            }
            catch { }
            return null;
        }

        // Dibuja el icono o, si no hay, una baldosa con la inicial
        public static void Draw(Graphics g, Bitmap icon, string name, RectangleF r)
        {
            if (icon != null)
            {
                var old = g.InterpolationMode;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(icon, r);
                g.InterpolationMode = old;
                return;
            }
            using (var p = Theme.Round(r, r.Width * 0.28f)) using (var b = new SolidBrush(Theme.Track)) g.FillPath(b, p);
            string letter = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1).ToUpperInvariant();
            using (var b = new SolidBrush(Theme.Accent)) using (var f = Theme.Semi(r.Height * 0.42f / Theme.Scale))
                g.DrawString(letter, f, b, r, new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
        }
    }
}
