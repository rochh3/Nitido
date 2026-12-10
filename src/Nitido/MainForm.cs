using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Security.Principal;
using System.Windows.Forms;

namespace Nitido
{
    public class NavButton : DBControl
    {
        public string Glyph, Number = ""; public bool Selected; bool hover;
        public NavButton() { Cursor = Cursors.Hand; Height = Theme.P(44); BackColor = Theme.Panel; }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Backdrop.Fill(g, this); Theme.Smooth(g);
            var r = new RectangleF(Theme.F(14), Theme.F(3), Width - Theme.F(28), Height - Theme.F(6));
            if (Selected || hover) using (var p = Theme.Round(r, r.Height / 2)) using (var b = new SolidBrush(Selected ? Color.FromArgb(150, Theme.Card) : Color.FromArgb(70, Theme.Card))) g.FillPath(b, p);
            if (Selected) using (var p = Theme.Round(r, r.Height / 2)) using (var pen = new Pen(Color.FromArgb(50, 160, 255, 200))) g.DrawPath(pen, p);
            Color c = Selected ? Theme.Text : hover ? Theme.Sub : Theme.Faint;
            Icons.Draw(g, Glyph, new RectangleF(Theme.F(30), (Height - Theme.F(16)) / 2, Theme.F(16), Theme.F(16)), Selected ? Theme.Accent : c);
            using (var b = new SolidBrush(c)) g.DrawString(Text, Selected ? Theme.BodyBold : Theme.Body, b, Theme.F(58), (Height - Theme.F(19)) / 2);
        }
    }

    // Franja superior con datos en directo (estilo consola)
    public class StatusStrip : DBControl
    {
        public StatusStrip() { BackColor = Theme.Bg; Height = Theme.P(34); Metrics.Updated += () => { try { Invalidate(); } catch { } }; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Backdrop.Fill(g, this); Theme.Smooth(g);
            float x = Theme.F(40), y = Theme.F(12);
            var items = new[] {
                new[] { "Procesador", Metrics.CpuNow.ToString("0") + " %" },
                new[] { "Memoria", Metrics.RamNow.ToString("0") + " %" },
                new[] { "Internet", Metrics.Speed(Metrics.DownBps) },
                new[] { "Encendido", Metrics.UptimeText(Metrics.Uptime) } };
            foreach (var it in items)
            {
                x = Theme.Spaced(g, it[0], Theme.Small, Theme.Faint, x, y - Theme.F(2)) + Theme.F(3);
                x = Theme.Spaced(g, it[1], Theme.SmallBold, Theme.Sub, x, y - Theme.F(2)) + Theme.F(24);
            }
            string st = McpHost.Clients > 0 ? "Claude está trabajando" : "Claude listo";
            var w = g.MeasureString(st, Theme.Small).Width;
            float sx = Width - Theme.F(40) - w;
            using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, sx - Theme.F(13), y + Theme.F(2), Theme.F(7), Theme.F(7));
            Theme.Spaced(g, st, Theme.Small, McpHost.Clients > 0 ? Theme.Accent : Theme.Sub, sx, y - Theme.F(2));
            using (var pen = new Pen(Color.FromArgb(70, Theme.Border))) g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }
    }

    public class MainForm : Form
    {
        Page[] pages;
        NavButton[] nav;
        Panel host;
        ClaudePanel claude;
        NavButton claudeNav;
        int current = -1;

        public MainForm()
        {
            Text = "Nítido";
            BackColor = Theme.Bg; ForeColor = Theme.Text; Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.None;
            var wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(Theme.P(1560), wa.Width - 40), Math.Min(Theme.P(900), wa.Height - 40));
            MinimumSize = new Size(Theme.P(1000), Theme.P(620));
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            DoubleBuffered = true;
            Backdrop.Host = this;
            Backdrop.Ensure(ClientSize);

            host = new BackPanel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            var strip = new StatusStrip { Dock = DockStyle.Top };
            claude = new ClaudePanel(this) { Dock = DockStyle.Right };
            var side = BuildSidebar();
            Controls.Add(host); Controls.Add(strip); Controls.Add(claude); Controls.Add(side);
            Metrics.Start();
            claude.CollapseRequested += () => SetChatOpen(false, true);
            claude.ExpandRequested += () => SetChatOpen(true, true);
            bool startOpen = true;
            try { startOpen = !System.IO.File.Exists(ChatStateFile) || System.IO.File.ReadAllText(ChatStateFile).Trim() != "0"; } catch { }
            chatOpen = !startOpen;
            SetChatOpen(startOpen, false);

            pages = new Page[] { new HomePage(this), new CleanPage(this), new SpacePage(this), new AppsPage(this), new StartupPage(this), new SecurityPage(this), new DriversPage(this) };
            Navigate(0);
            int dp;
            if (int.TryParse(Environment.GetEnvironmentVariable("DEMO_PAGE"), out dp)) Navigate(dp);
            if (Environment.GetEnvironmentVariable("DEMO_CHAT") == "1") Shown += (s, e) => DemoActivity();
            else if (Environment.GetEnvironmentVariable("DEMO_CHAT") == "0") ToggleClaude(false);
        }

        void DemoActivity()
        {
            claude.DemoConversation();
        }

        Panel BuildSidebar()
        {
            var side = new SidePanel { Dock = DockStyle.Left, Width = Theme.P(236) };
            var items = new[] {
                new[] { "Inicio", G.Home }, new[] { "Limpieza", G.Broom }, new[] { "Espacio", G.Disk }, new[] { "Programas", Theme.GApps },
                new[] { "Arranque", G.Bolt }, new[] { "Seguridad", Theme.GShield }, new[] { "Drivers", G.Chip } };
            nav = new NavButton[items.Length];
            int y = Theme.P(108);
            for (int i = 0; i < items.Length; i++)
            {
                int idx = i;
                nav[i] = new NavButton { Text = items[i][0], Glyph = items[i][1], Bounds = new Rectangle(0, y, Theme.P(235), Theme.P(44)) };
                nav[i].Click += (s, e) => Navigate(idx);
                side.Controls.Add(nav[i]); y += Theme.P(46);
            }
            claudeNav = new NavButton { Text = "Hablar con Claude", Glyph = G.Sparkle, Width = Theme.P(235), Selected = true };
            claudeNav.Click += (s, e) => ToggleClaude(!chatOpen);
            var settings = new NavButton { Text = "Conexión", Glyph = G.Gear, Width = Theme.P(235) };
            settings.Click += (s, e) => OpenSettings();
            side.Controls.Add(claudeNav); side.Controls.Add(settings);
            side.Resize += (s, e) =>
            {
                settings.Location = new Point(0, side.Height - Theme.P(66));
                claudeNav.Location = new Point(0, side.Height - Theme.P(110));
            };
            return side;
        }

        class SidePanel : Panel, IGlass
        {
            public SidePanel() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); BackColor = Theme.Panel; }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; Backdrop.Fill(g, this); Theme.Smooth(g);
                // Logotipo: hoja + nombre
                var r = new RectangleF(Theme.F(28), Theme.F(30), Theme.F(30), Theme.F(30));
                using (var pen = new Pen(Theme.Accent, Theme.F(1.4f))) g.DrawEllipse(pen, r);
                Icons.Draw(g, G.Sparkle, RectangleF.Inflate(r, -Theme.F(7), -Theme.F(7)), Theme.Accent);
                using (var f = Theme.Head(15f)) using (var b = new SolidBrush(Theme.Text)) g.DrawString("Nítido", f, b, Theme.F(66), Theme.F(27));
                Theme.Spaced(g, "Tu PC, en orden", Theme.Small, Theme.Faint, Theme.F(67), Theme.F(54));
                using (var pen = new Pen(Color.FromArgb(40, 160, 255, 200))) g.DrawLine(pen, Width - 1, 0, Width - 1, Height);
            }
        }

        public void Navigate(int i)
        {
            if (i == current) return;
            current = i;
            for (int k = 0; k < nav.Length; k++) { nav[k].Selected = k == i; nav[k].Invalidate(); }
            host.SuspendLayout();
            host.Controls.Clear();
            host.Controls.Add(pages[i]);
            host.ResumeLayout();
            if (IsHandleCreated) BeginInvoke((Action)(() => pages[i].OnShow()));
        }

        // ---------- Chat desplegable ----------
        bool chatOpen = true;
        static int OpenWidth { get { return Theme.P(400); } }
        static int RailWidth { get { return Theme.P(54); } }
        static string ChatStateFile { get { return System.IO.Path.Combine(McpHost.Dir, "chat-abierto.txt"); } }

        public bool ChatOpen { get { return chatOpen; } }

        public void ToggleClaude(bool show) { SetChatOpen(show, true); }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        const int WM_SETREDRAW = 0x000B;

        // Abre o recoge el chat de una vez: se congela el dibujado, se recoloca todo y se pinta una sola vez
        void SetChatOpen(bool open, bool animate)
        {
            if (open == chatOpen && claude.Width == (open ? OpenWidth : RailWidth)) return;
            chatOpen = open;
            claudeNav.Selected = open; claudeNav.Invalidate();
            try { System.IO.File.WriteAllText(ChatStateFile, open ? "1" : "0"); } catch { }
            bool live = IsHandleCreated && Visible;
            if (live) { try { SendMessage(Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero); } catch { live = false; } }
            SuspendLayout();
            try
            {
                claude.Width = open ? OpenWidth : RailWidth;
                claude.ShowCollapsed(!open);
            }
            finally
            {
                ResumeLayout(true);
                if (live)
                {
                    try { SendMessage(Handle, WM_SETREDRAW, new IntPtr(1), IntPtr.Zero); } catch { }
                    Invalidate(true); Update();
                }
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.K)) { SetChatOpen(!chatOpen, true); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // Abre el chat integrado y, si hay petición, se la envía a Claude
        public void OpenClaude(string prompt)
        {
            ToggleClaude(true);
            if (!string.IsNullOrEmpty(prompt)) claude.Ask(prompt);
        }

        public void AskClaude(string prompt) { OpenClaude(prompt); }

        public void ActionDone(string area)
        {
            foreach (var p in pages) { try { if (p.Loaded || p == pages[current]) p.OnActionDone(area); } catch { } }
        }

        public void OpenSettings()
        {
            using (var f = new ConnectForm()) f.ShowDialog(this);
        }

        protected override void OnShown(EventArgs e) { base.OnShown(e); if (current >= 0) pages[current].OnShow(); Backdrop.Animate(this); }

        protected override void OnPaintBackground(PaintEventArgs e) { Backdrop.Ensure(ClientSize); Backdrop.Fill(e.Graphics, this); }

        System.Windows.Forms.Timer resizeTimer;
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized) return;
            // Regenera el fondo al terminar de cambiar el tamaño
            if (resizeTimer == null)
            {
                resizeTimer = new System.Windows.Forms.Timer { Interval = 120 };
                resizeTimer.Tick += (s, ev) => { resizeTimer.Stop(); Backdrop.Ensure(ClientSize); Backdrop.Paused = false; Invalidate(true); };
            }
            Backdrop.Paused = true;
            resizeTimer.Stop(); resizeTimer.Start();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = 1;
            try { NativeMethods.DwmSetWindowAttribute(Handle, 20, ref on, 4); NativeMethods.DwmSetWindowAttribute(Handle, 19, ref on, 4); } catch { }
            try { int cap = 0x0C0A0A; NativeMethods.DwmSetWindowAttribute(Handle, 35, ref cap, 4); } catch { }
        }
    }

    static class Program
    {
        public static bool IsAdmin;

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetDpiForSystem();
        [System.Runtime.InteropServices.DllImport("shcore.dll")] static extern int SetProcessDpiAwareness(int v);

        [STAThread]
        static void Main(string[] args)
        {
            bool demo = args.Contains("--demo");
            IsAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
            if (!IsAdmin && !args.Contains("--elevated") && !demo)
            {
                try { Process.Start(new ProcessStartInfo(Application.ExecutablePath) { Verb = "runas", UseShellExecute = true, Arguments = "--elevated" }); return; }
                catch { }
            }
            bool created;
            var mutex = new System.Threading.Mutex(true, "Nitido_SingleInstance", out created);
            if (!created && !demo) return; // ya está abierta

            if (demo) { Theme.Scale = 1f; Metrics.Demo = true; }
            else
            {
                try { SetProcessDpiAwareness(1); } catch { try { SetProcessDPIAware(); } catch { } }
                try { Theme.Scale = GetDpiForSystem() / 96f; }
                catch { using (var g = Graphics.FromHwnd(IntPtr.Zero)) Theme.Scale = g.DpiX / 96f; }
                if (Theme.Scale < 1) Theme.Scale = 1;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) => { try { MessageBox.Show("Algo ha fallado: " + e.Exception.Message, "Nítido"); } catch { } };
            var form = new MainForm();
            McpHost.Start();
            Application.Run(form);
            GC.KeepAlive(mutex);
        }
    }
}
