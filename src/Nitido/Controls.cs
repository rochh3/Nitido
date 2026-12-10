using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

namespace Nitido
{
    public static class Theme
    {
        // Paleta inspirada en selvagencia.com: verde selva casi negro + acento lima
        public static readonly Color Bg = Color.FromArgb(5, 12, 7);
        public static readonly Color Panel = Color.FromArgb(8, 19, 12);
        public static readonly Color Card = Color.FromArgb(15, 36, 25);
        public static readonly Color CardHover = Color.FromArgb(20, 46, 32);
        public static readonly Color Border = Color.FromArgb(31, 48, 37);
        public static readonly Color Accent = Color.FromArgb(0, 216, 87);
        public static readonly Color AccentDeep = Color.FromArgb(14, 64, 36);
        public static readonly Color Green = Color.FromArgb(0, 216, 87);
        public static readonly Color Orange = Color.FromArgb(240, 184, 80);
        public static readonly Color Red = Color.FromArgb(242, 101, 96);
        public static readonly Color Text = Color.FromArgb(250, 250, 249);
        public static readonly Color Sub = Color.FromArgb(196, 201, 197);
        public static readonly Color Faint = Color.FromArgb(146, 155, 149);
        public static readonly Color Track = Color.FromArgb(30, 54, 40);
        public static readonly Color OnAccent = Color.FromArgb(4, 22, 11);

        public static float Scale = 1f;
        public static int P(float v) { return (int)Math.Round(v * Scale); }
        public static float F(float v) { return v * Scale; }

        static System.Collections.Generic.HashSet<string> fams;
        static string Fam(string want)
        {
            if (fams == null) { fams = new System.Collections.Generic.HashSet<string>(); try { foreach (var f in new InstalledFontCollection().Families) fams.Add(f.Name); } catch { } }
            return fams.Contains(want) ? want : "Segoe UI";
        }
        public static Font Ui(float size, FontStyle st = FontStyle.Regular) { return new Font("Segoe UI", size, st, GraphicsUnit.Point); }
        public static Font Light(float size) { return Head(size); }
        public static Font Semi(float size) { string f = Fam("Segoe UI Semibold"); return new Font(f, size, f == "Segoe UI" ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point); }
        // Títulos: Segoe UI Semibold (GDI+ no soporta bien las fuentes variables)
        public static Font Head(float size) { return Semi(size); }
        // Etiquetas técnicas: Cascadia Mono o Consolas
        public static Font Mono(float size, bool bold = false)
        {
            string f = Fam("Cascadia Mono"); if (f == "Segoe UI") f = Fam("Consolas"); if (f == "Segoe UI") f = "Courier New";
            return new Font(f, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
        }
        public static readonly Font Title = Head(22f);
        public static readonly Font Display = Head(26f);
        public static readonly Font H2 = Semi(10.5f);
        public static readonly Font Body = Ui(9.75f);
        public static readonly Font BodyBold = Semi(9.75f);
        public static readonly Font Small = Ui(8.5f);
        public static readonly Font SmallBold = Semi(8.5f);
        public static readonly Font Label = Semi(8.5f);
        public static readonly Font MonoSmall = Ui(8.75f);

        // Texto de etiqueta: tal cual, en tipografía normal (más fácil de leer)
        public static float Spaced(Graphics g, string text, Font f, Color c, float x, float y, float spacing = 0f)
        {
            using (var b = new SolidBrush(c)) g.DrawString(text, f, b, x, y);
            var sf = (StringFormat)StringFormat.GenericTypographic.Clone(); sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
            return x + g.MeasureString(text, f, PointF.Empty, sf).Width + F(2);
        }

        // Antetítulo discreto en verde
        public static void Kicker(Graphics g, string text, float x, float y, Color? c = null)
        {
            Spaced(g, text, SmallBold, c ?? Accent, x, y);
        }

        // Brillo difuso (bokeh): círculos concéntricos muy suaves
        public static void Glow(Graphics g, float cx, float cy, float r, int alpha)
        {
            int steps = 14;
            for (int i = 0; i < steps; i++)
            {
                float rr = r * (1f - (float)i / steps);
                int a = Math.Max(1, alpha / steps + (i * alpha) / (steps * steps));
                using (var b = new SolidBrush(Color.FromArgb(Math.Min(255, a), 0, 216, 87))) g.FillEllipse(b, cx - rr, cy - rr, rr * 2, rr * 2);
            }
        }

        static string iconFamily;
        public static string IconFamily
        {
            get
            {
                if (iconFamily == null)
                {
                    var fams = new InstalledFontCollection().Families.Select(f => f.Name).ToList();
                    iconFamily = fams.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
                }
                return iconFamily;
            }
        }
        public static Font Icon(float size) { return new Font(IconFamily, size, FontStyle.Regular, GraphicsUnit.Point); }

        public const string GHeadphones = "", GSpeaker = "", GMic = "", GMute = "", GVolume = "",
            GBluetooth = "", GShield = "", GMonitor = "", GDown = "", GCheck = "",
            GGame = "", GApps = "", GMicOff = "", GPower = "", GSound = "", GWarn = "";

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            if (r.Width < 2 || r.Height < 2) { p.AddRectangle(new RectangleF(r.X, r.Y, Math.Max(1, r.Width), Math.Max(1, r.Height))); return p; }
            float d = Math.Max(1, rad * 2);
            if (d > r.Height) d = r.Height;
            if (d > r.Width) d = r.Width;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        // Estado: punto de color + texto
        public static void Pill(Graphics g, string text, Color color, ref float x, float y)
        {
            float d = F(7);
            using (var b = new SolidBrush(color)) g.FillEllipse(b, x, y + F(5), d, d);
            x = Spaced(g, text, Small, Sub, x + d + F(6), y) + F(14);
        }

        public static string Trunc(Graphics g, string s, Font f, float max)
        {
            if (s == null) return "";
            if (g.MeasureString(s, f).Width <= max) return s;
            while (s.Length > 1 && g.MeasureString(s + "…", f).Width > max) s = s.Substring(0, s.Length - 1);
            return s + "…";
        }
    }


