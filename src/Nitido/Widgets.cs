using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Nitido
{
    public static class G
    {
        public const string Home = "home", Broom = "broom", Disk = "disk", Bolt = "bolt", Chip = "chip", Chat = "chat",
            Gear = "gear", Trash = "trash", Search = "search", Folder = "folder", File = "file", Send = "send",
            Refresh = "refresh", Stop = "stop", Sparkle = "sparkle", Close = "close", Activity = "activity",
            Open = "open", Play = "play", ChevronLeft = "chev-l", ChevronRight = "chev-r", Bug = "bug", Globe = "globe", Clock = "clock", Up = "up";
    }

    public static class IconsExtra
    {
        public static void Draw(Graphics g, string glyph, Pen pen, Brush br, Color c)
        {
            switch (glyph)
            {
                case G.Home:
                    g.DrawLines(pen, new[] { new PointF(3, 11), new PointF(12, 3.5f), new PointF(21, 11) });
                    g.DrawLines(pen, new[] { new PointF(5.5f, 9.5f), new PointF(5.5f, 20.5f), new PointF(18.5f, 20.5f), new PointF(18.5f, 9.5f) });
                    g.DrawLines(pen, new[] { new PointF(10, 20.5f), new PointF(10, 14.5f), new PointF(14, 14.5f), new PointF(14, 20.5f) });
                    break;
                case G.Broom:
                    g.DrawLine(pen, 20, 3, 13, 10.5f);
                    using (var p = new GraphicsPath())
                    {
                        p.AddPolygon(new[] { new PointF(13, 10.5f), new PointF(9, 9.5f), new PointF(3, 16.5f), new PointF(8, 21), new PointF(14.5f, 14.5f) });
                        g.DrawPath(pen, p);
                    }
                    g.DrawLine(pen, 6, 19, 10.5f, 13.5f);
                    break;
                case G.Disk:
                    using (var p = Theme.Round(new RectangleF(3, 6, 18, 12), 3)) g.DrawPath(pen, p);
                    g.DrawLine(pen, 3, 13, 21, 13);
                    g.FillEllipse(br, 16, 14.3f, 2.4f, 2.4f);
                    break;
                case G.Bolt:
                    using (var p = new GraphicsPath())
                    {
                        p.AddPolygon(new[] { new PointF(13.5f, 2.5f), new PointF(5, 13.5f), new PointF(11, 13.5f), new PointF(10, 21.5f), new PointF(19, 10), new PointF(13, 10) });
                        g.DrawPath(pen, p);
                    }
                    break;
                case G.Chip:
                    using (var p = Theme.Round(new RectangleF(6, 6, 12, 12), 2)) g.DrawPath(pen, p);
                    g.FillRectangle(br, 9.5f, 9.5f, 5, 5);
                    foreach (var v in new[] { 9.5f, 14.5f })
                    {
                        g.DrawLine(pen, v, 2.5f, v, 6); g.DrawLine(pen, v, 18, v, 21.5f);
                        g.DrawLine(pen, 2.5f, v, 6, v); g.DrawLine(pen, 18, v, 21.5f, v);
                    }
                    break;
                case G.Chat:
                    using (var p = Theme.Round(new RectangleF(3, 4, 18, 13), 4)) g.DrawPath(pen, p);
                    g.DrawLines(pen, new[] { new PointF(8, 17), new PointF(7, 21), new PointF(12.5f, 17) });
                    break;
                case G.Gear:
                    g.DrawEllipse(pen, 9, 9, 6, 6);
                    g.DrawEllipse(pen, 5, 5, 14, 14);
                    using (var tp = new Pen(c, 3f))
                        for (int i = 0; i < 8; i++)
                        {
                            double a = i * Math.PI / 4;
                            g.DrawLine(tp, 12 + (float)Math.Cos(a) * 7.5f, 12 + (float)Math.Sin(a) * 7.5f, 12 + (float)Math.Cos(a) * 10f, 12 + (float)Math.Sin(a) * 10f);
                        }
                    break;
                case G.Trash:
                    g.DrawLine(pen, 4, 6.5f, 20, 6.5f);
                    g.DrawLines(pen, new[] { new PointF(9.5f, 6.5f), new PointF(9.5f, 3.5f), new PointF(14.5f, 3.5f), new PointF(14.5f, 6.5f) });
                    g.DrawLines(pen, new[] { new PointF(6, 6.5f), new PointF(7, 20.5f), new PointF(17, 20.5f), new PointF(18, 6.5f) });
                    g.DrawLine(pen, 10, 10, 10, 17); g.DrawLine(pen, 14, 10, 14, 17);
                    break;
                case G.Search:
                    g.DrawEllipse(pen, 4, 4, 12, 12);
                    g.DrawLine(pen, 14.5f, 14.5f, 20.5f, 20.5f);
                    break;
                case G.Folder:
                    using (var p = new GraphicsPath())
                    {
                        p.AddPolygon(new[] { new PointF(3, 5.5f), new PointF(9.5f, 5.5f), new PointF(11.5f, 8.5f), new PointF(21, 8.5f), new PointF(21, 19), new PointF(3, 19) });
                        g.DrawPath(pen, p);
                    }
                    break;
                case G.File:
                    using (var p = new GraphicsPath())
                    {
                        p.AddPolygon(new[] { new PointF(6, 3), new PointF(14, 3), new PointF(19, 8), new PointF(19, 21), new PointF(6, 21) });
                        g.DrawPath(pen, p);
                    }
                    g.DrawLines(pen, new[] { new PointF(14, 3), new PointF(14, 8), new PointF(19, 8) });
                    break;
                case G.Send:
                    using (var p = new GraphicsPath())
                    {
                        p.AddPolygon(new[] { new PointF(3, 11), new PointF(21, 3.5f), new PointF(14, 20.5f), new PointF(11, 13) });
                        g.FillPath(br, p);
                    }
                    break;
                case G.Refresh:
                    g.DrawArc(pen, 4.5f, 4.5f, 15, 15, -20, 290);
                    g.DrawLines(pen, new[] { new PointF(19.8f, 3.5f), new PointF(19.8f, 9), new PointF(14.5f, 9) });
                    break;
                case G.Stop:
                    using (var p = Theme.Round(new RectangleF(6, 6, 12, 12), 2.5f)) g.FillPath(br, p);
                    break;
                case G.Sparkle:
                    Star(g, br, 11, 13, 9);
                    Star(g, br, 19, 5, 3.5f);
                    break;
                case G.Close:
                    g.DrawLine(pen, 6, 6, 18, 18); g.DrawLine(pen, 18, 6, 6, 18);
                    break;
                case G.Activity:
                    g.DrawLines(pen, new[] { new PointF(2.5f, 12), new PointF(7, 12), new PointF(10, 5), new PointF(14, 19), new PointF(17, 12), new PointF(21.5f, 12) });
                    break;
                case G.Open:
                    g.DrawLines(pen, new[] { new PointF(11, 5), new PointF(4, 5), new PointF(4, 20), new PointF(19, 20), new PointF(19, 13) });
                    g.DrawLine(pen, 11, 13, 20, 4);
                    g.DrawLines(pen, new[] { new PointF(14, 4), new PointF(20, 4), new PointF(20, 10) });
                    break;
                case G.Play:
                    using (var p = new GraphicsPath()) { p.AddPolygon(new[] { new PointF(8, 5), new PointF(19, 12), new PointF(8, 19) }); g.FillPath(br, p); }
                    break;
                case G.Bug:
                    g.DrawEllipse(pen, 7.5f, 8, 9, 12.5f);
                    g.DrawArc(pen, 9, 4, 6, 6, 180, 180);
                    g.DrawLine(pen, 12, 9, 12, 20);
                    g.DrawLine(pen, 7.5f, 12, 3.5f, 10.5f); g.DrawLine(pen, 7.5f, 16.5f, 3.5f, 18);
                    g.DrawLine(pen, 16.5f, 12, 20.5f, 10.5f); g.DrawLine(pen, 16.5f, 16.5f, 20.5f, 18);
                    break;
                case G.Globe:
                    g.DrawEllipse(pen, 3, 3, 18, 18);
                    g.DrawEllipse(pen, 8, 3, 8, 18);
                    g.DrawLine(pen, 3, 12, 21, 12);
                    break;
                case G.Clock:
                    g.DrawEllipse(pen, 3, 3, 18, 18);
                    g.DrawLines(pen, new[] { new PointF(12, 7), new PointF(12, 12), new PointF(15.5f, 14.5f) });
                    break;
                case G.ChevronLeft:
                    g.DrawLines(pen, new[] { new PointF(15, 5), new PointF(8, 12), new PointF(15, 19) });
                    break;
                case G.ChevronRight:
                    g.DrawLines(pen, new[] { new PointF(9, 5), new PointF(16, 12), new PointF(9, 19) });
                    break;
                case G.Up:
                    g.DrawLine(pen, 12, 20, 12, 5);
                    g.DrawLines(pen, new[] { new PointF(6, 11), new PointF(12, 5), new PointF(18, 11) });
                    break;
            }
        }

        static void Star(Graphics g, Brush br, float cx, float cy, float r)
        {
            using (var p = new GraphicsPath())
            {
                float k = r * 0.22f;
                p.AddBezier(cx, cy - r, cx + k * 0.4f, cy - k, cx + k, cy - k * 0.4f, cx + r, cy);
                p.AddBezier(cx + r, cy, cx + k, cy + k * 0.4f, cx + k * 0.4f, cy + k, cx, cy + r);
                p.AddBezier(cx, cy + r, cx - k * 0.4f, cy + k, cx - k, cy + k * 0.4f, cx - r, cy);
                p.AddBezier(cx - r, cy, cx - k, cy - k * 0.4f, cx - k * 0.4f, cy - k, cx, cy - r);
                g.FillPath(br, p);
            }
        }
    }

    // ---------- Lista oscura dibujada a mano (rápida con cientos de filas) ----------
    public class DarkList : DBControl
    {
        public List<object> Items = new List<object>();
        public int RowHeight = Theme.P(52);
        public Action<Graphics, object, Rectangle, bool, bool> DrawRow;
        public int SelectedIndex = -1;
        public string EmptyText = "";
        public event EventHandler SelectionChanged, ItemActivated;
        int hover = -1, scroll;
        VScrollBar bar;

        public DarkList()
        {
            BackColor = Theme.Card;
            bar = new VScrollBar { Dock = DockStyle.Right, Width = Theme.P(14), Visible = false };
            bar.Scroll += (s, e) => { scroll = bar.Value; Invalidate(); };
            bar.HandleCreated += (s, e) => { try { NativeMethods.SetWindowTheme(bar.Handle, "DarkMode_Explorer", null); } catch { } };
            Controls.Add(bar);
        }

        public object Selected { get { return SelectedIndex >= 0 && SelectedIndex < Items.Count ? Items[SelectedIndex] : null; } }

        public void SetItems(IEnumerable<object> items, bool keepScroll = false)
        {
            object sel = Selected;
            Items = items.ToList();
            SelectedIndex = sel != null ? Items.IndexOf(sel) : -1;
            if (!keepScroll) scroll = 0;
            UpdateBar(); Invalidate();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        int Total { get { return Items.Count * RowHeight; } }

        void UpdateBar()
        {
            int total = Total;
            bool need = total > Height;
            bar.Visible = need;
            int maxScroll = Math.Max(0, total - Height);
            scroll = Math.Max(0, Math.Min(scroll, maxScroll));
            if (need)
            {
                bar.Minimum = 0; bar.Maximum = Math.Max(0, total - 1);
                bar.LargeChange = Math.Max(1, Height); bar.SmallChange = RowHeight;
                bar.Value = Math.Min(scroll, Math.Max(0, bar.Maximum - bar.LargeChange + 1));
            }
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); UpdateBar(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            scroll -= e.Delta / 120 * RowHeight * 2;
            UpdateBar(); Invalidate();
        }

        int IndexAt(int y) { int i = (y + scroll) / RowHeight; return i >= 0 && i < Items.Count ? i : -1; }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int i = IndexAt(e.Y);
            if (i != hover) { hover = i; Invalidate(); Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; }
        }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            int i = IndexAt(e.Y);
            if (i != SelectedIndex) { SelectedIndex = i; Invalidate(); if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty); }
        }
        protected override void OnDoubleClick(EventArgs e) { if (Selected != null && ItemActivated != null) ItemActivated(this, EventArgs.Empty); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Theme.Card); Theme.Smooth(g);
            int w = Width - (bar.Visible ? bar.Width : 0);
            if (Items.Count == 0)
            {
                using (var b = new SolidBrush(Theme.Sub))
                    g.DrawString(EmptyText, Theme.Body, b, new RectangleF(Theme.F(20), 0, w - Theme.F(40), Height), new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
                return;
            }
            int first = scroll / RowHeight;
            for (int i = first; i < Items.Count; i++)
            {
                int y = i * RowHeight - scroll;
                if (y > Height) break;
                var r = new Rectangle(0, y, w, RowHeight);
                bool sel = i == SelectedIndex, hov = i == hover;
                if (sel || hov) using (var b = new SolidBrush(Theme.CardHover)) g.FillRectangle(b, r);
                if (sel) using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, r.X, r.Y + Theme.F(10), Theme.F(2), r.Height - Theme.F(20));
                if (i < Items.Count - 1) using (var pen = new Pen(Theme.Border)) g.DrawLine(pen, r.X + Theme.F(18), r.Bottom - 1, r.Right - Theme.F(18), r.Bottom - 1);
                if (DrawRow != null) DrawRow(g, Items[i], r, sel, hov);
            }
        }
    }

    // Helpers para dibujar texto en filas
    public static class Draw
    {
        public static void Text(Graphics g, string s, Font f, Color c, float x, float y, float maxW)
        {
            using (var b = new SolidBrush(c)) g.DrawString(Theme.Trunc(g, s ?? "", f, maxW), f, b, x, y);
        }
        public static void TextRight(Graphics g, string s, Font f, Color c, float right, float y)
        {
            using (var b = new SolidBrush(c))
            {
                var sz = g.MeasureString(s ?? "", f);
                g.DrawString(s ?? "", f, b, right - sz.Width, y);
            }
        }
        public static void Bar(Graphics g, RectangleF r, float frac, Color c)
        {
            using (var p = Theme.Round(r, r.Height / 2)) using (var b = new SolidBrush(Theme.Track)) g.FillPath(b, p);
            if (frac <= 0) return;
            var f = new RectangleF(r.X, r.Y, Math.Max(r.Height, r.Width * Math.Min(1, frac)), r.Height);
            using (var p = Theme.Round(f, r.Height / 2)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }
        public static void IconCircle(Graphics g, string glyph, RectangleF r, Color c)
        {
            // Icono fino sin círculo de color: solo los estados (rojo/naranja) llevan color
            bool status = c.ToArgb() == Theme.Red.ToArgb() || c.ToArgb() == Theme.Orange.ToArgb() || c.ToArgb() == Theme.Green.ToArgb();
            float pad = r.Width * 0.22f;
            Icons.Draw(g, glyph, RectangleF.Inflate(r, -pad, -pad), status ? c : Theme.Sub);
        }
    }

    public static class Fmt
    {
        public static string Size(long bytes)
        {
            if (bytes < 0) return "?";
            double b = bytes;
            string[] u = { "B", "KB", "MB", "GB", "TB" };
            int i = 0;
            while (b >= 1024 && i < u.Length - 1) { b /= 1024; i++; }
            return (i == 0 ? b.ToString("0") : b.ToString(b < 10 ? "0.0" : "0")) + " " + u[i];
        }
    }

    public static class NativeMethods
    {
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        [System.Runtime.InteropServices.DllImport("uxtheme.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] public static extern int SetWindowTheme(IntPtr hwnd, string app, string id);
    }
}
