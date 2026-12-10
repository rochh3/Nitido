using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Nitido
{
    // Marca los contenedores con efecto cristal (menú lateral y chat)
    public interface IGlass { }

    // =============================================================
    //  Fondo artístico de la ventana: degradado selva, brillos
    //  difusos, retícula de puntos y viñeta. Cada control pinta el
    //  trozo que le corresponde, así el fondo se ve continuo y las
    //  barras laterales parecen de cristal.
    // =============================================================
    public static class Backdrop
    {
        // Capas: base (degradado + grano, fija), luz (brillos y auroras a baja resolución,
        // se mueve), bokeh (se mueve) y encima (retícula + viñeta, fija). "art" es el
        // resultado que pintan los controles.
        static Bitmap art, baseLayer, topLayer, lightLayer;
        static Size artSize;
        public static Form Host;
        public const int GlassAlpha = 138;
        public static readonly Color GlassTint = Color.FromArgb(GlassAlpha, 6, 16, 10);
        const int LightDiv = 6;
        static readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        static System.Windows.Forms.Timer timer;
        public static bool Paused;

        struct Orb { public float X, Y, R, Amp, Period, Phase; public int A; public Color C; }
        static readonly Orb[] glows = {
            new Orb { X = 0.08f, Y = 0.10f, R = 0.26f, A = 70, C = Color.FromArgb(0, 216, 87),  Amp = 0.035f, Period = 47, Phase = 0.0f },
            new Orb { X = 0.62f, Y = 0.02f, R = 0.30f, A = 48, C = Color.FromArgb(0, 196, 160), Amp = 0.045f, Period = 61, Phase = 1.7f },
            new Orb { X = 0.97f, Y = 0.50f, R = 0.28f, A = 60, C = Color.FromArgb(0, 216, 87),  Amp = 0.030f, Period = 53, Phase = 3.1f },
            new Orb { X = 0.38f, Y = 0.98f, R = 0.34f, A = 52, C = Color.FromArgb(20, 200, 120), Amp = 0.040f, Period = 71, Phase = 4.4f },
            new Orb { X = 0.78f, Y = 0.86f, R = 0.15f, A = 36, C = Color.FromArgb(120, 230, 90), Amp = 0.025f, Period = 39, Phase = 2.2f },
        };
        static Orb[] bokeh;

        public static void Ensure(Size size)
        {
            if (size.Width < 10 || size.Height < 10) return;
            if (art != null && artSize == size) return;
            var olds = new Bitmap[] { art, baseLayer, topLayer, lightLayer };
            artSize = size;
            baseLayer = RenderBase(size);
            topLayer = RenderTop(size);
            lightLayer = new Bitmap(Math.Max(2, size.Width / LightDiv + 2), Math.Max(2, size.Height / LightDiv + 2), System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            art = new Bitmap(size.Width, size.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            if (bokeh == null)
            {
                var rnd = new Random(11);
                bokeh = new Orb[24];
                for (int i = 0; i < bokeh.Length; i++)
                    bokeh[i] = new Orb { X = (float)rnd.NextDouble(), Y = (float)rnd.NextDouble(), R = (float)(rnd.NextDouble() * 0.055 + 0.012),
                        A = 8 + rnd.Next(0, 15), Amp = (float)(rnd.NextDouble() * 0.012 + 0.006), Period = 35 + rnd.Next(0, 40), Phase = (float)(rnd.NextDouble() * 6.28) };
            }
            Compose();
            foreach (var o in olds) if (o != null) o.Dispose();
        }

        static Bitmap RenderBase(Size s)
        {
            var bmp = new Bitmap(s.Width, s.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            var full = new Rectangle(0, 0, s.Width, s.Height);
            using (var g = Graphics.FromImage(bmp))
            using (var b = new LinearGradientBrush(full, Color.FromArgb(3, 10, 6), Color.FromArgb(6, 22, 13), 35f))
            {
                b.SetSigmaBellShape(0.55f, 0.9f);
                g.FillRectangle(b, full);
            }
            // Grano fino: quita el "bandeado" de los degradados oscuros
            try
            {
                var d = bmp.LockBits(full, System.Drawing.Imaging.ImageLockMode.ReadWrite, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
                var row = new byte[d.Stride];
                var rnd = new Random(5);
                for (int y = 0; y < s.Height; y++)
                {
                    IntPtr p = new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride);
                    System.Runtime.InteropServices.Marshal.Copy(p, row, 0, row.Length);
                    for (int x = 0; x < s.Width; x++)
                    {
                        int n = rnd.Next(-2, 3);
                        int i = x * 4;
                        row[i] = Clamp(row[i] + n); row[i + 1] = Clamp(row[i + 1] + n); row[i + 2] = Clamp(row[i + 2] + n);
                    }
                    System.Runtime.InteropServices.Marshal.Copy(row, 0, p, row.Length);
                }
                bmp.UnlockBits(d);
            }
            catch { }
            return bmp;
        }

        static byte Clamp(int v) { return (byte)(v < 0 ? 0 : v > 255 ? 255 : v); }

        static Bitmap RenderTop(Size s)
        {
            var bmp = new Bitmap(s.Width, s.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            float W = s.Width, H = s.Height;
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                // Retícula de puntos muy sutil
                int step = Theme.P(26);
                using (var b = new SolidBrush(Color.FromArgb(15, 200, 255, 220)))
                    for (int y = step / 2; y < s.Height; y += step)
                        for (int x = step / 2; x < s.Width; x += step)
                            g.FillRectangle(b, x, y, 1.2f, 1.2f);
                // Viñeta para dar profundidad
                using (var p = new GraphicsPath())
                {
                    p.AddEllipse(-W * 0.25f, -H * 0.25f, W * 1.5f, H * 1.5f);
                    using (var b = new PathGradientBrush(p) { CenterColor = Color.FromArgb(0, 0, 0, 0), SurroundColors = new[] { Color.FromArgb(150, 0, 0, 0) }, FocusScales = new PointF(0.6f, 0.6f) })
                        g.FillRectangle(b, 0, 0, W, H);
                }
            }
            return bmp;
        }

        static float Sin(double t, float period, float phase) { return (float)Math.Sin(t * 2 * Math.PI / period + phase); }
        static float Cos(double t, float period, float phase) { return (float)Math.Cos(t * 2 * Math.PI / period + phase); }

        // Monta el fotograma actual del fondo
        static void Compose()
        {
            if (art == null) return;
            double t = clock.Elapsed.TotalSeconds;
            float W = artSize.Width, H = artSize.Height;

            // 1) Luz a baja resolución (al ampliarla queda muy difusa y cuesta poco)
            float lw = lightLayer.Width, lh = lightLayer.Height, k = 1f / LightDiv;
            using (var g = Graphics.FromImage(lightLayer))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                foreach (var o in glows)
                {
                    float cx = (o.X * W + o.Amp * W * Sin(t, o.Period, o.Phase)) * k;
                    float cy = (o.Y * H + o.Amp * W * 0.7f * Cos(t, o.Period * 1.3f, o.Phase)) * k;
                    float r = o.R * W * k * (1f + 0.04f * Sin(t, o.Period * 0.8f, o.Phase + 1));
                    int a = (int)(o.A * (1f + 0.12f * Sin(t, o.Period * 0.6f, o.Phase + 2)));
                    using (var p = new GraphicsPath())
                    {
                        p.AddEllipse(cx - r, cy - r, r * 2, r * 2);
                        using (var b = new PathGradientBrush(p) { CenterColor = Color.FromArgb(Math.Min(255, a), o.C), SurroundColors = new[] { Color.FromArgb(0, o.C) } })
                        {
                            var blend = new Blend(4) { Positions = new[] { 0f, 0.35f, 0.7f, 1f }, Factors = new[] { 0f, 0.35f, 0.75f, 1f } };
                            b.Blend = blend;
                            g.FillEllipse(b, cx - r, cy - r, r * 2, r * 2);
                        }
                    }
                }
                // Auroras: dos cintas suaves que ondulan despacio
                Ribbon(g, lw, lh, t, 0.30f, 0.16f, 83, 0.0f, Color.FromArgb(0, 210, 120));
                Ribbon(g, lw, lh, t, 0.72f, 0.12f, 97, 2.6f, Color.FromArgb(0, 180, 170));
            }

            using (var g = Graphics.FromImage(art))
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImageUnscaled(baseLayer, 0, 0);
                g.CompositingMode = CompositingMode.SourceOver;
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(lightLayer, new RectangleF(0, 0, lightLayer.Width * (float)LightDiv, lightLayer.Height * (float)LightDiv));
                g.PixelOffsetMode = PixelOffsetMode.Default;

                // 2) Bokeh: discos que flotan muy despacio
                g.SmoothingMode = SmoothingMode.AntiAlias;
                foreach (var o in bokeh)
                {
                    float r = o.R * W;
                    float x = o.X * W + o.Amp * W * Sin(t, o.Period, o.Phase);
                    float y = o.Y * H + o.Amp * W * Cos(t, o.Period * 1.4f, o.Phase) - o.Amp * W * 0.5f * Sin(t, o.Period * 2.1f, o.Phase);
                    int a = Math.Max(2, (int)(o.A * (0.75f + 0.25f * Sin(t, o.Period * 0.5f, o.Phase))));
                    using (var b = new SolidBrush(Color.FromArgb(a, 40, 230, 120))) g.FillEllipse(b, x - r, y - r, r * 2, r * 2);
                    using (var p = new Pen(Color.FromArgb(a + 6, 90, 255, 160), 1f)) g.DrawEllipse(p, x - r, y - r, r * 2, r * 2);
                }
                g.DrawImageUnscaled(topLayer, 0, 0);
            }
        }

        static void Ribbon(Graphics g, float w, float h, double t, float yRel, float amp, float period, float phase, Color c)
        {
            float y0 = h * yRel;
            var pts = new PointF[] {
                new PointF(-w * 0.1f, y0 + h * amp * Sin(t, period, phase)),
                new PointF(w * 0.3f,  y0 - h * amp * 1.6f * Cos(t, period * 1.2f, phase)),
                new PointF(w * 0.7f,  y0 + h * amp * 1.6f * Sin(t, period * 0.9f, phase + 1)),
                new PointF(w * 1.1f,  y0 - h * amp * Cos(t, period * 1.1f, phase + 2)) };
            float[] widths = { 0.30f, 0.20f, 0.12f, 0.06f };
            foreach (var wd in widths)
                using (var p = new Pen(Color.FromArgb(9, c), h * wd) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawBezier(p, pts[0], pts[1], pts[2], pts[3]);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SystemParametersInfo(int action, int param, ref bool value, int ini);

        // Animaciones de Windows desactivadas (Accesibilidad → Efectos visuales) => fondo quieto
        static bool SystemAllowsAnimation()
        {
            try { bool on = true; if (SystemParametersInfo(0x1042, 0, ref on, 0)) return on; } catch { }
            return true;
        }

        // Arranca el movimiento lento del fondo. Solo se mueve con la ventana activa y visible.
        public static void Animate(Form host)
        {
            if (timer != null) return;
            if (Environment.GetEnvironmentVariable("NITIDO_FONDO_QUIETO") == "1") return;
            timer = new System.Windows.Forms.Timer { Interval = 110 };
            timer.Tick += (s, e) =>
            {
                if (Paused || art == null || !host.Visible || host.WindowState == FormWindowState.Minimized) return;
                if (Form.ActiveForm != host && Environment.GetEnvironmentVariable("NITIDO_DEMO_ANIM") != "1") return;
                if (Control.MouseButtons != MouseButtons.None) return; // no estorbar al arrastrar o desplazar
                if (!SystemAllowsAnimation()) return;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                Compose();
                Refresh(host);
                if (Environment.GetEnvironmentVariable("NITIDO_ANIM_LOG") == "1") { host.Update(); Console.Error.WriteLine("frame " + sw.ElapsedMilliseconds + " ms"); }
            };
            timer.Start();
        }

        // Repinta todo salvo los cuadros de texto (para no hacer parpadear el cursor)
        static void Refresh(Control c)
        {
            if (!c.Visible || c is TextBoxBase) return;
            c.Invalidate(false);
            foreach (Control ch in c.Controls) Refresh(ch);
        }

        static bool IsGlass(Control c)
        {
            for (var p = c; p != null; p = p.Parent) if (p is IGlass) return true;
            return false;
        }

        // Pinta el fondo que corresponde a este control (con velo si está en una barra de cristal)
        public static void Fill(Graphics g, Control c)
        {
            var form = c.FindForm();
            if (art == null || form == null || form != Host || !c.IsHandleCreated)
            {
                g.Clear(IsGlass(c) ? Theme.Panel : Theme.Bg);
                return;
            }
            Point o;
            try { o = form.PointToClient(c.PointToScreen(Point.Empty)); } catch { g.Clear(Theme.Bg); return; }
            var im = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.DrawImage(art, new Rectangle(0, 0, c.Width, c.Height), new Rectangle(o.X, o.Y, c.Width, c.Height), GraphicsUnit.Pixel);
            g.InterpolationMode = im;
            if (IsGlass(c)) using (var b = new SolidBrush(GlassTint)) g.FillRectangle(b, 0, 0, c.Width, c.Height);
        }
    }

    // Panel transparente que pinta su trozo de fondo (para contenedores normales)
    public class BackPanel : Panel
    {
        public BackPanel() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
        protected override void OnPaintBackground(PaintEventArgs e) { Backdrop.Fill(e.Graphics, this); }
    }

    public class BackFlow : FlowLayoutPanel
    {
        public BackFlow() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
        protected override void OnPaintBackground(PaintEventArgs e) { Backdrop.Fill(e.Graphics, this); }
        protected override void OnScroll(ScrollEventArgs se) { base.OnScroll(se); Invalidate(true); }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Invalidate(true); }
    }

    public class BackTable : TableLayoutPanel
    {
        public BackTable() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
        protected override void OnPaintBackground(PaintEventArgs e) { Backdrop.Fill(e.Graphics, this); }
    }
}