    // Iconos dibujados a mano (no dependen de fuentes de Windows)
    public static class Icons
    {
        public static void Draw(Graphics g, string glyph, RectangleF r, Color c)
        {
            var state = g.Save();
            Theme.Smooth(g);
            float s = Math.Min(r.Width, r.Height) / 24f;
            g.TranslateTransform(r.X + (r.Width - 24 * s) / 2, r.Y + (r.Height - 24 * s) / 2);
            g.ScaleTransform(s, s);
            using (var pen = new Pen(c, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var br = new SolidBrush(c))
            {
                switch (glyph)
                {
                    case Theme.GHeadphones:
                        g.DrawArc(pen, 4, 4, 16, 16, 180, 180);
                        g.DrawLine(pen, 4, 12, 4, 15); g.DrawLine(pen, 20, 12, 20, 15);
                        using (var p = Theme.Round(new RectangleF(3, 13, 5.5f, 8), 2)) g.FillPath(br, p);
                        using (var p = Theme.Round(new RectangleF(15.5f, 13, 5.5f, 8), 2)) g.FillPath(br, p);
                        break;
                    case Theme.GSpeaker:
                        using (var p = Theme.Round(new RectangleF(6, 3, 12, 18), 3)) g.DrawPath(pen, p);
                        g.DrawEllipse(pen, 9, 11, 6, 6);
                        g.FillEllipse(br, 11, 6, 2, 2);
                        break;
                    case Theme.GVolume:
                    case Theme.GSound:
                        Speaker(g, br);
                        g.DrawArc(pen, 9, 8, 8, 8, -50, 100);
                        g.DrawArc(pen, 7, 4.5f, 15, 15, -50, 100);
                        break;
                    case Theme.GMute:
                        Speaker(g, br);
                        g.DrawLine(pen, 16, 9, 21, 15); g.DrawLine(pen, 21, 9, 16, 15);
                        break;
                    case Theme.GMic:
                    case Theme.GMicOff:
                        using (var p = Theme.Round(new RectangleF(9, 3, 6, 11), 3)) g.FillPath(br, p);
                        g.DrawArc(pen, 6, 6, 12, 11, 0, 180);
                        g.DrawLine(pen, 12, 17, 12, 21); g.DrawLine(pen, 9, 21, 15, 21);
                        if (glyph == Theme.GMicOff) { using (var bg = new Pen(Theme.Card, 4f)) g.DrawLine(bg, 4, 4, 20, 20); g.DrawLine(pen, 4, 4, 20, 20); }
                        break;
                    case Theme.GBluetooth:
                        g.DrawLines(pen, new[] { new PointF(7, 7.5f), new PointF(16.5f, 16), new PointF(12, 20.5f), new PointF(12, 3.5f), new PointF(16.5f, 8), new PointF(7, 16.5f) });
                        break;
                    case Theme.GShield:
                        using (var p = new GraphicsPath())
                        {
                            p.AddLine(12, 2.5f, 20, 5.5f); p.AddLine(20, 5.5f, 20, 11);
                            p.AddBezier(20, 11, 20, 16, 16.5f, 19.5f, 12, 21.5f);
                            p.AddBezier(12, 21.5f, 7.5f, 19.5f, 4, 16, 4, 11);
                            p.AddLine(4, 11, 4, 5.5f); p.CloseFigure();
                            g.DrawPath(pen, p);
                        }
                        g.DrawLines(pen, new[] { new PointF(8.5f, 12), new PointF(11, 14.5f), new PointF(15.5f, 9.5f) });
                        break;
                    case Theme.GMonitor:
                        using (var p = Theme.Round(new RectangleF(3, 4, 18, 12), 2)) g.DrawPath(pen, p);
                        g.DrawLine(pen, 12, 16, 12, 20); g.DrawLine(pen, 8, 20, 16, 20);
                        break;
                    case Theme.GCheck:
                        using (var pk = new Pen(c, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                            g.DrawLines(pk, new[] { new PointF(5, 12.5f), new PointF(10, 17.5f), new PointF(19, 7) });
                        break;
                    case Theme.GGame:
                        using (var p = Theme.Round(new RectangleF(2.5f, 7, 19, 11), 5)) g.DrawPath(pen, p);
                        g.DrawLine(pen, 6, 12.5f, 10, 12.5f); g.DrawLine(pen, 8, 10.5f, 8, 14.5f);
                        g.FillEllipse(br, 14.5f, 10, 2.5f, 2.5f); g.FillEllipse(br, 17, 12.5f, 2.5f, 2.5f);
                        break;
                    case Theme.GApps:
                        foreach (var pt in new[] { new PointF(4, 4), new PointF(13, 4), new PointF(4, 13), new PointF(13, 13) })
                            using (var p = Theme.Round(new RectangleF(pt.X, pt.Y, 7, 7), 2)) g.FillPath(br, p);
                        break;
                    case Theme.GPower:
                        g.DrawArc(pen, 4.5f, 5, 15, 15, -55, 290);
                        g.DrawLine(pen, 12, 3, 12, 11);
                        break;
                    case Theme.GWarn:
                        using (var p = new GraphicsPath()) { p.AddLine(12, 3, 21.5f, 20); p.AddLine(21.5f, 20, 2.5f, 20); p.CloseFigure(); g.DrawPath(pen, p); }
                        g.DrawLine(pen, 12, 9, 12, 14); g.FillEllipse(br, 10.8f, 16, 2.4f, 2.4f);
                        break;
                    case Theme.GDown:
                        g.DrawLines(pen, new[] { new PointF(6, 9), new PointF(12, 15), new PointF(18, 9) });
                        break;
                    default:
                        IconsExtra.Draw(g, glyph, pen, br, c);
                        break;
                }
            }
            g.Restore(state);
        }

        static void Speaker(Graphics g, Brush br)
        {
            using (var p = new GraphicsPath())
            {
                p.AddPolygon(new[] { new PointF(3, 9), new PointF(7, 9), new PointF(12, 4.5f), new PointF(12, 19.5f), new PointF(7, 15), new PointF(3, 15) });
                g.FillPath(br, p);
            }
        }
    }

    public class DBControl : Control
    {
        public DBControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        }
    }

    // ---------- Deslizador de volumen ----------
    public class Slider : DBControl
    {
        float val;
        bool drag, hover;
        public Color Fill = Theme.Accent;
        public bool Dragging { get { return drag; } }
        public event EventHandler ValueChanged;

        public Slider() { Height = Theme.P(24); Cursor = Cursors.Hand; }

        public float Value
        {
            get { return val; }
            set { float v = Math.Max(0, Math.Min(1, value)); if (Math.Abs(v - val) > 0.001f) { val = v; Invalidate(); } }
        }

        void SetFromMouse(int x)
        {
            float v = (x - Theme.F(9)) / Math.Max(1, Width - Theme.F(18));
            Value = v;
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }

        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { drag = true; SetFromMouse(e.X); } }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) SetFromMouse(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { drag = false; }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            Value = val + (e.Delta > 0 ? 0.02f : -0.02f);
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.Smooth(g);
            float cy = Height / 2f;
            float m = Theme.F(9), th = Theme.F(5);
            var track = new RectangleF(m, cy - th / 2, Width - 2 * m, th);
            using (var p = Theme.Round(track, th / 2)) using (var b = new SolidBrush(Theme.Track)) g.FillPath(b, p);
            var fill = new RectangleF(m, cy - th / 2, Math.Max(th, (Width - 2 * m) * val), th);
            using (var p = Theme.Round(fill, th / 2)) using (var b = new SolidBrush(Fill)) g.FillPath(b, p);
            float tx = m + (Width - 2 * m) * val;
            float tr = Theme.F((hover || drag) ? 8.5f : 7.5f);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, tx - tr, cy - tr, tr * 2, tr * 2);
            float ir = Theme.F(3.5f);
            using (var b = new SolidBrush(Fill)) g.FillEllipse(b, tx - ir, cy - ir, ir * 2, ir * 2);
        }
    }

