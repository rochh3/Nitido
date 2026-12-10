using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Nitido
{
    // =============================================================
    //  Chat de Claude integrado: conversación, actividad en directo
    //  de las herramientas y tarjetas de aprobación, todo en un hilo.
    // =============================================================
    public class ClaudePanel : Panel, IChatUi, IGlass
    {
        readonly MainForm main;
        public readonly ClaudeSession Session = new ClaudeSession();
        FlowLayoutPanel feed;
        PanelHeader header;
        InputBox input;
        FlatButton sendBtn, newBtn, moreBtn, collapseBtn;
        CollapsedRail rail;
        Panel footerPanel;
        public event Action CollapseRequested, ExpandRequested;
        EmptyState empty;
        Bubble current;
        ThinkingRow thinking;
        DateTime lastFit;

        [DllImport("user32.dll")] static extern bool FlashWindowEx(ref FLASHWINFO pwfi);
        [StructLayout(LayoutKind.Sequential)] struct FLASHWINFO { public uint cbSize; public IntPtr hwnd; public uint dwFlags; public uint uCount; public uint dwTimeout; }

        public ClaudePanel(MainForm main)
        {
            this.main = main;
            BackColor = Theme.Panel;
            Width = Theme.P(400);
            McpHost.Ui = this;

            feed = new BackFlow { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Theme.Panel, Padding = new Padding(Theme.P(24), Theme.P(4), Theme.P(24), Theme.P(16)) };
            feed.HandleCreated += (s, e) => { try { NativeMethods.SetWindowTheme(feed.Handle, "DarkMode_Explorer", null); } catch { } };
            feed.Resize += (s, e) => FitAll();
            // Sin barra horizontal: solo desplazamiento vertical
            feed.AutoScroll = false; feed.HorizontalScroll.Maximum = 0; feed.HorizontalScroll.Visible = false; feed.AutoScroll = true;

            // Caja de escritura
            var footer = new BackPanel { Dock = DockStyle.Bottom, Height = Theme.P(112), BackColor = Theme.Panel, Padding = new Padding(Theme.P(20), Theme.P(8), Theme.P(20), Theme.P(28)) };
            input = new InputBox(true) { Dock = DockStyle.Fill, Placeholder = "Pregúntale a Claude por tu PC…", BackColor = Theme.Panel };
            input.Box.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter && !e.Shift) { e.SuppressKeyPress = true; SendInput(); } };
            sendBtn = new FlatButton { Glyph = G.Send, Dock = DockStyle.Right, Width = Theme.P(52), BgColor = Theme.Accent, HoverColor = Color.FromArgb(60, 232, 130), Fore = Theme.OnAccent, Radius = Theme.F(26), BackColor = Color.Transparent };
            sendBtn.Click += (s, e) => { if (Session.Busy) Session.Cancel(); else SendInput(); };
            footer.Controls.Add(input);
            footer.Controls.Add(new BackPanel { Dock = DockStyle.Right, Width = Theme.P(8), BackColor = Theme.Panel });
            footer.Controls.Add(sendBtn);
            footer.Paint += (s, e) => { Theme.Spaced(e.Graphics, "Enter para enviar · Mayús + Enter para otra línea", Theme.Small, Theme.Faint, Theme.F(22), footer.Height - Theme.F(22)); };

            header = new PanelHeader { Dock = DockStyle.Top, Height = Theme.P(92) };
            newBtn = Buttons.Make(null, G.Refresh, Buttons.Kind.Outline, Color.Transparent, 34); newBtn.Width = Theme.P(34);
            newBtn.Click += (s, e) => NewChat();
            moreBtn = Buttons.Make(null, G.Gear, Buttons.Kind.Outline, Color.Transparent, 34); moreBtn.Width = Theme.P(34);
            moreBtn.Click += (s, e) => main.OpenSettings();
            var tip = new ToolTip(); tip.SetToolTip(newBtn, "Nueva conversación"); tip.SetToolTip(moreBtn, "Conexión con Claude (terminal, Claude Desktop)");
            collapseBtn = Buttons.Make(null, G.ChevronRight, Buttons.Kind.Outline, Color.Transparent, 34); collapseBtn.Width = Theme.P(34);
            collapseBtn.Click += (s, e) => { var h = CollapseRequested; if (h != null) h(); };
            tip.SetToolTip(collapseBtn, "Recoger el chat (Ctrl + K)");
            header.Controls.Add(newBtn); header.Controls.Add(moreBtn); header.Controls.Add(collapseBtn);
            header.Resize += (s, e) =>
            {
                collapseBtn.Location = new Point(header.Width - Theme.P(58), Theme.P(28));
                moreBtn.Location = new Point(header.Width - Theme.P(100), Theme.P(28));
                newBtn.Location = new Point(header.Width - Theme.P(142), Theme.P(28));
            };

            footerPanel = footer;
            rail = new CollapsedRail { Dock = DockStyle.Fill, Visible = false };
            rail.Click += (s, e) => { var h = ExpandRequested; if (h != null) h(); };
            Controls.Add(rail);
            Controls.Add(feed); Controls.Add(footer); Controls.Add(header);

            Session.TextStart += t => UiDo(() => { RemoveThinking(); current = new Bubble(t, Bubble.Kind.Assistant); AddRow(current); });
            Session.TextDelta += t => UiDo(() =>
            {
                if (current == null) { RemoveThinking(); current = new Bubble("", Bubble.Kind.Assistant); AddRow(current); }
                current.Append(t);
                if ((DateTime.Now - lastFit).TotalMilliseconds > 120) { lastFit = DateTime.Now; current.Invalidate(); ScrollEnd(); }
            });
            Session.FullText += t => UiDo(() => { RemoveThinking(); AddRow(new Bubble(t, Bubble.Kind.Assistant)); });
            Session.ToolUse += (name, arg) => UiDo(() => AddRow(new ActivityRow(name.StartsWith("WebSearch") ? G.Globe : G.Open, (name == "WebSearch" ? "Buscando en internet: " : name == "WebFetch" ? "Leyendo web: " : name + " ") + arg)));
            Session.Status += st => UiDo(() => { header.State = st; header.Invalidate(); });
            Session.Finished += (err, text) => UiDo(() => Done(err, text));

            empty = new EmptyState(this);
            AddRow(empty);
            header.State = ClaudeLink.FindClaude() != null || Metrics.Demo ? "Listo" : "Claude Code no instalado";
        }

        protected override void OnPaintBackground(PaintEventArgs e) { Backdrop.Fill(e.Graphics, this); }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Color.FromArgb(40, 160, 255, 200))) e.Graphics.DrawLine(pen, 0, 0, 0, Height);
        }

        // ---------- Conversación ----------
        void SendInput()
        {
            string t = input.Box.Text.Trim();
            if (t.Length == 0) return;
            input.Box.Text = "";
            Ask(t);
        }

        public void Ask(string text)
        {
            if (Session.Busy) { MessageBox.Show(FindForm(), "Claude está trabajando. Espera a que termine o pulsa el botón de parar.", "Nítido"); return; }
            if (ClaudeLink.FindClaude() == null) { ShowNotInstalled(); return; }
            HideEmpty();
            AddRow(new Bubble(text, Bubble.Kind.User));
            current = null;
            thinking = new ThinkingRow(); AddRow(thinking);
            SetBusy(true);
            Session.Send(text);
        }

        void Done(bool error, string text)
        {
            RemoveThinking();
            current = null;
            SetBusy(false);
            if (!error) { header.State = "Listo"; header.Invalidate(); return; }
            if (text == "NO_INSTALADO") { ShowNotInstalled(); return; }
            string low = (text ?? "").ToLowerInvariant();
            if (low.Contains("login") || low.Contains("log in") || low.Contains("not logged") || low.Contains("authentication") || low.Contains("api key"))
            {
                AddRow(new NoticeCard("Inicia sesión en Claude Code", "Claude Code necesita que inicies sesión con tu cuenta de Claude una vez. Se abrirá una terminal: escribe /login, sigue los pasos en el navegador y vuelve aquí.", "Iniciar sesión", () => ClaudeLink.OpenTerminal(null)));
            }
            else AddRow(new Bubble(text, Bubble.Kind.Error));
            header.State = "Listo"; header.Invalidate();
        }

        void ShowNotInstalled()
        {
            HideEmpty();
            AddRow(new NoticeCard("Instala Claude Code", "El chat funciona con Claude Code, el asistente oficial de Anthropic, y usa tu suscripción de Claude (Pro o superior). Se abrirá el instalador oficial en una ventana; cuando acabe, vuelve aquí y escribe tu pregunta.", "Instalar Claude Code", () => ClaudeLink.InstallClaudeCode()));
        }

        public void DemoConversation()
        {
            HideEmpty();
            AddRow(new Bubble("¿Qué está ocupando más espacio?", Bubble.Kind.User));
            AddRow(new ActivityRow(G.Activity, "Mirando el resumen del sistema"));
            AddRow(new ActivityRow(G.Disk, "Midiendo carpetas en C:\\Users\\rochh"));
            AddRow(new ActivityRow(G.Search, "Buscando archivos grandes en Descargas"));
            AddRow(new Bubble("Tu disco C: tiene **38 GB libres** de 476 GB. Lo que más pesa:\n\n- **Descargas** · 41 GB: tres instaladores de juegos que ya tienes instalados (18 GB).\n- **Temporales** · 6,2 GB.\n- **Caché de Chrome** · 2,1 GB.\n\nTe propongo mandar los instaladores a la papelera:", Bubble.Kind.Assistant));
            var t = new Thread(() => RequestApproval("Enviar 3 elementos a la papelera", "Son instaladores de juegos que ya tienes instalados. Se pueden volver a descargar.",
                new List<string> { "Descargas\\GTAV_setup.exe  ·  9,8 GB", "Descargas\\Fortnite.iso  ·  6,1 GB", "Descargas\\steam_backup.zip  ·  2,3 GB" })) { IsBackground = true };
            t.Start();
        }

        public void NewChat()
        {
            Session.Reset();
            var old = feed.Controls.Cast<Control>().Where(c => c != empty).ToList();
            foreach (var c in old) { feed.Controls.Remove(c); c.Dispose(); }
            thinking = null; current = null;
            if (!feed.Controls.Contains(empty)) AddRow(empty);
            SetBusy(false);
        }

        // Muestra el chat completo o solo la franja recogida
        public void ShowCollapsed(bool collapsed)
        {
            SuspendLayout();
            rail.Visible = collapsed;
            feed.Visible = footerPanel.Visible = header.Visible = !collapsed;
            if (collapsed) rail.BringToFront();
            ResumeLayout();
        }

        public void HideContentForAnimation() { feed.Visible = footerPanel.Visible = header.Visible = false; rail.Visible = false; }

        void SetBusy(bool b)
        {
            rail.Busy = b; rail.Invalidate();
            sendBtn.Glyph = b ? G.Stop : G.Send;
            sendBtn.BgColor = b ? Theme.Red : Theme.Accent;
            sendBtn.Invalidate();
            header.Busy = b; header.State = b ? "Trabajando" : header.State; header.Invalidate();
        }

        void HideEmpty() { if (feed.Controls.Contains(empty)) feed.Controls.Remove(empty); }
        void RemoveThinking() { if (thinking != null) { feed.Controls.Remove(thinking); thinking.Dispose(); thinking = null; } }

        // ---------- IChatUi (llamado desde el hilo de cada herramienta) ----------
        void UiDo(Action a) { try { if (IsHandleCreated && InvokeRequired) BeginInvoke(a); else if (IsHandleCreated) a(); } catch { } }
        void UiDoSync(Action a) { try { if (IsHandleCreated && InvokeRequired) Invoke(a); else if (IsHandleCreated) a(); } catch { } }

        public void AddToolActivity(string glyph, string text)
        {
            UiDo(() =>
            {
                HideEmpty();
                current = null; // el siguiente texto de Claude va en un bloque nuevo, debajo de la actividad
                AddRow(new ActivityRow(glyph, text));
                if (thinking != null) { feed.Controls.SetChildIndex(thinking, feed.Controls.Count - 1); }
            });
        }

        public void ActionDone(string area) { UiDo(() => main.ActionDone(area)); }

        public bool RequestApproval(string title, string reason, List<string> items)
        {
            var done = new ManualResetEvent(false);
            bool result = false;
            UiDoSync(() =>
            {
                HideEmpty();
                var card = new ApprovalCard(title, reason, items);
                card.Decided += ok => { result = ok; done.Set(); };
                AddRow(card);
                main.ToggleClaude(true);
                Attention();
            });
            done.WaitOne(TimeSpan.FromMinutes(30));
            return result;
        }

        void Attention()
        {
            try
            {
                var f = FindForm();
                if (f == null) return;
                if (f.WindowState == FormWindowState.Minimized) f.WindowState = FormWindowState.Normal;
                f.Activate();
                var fi = new FLASHWINFO { cbSize = (uint)Marshal.SizeOf(typeof(FLASHWINFO)), hwnd = f.Handle, dwFlags = 3 | 12, uCount = 5, dwTimeout = 0 };
                FlashWindowEx(ref fi);
            }
            catch { }
        }

        void AddRow(Control c)
        {
            feed.SuspendLayout();
            feed.Controls.Add(c);
            if (thinking != null && c != thinking) feed.Controls.SetChildIndex(thinking, feed.Controls.Count - 1);
            Fit(c);
            feed.ResumeLayout();
            ScrollEnd();
        }

        void ScrollEnd()
        {
            try { feed.AutoScrollPosition = new Point(0, feed.DisplayRectangle.Height + 1000); } catch { }
        }

        int RowWidth { get { return feed.ClientSize.Width - feed.Padding.Horizontal - Theme.P(4) - (feed.VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth); } }
        void Fit(Control c) { var f = c as IFit; if (f != null) f.FitWidth(RowWidth); else c.Width = RowWidth; }
        void FitAll() { foreach (Control c in feed.Controls) Fit(c); }

        class PanelHeader : Panel
        {
            public string State = "";
            public bool Busy;
            public PanelHeader() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); BackColor = Theme.Panel; }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; Backdrop.Fill(g, this); Theme.Smooth(g);
                using (var f = Theme.Head(18f))
                    using (var b = new SolidBrush(Theme.Text)) g.DrawString("Claude", f, b, Theme.F(20), Theme.F(26));
                float x = Theme.F(24);
                Color c = State.Contains("no instalado") ? Theme.Orange : Busy ? Theme.Accent : Theme.Accent;
                Theme.Pill(g, State == "Listo" ? "Listo para ayudarte" : State, c, ref x, Theme.F(60));
                using (var pen = new Pen(Color.FromArgb(60, Theme.Border))) g.DrawLine(pen, Theme.F(24), Height - 1, Width - Theme.F(24), Height - 1);
            }
        }
    }

    public interface IFit { void FitWidth(int w); }

    // ---------- Franja del chat recogido ----------
    public class CollapsedRail : Control
    {
        public bool Busy;
        bool hover;
        int phase;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 90 };
        public CollapsedRail()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel; Cursor = Cursors.Hand;
            timer.Tick += (s, e) => { if (Busy && Visible) { phase++; Invalidate(); } };
            timer.Start();
            new ToolTip().SetToolTip(this, "Abrir el chat con Claude (Ctrl + K)");
        }
        protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Backdrop.Fill(g, this); if (hover) using (var hb = new SolidBrush(Color.FromArgb(60, Theme.Card))) g.FillRectangle(hb, ClientRectangle); Theme.Smooth(g);
            using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, 0, 0, 0, Height);
            float cx = Width / 2f;
            // Botón desplegar
            var r = new RectangleF(cx - Theme.F(17), Theme.F(28), Theme.F(34), Theme.F(34));
            using (var p = Theme.Round(r, r.Height / 2)) using (var pen = new Pen(hover ? Theme.Faint : Theme.Border)) g.DrawPath(pen, p);
            Icons.Draw(g, G.ChevronLeft, RectangleF.Inflate(r, -Theme.F(9), -Theme.F(9)), Theme.Text);
            // Icono de Claude
            var c = new RectangleF(cx - Theme.F(18), Theme.F(84), Theme.F(36), Theme.F(36));
            using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, c);
            Icons.Draw(g, G.Sparkle, RectangleF.Inflate(c, -Theme.F(9), -Theme.F(9)), Theme.OnAccent);
            if (Busy)
            {
                int a = 120 + (int)(120 * Math.Abs(Math.Sin(phase * 0.25)));
                using (var b = new SolidBrush(Color.FromArgb(a, Theme.Accent))) g.FillEllipse(b, c.Right - Theme.F(8), c.Top - Theme.F(2), Theme.F(11), Theme.F(11));
            }
            // Texto vertical
            var st = g.Save();
            g.TranslateTransform(cx + Theme.F(7), Theme.F(140));
            g.RotateTransform(90);
            using (var b = new SolidBrush(Theme.Sub)) g.DrawString(Busy ? "Claude está pensando…" : "Hablar con Claude", Theme.BodyBold, b, 0, 0);
            g.Restore(st);
        }
    }

    // ---------- Aviso con botón (instalar, iniciar sesión) ----------
    public class NoticeCard : Panel, IFit
    {
        readonly string title, text;
        readonly FlatButton btn;
        public NoticeCard(string title, string text, string button, Action action)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            this.title = title; this.text = text; BackColor = Theme.Card; Margin = new Padding(0, Theme.P(10), 0, Theme.P(10));
            btn = Buttons.Make(button, G.Up, Buttons.Kind.Primary, Theme.Card, 38);
            btn.Click += (s, e) => action();
            Controls.Add(btn);
        }
        int textH;
        public void FitWidth(int w)
        {
            Width = w;
            int inner = w - Theme.P(40);
            textH = TextRenderer.MeasureText(text, Theme.Small, new Size(inner, int.MaxValue), TextFormatFlags.WordBreak).Height;
            btn.Location = new Point(Theme.P(20), Theme.P(54) + textH + Theme.P(12));
            Height = btn.Bottom + Theme.P(20);
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Backdrop.Fill(g, this); Theme.Smooth(g);
            using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.F(18))) { using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, p); using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, p); }
            Theme.Kicker(g, "Falta un paso", Theme.F(20), Theme.F(16));
            TextRenderer.DrawText(g, title, Theme.H2, new Point(Theme.P(20), Theme.P(32)), Theme.Text);
            TextRenderer.DrawText(g, text, Theme.Small, new Rectangle(Theme.P(20), Theme.P(56), Width - Theme.P(40), textH + 4), Theme.Sub, TextFormatFlags.WordBreak);
        }
    }

    public class ThinkingRow : Control, IFit
    {
        readonly System.Windows.Forms.Timer timer;
        int phase;
        public ThinkingRow()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel; Height = Theme.P(30); Margin = new Padding(0, Theme.P(4), 0, Theme.P(6));
            timer = new System.Windows.Forms.Timer { Interval = 120 };
            timer.Tick += (s, e) => { phase++; Invalidate(); };
            timer.Start();
        }
        public void FitWidth(int w) { Width = w; }
        protected override void Dispose(bool disposing) { if (disposing) timer.Dispose(); base.Dispose(disposing); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Backdrop.Fill(g, this); Theme.Smooth(g);
            for (int i = 0; i < 3; i++)
            {
                double a = Math.Sin((phase - i * 2) * 0.5);
                int alpha = 70 + (int)(170 * Math.Max(0, a));
                using (var b = new SolidBrush(Color.FromArgb(alpha, Theme.Accent))) g.FillEllipse(b, Theme.F(2) + i * Theme.F(12), Theme.F(11), Theme.F(7), Theme.F(7));
            }
            Theme.Spaced(g, "Claude está pensando…", Theme.Small, Theme.Sub, Theme.F(46), Theme.F(7));
        }
    }

    // ---------- Estado vacío con sugerencias ----------
    public class EmptyState : Panel, IFit
    {
        readonly List<FlatButton> chips = new List<FlatButton>();
        static readonly string[][] suggestions = {
            new[] { "Revisión completa del PC", "Haz una revisión completa de mi PC: espacio, basura, programas al arranque, antivirus y cualquier cosa sospechosa. Al final dame un resumen ordenado por importancia con lo que recomiendas." },
            new[] { "¿Qué ocupa más espacio?", "Averigua qué está ocupando más espacio en mis discos y dime qué podría borrar o mover con seguridad." },
            new[] { "¿Hay algo sospechoso?", "Haz un rastreo de seguridad: procesos sin firma o en carpetas raras, arranque, tareas programadas y conexiones de red. Dime qué encuentras y cuánto de preocupante es." },
            new[] { "Que el PC arranque antes", "Revisa los programas que se abren al encender el PC y propón desactivar los que sobran, explicando qué es cada uno." },
            new[] { "¿Por qué va lento?", "Mi PC va lento. Revisa qué está consumiendo CPU y memoria ahora mismo, el arranque y el espacio libre, y dime qué hacer." } };

        public EmptyState(ClaudePanel panel)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel;
            foreach (var s in suggestions)
            {
                string prompt = s[1];
                var b = new FlatButton { Text = s[0] + "  →", Font = Theme.Body, BgColor = Color.Transparent, BorderColor = Theme.Border, HoverColor = Theme.Card, Height = Theme.P(42), BackColor = Color.Transparent, Fore = Theme.Text, Radius = Theme.F(21) };
                b.Click += (o, e) => panel.Ask(prompt);
                chips.Add(b); Controls.Add(b);
            }
        }

        public void FitWidth(int w)
        {
            Width = w;
            int y = Theme.P(150);
            foreach (var c in chips) { c.Bounds = new Rectangle(0, y, w, Theme.P(42)); y += Theme.P(50); }
            Height = y + Theme.P(8);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Backdrop.Fill(g, this); Theme.Smooth(g);
            using (var f = Theme.Head(15f))
            {
                using (var b = new SolidBrush(Theme.Text)) g.DrawString("¿En qué te ayudo?", f, b, -Theme.F(2), Theme.F(14));
                using (var b = new SolidBrush(Theme.Accent)) g.DrawString("Pregúntame por tu PC.", f, b, -Theme.F(2), Theme.F(40));
            }
            TextRenderer.DrawText(g, "Puedo revisar el espacio, la limpieza, los programas y la seguridad. Verás cada paso que doy, y antes de borrar o cambiar algo te pediré permiso.", Theme.Small, new Rectangle(0, Theme.P(76), Width, Theme.P(50)), Theme.Sub, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            Theme.Spaced(g, "Prueba con una de estas:", Theme.SmallBold, Theme.Sub, 0, Theme.F(126));
        }
    }

    // ---------- Burbuja de mensaje ----------
    public class Bubble : Control, IFit
    {
        public enum Kind { User, Assistant, Error }
        readonly Kind kind;
        string raw;
        List<Line> lines;
        int bubbleW;

        class Line { public string Text; public Font Font; public int Indent; public int Height; public int Gap; public bool Code; }

        public string RawText { get { return raw; } }
        int lastW;
        public void Append(string more)
        {
            raw += more; Parse();
            if (lastW > 0) FitWidth(lastW);
        }

        public Bubble(string text, Kind k)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            raw = text; kind = k; BackColor = Theme.Panel;
            Margin = new Padding(0, 0, 0, Theme.P(10));
            var menu = new ContextMenuStrip { Renderer = new DarkRenderer(), BackColor = Theme.Card, ForeColor = Theme.Text };
            menu.Items.Add("Copiar texto", null, (s, e) => { try { Clipboard.SetText(raw); } catch { } });
            ContextMenuStrip = menu;
            Parse();
        }

        static readonly Font Mono = new Font("Consolas", 9f);

        void Parse()
        {
            lines = new List<Line>();
            bool inCode = false;
            foreach (var l0 in raw.Replace("\r", "").Split('\n'))
            {
                string l = l0;
                if (l.TrimStart().StartsWith("```")) { inCode = !inCode; continue; }
                if (inCode) { lines.Add(new Line { Text = l.Length == 0 ? " " : l, Font = Mono, Code = true }); continue; }
                if (l.Trim().Length == 0) { lines.Add(new Line { Text = "", Font = Theme.Body, Gap = Theme.P(6) }); continue; }
                if (Regex.IsMatch(l.Trim(), @"^(-{3,}|\*{3,}|_{3,})$")) { lines.Add(new Line { Text = "", Font = Theme.Body, Gap = Theme.P(6) }); continue; }
                var line = new Line { Font = Theme.Body };
                var m = Regex.Match(l, @"^\s*(#{1,6})\s+(.*)$");
                if (m.Success) { line.Font = Theme.BodyBold; l = m.Groups[2].Value; }
                else
                {
                    m = Regex.Match(l, @"^(\s*)[-*•]\s+(.*)$");
                    if (m.Success) { line.Indent = Theme.P(14) + m.Groups[1].Value.Length * Theme.P(5); l = "•  " + m.Groups[2].Value; }
                    else
                    {
                        m = Regex.Match(l, @"^(\s*)(\d+[.)])\s+(.*)$");
                        if (m.Success) { line.Indent = Theme.P(10) + m.Groups[1].Value.Length * Theme.P(5); l = m.Groups[2].Value + " " + m.Groups[3].Value; }
                    }
                }
                // Línea entera en negrita → negrita
                var b = Regex.Match(l.Trim(), @"^\*\*(.+)\*\*:?$");
                if (b.Success) line.Font = Theme.BodyBold;
                l = Regex.Replace(l, @"\*\*(.+?)\*\*", "$1");
                l = Regex.Replace(l, @"(?<!\w)\*(\S.*?)\*(?!\w)", "$1");
                l = Regex.Replace(l, @"`([^`]+)`", "«$1»");
                l = Regex.Replace(l, @"\[([^\]]+)\]\(([^)]+)\)", "$1 ($2)");
                if (l.StartsWith("|") && l.EndsWith("|")) { if (Regex.IsMatch(l, @"^\|[\s:\-|]+\|$")) continue; l = l.Trim('|').Replace("|", "  ·  ").Trim(); }
                line.Text = l;
                lines.Add(line);
            }
            while (lines.Count > 0 && lines[lines.Count - 1].Text == "" && !lines[lines.Count - 1].Code) lines.RemoveAt(lines.Count - 1);
        }

        const TextFormatFlags Flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;

        public void FitWidth(int w)
        {
            lastW = w;
            Width = w;
            int pad = kind == Kind.Assistant ? Theme.P(2) : Theme.P(14);
            int maxText = (kind == Kind.User ? (int)(w * 0.85f) : w) - pad * 2;
            int h = 0, widest = 0;
            foreach (var l in lines)
            {
                if (l.Text == "" && !l.Code) { l.Height = l.Gap; h += l.Height; continue; }
                var sz = TextRenderer.MeasureText(l.Text, l.Font, new Size(maxText - l.Indent, int.MaxValue), Flags);
                l.Height = sz.Height + (l.Code ? 0 : Theme.P(2));
                widest = Math.Max(widest, sz.Width + l.Indent);
                h += l.Height;
            }
            bubbleW = kind == Kind.User ? Math.Min(maxText, widest + 4) + pad * 2 : w;
            Height = h + pad * 2 - Theme.P(2);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Backdrop.Fill(g, this); Theme.Smooth(g);
            int pad = kind == Kind.Assistant ? Theme.P(2) : Theme.P(14);
            var r = kind == Kind.User ? new RectangleF(Width - bubbleW, 0, bubbleW - 1, Height - 1) : new RectangleF(0, 0, Width - 1, Height - 1);
            Color bg = kind == Kind.User ? Theme.Card : kind == Kind.Error ? Color.FromArgb(52, 22, 22) : Theme.Panel;
            using (var p = Theme.Round(r, Theme.F(16))) { using (var b = new SolidBrush(bg)) g.FillPath(b, p); if (kind == Kind.User) using (var pen = new Pen(Theme.Border)) g.DrawPath(pen, p); }
            int y = pad - Theme.P(1);
            int x0 = (int)r.X + pad;
            int maxText = (int)r.Width - pad * 2;
            Color fc = kind == Kind.Error ? Color.FromArgb(255, 170, 170) : Theme.Text;
            foreach (var l in lines)
            {
                if (l.Text != "" || l.Code)
                {
                    if (l.Code) using (var b = new SolidBrush(Theme.Bg)) g.FillRectangle(b, x0 + l.Indent - 4, y, maxText - l.Indent + 8, l.Height);
                    TextRenderer.DrawText(g, l.Text, l.Font, new Rectangle(x0 + l.Indent, y, maxText - l.Indent, l.Height + 4), l.Code ? Theme.Accent : fc, Flags);
                }
                y += l.Height;
            }
        }
    }

    // ---------- Fila de actividad ----------
    public class ActivityRow : Control, IFit
    {
        readonly string glyph, text, time;
        public ActivityRow(string glyph, string text)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            this.glyph = glyph; this.text = text; time = DateTime.Now.ToString("HH:mm");
            BackColor = Theme.Panel; Height = Theme.P(32); Margin = new Padding(0);
        }
        public void FitWidth(int w) { Width = w; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Backdrop.Fill(g, this); Theme.Smooth(g);
            using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, Theme.F(7.5f), 0, Theme.F(7.5f), Height);
            using (var b = new SolidBrush(Theme.Panel)) g.FillEllipse(b, 0, Theme.F(8), Theme.F(16), Theme.F(16));
            Icons.Draw(g, glyph ?? G.Search, new RectangleF(Theme.F(1), Theme.F(9), Theme.F(14), Theme.F(14)), Theme.Accent);
            TextRenderer.DrawText(g, text, Theme.Small, new Rectangle(Theme.P(26), Theme.P(9), Width - Theme.P(70), Theme.P(18)), Theme.Sub, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            var sz = g.MeasureString(time, Theme.Small);
            using (var b = new SolidBrush(Theme.Faint)) g.DrawString(time, Theme.Small, b, Width - sz.Width, Theme.F(8));
        }
    }

    // ---------- Tarjeta de aprobación ----------
    public class ApprovalCard : Panel, IFit
    {
        public event Action<bool> Decided;
        readonly string title, reason;
        readonly List<string> items;
        FlatButton yes, no;
        string verdict;
        int textTop, listTop, btnTop;
        const TextFormatFlags Flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;

        public ApprovalCard(string title, string reason, List<string> items)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            this.title = title; this.reason = reason ?? ""; this.items = items ?? new List<string>();
            BackColor = Theme.Card; Margin = new Padding(0, Theme.P(12), 0, Theme.P(12));
            yes = Buttons.Make("Aprobar", Theme.GCheck, Buttons.Kind.Primary, Theme.Card, 40);
            no = Buttons.Make("Rechazar", G.Close, Buttons.Kind.Outline, Theme.Card, 40); no.HoverColor = Theme.CardHover;
            yes.Click += (s, e) => Decide(true);
            no.Click += (s, e) => Decide(false);
            Controls.Add(yes); Controls.Add(no);
        }

        void Decide(bool ok)
        {
            if (verdict != null) return;
            verdict = ok ? "Aprobado" : "Rechazado";
            yes.Visible = no.Visible = false;
            Height = btnTop + Theme.P(34);
            Invalidate();
            if (Decided != null) Decided(ok);
        }

        public void FitWidth(int w)
        {
            Width = w;
            int pad = Theme.P(18), inner = w - pad * 2;
            int y = Theme.P(68);
            textTop = y;
            if (reason.Length > 0) y += TextRenderer.MeasureText(reason, Theme.Small, new Size(inner, int.MaxValue), Flags).Height + Theme.P(10);
            listTop = y;
            foreach (var it in items.Take(12)) y += TextRenderer.MeasureText(it, Theme.Small, new Size(inner, int.MaxValue), Flags).Height + Theme.P(4);
            if (items.Count > 12) y += Theme.P(18);
            btnTop = y + Theme.P(10);
            int bw = (inner - Theme.P(8)) / 2;
            yes.Bounds = new Rectangle(pad, btnTop, bw, Theme.P(40));
            no.Bounds = new Rectangle(pad + bw + Theme.P(8), btnTop, bw, Theme.P(40));
            Height = verdict == null ? btnTop + Theme.P(40) + pad : btnTop + Theme.P(34);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Backdrop.Fill(g, this); Theme.Smooth(g);
            Color accent = verdict == null ? Theme.Orange : verdict == "Aprobado" ? Theme.Green : Theme.Faint;
            using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.F(18)))
            {
                using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, p);
                using (var pen = new Pen(verdict == null ? Color.FromArgb(110, Theme.Orange) : Theme.Border, verdict == null ? Theme.F(1.3f) : 1f)) g.DrawPath(pen, p);
            }
            int pad = Theme.P(18), inner = Width - pad * 2;
            float x = pad;
            Theme.Pill(g, verdict == null ? "Claude pide permiso" : verdict, accent, ref x, Theme.F(16));
            TextRenderer.DrawText(g, title, Theme.H2, new Rectangle(pad, Theme.P(38), inner, Theme.P(24)), Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            if (reason.Length > 0) TextRenderer.DrawText(g, reason, Theme.Small, new Rectangle(pad, textTop, inner, listTop - textTop), Theme.Sub, Flags);
            int y = listTop;
            foreach (var it in items.Take(12))
            {
                int h = TextRenderer.MeasureText(it, Theme.Small, new Size(inner, int.MaxValue), Flags).Height;
                TextRenderer.DrawText(g, it, Theme.Small, new Rectangle(pad, y, inner, h), Theme.Text, Flags);
                y += h + Theme.P(4);
            }
            if (items.Count > 12) TextRenderer.DrawText(g, "y " + (items.Count - 12) + " más", Theme.Small, new Point(pad, y), Theme.Faint);
            if (verdict != null)
                TextRenderer.DrawText(g, verdict == "Aprobado" ? "Hecho." : "No se ha cambiado nada.", Theme.Small, new Point(pad, btnTop + Theme.P(4)), Theme.Sub);
        }
    }

    // ---------- Ajustes de conexión ----------
    public class ConnectForm : Form
    {
        public ConnectForm()
        {
            Text = "Conexión con Claude"; BackColor = Theme.Bg; ForeColor = Theme.Text; Font = Theme.Body;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(Theme.P(560), Theme.P(470));
            int x = Theme.P(32), w = Theme.P(496), y = Theme.P(28);
            string claude = ClaudeLink.FindClaude();

            AddLabel("Claude Code", Theme.H2, Theme.Accent, x, ref y, w, 22);
            AddLabel(claude != null ? "Instalado. El chat de Nítido lo usa en segundo plano. Si quieres, también puedes abrirlo en una terminal (sirve, por ejemplo, para iniciar sesión con /login)." : "No está instalado. El chat de Nítido lo necesita: es el asistente oficial de Anthropic y usa tu suscripción de Claude.", Theme.Body, Theme.Sub, x, ref y, w, 44);
            var useTerm = Button(claude != null ? "Abrir en terminal" : "Instalar Claude Code", claude != null ? G.Open : G.Up, true, x, y, Theme.P(220));
            useTerm.Click += (s, e) =>
            {
                if (ClaudeLink.FindClaude() == null) { ClaudeLink.InstallClaudeCode(); MessageBox.Show(this, "Se ha abierto el instalador oficial en una ventana. Cuando termine, escribe en el chat de Nítido. Si te pide iniciar sesión, vuelve aquí y pulsa «Abrir en terminal» para hacer /login.", "Nítido"); }
                else ClaudeLink.OpenTerminal(null);
                ClaudeLink.Mode = "terminal"; DialogResult = DialogResult.OK; Close();
            };
            y += Theme.P(66);

            using (var pen = new Pen(Theme.Border)) { }
            AddLabel("Claude Desktop", Theme.H2, Theme.Accent, x, ref y, w, 22);
            AddLabel("Añade Nítido como servidor MCP en la app de escritorio de Claude. Después hay que cerrar Claude Desktop del todo y volver a abrirlo.", Theme.Body, Theme.Sub, x, ref y, w, 44);
            var useDesk = Button("Conectar con Claude Desktop", Theme.GApps, false, x, y, Theme.P(260));
            useDesk.Click += (s, e) =>
            {
                string err = ClaudeLink.AddToDesktop();
                if (err != null) { MessageBox.Show(this, err, "Nítido"); return; }
                ClaudeLink.Mode = "desktop";
                MessageBox.Show(this, "Listo. Cierra Claude Desktop por completo (también desde el icono junto al reloj) y ábrelo de nuevo. Verás las herramientas de «nitido» disponibles.", "Nítido");
                DialogResult = DialogResult.OK; Close();
            };
            y += Theme.P(66);

            AddLabel("Configuración manual", Theme.H2, Theme.Accent, x, ref y, w, 22);
            AddLabel("Servidor MCP (stdio): " + ClaudeLink.BridgePath, Theme.Small, Theme.Sub, x, ref y, w, 36);
            var copy = Button("Copiar comando de Claude Code", G.File, false, x, y, Theme.P(260));
            copy.Click += (s, e) => { try { Clipboard.SetText("claude mcp add nitido -- \"" + ClaudeLink.BridgePath + "\""); copy.Text = "Copiado"; copy.Invalidate(); } catch { } };
        }

        void AddLabel(string text, Font f, Color c, int x, ref int y, int w, int h)
        {
            Controls.Add(new Label { Text = text, Font = f, ForeColor = c, Location = new Point(x, y), Size = new Size(w, Theme.P(h)), BackColor = Theme.Bg });
            y += Theme.P(h);
        }

        FlatButton Button(string text, string glyph, bool primary, int x, int y, int w)
        {
            var b = Buttons.Make(text, glyph, primary ? Buttons.Kind.Primary : Buttons.Kind.Outline, Theme.Bg, 40);
            b.Location = new Point(x, y); b.Width = w;
            Controls.Add(b);
            return b;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = 1; try { NativeMethods.DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch { }
        }
    }
}
