using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace Nitido
{
    // ================= INICIO =================

    // Tarjeta de métrica en directo con gráfica
    public class LiveCard : Card
    {
        public string Label = "", Value = "—", Unit = "", Detail = "";
        public Color Dot = Color.Empty;
        public List<float> History, History2;
        public float Max = 100;
        public bool AutoMax;
        public LiveCard() { Margin = new Padding(Theme.P(6)); }
        protected override void PaintContent(Graphics g)
        {
            float pad = Theme.F(20);
            float lx = Theme.Spaced(g, Label, Theme.SmallBold, Theme.Sub, pad, pad - Theme.F(2));
            if (!Dot.IsEmpty) using (var b = new SolidBrush(Dot)) g.FillEllipse(b, lx + Theme.F(4), pad + Theme.F(3), Theme.F(7), Theme.F(7));
            using (var f = Theme.Head(22f)) using (var b = new SolidBrush(Theme.Text))
            {
                g.DrawString(Value, f, b, pad - Theme.F(3), pad + Theme.F(16));
                float w = g.MeasureString(Value, f, PointF.Empty, StringFormat.GenericTypographic).Width;
                using (var fu = Theme.Ui(10f)) using (var bu = new SolidBrush(Theme.Sub)) g.DrawString(Unit, fu, bu, pad + w + Theme.F(2), pad + Theme.F(30));
            }
            using (var b = new SolidBrush(Dot.IsEmpty ? Theme.Sub : Dot)) g.DrawString(Theme.Trunc(g, Detail, Theme.Small, Width - pad * 2), Theme.Small, b, pad, pad + Theme.F(56));
            var area = new RectangleF(Theme.F(2), Height - Theme.F(46), Width - Theme.F(4), Theme.F(40));
            float max = Max;
            if (AutoMax) { max = 1; if (History != null && History.Count > 0) max = Math.Max(max, History.Max()); if (History2 != null && History2.Count > 0) max = Math.Max(max, History2.Max()); max *= 1.15f; }
            if (History2 != null) Spark(g, History2, area, max, Color.FromArgb(120, 140, 255, 190), false);
            if (History != null) Spark(g, History, area, max, Theme.Accent, true);
        }

        static void Spark(Graphics g, List<float> h, RectangleF r, float max, Color c, bool fill)
        {
            if (h.Count < 2) return;
            var pts = new List<PointF>();
            int n = Metrics.HistoryLen;
            for (int i = 0; i < h.Count; i++)
            {
                float x = r.Right - (h.Count - 1 - i) * r.Width / (n - 1);
                float y = r.Bottom - Math.Min(1, h[i] / Math.Max(0.001f, max)) * r.Height;
                pts.Add(new PointF(x, y));
            }
            if (fill)
                using (var path = new System.Drawing.Drawing2D.GraphicsPath())
                {
                    path.AddLines(pts.ToArray());
                    path.AddLine(pts[pts.Count - 1], new PointF(pts[pts.Count - 1].X, r.Bottom));
                    path.AddLine(new PointF(pts[pts.Count - 1].X, r.Bottom), new PointF(pts[0].X, r.Bottom));
                    path.CloseFigure();
                    using (var b = new System.Drawing.Drawing2D.LinearGradientBrush(r, Color.FromArgb(70, c), Color.FromArgb(0, c), 90f)) g.FillPath(b, path);
                }
            using (var pen = new Pen(c, Theme.F(1.6f)) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round }) g.DrawLines(pen, pts.ToArray());
        }
    }

    // Lista de mantenimiento: filas clicables
    public class InfoRow { public string Glyph, Label, Value, Hint; public Color Status = Color.Empty; public int Page = -1; }

    public class InfoCard : Card
    {
        public string Kicker = "";
        public List<InfoRow> Rows = new List<InfoRow>();
        public event Action<int> Open;
        int hoverRow = -1;
        public InfoCard() { Margin = new Padding(Theme.P(6)); }
        float RowH { get { return Theme.F(52); } }
        float Top0 { get { return Theme.F(54); } }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int h = (int)((e.Y - Top0) / RowH); if (e.Y < Top0 || h >= Rows.Count || Rows[h].Page < 0) h = -1;
            if (h != hoverRow) { hoverRow = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { hoverRow = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e) { if (hoverRow >= 0 && Open != null) Open(Rows[hoverRow].Page); }
        protected override void PaintContent(Graphics g)
        {
            float pad = Theme.F(22);
            Theme.Kicker(g, Kicker, pad, pad);
            for (int i = 0; i < Rows.Count; i++)
            {
                var r = Rows[i];
                float y = Top0 + i * RowH;
                if (y + RowH > Height - Theme.F(8)) break;
                if (i == hoverRow) using (var b = new SolidBrush(Theme.CardHover)) g.FillRectangle(b, Theme.F(1), y, Width - Theme.F(2), RowH);
                if (i > 0) using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, pad, y, Width - pad, y);
                Icons.Draw(g, r.Glyph, new RectangleF(pad, y + (RowH - Theme.F(18)) / 2, Theme.F(18), Theme.F(18)), r.Status.IsEmpty ? Theme.Sub : r.Status);
                float valW = g.MeasureString(r.Value ?? "", Theme.BodyBold).Width + (r.Page >= 0 ? Theme.F(30) : Theme.F(6));
                float maxW = Width - pad * 2 - Theme.F(32) - valW - Theme.F(10);
                Draw.Text(g, r.Label, Theme.BodyBold, Theme.Text, pad + Theme.F(32), y + Theme.F(8), maxW);
                Draw.Text(g, r.Hint ?? "", Theme.Small, Theme.Faint, pad + Theme.F(32), y + Theme.F(28), maxW);
                Draw.TextRight(g, r.Value ?? "", Theme.BodyBold, r.Status.IsEmpty ? Theme.Text : r.Status, Width - pad - (r.Page >= 0 ? Theme.F(22) : 0), y + Theme.F(16));
                if (r.Page >= 0) using (var b = new SolidBrush(i == hoverRow ? Theme.Accent : Theme.Faint)) g.DrawString("→", Theme.Body, b, Width - pad - Theme.F(14), y + Theme.F(15));
            }
        }
    }

    // Lo que más consume ahora
    public class TopCard : Card
    {
        public TopCard() { Margin = new Padding(Theme.P(6)); }
        protected override void PaintContent(Graphics g)
        {
            float pad = Theme.F(22);
            Theme.Kicker(g, "Lo que más consume ahora", pad, pad);
            float y = Theme.F(54), rh = Theme.F(46);
            foreach (var p in Metrics.Top.Take(8))
            {
                if (y + rh > Height - Theme.F(8)) break;
                var icon = p.Path != null ? IconCache.Get(p.Path) : null;
                IconCache.Draw(g, icon, p.Name, new RectangleF(pad, y + Theme.F(10), Theme.F(24), Theme.F(24)));
                string name = p.Name;
                try { if (p.Path != null) { var d = FileVersionInfo.GetVersionInfo(p.Path).FileDescription; if (!string.IsNullOrWhiteSpace(d)) name = d.Trim(); } } catch { }
                Draw.Text(g, name, Theme.BodyBold, Theme.Text, pad + Theme.F(38), y + Theme.F(13), Width - pad * 2 - Theme.F(200));
                Draw.TextRight(g, p.Cpu.ToString("0") + " % CPU", Theme.MonoSmall, Theme.Sub, Width - pad - Theme.F(84), y + Theme.F(14));
                Draw.TextRight(g, Fmt.Size(p.Memory), Theme.MonoSmall, Theme.Text, Width - pad, y + Theme.F(14));
                using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, pad, y + rh, Width - pad, y + rh);
                y += rh;
            }
        }
    }

    public class HomePage : Page
    {
        LiveCard cpu, ram, net, disk;
        TableLayoutPanel grid;
        bool compact;
        InfoCard info;
        TopCard top;
        FlatButton cleanBtn;
        InfoRow rJunk, rStart, rAv, rDev, rUp, rApps;

        public HomePage(MainForm m) : base(m, Greeting(), "Tu PC, |de un vistazo.", "Analizando…", G.Home)
        {
            AddButton("Revisar con Claude", G.Sparkle, true, (s, e) => Main.AskClaude("Haz una revisión completa de mi PC: espacio en disco, basura que se puede limpiar, programas al arranque que sobran, estado del antivirus y cualquier cosa sospechosa (procesos sin firma, tareas programadas raras, conexiones extrañas). Al final dame un resumen claro con lo que recomiendas hacer, ordenado por importancia."));
            cleanBtn = AddButton("Limpiar ahora", G.Broom, false, (s, e) => Main.Navigate(1));
            AddButton("Actualizar", G.Refresh, false, (s, e) => Load());

            grid = new BackTable { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 2, BackColor = Theme.Bg, Margin = new Padding(0), Padding = new Padding(0) };
            for (int i = 0; i < 4; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.P(160)));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            grid.Resize += (s, e) => Arrange();
            cpu = new LiveCard { Label = "Procesador", Dock = DockStyle.Fill, History = Metrics.Cpu, Unit = "%" };
            ram = new LiveCard { Label = "Memoria", Dock = DockStyle.Fill, History = Metrics.Ram, Unit = "%" };
            net = new LiveCard { Label = "Internet", Dock = DockStyle.Fill, History = Metrics.NetDown, History2 = Metrics.NetUp, AutoMax = true };
            disk = new LiveCard { Label = "Espacio en disco", Dock = DockStyle.Fill };
            grid.Controls.Add(cpu, 0, 0); grid.Controls.Add(ram, 1, 0); grid.Controls.Add(net, 2, 0); grid.Controls.Add(disk, 3, 0);
            info = new InfoCard { Kicker = "Mantenimiento pendiente", Dock = DockStyle.Fill };
            top = new TopCard { Dock = DockStyle.Fill };
            info.Open += i => Main.Navigate(i);
            grid.Controls.Add(info, 0, 1); grid.SetColumnSpan(info, 2);
            grid.Controls.Add(top, 2, 1); grid.SetColumnSpan(top, 2);
            Body.Controls.Add(grid);

            rJunk = new InfoRow { Glyph = G.Broom, Label = "Archivos basura", Hint = "Temporales, cachés y papelera", Value = "…", Page = 1 };
            rStart = new InfoRow { Glyph = G.Bolt, Label = "Programas al arrancar", Hint = "Cuantos menos, antes enciende el PC", Value = "…", Page = 4 };
            rAv = new InfoRow { Glyph = Theme.GShield, Label = "Protección antivirus", Hint = "Microsoft Defender", Value = "…", Page = 5 };
            rDev = new InfoRow { Glyph = G.Chip, Label = "Dispositivos", Hint = "Hardware con errores o sin driver", Value = "…", Page = 6 };
            rApps = new InfoRow { Glyph = Theme.GApps, Label = "Programas instalados", Hint = "Ordénalos por tamaño en Programas", Value = "…", Page = 3 };
            rUp = new InfoRow { Glyph = G.Clock, Label = "Encendido desde hace", Hint = "Reiniciar de vez en cuando aplica actualizaciones", Value = "…" };
            info.Rows.AddRange(new[] { rJunk, rStart, rAv, rDev, rApps, rUp });

            Metrics.Updated += Live;
        }

        static string Greeting()
        {
            int h = DateTime.Now.Hour;
            return h < 6 ? "Buenas noches" : h < 14 ? "Buenos días" : h < 21 ? "Buenas tardes" : "Buenas noches";
        }

        // Con poco ancho, las métricas pasan a 2 columnas y las listas van una debajo de otra
        void Arrange()
        {
            bool c = grid.Width < Theme.P(820);
            if (c == compact && grid.RowCount > 0 && grid.Tag != null) return;
            compact = c; grid.Tag = "ok";
            grid.SuspendLayout();
            grid.Controls.Clear(); grid.ColumnStyles.Clear(); grid.RowStyles.Clear();
            if (!c)
            {
                grid.ColumnCount = 4; grid.RowCount = 2;
                for (int i = 0; i < 4; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.P(160)));
                grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                grid.Controls.Add(cpu, 0, 0); grid.Controls.Add(ram, 1, 0); grid.Controls.Add(net, 2, 0); grid.Controls.Add(disk, 3, 0);
                grid.Controls.Add(info, 0, 1); grid.SetColumnSpan(info, 2);
                grid.Controls.Add(top, 2, 1); grid.SetColumnSpan(top, 2);
            }
            else
            {
                grid.ColumnCount = 2; grid.RowCount = 3;
                for (int i = 0; i < 2; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.P(150)));
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, Theme.P(150)));
                grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                grid.Controls.Add(cpu, 0, 0); grid.Controls.Add(ram, 1, 0); grid.Controls.Add(net, 0, 1); grid.Controls.Add(disk, 1, 1);
                grid.Controls.Add(info, 0, 2); grid.SetColumnSpan(info, 1);
                grid.Controls.Add(top, 1, 2); grid.SetColumnSpan(top, 1);
            }
            grid.ResumeLayout();
        }

        void Live()
        {
            if (!Visible) return;
            float c0 = Metrics.CpuNow, r0 = Metrics.RamNow;
            cpu.Value = c0.ToString("0"); cpu.Detail = c0 < 50 ? "Uso normal" : c0 < 85 ? "Bastante ocupado" : "Muy ocupado ahora mismo";
            cpu.Dot = c0 < 85 ? Color.Empty : Theme.Orange;
            ram.Value = r0.ToString("0"); ram.Detail = (r0 < 75 ? "Va sobrada · " : r0 < 90 ? "Algo justa · " : "Casi llena · ") + Fmt.Size(Metrics.RamUsed) + " de " + Fmt.Size(Metrics.RamTotal);
            ram.Dot = r0 < 90 ? Color.Empty : Theme.Orange;
            string down = Metrics.Speed(Metrics.DownBps); int sp = down.LastIndexOf(' ');
            net.Value = down.Substring(0, sp); net.Unit = down.Substring(sp + 1) + " de bajada"; net.Detail = "Subida: " + Metrics.Speed(Metrics.UpBps);
            rUp.Value = Metrics.UptimeText(Metrics.Uptime);
            foreach (Control c in new Control[] { cpu, ram, net, top, info }) c.Invalidate();
        }

        public override void OnShow() { Metrics.Start(); if (!Loaded) { Loaded = true; Load(); } Live(); }
        public override void OnActionDone(string area) { Load(); }

        void Load()
        {
            try
            {
                var c = new DriveInfo(Path.GetPathRoot(Env.Win));
                float used = 1f - (float)c.TotalFreeSpace / c.TotalSize;
                string free = Fmt.Size(c.TotalFreeSpace); int i = free.LastIndexOf(' ');
                disk.Value = free.Substring(0, i); disk.Unit = free.Substring(i + 1) + " libres";
                disk.Detail = (used > 0.9f ? "Casi lleno · " : used > 0.8f ? "Empieza a llenarse · " : "Con espacio de sobra · ") + "de " + Fmt.Size(c.TotalSize);
                disk.Dot = used > 0.9f ? Theme.Orange : Color.Empty;
                disk.History = new List<float>(); for (int k = 0; k < Metrics.HistoryLen; k++) disk.History.Add(used * 100);
            }
            catch { }
            try
            {
                var bat = SystemInformation.PowerStatus;
                if (bat.BatteryChargeStatus != BatteryChargeStatus.NoSystemBattery && bat.BatteryLifePercent <= 1)
                    disk.Detail += " · batería " + (int)(bat.BatteryLifePercent * 100) + "%" + (bat.PowerLineStatus == PowerLineStatus.Online ? " (cargando)" : "");
            }
            catch { }
            disk.Invalidate();

            long jt = 0; int stOn = 0, stAll = 0, probs = 0, apps = 0; DefenderStatus st = null;
            if (Metrics.Demo)
            {
                disk.Value = "38"; disk.Unit = "GB libres"; disk.Detail = "Casi lleno · de 476 GB"; disk.Dot = Theme.Orange;
                disk.History = new List<float>(); for (int k = 0; k < Metrics.HistoryLen; k++) disk.History.Add(92);
            }
            RunBg("Analizando…", () =>
            {
                if (Metrics.Demo) { jt = 6800L << 20; stOn = 14; stAll = 19; apps = 87; st = new DefenderStatus { Available = true, AntivirusEnabled = true, RealTime = true, SignatureDate = DateTime.Now.ToString("dd/MM/yyyy") }; return; }
                try { var l = Startup.List(); stAll = l.Count; stOn = l.Count(x => x.Enabled); } catch { }
                try { st = Defender.Status(); } catch { }
                try { probs = Drivers.ProblemDevices().Count; } catch { }
                try { apps = Apps.List().Count; } catch { }
                foreach (var cat in Junk.Categories().Where(x => x.Default)) { try { jt += Junk.Measure(cat); } catch { } }
            }, () =>
            {
                rJunk.Value = Fmt.Size(jt); rJunk.Status = jt > 2L * 1024 * 1024 * 1024 ? Theme.Orange : Color.Empty;
                rStart.Value = stOn + " de " + stAll; rStart.Status = stOn > 12 ? Theme.Orange : Color.Empty;
                bool avOk = st != null && st.Available && st.AntivirusEnabled && st.RealTime;
                if (st != null && !st.Available && st.OtherAv != null) avOk = true;
                rAv.Value = avOk ? "Activa" : "Revisar"; rAv.Status = avOk ? Theme.Accent : Theme.Red;
                rAv.Hint = st != null && st.Available ? "Defender · firmas del " + st.SignatureDate : st != null && st.OtherAv != null ? st.OtherAv : "No se pudo leer el antivirus";
                rDev.Value = probs == 0 ? "Todo bien" : probs + " con fallos"; rDev.Status = probs == 0 ? Color.Empty : Theme.Orange;
                rApps.Value = apps.ToString();
                cleanBtn.Text = "Limpiar " + Fmt.Size(jt); cleanBtn.Invalidate();
                var issues = new List<string>();
                if (!avOk) issues.Add("la protección antivirus");
                if (jt > 2L * 1024 * 1024 * 1024) issues.Add(Fmt.Size(jt) + " de archivos basura");
                if (probs > 0) issues.Add(probs + " dispositivo" + (probs > 1 ? "s" : "") + " con fallos");
                if (stOn > 12) issues.Add("muchos programas al arrancar");
                Header.Subtitle = issues.Count == 0 ? "Todo en orden. Tu PC está limpio y protegido; cuando quieras, Claude puede hacer una revisión a fondo." : "Conviene revisar " + string.Join(", ", issues) + ". Puedes hacerlo tú desde cada sección o pedírselo a Claude.";
                Header.Invalidate(); info.Invalidate();
            });
        }
    }

    // ================= LIMPIEZA =================
    public class CleanPage : Page
    {
        DarkList list;
        List<JunkCategory> cats;
        HashSet<string> checkedIds = new HashSet<string>();

        public CleanPage(MainForm m) : base(m, null, "Limpieza |a fondo.", "Temporales y cachés que Windows y tus programas van acumulando. Lo marcado se puede borrar sin riesgo: se vuelve a crear solo si hace falta.", G.Broom)
        {
            AddButton("Analizar", G.Search, false, (s, e) => Analyze());
            AddButton("Limpiar seleccionado", G.Broom, true, (s, e) => Clean());
            AddClaudeButton("¿Qué me recomiendas?", () => "Analiza la basura de mi PC con analizar_basura y dime qué categorías conviene limpiar y por qué. Si te parece bien, propón la limpieza.");
            list = new DarkList { Dock = DockStyle.Fill, RowHeight = Theme.P(64), EmptyText = "Pulsa «Analizar» para ver cuánto espacio puedes recuperar." };
            list.DrawRow = DrawCat;
            list.MouseClick += (s, e) => { var c = list.Selected as JunkCategory; if (c != null) { if (!checkedIds.Remove(c.Id)) checkedIds.Add(c.Id); list.Invalidate(); UpdateTotal(); } };
            Body.Controls.Add(new RoundedHost(list));
        }

        public override void OnShow() { if (!Loaded) { Loaded = true; Analyze(); } }
        public override void OnActionDone(string area) { if (area == "limpieza" && Visible) Analyze(); }

        void Analyze()
        {
            var c = Junk.Categories();
            if (checkedIds.Count == 0) foreach (var x in c.Where(x => x.Default)) checkedIds.Add(x.Id);
            cats = c; list.SetItems(cats.Cast<object>());
            RunBg("Midiendo…", () => { foreach (var x in c) { x.Size = Junk.Measure(x); try { list.BeginInvoke((Action)list.Invalidate); } catch { } } }, () => { list.Invalidate(); UpdateTotal(); });
        }

        void UpdateTotal()
        {
            if (cats == null) return;
            long t = cats.Where(x => checkedIds.Contains(x.Id) && x.Size > 0).Sum(x => x.Size);
            SetStatus("Seleccionado: " + Fmt.Size(t));
        }

        void Clean()
        {
            if (cats == null) return;
            var sel = cats.Where(x => checkedIds.Contains(x.Id)).ToList();
            if (sel.Count == 0) return;
            if (!Confirm("Se van a borrar definitivamente:\n\n" + string.Join("\n", sel.Select(x => "• " + x.Name + " (" + (x.Size >= 0 ? Fmt.Size(x.Size) : "?") + ")")) + "\n\n¿Continuar?")) return;
            long freed = 0;
            RunBg("Limpiando…", () => { foreach (var x in sel) freed += Junk.Clean(x); }, () =>
            {
                MessageBox.Show(FindForm(), "Listo. Has recuperado " + Fmt.Size(freed) + ".\n(Los archivos que estaban en uso por programas abiertos se han saltado.)", "Nítido", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Analyze();
            });
        }

        void DrawCat(Graphics g, object o, Rectangle r, bool sel, bool hov)
        {
            var c = (JunkCategory)o;
            bool on = checkedIds.Contains(c.Id);
            var box = new RectangleF(r.X + Theme.F(20), r.Y + (r.Height - Theme.F(18)) / 2, Theme.F(18), Theme.F(18));
            using (var p = Theme.Round(box, Theme.F(4)))
            {
                if (on) { using (var b = new SolidBrush(Theme.Text)) g.FillPath(b, p); Icons.Draw(g, Theme.GCheck, RectangleF.Inflate(box, -Theme.F(4.5f), -Theme.F(4.5f)), Theme.Bg); }
                else using (var pen = new Pen(Theme.Faint, 1f)) g.DrawPath(pen, p);
            }
            float x = r.X + Theme.F(58);
            Draw.Text(g, c.Name + (c.NeedsAdmin && !Program.IsAdmin ? "  (necesita permisos)" : ""), Theme.BodyBold, Theme.Text, x, r.Y + Theme.F(12), r.Width - x - Theme.F(140));
            Draw.Text(g, c.Description, Theme.Small, Theme.Sub, x, r.Y + Theme.F(34), r.Width - x - Theme.F(140));
            Draw.TextRight(g, c.Size < 0 ? "midiendo…" : Fmt.Size(c.Size), Theme.H2, Theme.Text, r.Right - Theme.F(22), r.Y + Theme.F(20));
        }
    }

    // Contenedor redondeado para listas
    public class RoundedHost : Panel
    {
        public RoundedHost(Control inner)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Dock = DockStyle.Fill; BackColor = Theme.Bg;
            Padding = new Padding(Theme.P(4), Theme.P(8), Theme.P(4), Theme.P(8));
            inner.Dock = DockStyle.Fill; Controls.Add(inner);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Backdrop.Fill(g, this); Theme.Smooth(g);
            using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.F(8)))
            {
                using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, p);
                using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, p);
            }
        }
    }

    // ================= ESPACIO =================
    public class SpacePage : Page
    {
        DarkList list;
        DrivesBar drives;
        string current;
        long maxSize = 1;
        bool showingFiles;

        public SpacePage(MainForm m) : base(m, null, "Qué llena |tu disco.", "Doble clic en una carpeta para entrar en ella. Lo que mandes a la papelera se puede recuperar.", G.Disk)
        {
            current = Env.User;
            AddButton("Subir", G.Up, false, (s, e) => { var p = Directory.GetParent(current); if (p != null) Open(p.FullName); });
            AddButton("Elegir carpeta", G.Folder, false, (s, e) => { using (var d = new FolderBrowserDialog { SelectedPath = current }) if (d.ShowDialog(FindForm()) == DialogResult.OK) Open(d.SelectedPath); });
            AddButton("Archivos grandes", G.File, false, (s, e) => LargeFiles());
            AddButton("Abrir", G.Open, false, (s, e) => { var it = list.Selected as Fs.Folder; Fs.OpenInExplorer(it != null ? it.Path : current); });
            AddButton("A la papelera", G.Trash, false, (s, e) => Recycle());
            AddClaudeButton("Pregunta a Claude", () => "Analiza qué ocupa más espacio en " + current + " (y si hace falta en el resto del disco) y dime qué podría borrar o mover con seguridad. Explica qué es cada cosa grande.");
            drives = new DrivesBar { Dock = DockStyle.Top, Height = Theme.P(86) };
            drives.DriveClicked += d => Open(d);
            list = new DarkList { Dock = DockStyle.Fill, RowHeight = Theme.P(56), EmptyText = "Calculando…" };
            list.DrawRow = DrawItem;
            list.ItemActivated += (s, e) => { var it = list.Selected as Fs.Folder; if (it != null && !it.IsFile && Directory.Exists(it.Path)) Open(it.Path); };
            Body.Controls.Add(new RoundedHost(list));
            Body.Controls.Add(new BackPanel { Dock = DockStyle.Top, Height = Theme.P(10), BackColor = Theme.Bg });
            Body.Controls.Add(drives);
        }

        public override void OnShow() { drives.Reload(); if (!Loaded) { Loaded = true; Open(current); } }
        public override void OnActionDone(string area) { if (area == "espacio" && Visible) { drives.Reload(); Open(current); } }

        void Open(string path)
        {
            current = path; showingFiles = false;
            list.SetItems(new object[0]); list.EmptyText = "Calculando el tamaño de las carpetas de " + path + "…";
            List<Fs.Folder> res = null;
            RunBg("Midiendo " + path + "…", () => res = Fs.SubfolderSizes(path), () =>
            {
                maxSize = Math.Max(1, res.Count > 0 ? res[0].Size : 1);
                list.EmptyText = "Carpeta vacía o sin permisos.";
                list.SetItems(res.Cast<object>());
                SetStatus(path + " · " + Fmt.Size(res.Sum(x => x.Size)));
            });
        }

        void LargeFiles()
        {
            showingFiles = true;
            list.SetItems(new object[0]); list.EmptyText = "Buscando archivos de más de 100 MB en " + current + "…";
            List<FileInfo> files = null;
            RunBg("Buscando archivos grandes…", () => files = Fs.LargeFiles(current, 100L * 1024 * 1024, 60), () =>
            {
                var items = files.Select(f => new Fs.Folder { Path = f.FullName, Name = f.Name, Size = f.Length, IsFile = true }).ToList();
                maxSize = Math.Max(1, items.Count > 0 ? items[0].Size : 1);
                list.EmptyText = "No hay archivos de más de 100 MB aquí.";
                list.SetItems(items.Cast<object>());
                SetStatus(items.Count + " archivos grandes en " + current);
            });
        }

        void Recycle()
        {
            var it = list.Selected as Fs.Folder;
            if (it == null || (it.IsFile && !File.Exists(it.Path))) return;
            string why = Fs.Unsafe(it.Path);
            if (why != null) { MessageBox.Show(FindForm(), "No se puede borrar: " + why + ".", "Nítido", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (!Confirm("¿Enviar a la papelera?\n\n" + it.Path + "\n(" + Fmt.Size(it.Size) + ")\n\nSe podrá recuperar desde la papelera.")) return;
            string err;
            if (!Fs.ToRecycleBin(it.Path, out err)) MessageBox.Show(FindForm(), "No se pudo: " + err, "Nítido");
            if (showingFiles) LargeFiles(); else Open(current);
            drives.Reload();
        }

        void DrawItem(Graphics g, object o, Rectangle r, bool sel, bool hov)
        {
            var f = (Fs.Folder)o;
            Draw.IconCircle(g, f.IsFile ? G.File : G.Folder, new RectangleF(r.X + Theme.F(16), r.Y + Theme.F(10), Theme.F(36), Theme.F(36)), f.IsFile ? Theme.Sub : Theme.Orange);
            float x = r.X + Theme.F(64);
            float barW = Math.Min(Theme.F(220), r.Width * 0.28f);
            Draw.Text(g, showingFiles ? f.Name : f.Name, Theme.BodyBold, Theme.Text, x, r.Y + Theme.F(9), r.Width - x - barW - Theme.F(130));
            Draw.Text(g, showingFiles ? Path.GetDirectoryName(f.Path) : (f.IsFile ? "Archivos directamente en esta carpeta" : "Doble clic para entrar"), Theme.Small, Theme.Sub, x, r.Y + Theme.F(31), r.Width - x - barW - Theme.F(130));
            Draw.Bar(g, new RectangleF(r.Right - barW - Theme.F(120), r.Y + r.Height / 2f - Theme.F(4), barW, Theme.F(8)), (float)f.Size / maxSize, Theme.Accent);
            Draw.TextRight(g, Fmt.Size(f.Size), Theme.BodyBold, Theme.Text, r.Right - Theme.F(20), r.Y + Theme.F(17));
        }
    }

    public class DrivesBar : Panel
    {
        List<DriveInfo> drives = new List<DriveInfo>();
        List<RectangleF> rects = new List<RectangleF>();
        public event Action<string> DriveClicked;
        public DrivesBar() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); BackColor = Theme.Bg; Cursor = Cursors.Hand; }
        public void Reload()
        {
            drives = new List<DriveInfo>();
            foreach (var d in DriveInfo.GetDrives()) { try { if (d.IsReady && (d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable)) drives.Add(d); } catch { } }
            Invalidate();
        }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            for (int i = 0; i < rects.Count; i++) if (rects[i].Contains(e.Location) && DriveClicked != null) DriveClicked(drives[i].RootDirectory.FullName);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Backdrop.Fill(g, this); Theme.Smooth(g);
            rects.Clear();
            if (drives.Count == 0) return;
            float gap = Theme.F(12);
            float w = Math.Min(Theme.F(330), (Width - gap * (drives.Count - 1)) / drives.Count);
            for (int i = 0; i < drives.Count; i++)
            {
                var d = drives[i];
                var r = new RectangleF(i * (w + gap), 0, w, Height - 1);
                rects.Add(r);
                using (var p = Theme.Round(r, Theme.F(12))) { using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, p); using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, p); }
                long total = 0, free = 0; string label = "";
                try { total = d.TotalSize; free = d.TotalFreeSpace; label = d.VolumeLabel; } catch { }
                float used = total > 0 ? 1f - (float)free / total : 0;
                Draw.IconCircle(g, G.Disk, new RectangleF(r.X + Theme.F(14), r.Y + Theme.F(14), Theme.F(36), Theme.F(36)), Theme.Accent);
                Draw.Text(g, d.Name.TrimEnd('\\') + "  " + label, Theme.BodyBold, Theme.Text, r.X + Theme.F(60), r.Y + Theme.F(12), r.Width - Theme.F(70));
                Draw.Text(g, Fmt.Size(free) + " libres de " + Fmt.Size(total), Theme.Small, Theme.Sub, r.X + Theme.F(60), r.Y + Theme.F(34), r.Width - Theme.F(70));
                Draw.Bar(g, new RectangleF(r.X + Theme.F(14), r.Bottom - Theme.F(20), r.Width - Theme.F(28), Theme.F(7)), used, used > 0.9f ? Theme.Red : used > 0.75f ? Theme.Orange : Theme.Accent);
            }
        }
    }

    // ================= PROGRAMAS =================
    public class AppsPage : Page
    {
        DarkList list;
        InputBox search;
        List<InstalledApp> all = new List<InstalledApp>();
        Segmented sort;
        int sortMode;

        public AppsPage(MainForm m) : base(m, null, "Tus |programas.", "Todo lo que tienes instalado. Ordena por tamaño para ver qué ocupa más y desinstala lo que ya no uses.", Theme.GApps)
        {
            AddButton("Desinstalar", G.Trash, true, (s, e) => Uninstall());
            AddButton("Abrir carpeta", G.Open, false, (s, e) => { var a = list.Selected as InstalledApp; if (a != null && !string.IsNullOrEmpty(a.Location)) Fs.OpenInExplorer(a.Location); });
            AddButton("Recargar", G.Refresh, false, (s, e) => Load());
            AddClaudeButton("¿Qué me sobra?", () => "Revisa mis programas instalados y dime cuáles parecen innecesarios, duplicados, bloatware del fabricante o potencialmente no deseados, y cuáles conviene mantener. Explícalo brevemente y propón desinstalar solo los que estés seguro.");
            var top = new BackPanel { Dock = DockStyle.Top, Height = Theme.P(52), BackColor = Theme.Bg };
            search = new InputBox { GlyphIcon = G.Search, Placeholder = "Buscar programa o editor…", Width = Theme.P(340), Location = new Point(0, Theme.P(2)) };
            search.Box.TextChanged += (s, e) => Filter();
            sort = new Segmented(new[] { "Nombre", Theme.GApps }, new[] { "Tamaño", G.Disk }, new[] { "Recientes", G.Clock }) { Location = new Point(Theme.P(356), 0), Width = Theme.P(460) };
            sort.Changed += i => { sortMode = i; Filter(); };
            top.Controls.Add(search); top.Controls.Add(sort);
            list = new DarkList { Dock = DockStyle.Fill, RowHeight = Theme.P(58), EmptyText = "Cargando programas…" };
            list.DrawRow = DrawApp;
            list.ItemActivated += (s, e) => Uninstall();
            Body.Controls.Add(new RoundedHost(list)); Body.Controls.Add(top);
        }

        public override void OnShow() { if (!Loaded) { Loaded = true; Load(); } }
        public override void OnActionDone(string area) { if (area == "apps") Load(); }

        void Load()
        {
            List<InstalledApp> res = null;
            RunBg("Leyendo programas…", () => res = Apps.List(), () =>
            {
                all = res; Filter();
                var copy = res.ToList();
                RunBg("Cargando iconos…", () => { foreach (var a in copy) IconCache.Get(IconCache.SpecFor(a)); }, () => list.Invalidate());
            });
        }

        void Filter()
        {
            string q = search.Box.Text.Trim();
            IEnumerable<InstalledApp> l = all.Where(a => q == "" || a.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || (a.Publisher ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
            if (sortMode == 1) l = l.OrderByDescending(a => a.SizeBytes);
            else if (sortMode == 2) l = l.OrderByDescending(a => SortableDate(a.InstallDate));
            list.SetItems(l.Cast<object>());
            SetStatus(all.Count + " programas · " + Fmt.Size(all.Sum(a => a.SizeBytes)));
        }

        static string SortableDate(string d) { return d != null && d.Length == 10 ? d.Substring(6) + d.Substring(3, 2) + d.Substring(0, 2) : ""; }

        void Uninstall()
        {
            var a = list.Selected as InstalledApp;
            if (a == null) { SetStatus("Selecciona un programa primero"); return; }
            if (!Confirm("¿Abrir el desinstalador de " + a.Name + "?")) return;
            SetStatus(Apps.RunUninstaller(a));
        }

        void DrawApp(Graphics g, object o, Rectangle r, bool sel, bool hov)
        {
            var a = (InstalledApp)o;
            var ic = new RectangleF(r.X + Theme.F(20), r.Y + (r.Height - Theme.F(30)) / 2, Theme.F(30), Theme.F(30));
            string spec = IconCache.SpecFor(a);
            IconCache.Draw(g, spec != null && IconCache.Has(spec) ? IconCache.Get(spec) : null, a.Name, ic);
            float x = r.X + Theme.F(64);
            float right = Theme.F(260);
            Draw.Text(g, a.Name, Theme.BodyBold, Theme.Text, x, r.Y + Theme.F(10), r.Width - x - right);
            Draw.Text(g, (string.IsNullOrEmpty(a.Publisher) ? "Editor desconocido" : a.Publisher) + (string.IsNullOrEmpty(a.Version) ? "" : " · v" + a.Version), Theme.Small, Theme.Sub, x, r.Y + Theme.F(32), r.Width - x - right);
            Draw.TextRight(g, a.SizeBytes > 0 ? Fmt.Size(a.SizeBytes) : "—", Theme.BodyBold, Theme.Text, r.Right - Theme.F(20), r.Y + Theme.F(10));
            Draw.TextRight(g, a.InstallDate ?? "", Theme.Small, Theme.Sub, r.Right - Theme.F(20), r.Y + Theme.F(32));
        }
    }

    // ================= ARRANQUE =================
    public class StartupPage : Page
    {
        DarkList list;
        public StartupPage(MainForm m) : base(m, null, "Lo que se abre |al encender.", "Cada programa activado aquí retrasa el encendido. Desactivarlo no lo desinstala: lo puedes volver a activar cuando quieras.", G.Bolt)
        {
            AddButton("Activar / desactivar", G.Bolt, true, (s, e) => Toggle());
            AddButton("Abrir ubicación", G.Open, false, (s, e) => { var it = list.Selected as StartupItem; if (it != null && it.FilePath != null) Fs.OpenInExplorer(it.FilePath); });
            AddButton("Recargar", G.Refresh, false, (s, e) => Load());
            AddClaudeButton("¿Cuáles quito?", () => "Revisa los programas que se abren al arrancar Windows. Explica qué es cada uno, cuáles se pueden desactivar sin problema para que el PC arranque más rápido y si alguno te parece sospechoso (revisa la firma si dudas). Luego propón desactivar los que sobran.");
            list = new DarkList { Dock = DockStyle.Fill, RowHeight = Theme.P(62), EmptyText = "No hay programas en el arranque." };
            list.DrawRow = DrawItem;
            list.ItemActivated += (s, e) => Toggle();
            Body.Controls.Add(new RoundedHost(list));
        }

        public override void OnShow() { Load(); }
        public override void OnActionDone(string area) { if (area == "arranque") Load(); }

        void Load()
        {
            List<StartupItem> res = null;
            RunBg("Leyendo…", () => { res = Startup.List(); foreach (var x in res) IconCache.Get(x.FilePath); }, () => { list.SetItems(res.Cast<object>(), true); SetStatus(res.Count(x => x.Enabled) + " activados de " + res.Count); });
        }

        void Toggle()
        {
            var it = list.Selected as StartupItem;
            if (it == null) { SetStatus("Selecciona un programa primero"); return; }
            if (!Startup.SetEnabled(it, !it.Enabled)) MessageBox.Show(FindForm(), "No se pudo cambiar (puede necesitar permisos de administrador).", "Nítido");
            Load();
        }

        void DrawItem(Graphics g, object o, Rectangle r, bool sel, bool hov)
        {
            var it = (StartupItem)o;
            IconCache.Draw(g, it.FilePath != null && IconCache.Has(it.FilePath) ? IconCache.Get(it.FilePath) : null, it.Name, new RectangleF(r.X + Theme.F(20), r.Y + (r.Height - Theme.F(30)) / 2, Theme.F(30), Theme.F(30)));
            float x = r.X + Theme.F(66);
            Draw.Text(g, it.Name, Theme.BodyBold, it.Enabled ? Theme.Text : Theme.Sub, x, r.Y + Theme.F(10), r.Width - x - Theme.F(190));
            Draw.Text(g, (it.Publisher ?? "Editor desconocido") + " · " + it.Source + " · " + it.Command, Theme.Small, Theme.Sub, x, r.Y + Theme.F(33), r.Width - x - Theme.F(190));
            float px = r.Right - Theme.F(150);
            Theme.Pill(g, it.Enabled ? "Activado" : "Desactivado", it.Enabled ? Theme.Accent : Theme.Faint, ref px, r.Y + (r.Height - Theme.F(18)) / 2);
        }
    }

    // ================= SEGURIDAD =================
    public class SecurityPage : Page
    {
        DarkList list;
        Segmented seg;
        AvCard card;
        int mode;
        List<ThreatInfo> threats = new List<ThreatInfo>();
        List<ProcInfo> procs = new List<ProcInfo>();

        public SecurityPage(MainForm m) : base(m, null, "Tu PC, |protegido.", "Microsoft Defender busca virus. En procesos, lo marcado en naranja se ejecuta desde carpetas poco habituales y sin editor conocido: no tiene por qué ser malo, pero conviene revisarlo.", Theme.GShield)
        {
            AddButton("Análisis rápido", G.Play, true, (s, e) => Scan(1));
            AddButton("Análisis completo", G.Bug, false, (s, e) => Scan(2));
            AddButton("Actualizar firmas", G.Refresh, false, (s, e) => { string r = null; RunBg("Actualizando firmas…", () => r = Defender.UpdateSignatures(), () => { SetStatus("Firmas actualizadas"); LoadStatus(); }); });
            AddButton("Cerrar proceso", G.Stop, false, (s, e) => KillSelected());
            AddClaudeButton("Rastreo con Claude", () => "Haz un rastreo de seguridad de mi PC: revisa el estado del antivirus y las amenazas detectadas, los procesos en ejecución (fíjate en los que no tienen firma o se ejecutan desde AppData, Temp o carpetas raras), los programas de arranque, las tareas programadas que no son de Microsoft y las conexiones de red. Investiga con info_archivo lo que te parezca raro. Dime qué has encontrado y cuánto de preocupante es.");
            card = new AvCard { Dock = DockStyle.Top, Height = Theme.P(96) };
            seg = new Segmented(new[] { "Procesos", G.Activity }, new[] { "Amenazas detectadas", G.Bug }) { Dock = DockStyle.Top };
            seg.Changed += i => { mode = i; ShowList(); };
            list = new DarkList { Dock = DockStyle.Fill, RowHeight = Theme.P(56) };
            list.DrawRow = DrawRow;
            Body.Controls.Add(new RoundedHost(list));
            Body.Controls.Add(seg);
            Body.Controls.Add(new BackPanel { Dock = DockStyle.Top, Height = Theme.P(10), BackColor = Theme.Bg });
            Body.Controls.Add(card);
        }

        public override void OnShow() { if (!Loaded) { Loaded = true; LoadStatus(); } LoadLists(); }

        void LoadStatus()
        {
            DefenderStatus s = null;
            RunBg("Consultando Defender…", () => s = Defender.Status(), () => { card.Status = s; card.Invalidate(); });
        }

        void LoadLists()
        {
            List<ThreatInfo> t = null; List<ProcInfo> p = null;
            RunBg("Leyendo procesos…", () => { t = Defender.Threats(); p = Procs.List(); foreach (var x in p) IconCache.Get(x.Path); }, () => { threats = t; procs = p; ShowList(); });
        }

        void ShowList()
        {
            if (mode == 0) { list.EmptyText = ""; list.SetItems(procs.Cast<object>(), true); SetStatus(procs.Count + " procesos en ejecución"); }
            else { list.EmptyText = "Defender no ha detectado ninguna amenaza."; list.SetItems(threats.Cast<object>()); SetStatus(threats.Count + " amenazas en el historial"); }
        }

        void Scan(int type)
        {
            if (type == 2 && !Confirm("El análisis completo puede tardar más de una hora. Puedes seguir usando el PC mientras tanto.\n¿Empezar?")) return;
            string res = null;
            RunBg(type == 1 ? "Análisis rápido en curso (unos minutos)…" : "Análisis completo en curso…", () => res = Defender.Scan(type, null, type == 1 ? 30 * 60 * 1000 : 6 * 3600 * 1000), () =>
            {
                MessageBox.Show(FindForm(), string.IsNullOrWhiteSpace(res) ? "Análisis terminado." : res, "Resultado del análisis", MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadStatus(); LoadLists();
            });
        }

        void KillSelected()
        {
            var p = list.Selected as ProcInfo;
            if (p == null) { SetStatus("Selecciona un proceso en la lista"); return; }
            if (!Confirm("¿Cerrar " + p.Name + " (pid " + p.Pid + ")?\nSi es un programa con cosas sin guardar, las perderás.")) return;
            SetStatus(Procs.Kill(p.Pid)); LoadLists();
        }

        void DrawRow(Graphics g, object o, Rectangle r, bool sel, bool hov)
        {
            var p = o as ProcInfo;
            if (p != null)
            {
                bool odd = p.Path != null && (p.Path.IndexOf("\\AppData\\", StringComparison.OrdinalIgnoreCase) >= 0 || p.Path.IndexOf("\\Temp\\", StringComparison.OrdinalIgnoreCase) >= 0) && string.IsNullOrEmpty(p.Company);
                IconCache.Draw(g, p.Path != null && IconCache.Has(p.Path) ? IconCache.Get(p.Path) : null, p.Name, new RectangleF(r.X + Theme.F(20), r.Y + (r.Height - Theme.F(28)) / 2, Theme.F(28), Theme.F(28)));
                float x = r.X + Theme.F(64);
                Draw.Text(g, p.Name + "  ·  pid " + p.Pid, Theme.BodyBold, Theme.Text, x, r.Y + Theme.F(8), r.Width - x - Theme.F(130));
                Draw.Text(g, (p.Company ?? "Sin editor") + " · " + (p.Path ?? "ruta protegida"), Theme.Small, odd ? Theme.Orange : Theme.Sub, x, r.Y + Theme.F(30), r.Width - x - Theme.F(130));
                Draw.TextRight(g, Fmt.Size(p.Memory), Theme.BodyBold, Theme.Text, r.Right - Theme.F(20), r.Y + Theme.F(17));
                return;
            }
            var t = (ThreatInfo)o;
            bool active = t.Status == "ACTIVA";
            Draw.IconCircle(g, G.Bug, new RectangleF(r.X + Theme.F(16), r.Y + Theme.F(10), Theme.F(36), Theme.F(36)), active ? Theme.Red : Theme.Sub);
            float tx = r.X + Theme.F(64);
            Draw.Text(g, t.Name + " · gravedad " + t.Severity, Theme.BodyBold, Theme.Text, tx, r.Y + Theme.F(8), r.Width - tx - Theme.F(200));
            Draw.Text(g, t.Detected + " · " + t.Resources, Theme.Small, Theme.Sub, tx, r.Y + Theme.F(30), r.Width - tx - Theme.F(200));
            float px = r.Right - Theme.F(190);
            Theme.Pill(g, t.Status, active ? Theme.Red : Theme.Green, ref px, r.Y + Theme.F(18));
        }
    }

    public class AvCard : Card
    {
        public DefenderStatus Status;
        protected override void PaintContent(Graphics g)
        {
            bool ok = Status != null && Status.Available && Status.AntivirusEnabled && Status.RealTime;
            Color c = Status == null ? Theme.Sub : ok ? Theme.Green : Theme.Red;
            Draw.IconCircle(g, Theme.GShield, new RectangleF(Theme.F(18), Theme.F(18), Theme.F(58), Theme.F(58)), c);
            string title = Status == null ? "Consultando…" : !Status.Available ? (Status.OtherAv != null ? "Usas otro antivirus: " + Status.OtherAv : "No se pudo leer Microsoft Defender") : ok ? "Tu PC está protegido" : "La protección está desactivada";
            using (var b = new SolidBrush(Theme.Text)) g.DrawString(title, Theme.H2, b, Theme.F(92), Theme.F(18));
            if (Status != null && Status.Available)
            {
                float x = Theme.F(92);
                Theme.Pill(g, Status.RealTime ? "Tiempo real: activo" : "Tiempo real: APAGADO", Status.RealTime ? Theme.Green : Theme.Red, ref x, Theme.F(44));
                Theme.Pill(g, "Firmas: " + Status.SignatureDate, Theme.Accent, ref x, Theme.F(44));
                using (var b = new SolidBrush(Theme.Sub)) g.DrawString("Último análisis rápido: " + Status.LastQuickScan + "   ·   completo: " + Status.LastFullScan, Theme.Small, b, Theme.F(92), Theme.F(68));
            }
        }
    }

    // ================= DRIVERS =================
    public class DriversPage : Page
    {
        DarkList list;
        List<ProblemDevice> problems = new List<ProblemDevice>();
        List<DriverUpdate> updates;

        public DriversPage(MainForm m) : base(m, null, "Hardware |al día.", "Dispositivos con errores y drivers pendientes en Windows Update. Para la tarjeta gráfica suele ir mejor la app del fabricante (NVIDIA, AMD, Intel).", G.Chip)
        {
            AddButton("Buscar actualizaciones", G.Search, true, (s, e) => Search());
            AddButton("Instalar seleccionado", G.Up, false, (s, e) => Install());
            AddButton("Administrador de dispositivos", G.Open, false, (s, e) => { try { Process.Start("devmgmt.msc"); } catch { } });
            AddClaudeButton("Pregunta a Claude", () => "Revisa los dispositivos con problemas y busca actualizaciones de drivers. Explícame qué hace falta actualizar de verdad y qué no, y si para la gráfica me conviene usar la app del fabricante.");
            list = new DarkList { Dock = DockStyle.Fill, RowHeight = Theme.P(58), EmptyText = "Buscando dispositivos con problemas…" };
            list.DrawRow = DrawRow;
            Body.Controls.Add(new RoundedHost(list));
        }

        public override void OnShow() { if (!Loaded) { Loaded = true; LoadProblems(); } }
        public override void OnActionDone(string area) { if (area == "drivers") { LoadProblems(); } }

        void LoadProblems()
        {
            List<ProblemDevice> res = null;
            RunBg("Revisando dispositivos…", () => res = Drivers.ProblemDevices(), () => { problems = res; Refresh2(); });
        }

        void Refresh2()
        {
            var items = new List<object>();
            items.AddRange(problems.Cast<object>());
            if (updates != null) items.AddRange(updates.Cast<object>());
            list.EmptyText = updates == null ? "Ningún dispositivo con problemas. Pulsa «Buscar actualizaciones» para mirar Windows Update." : "Todo al día: no hay drivers pendientes ni dispositivos con problemas.";
            list.SetItems(items);
            SetStatus(problems.Count + " con problemas" + (updates != null ? " · " + updates.Count + " actualizaciones" : ""));
        }

        void Search()
        {
            List<DriverUpdate> res = null;
            RunBg("Buscando en Windows Update (1-3 min)…", () => res = Drivers.SearchUpdates(), () => { updates = res; Refresh2(); });
        }

        void Install()
        {
            var u = list.Selected as DriverUpdate;
            if (u == null) { SetStatus("Selecciona una actualización de la lista"); return; }
            if (!Confirm("¿Descargar e instalar este driver?\n\n" + u.Title)) return;
            string r = null;
            RunBg("Instalando driver…", () => r = Drivers.Install(new[] { u.Id }), () => { MessageBox.Show(FindForm(), r, "Nítido"); Search(); LoadProblems(); });
        }

        void DrawRow(Graphics g, object o, Rectangle r, bool sel, bool hov)
        {
            float x = r.X + Theme.F(64);
            var p = o as ProblemDevice;
            if (p != null)
            {
                Draw.IconCircle(g, Theme.GWarn, new RectangleF(r.X + Theme.F(16), r.Y + Theme.F(11), Theme.F(36), Theme.F(36)), Theme.Orange);
                Draw.Text(g, p.Name, Theme.BodyBold, Theme.Text, x, r.Y + Theme.F(9), r.Width - x - Theme.F(30));
                Draw.Text(g, p.Problem + (string.IsNullOrEmpty(p.Class) ? "" : " · " + p.Class), Theme.Small, Theme.Orange, x, r.Y + Theme.F(31), r.Width - x - Theme.F(30));
                return;
            }
            var u = (DriverUpdate)o;
            Draw.IconCircle(g, G.Chip, new RectangleF(r.X + Theme.F(16), r.Y + Theme.F(11), Theme.F(36), Theme.F(36)), Theme.Accent);
            Draw.Text(g, u.Title, Theme.BodyBold, Theme.Text, x, r.Y + Theme.F(9), r.Width - x - Theme.F(110));
            Draw.Text(g, "Actualización disponible · " + u.Manufacturer + " · " + u.Date, Theme.Small, Theme.Sub, x, r.Y + Theme.F(31), r.Width - x - Theme.F(110));
            Draw.TextRight(g, Fmt.Size(u.Size), Theme.BodyBold, Theme.Text, r.Right - Theme.F(20), r.Y + Theme.F(18));
        }
    }
}