    // ---------- Interruptor ----------
    public class Toggle : DBControl
    {
        bool on;
        public event EventHandler CheckedChanged;
        public Color OnColor = Theme.Green;
        public Toggle() { Size = new Size(Theme.P(46), Theme.P(26)); Cursor = Cursors.Hand; }
        public bool Checked { get { return on; } set { if (on != value) { on = value; Invalidate(); } } }
        protected override void OnClick(EventArgs e)
        {
            if (!Enabled) return;
            on = !on; Invalidate();
            if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.Smooth(g);
            var r = new RectangleF(1, 1, Width - 3, Height - 3);
            Color bg = on ? OnColor : Theme.Track;
            if (!Enabled) bg = Color.FromArgb(120, bg);
            using (var p = Theme.Round(r, r.Height / 2)) using (var b = new SolidBrush(bg)) g.FillPath(b, p);
            float pad = Theme.F(3); float d = r.Height - 2 * pad;
            float x = on ? r.Right - d - pad : r.X + pad;
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, x, r.Y + pad, d, d);
        }
    }

    // ---------- Botón con icono / texto ----------
    public class FlatButton : DBControl
    {
        bool hover, down;
        public string Glyph;
        public Color Fore = Theme.Text;
        public Color BgColor = Color.Transparent;
        public Color HoverColor = Theme.Track;
        public float Radius = Theme.F(18);
        public Color BorderColor = Color.Empty;
        public FlatButton() { Cursor = Cursors.Hand; Size = new Size(Theme.P(32), Theme.P(32)); Font = Theme.Small; }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.Smooth(g);
            Color bg = hover ? HoverColor : BgColor;
            if (down) bg = ControlPaint.Light(bg, 0.1f);
            if (bg.A > 0) using (var p = Theme.Round(new RectangleF(0, 0, Width - 1, Height - 1), Radius)) using (var b = new SolidBrush(bg)) g.FillPath(b, p);
            if (!BorderColor.IsEmpty) using (var p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Radius)) using (var pen = new Pen(hover ? Theme.Faint : BorderColor)) g.DrawPath(pen, p);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using (var b = new SolidBrush(Enabled ? Fore : Theme.Sub))
            {
                Color fc = Enabled ? Fore : Theme.Sub;
                if (!string.IsNullOrEmpty(Glyph) && string.IsNullOrEmpty(Text))
                {
                    float sz = Theme.F(18);
                    Icons.Draw(g, Glyph, new RectangleF((Width - sz) / 2, (Height - sz) / 2, sz, sz), fc);
                }
                else if (!string.IsNullOrEmpty(Glyph))
                {
                    float isz = Theme.F(15);
                    float maxText = Width - isz - Theme.F(20);
                    string t = Theme.Trunc(g, Text, Font, maxText);
                    var ts = g.MeasureString(t, Font);
                    float total = isz + Theme.F(5) + ts.Width;
                    float x0 = Math.Max(Theme.F(8), (Width - total) / 2);
                    Icons.Draw(g, Glyph, new RectangleF(x0, (Height - isz) / 2, isz, isz), fc);
                    g.DrawString(t, Font, b, new RectangleF(x0 + isz + Theme.F(5), 0, ts.Width + 4, Height), new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap });
                }
                else g.DrawString(Text, Font, b, new RectangleF(0, 0, Width, Height), sf);
            }
        }
    }

    // ---------- Pestaña ----------
    public class TabButton : DBControl
    {
        public bool Selected;
        public string Glyph;
        bool hover;
        public TabButton() { Cursor = Cursors.Hand; Height = Theme.P(40); Font = Theme.Body; }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.Smooth(g);
            var r = new RectangleF(2, 2, Width - 5, Height - 5);
            Color bg = Color.Transparent;
            if (bg.A > 0) using (var p = Theme.Round(r, Theme.F(9))) using (var b = new SolidBrush(bg)) g.FillPath(b, p);
            Color fc = Selected ? Theme.Text : hover ? Color.FromArgb(200, 200, 206) : Theme.Sub;
            using (var b = new SolidBrush(fc))
            {
                Font ft = Selected ? Theme.BodyBold : Theme.Body;
                var ts = g.MeasureString(Text, ft);
                float isz = Theme.F(16);
                float total = isz + Theme.F(6) + ts.Width;
                float x0 = (Width - total) / 2;
                Icons.Draw(g, Glyph, new RectangleF(x0, (Height - isz) / 2 - 1, isz, isz), fc);
                g.DrawString(Text, ft, b, new RectangleF(x0 + isz + Theme.F(6), 0, ts.Width + 4, Height - 2), new StringFormat { LineAlignment = StringAlignment.Center });
            }
            if (Selected) using (var b = new SolidBrush(Theme.Text)) g.FillRectangle(b, Theme.F(14), Height - Theme.F(3), Width - Theme.F(28), Theme.F(1.5f));
        }
    }

    // ---------- Tarjeta base ----------
    public class Card : Panel
    {
        protected bool hover;
        public bool Highlight;
        public Color HighlightColor = Theme.Accent;
        public bool Clickable;
        public Card()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
            Margin = new Padding(0, 0, 0, Theme.P(10));
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e)
        {
            if (!ClientRectangle.Contains(PointToClient(Cursor.Position))) { hover = false; Invalidate(); }
            base.OnMouseLeave(e);
        }
        protected override void OnPaintBackground(PaintEventArgs e) { Backdrop.Fill(e.Graphics, this); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; Theme.Smooth(g);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var p = Theme.Round(r, Theme.F(18)))
            {
                using (var b = new SolidBrush(Theme.Card)) g.FillPath(b, p);
                Color bc = Highlight ? HighlightColor : (hover && Clickable ? Theme.Sub : Theme.Border);
                using (var pen = new Pen(bc, Highlight ? Theme.F(1.6f) : 1f)) g.DrawPath(pen, p);
            }
            PaintContent(g);
        }
        protected virtual void PaintContent(Graphics g) { }
    }

    public static class Meter
    {
        public static void Draw(Graphics g, RectangleF r, float level, bool muted)
        {
            using (var p = Theme.Round(r, r.Height / 2)) using (var b = new SolidBrush(Theme.Track)) g.FillPath(b, p);
            if (level <= 0.005f) return;
            var f = new RectangleF(r.X, r.Y, Math.Max(r.Height, r.Width * Math.Min(1, level)), r.Height);
            Color c = muted ? Theme.Sub : (level > 0.9f ? Theme.Orange : Theme.Green);
            using (var p = Theme.Round(f, r.Height / 2)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }
    }

    // ---------- Renderizador oscuro para menús ----------
    public class DarkRenderer : ToolStripProfessionalRenderer
    {
        public DarkRenderer() : base(new DarkColors()) { RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Sub;
            base.OnRenderItemText(e);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Theme.Text; base.OnRenderArrow(e); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics; Theme.Smooth(g);
            var r = e.ImageRectangle;
            using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
        }
    }

    public class DarkColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected { get { return Theme.CardHover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.CardHover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.CardHover; } }
        public override Color MenuItemBorder { get { return Theme.CardHover; } }
        public override Color MenuBorder { get { return Theme.Border; } }
        public override Color ToolStripDropDownBackground { get { return Theme.Card; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Card; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Card; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Card; } }
        public override Color SeparatorDark { get { return Theme.Border; } }
        public override Color SeparatorLight { get { return Theme.Card; } }
        public override Color CheckBackground { get { return Theme.Card; } }
        public override Color CheckSelectedBackground { get { return Theme.CardHover; } }
        public override Color CheckPressedBackground { get { return Theme.CardHover; } }
    }
}
