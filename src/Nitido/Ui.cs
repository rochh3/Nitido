using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace Nitido
{
    // ---------- Base de cada página ----------
    public abstract class Page : Panel
    {
        protected MainForm Main;
        public string Title, Subtitle, Glyph;
        protected HeaderBar Header;
        protected FlowLayoutPanel Toolbar;
        protected Panel Body;
        public bool Loaded;
        int busyCount;

        public string Kicker;
        protected Page(MainForm main, string kicker, string title, string subtitle, string glyph)
        {
            Main = main; Title = title; Subtitle = subtitle; Glyph = glyph; Kicker = kicker;
            Dock = DockStyle.Fill; BackColor = Theme.Bg;
            Padding = new Padding(Theme.P(40), Theme.P(26), Theme.P(40), Theme.P(26));
            Body = new BackPanel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            Toolbar = new BackFlow { Dock = DockStyle.Top, Height = Theme.P(58), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Theme.Bg, WrapContents = true, Padding = new Padding(0, Theme.P(4), 0, Theme.P(8)) };
            Header = new HeaderBar { Dock = DockStyle.Top, Height = Theme.P(kicker != null && kicker.Length > 0 ? 128 : 114), Title = title, Subtitle = subtitle, Glyph = glyph, Kicker = kicker };
            Controls.Add(Body); Controls.Add(Toolbar); Controls.Add(Header);
        }

        protected override void OnPaintBackground(PaintEventArgs e) { Backdrop.Fill(e.Graphics, this); }
        public virtual void OnShow() { }
        public virtual void OnActionDone(string area) { }

        public void SetStatus(string s) { Header.Status = s; Header.Invalidate(); }

        protected FlatButton AddButton(string text, string glyph, bool primary, EventHandler click)
        {
            var b = Buttons.Make(text, glyph, primary ? Buttons.Kind.Primary : Buttons.Kind.Outline, Color.Transparent);
            b.Margin = new Padding(0, 0, Theme.P(8), Theme.P(8));
            b.Click += click;
            Toolbar.Controls.Add(b);
            return b;
        }

        protected FlatButton AddClaudeButton(string text, Func<string> prompt)
        {
            var b = AddButton(text, G.Sparkle, false, (s, e) => Main.AskClaude(prompt()));
            b.Fore = Theme.Accent; b.BorderColor = Theme.AccentDeep;
            return b;
        }

        // Ejecuta trabajo en segundo plano (hilo STA para COM) y vuelve a la interfaz al terminar
        protected void RunBg(string status, Action work, Action done)
        {
            busyCount++;
            SetStatus(status);
            var t = new Thread(() =>
            {
                Exception error = null;
                try { work(); } catch (Exception ex) { error = ex; }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        busyCount--;
                        if (busyCount == 0) SetStatus("");
                        if (error != null) { SetStatus("Error: " + error.Message); return; }
                        try { if (done != null) done(); } catch (Exception ex) { SetStatus("Error: " + ex.Message); }
                    }));
                }
                catch { }
            });
            t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        protected bool Confirm(string text)
        {
            return MessageBox.Show(FindForm(), text, "Nítido", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }
    }

    public class HeaderBar : Panel
    {
        public string Title, Subtitle, Glyph, Kicker, Status = "";
        public HeaderBar() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); BackColor = Theme.Bg; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Backdrop.Fill(g, this); Theme.Smooth(g);
            bool k = !string.IsNullOrEmpty(Kicker);
            if (k) Theme.Kicker(g, Kicker, 0, Theme.F(4));
            // Título bicolor: «Parte blanca|parte verde»
            string[] parts = (Title ?? "").Split('|');
            float x = -Theme.F(3), y = k ? Theme.F(24) : Theme.F(10);
            using (var b = new SolidBrush(Theme.Text)) g.DrawString(parts[0], Theme.Title, b, x, y);
            if (parts.Length > 1)
            {
                var sf = (StringFormat)StringFormat.GenericTypographic.Clone(); sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
                x += g.MeasureString(parts[0], Theme.Title, PointF.Empty, sf).Width + Theme.F(4);
                using (var b = new SolidBrush(Theme.Accent)) g.DrawString(parts[1], Theme.Title, b, x, y);
            }
            using (var b = new SolidBrush(Theme.Sub)) g.DrawString(Subtitle, Theme.Body, b, new RectangleF(0, y + Theme.F(50), Width * 0.72f, Theme.F(44)));
            if (!string.IsNullOrEmpty(Status))
            {
                string s = Theme.Trunc(g, Status, Theme.Small, Width * 0.4f);
                var sz = g.MeasureString(s, Theme.Small);
                using (var b = new SolidBrush(Theme.Faint)) g.DrawString(s, Theme.Small, b, Width - sz.Width, Theme.F(14));
            }
        }
    }

    public static class Buttons
    {
        public enum Kind { Primary, Outline, Ghost }
        public static FlatButton Make(string text, string glyph, Kind kind, Color parentBg, int height = 38)
        {
            var b = new FlatButton { Text = text, Glyph = glyph, Font = Theme.BodyBold, Height = Theme.P(height), Radius = Theme.F(height / 2f), BackColor = parentBg };
            if (kind == Kind.Primary) { b.BgColor = Theme.Accent; b.HoverColor = Color.FromArgb(60, 232, 130); b.Fore = Theme.OnAccent; }
            else if (kind == Kind.Outline) { b.BgColor = Color.Transparent; b.BorderColor = Theme.Border; b.HoverColor = Theme.Card; b.Fore = Theme.Text; }
            else { b.BgColor = Color.Transparent; b.HoverColor = Theme.Card; b.Fore = Theme.Sub; }
            if (text != null)
                using (var bmp = new Bitmap(1, 1)) using (var g = Graphics.FromImage(bmp))
                    b.Width = (int)(g.MeasureString(text, Theme.BodyBold).Width + Theme.F(glyph != null ? 56 : 36));
            return b;
        }
    }

    // ---------- Caja de texto oscura ----------
    public class InputBox : Panel
    {
        public TextBox Box;
        Label hint;
        public string Placeholder { get { return hint.Text; } set { hint.Text = value; } }
        public string GlyphIcon;
        public InputBox(bool multiline = false)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            Box = new TextBox { BorderStyle = BorderStyle.None, BackColor = Theme.Card, ForeColor = Theme.Text, Font = Theme.Body, Multiline = multiline };
            if (multiline) Box.ScrollBars = ScrollBars.None;
            hint = new Label { AutoSize = false, BackColor = Theme.Card, ForeColor = Theme.Sub, Font = Theme.Body, Cursor = Cursors.IBeam };
            hint.Click += (s, e) => Activate();
            Controls.Add(hint);
            Controls.Add(Box);
            Box.Visible = false;
            Box.TextChanged += (s, e) => { if (Box.Text.Length > 0 && !Box.Visible) { Box.Visible = true; hint.Visible = false; } Invalidate(); };
            Box.GotFocus += (s, e) => Invalidate();
            Box.LostFocus += (s, e) => { if (Box.Text.Length == 0) { Box.Visible = false; hint.Visible = true; } Invalidate(); };
            Height = Theme.P(40);
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int left = Theme.P(GlyphIcon != null ? 38 : 14);
            if (Box.Multiline) Box.Bounds = new Rectangle(left, Theme.P(10), Width - left - Theme.P(14), Height - Theme.P(18));
            else Box.Bounds = new Rectangle(left, (Height - Box.PreferredHeight) / 2 + 1, Width - left - Theme.P(14), Box.PreferredHeight);
            if (Box.Multiline) { hint.TextAlign = ContentAlignment.TopLeft; hint.Bounds = new Rectangle(Box.Left, Box.Top, Box.Width, Math.Max(10, Box.Height)); }
            else { hint.TextAlign = ContentAlignment.MiddleLeft; hint.Bounds = new Rectangle(left - 3, Theme.P(4), Math.Max(10, Width - left - Theme.P(12)), Math.Max(10, Height - Theme.P(8))); }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Backdrop.Fill(g, this); Theme.Smooth(g);
            using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Theme.F(10)))
            {
                using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, p);
                using (var pen = new Pen(Box.Visible && Box.Focused ? Theme.Accent : Theme.Border, Box.Focused ? Theme.F(1.4f) : 1f)) g.DrawPath(pen, p);
            }
            if (GlyphIcon != null) Icons.Draw(g, GlyphIcon, new RectangleF(Theme.F(12), (Height - Theme.F(18)) / 2, Theme.F(18), Theme.F(18)), Theme.Sub);
        }
        public void Activate() { hint.Visible = false; Box.Visible = true; Box.Focus(); }
        protected override void OnClick(EventArgs e) { Activate(); }
    }

    // ---------- Pestañas pequeñas dentro de una página ----------
    public class Segmented : BackPanel
    {
        public TabButton[] Buttons;
        public event Action<int> Changed;
        public Segmented(params string[][] items)
        {
            BackColor = Theme.Bg; Height = Theme.P(44);
            Buttons = new TabButton[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                int idx = i;
                Buttons[i] = new TabButton { Text = items[i][0], Glyph = items[i][1], Selected = i == 0, BackColor = Color.Transparent };
                Buttons[i].Click += (s, e) => Select(idx);
                Controls.Add(Buttons[i]);
            }
        }
        public void Select(int i)
        {
            for (int k = 0; k < Buttons.Length; k++) { Buttons[k].Selected = k == i; Buttons[k].Invalidate(); }
            if (Changed != null) Changed(i);
        }
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Buttons == null) return;
            int x = 0;
            using (var g = CreateGraphics())
                foreach (var b in Buttons)
                {
                    int w = (int)(g.MeasureString(b.Text, Theme.BodyBold).Width + Theme.F(64));
                    b.Bounds = new Rectangle(x, 0, w, Height); x += w + Theme.P(4);
                }
        }
    }
}
