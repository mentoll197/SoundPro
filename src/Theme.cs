using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace SoundPadLite
{
    internal static class Theme
    {
        // Refined Nexux Midnight-Indigo Luxury Glass Palette
        public static readonly Color Bg = Color.FromArgb(4, 6, 18);
        public static readonly Color Panel = Color.FromArgb(7, 11, 28);
        public static readonly Color Card = Color.FromArgb(13, 19, 44);
        public static readonly Color CardTop = Color.FromArgb(18, 26, 58);
        public static readonly Color CardHover = Color.FromArgb(20, 30, 68);
        public static readonly Color CardPressed = Color.FromArgb(26, 38, 84);
        public static readonly Color Border = Color.FromArgb(32, 45, 92);
        public static readonly Color Specular = Color.FromArgb(32, 255, 255, 255);

        public static readonly Color Accent = Color.FromArgb(66, 126, 255);      // Royal Electric Blue
        public static readonly Color AccentDim = Color.FromArgb(42, 82, 185);
        public static readonly Color Cyan = Color.FromArgb(36, 214, 255);        // Soft Ice Cyan
        public static readonly Color Purple = Color.FromArgb(142, 92, 255);      // Soft Violet
        public static readonly Color Pink = Color.FromArgb(228, 72, 245);        // Aurora Magenta
        public static readonly Color Text = Color.FromArgb(244, 247, 255);
        public static readonly Color Muted = Color.FromArgb(132, 146, 186);
        public static readonly Color Ok = Color.FromArgb(46, 226, 158);
        public static readonly Color Warn = Color.FromArgb(255, 184, 62);
        public static readonly Color Danger = Color.FromArgb(255, 82, 112);

        public static readonly Font Body = new Font("Segoe UI", 9f);
        public static readonly Font Small = new Font("Segoe UI", 8.25f);
        public static readonly Font Tiny = new Font("Segoe UI", 7.75f);
        public static readonly Font Semi = new Font("Segoe UI Semibold", 9f);
        public static readonly Font TileTitle = new Font("Segoe UI Semibold", 9.5f);
        public static readonly Font Button = new Font("Segoe UI Semibold", 8.75f);
        public static readonly Font HeaderTitle = new Font("Segoe UI", 17f, FontStyle.Bold);
        public static readonly Font HeaderSub = new Font("Segoe UI", 8f);

        private static Image cachedLogo;
        public static Image GetLogo()
        {
            if (cachedLogo != null) return cachedLogo;
            try
            {
                using (var s = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("SoundProLogo.png"))
                {
                    if (s != null) cachedLogo = Image.FromStream(s);
                }
            }
            catch { }
            return cachedLogo;
        }

        /// <summary>
        /// Pre-renders the SoundPro 3D midnight-purple/indigo aurora backdrop into a cached Bitmap (0% CPU at runtime!).
        /// </summary>
        public static Bitmap RenderBackdropBitmap(int width, int height)
        {
            int w = Math.Max(64, width);
            int h = Math.Max(64, height);
            var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                DrawNexuxBackdrop(g, new Rectangle(0, 0, w, h), 0.8, 0.25f);
            }
            return bmp;
        }

        /// <summary>
        /// Draws a high-craft 3D shaded glossy sphere (metallic rim + top-left specular dome + soft shadow).
        /// </summary>
        public static void Draw3DSphere(Graphics g, float cx, float cy, float r, Color baseColor, Color glowColor)
        {
            var rect = new RectangleF(cx - r, cy - r, r * 2f, r * 2f);
            // Soft bottom drop shadow
            using (var sh = new SolidBrush(Color.FromArgb(90, 0, 0, 10)))
                g.FillEllipse(sh, cx - r, cy - r + 2.5f, r * 2f, r * 2f);
            // 3D sphere gradient body
            using (var br = new LinearGradientBrush(rect, Blend(baseColor, Color.White, 0.28), Blend(glowColor, Color.Black, 0.35), 45f))
                g.FillEllipse(br, rect);
            // Crisp 3D top-left specular highlight
            var spec = new RectangleF(cx - r * 0.58f, cy - r * 0.68f, r * 0.95f, r * 0.55f);
            using (var sb = new SolidBrush(Color.FromArgb(115, 255, 255, 255)))
                g.FillEllipse(sb, spec);
            // Subtle rim light
            using (var pen = new Pen(WithAlpha(Color.White, 70), 1f))
                g.DrawEllipse(pen, rect);
        }

        // Pre-seeded deterministic floating bokeh particles for zero-alloc 60fps animation
        private static readonly float[] PartX = { 0.08f, 0.17f, 0.26f, 0.35f, 0.44f, 0.53f, 0.62f, 0.71f, 0.80f, 0.89f, 0.14f, 0.31f, 0.49f, 0.67f, 0.84f, 0.94f };
        private static readonly float[] PartY = { 0.22f, 0.74f, 0.41f, 0.85f, 0.18f, 0.63f, 0.30f, 0.79f, 0.15f, 0.58f, 0.91f, 0.12f, 0.48f, 0.88f, 0.36f, 0.72f };
        private static readonly float[] PartS = { 2.2f, 3.4f, 1.8f, 2.8f, 3.8f, 2.0f, 3.0f, 2.4f, 3.6f, 1.9f, 2.6f, 3.2f, 2.1f, 2.9f, 3.5f, 2.0f };

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 0 || r.Width <= 0 || r.Height <= 0)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, Rectangle r, int radius, Color color)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (var path = Round(r, radius))
            using (var brush = new SolidBrush(color))
                g.FillPath(brush, path);
        }

        public static void FillRoundGradient(Graphics g, Rectangle r, int radius, Color c1, Color c2, float angle = 0f)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (var path = Round(r, radius))
            using (var brush = new LinearGradientBrush(r, c1, c2, angle))
                g.FillPath(brush, path);
        }

        public static void DrawRound(Graphics g, Rectangle r, int radius, Color color, float width = 1f)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            using (var path = Round(r, radius))
            using (var pen = new Pen(color, width))
                g.DrawPath(pen, path);
        }

        /// <summary>
        /// Draws a refined Apple/Nexux glassmorphic card with vertical gradient, crisp border, and 1px top specular highlight.
        /// </summary>
        public static void DrawGlassCard(Graphics g, Rectangle r, int radius, Color borderColor)
        {
            if (r.Width <= 4 || r.Height <= 4) return;
            FillRoundGradient(g, r, radius, CardTop, Card, 90f);
            DrawRound(g, r, radius, borderColor, 1f);
            // Subtle top specular glass rim
            using (var rim = new Pen(Specular, 1f))
                g.DrawLine(rim, r.X + radius, r.Y + 1, r.Right - radius, r.Y + 1);
        }

        public static Color Blend(Color a, Color b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        public static Color WithAlpha(Color c, int alpha)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), c.R, c.G, c.B);
        }

        /// <summary>
        /// Draws a silky, atmospheric Nexux midnight canvas with volumetric ambient nebula glows,
        /// subtle dot-matrix grid, flowing aurora light ribbons, and drifting bokeh particles.
        /// </summary>
        public static void DrawNexuxBackdrop(Graphics g, Rectangle r, double phase, float energy)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // 1. Deep midnight-indigo base gradient
            using (var bgBrush = new LinearGradientBrush(r, Color.FromArgb(6, 10, 30), Color.FromArgb(3, 5, 16), 110f))
                g.FillRectangle(bgBrush, r);

            // 2. Volumetric ambient nebula glows (top-left royal blue, bottom-right violet-magenta)
            DrawOrb(g, (int)(r.Width * 0.16 + Math.Sin(phase * 0.4) * 35), (int)(r.Height * 0.18 + Math.Cos(phase * 0.35) * 20),
                Math.Max(220, r.Width / 2), Accent, (int)(36 + energy * 28));
            DrawOrb(g, (int)(r.Width * 0.86 + Math.Cos(phase * 0.3) * 30), (int)(r.Height * 0.82 + Math.Sin(phase * 0.4) * 25),
                Math.Max(240, r.Width / 2), Purple, (int)(34 + energy * 30));
            DrawOrb(g, (int)(r.Width * 0.55), (int)(r.Height * 0.96),
                Math.Max(180, r.Width / 3), Pink, (int)(20 + energy * 26));

            // 3. Ultra-subtle refined dot-matrix + faint architectural grid
            using (var gridPen = new Pen(Color.FromArgb(10, 95, 140, 255), 1f))
            {
                int step = 48;
                for (int x = 0; x < r.Width; x += step) g.DrawLine(gridPen, x, 0, x, r.Height);
                for (int y = 0; y < r.Height; y += step) g.DrawLine(gridPen, 0, y, r.Width, y);
            }

            // 4. Silky flowing aurora light waves
            float boost = 1f + Math.Min(0.9f, energy * 1.1f);
            for (int ribbon = 0; ribbon < 3; ribbon++)
            {
                var pts = new PointF[16];
                float baseY = r.Height * (0.34f + ribbon * 0.22f);
                float amp = (14f + ribbon * 9f) * boost;
                for (int i = 0; i < pts.Length; i++)
                {
                    float t = i / (float)(pts.Length - 1);
                    float x = t * r.Width;
                    float y = baseY + (float)Math.Sin(t * 3.8 + phase * (0.55 + ribbon * 0.18) + ribbon * 1.4) * amp
                                    + (float)Math.Cos(t * 2.1 - phase * 0.4) * (amp * 0.4f);
                    pts[i] = new PointF(x, y);
                }

                Color c = ribbon == 0 ? Accent : (ribbon == 1 ? Purple : Pink);
                int alpha = (int)Math.Min(52, 16 + energy * 30);
                using (var penGlow = new Pen(WithAlpha(c, alpha / 2), 22f) { LineJoin = LineJoin.Round })
                    g.DrawCurve(penGlow, pts);
                using (var penCore = new Pen(WithAlpha(c, alpha), 1.6f) { LineJoin = LineJoin.Round })
                    g.DrawCurve(penCore, pts);
            }

            // 5. Slow-drifting ambient bokeh light particles
            for (int i = 0; i < PartX.Length; i++)
            {
                float px = ((PartX[i] + (float)(phase * 0.008 * (1 + (i % 3) * 0.35))) % 1f) * r.Width;
                float py = ((PartY[i] - (float)(phase * 0.006 * (1 + (i % 2) * 0.5)) + 10f) % 1f) * r.Height;
                float sz = PartS[i] * (1f + energy * 0.4f);
                float twinkle = 0.45f + 0.55f * (float)Math.Sin(phase * 1.2 + i * 1.1);
                Color pc = (i % 3 == 0) ? Cyan : ((i % 3 == 1) ? Purple : Pink);
                using (var b = new SolidBrush(WithAlpha(pc, (int)(85 * twinkle))))
                    g.FillEllipse(b, px - sz / 2f, py - sz / 2f, sz, sz);
            }
        }

        private static void DrawOrb(Graphics g, int cx, int cy, int radius, Color color, int centerAlpha)
        {
            if (radius <= 10 || centerAlpha <= 2) return;
            using (var gp = new GraphicsPath())
            {
                gp.AddEllipse(cx - radius, cy - radius, radius * 2, radius * 2);
                using (var pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterColor = WithAlpha(color, Math.Min(120, centerAlpha));
                    pgb.SurroundColors = new[] { Color.Transparent };
                    g.FillPath(pgb, gp);
                }
            }
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public static void DarkTitleBar(IntPtr handle)
        {
            try
            {
                int one = 1;
                DwmSetWindowAttribute(handle, 20, ref one, sizeof(int));
            }
            catch { }
        }
    }

    internal sealed class RoundButton : Control
    {
        public bool Accent;
        public bool Subtle;
        public bool Active;
        public bool Pill;
        public Color CustomAccent = Color.Empty;
        public Color CustomAccent2 = Color.Empty;

        private bool hover;
        private bool down;
        private float hoverT;
        private readonly Timer anim;

        public RoundButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Theme.Text;
            Font = Theme.Button;
            Cursor = Cursors.Hand;
            Size = new Size(120, 34);

            anim = new Timer { Interval = 16 };
            anim.Tick += (s, e) =>
            {
                float target = hover ? 1f : 0f;
                hoverT += (target - hoverT) * 0.22f;
                if (Math.Abs(hoverT - target) < 0.015f) { hoverT = target; anim.Stop(); }
                Invalidate();
            };
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; anim.Start(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; anim.Start(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(2, 2, Width - 5, Height - 5);
            if (r.Width <= 0 || r.Height <= 0) return;
            int rad = Pill ? Math.Max(8, r.Height / 2) : 10;

            Color c1 = CustomAccent.IsEmpty ? Theme.Accent : CustomAccent;
            Color c2 = CustomAccent2.IsEmpty ? Theme.Purple : CustomAccent2;

            if (Accent || Active)
            {
                // Soft outer neon halo on hover
                if (hoverT > 0.04f)
                    Theme.DrawRound(g, new Rectangle(1, 1, Width - 3, Height - 3), rad + 1,
                        Theme.WithAlpha(c1, (int)(110 * hoverT)), 2.2f);

                if (down)
                    Theme.FillRound(g, r, rad, Theme.Blend(c1, Color.Black, 0.22));
                else
                    Theme.FillRoundGradient(g, r, rad,
                        Theme.Blend(c1, Color.White, hoverT * 0.14),
                        Theme.Blend(c2, Color.White, hoverT * 0.14), 12f);

                // Subtle top specular glass sheen
                using (var rim = new Pen(Color.FromArgb(65, 255, 255, 255), 1f))
                    g.DrawLine(rim, r.X + rad, r.Y + 1, r.Right - rad, r.Y + 1);
            }
            else if (Subtle)
            {
                Color bg = down ? Theme.CardPressed : Theme.WithAlpha(Theme.CardHover, (int)(210 * hoverT));
                if (bg.A > 5) Theme.FillRound(g, r, rad, bg);
                Theme.DrawRound(g, r, rad, Theme.Blend(Theme.WithAlpha(Theme.Border, 175), c1, hoverT * 0.85));
            }
            else
            {
                Color bgTop = down ? Theme.CardPressed : Theme.Blend(Theme.CardTop, Theme.CardHover, hoverT);
                Color bgBot = down ? Theme.CardPressed : Theme.Blend(Theme.Card, Theme.CardHover, hoverT);
                Theme.FillRoundGradient(g, r, rad, bgTop, bgBot, 90f);
                Theme.DrawRound(g, r, rad, Theme.Blend(Theme.Border, c1, hoverT * 0.85));
                using (var rim = new Pen(Theme.Specular, 1f))
                    g.DrawLine(rim, r.X + rad, r.Y + 1, r.Right - rad, r.Y + 1);
            }

            Color fg = (Accent || Active) ? Color.White : Theme.Text;
            TextRenderer.DrawText(g, Text, Font, r, Enabled ? fg : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) anim.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class RadialGauge : Control
    {
        private float current;
        private float target;
        private readonly Timer anim;

        public string Title = "MASTER";
        public string ValueText = "90%";
        public Color ArcColor1 = Theme.Accent;
        public Color ArcColor2 = Theme.Cyan;

        public RadialGauge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(106, 94);

            anim = new Timer { Interval = 16 };
            anim.Tick += (s, e) =>
            {
                current += (target - current) * 0.16f;
                if (Math.Abs(current - target) < 0.004f) { current = target; anim.Stop(); }
                Invalidate();
            };
        }

        public void SetProgress(float value01, string label)
        {
            target = Math.Max(0f, Math.Min(1f, value01));
            ValueText = label;
            anim.Start();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var card = new Rectangle(1, 1, Width - 3, Height - 3);
            Theme.DrawGlassCard(g, card, 13, Theme.Border);

            int d = Math.Min(Width - 30, Height - 32);
            int cx = Width / 2;
            int cy = Height / 2 - 3;
            var arcRect = new Rectangle(cx - d / 2, cy - d / 2, d, d);

            using (var bgPen = new Pen(Color.FromArgb(26, 38, 82), 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawArc(bgPen, arcRect, 140, 260);

            float sweep = Math.Max(2f, current * 260f);
            if (current > 0.01f)
            {
                using (var glowPen = new Pen(Theme.WithAlpha(ArcColor1, 48), 11f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(glowPen, arcRect, 140, sweep);
                using (var brush = new LinearGradientBrush(arcRect, ArcColor1, ArcColor2, 25f))
                using (var fgPen = new Pen(brush, 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(fgPen, arcRect, 140, sweep);
            }

            TextRenderer.DrawText(g, ValueText, Theme.Semi, new Rectangle(0, cy - 10, Width, 20), Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, Title, Theme.Tiny, new Rectangle(0, Height - 21, Width, 16), Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) anim.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class ToggleSwitch : Control
    {
        private bool isChecked;
        private float slideT;
        private bool hover;
        private readonly Timer anim;

        public Color OnColor = Theme.Accent;
        public Color OnColor2 = Theme.Purple;
        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return isChecked; }
            set
            {
                if (isChecked == value) return;
                isChecked = value;
                anim.Start();
                Invalidate();
                var h = CheckedChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public void SetCheckedSilent(bool value)
        {
            isChecked = value;
            slideT = value ? 1f : 0f;
            Invalidate();
        }

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Theme.Text;
            Font = Theme.Small;
            Cursor = Cursors.Hand;
            Size = new Size(300, 26);

            anim = new Timer { Interval = 16 };
            anim.Tick += (s, e) =>
            {
                float target = isChecked ? 1f : 0f;
                slideT += (target - slideT) * 0.24f;
                if (Math.Abs(slideT - target) < 0.012f) { slideT = target; anim.Stop(); }
                Invalidate();
            };
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location))
                Checked = !Checked;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int tw = 40, th = 20;
            int ty = (Height - th) / 2;
            var track = new Rectangle(0, ty, tw, th);

            if (slideT > 0.02f)
            {
                Theme.FillRoundGradient(g, track, 10,
                    Theme.Blend(Theme.Border, OnColor, slideT),
                    Theme.Blend(Theme.Border, OnColor2, slideT), 0f);
            }
            else
            {
                Theme.FillRound(g, track, 10, hover ? Theme.CardHover : Color.FromArgb(24, 34, 72));
            }
            Theme.DrawRound(g, track, 10, hover ? Theme.Blend(Theme.Border, OnColor, 0.7) : Theme.WithAlpha(OnColor, (int)(140 * slideT)));

            float knobX = 3f + slideT * (tw - th);
            using (var b = new SolidBrush(Color.White))
                g.FillEllipse(b, knobX, ty + 3f, th - 6f, th - 6f);

            var textRect = new Rectangle(tw + 10, 0, Math.Max(10, Width - tw - 10), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, isChecked ? Theme.Text : Theme.Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) anim.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class VuMeter : Control
    {
        private float level;
        private float peakHold;
        private int holdTicks;

        public VuMeter()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(280, 10);
        }

        public void SetLevel(float value)
        {
            float clamped = Math.Max(0f, Math.Min(1.25f, value)) / 1.15f;
            if (clamped > 1f) clamped = 1f;
            float nextLevel = clamped >= level ? clamped : level * 0.78f + clamped * 0.22f;
            if (nextLevel < 0.004f) nextLevel = 0f;

            float nextPeak = peakHold;
            if (nextLevel >= peakHold) { nextPeak = nextLevel; holdTicks = 14; }
            else if (holdTicks > 0) holdTicks--;
            else nextPeak *= 0.91f;
            if (nextPeak < 0.004f) nextPeak = 0f;

            // Dirty-check: skip repaint completely when silent or unchanged (0% CPU!)
            if (Math.Abs(nextLevel - level) < 0.008f && Math.Abs(nextPeak - peakHold) < 0.008f)
                return;

            level = nextLevel;
            peakHold = nextPeak;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 1, Width - 1, Height - 2);
            Theme.FillRound(g, r, 4, Color.FromArgb(6, 9, 24));
            Theme.DrawRound(g, r, 4, Color.FromArgb(26, 36, 78));

            int segs = 26;
            float segW = (Width - 6f) / segs;
            int lit = (int)Math.Round(level * segs);

            for (int i = 0; i < segs; i++)
            {
                float x = 3f + i * segW;
                var sr = new RectangleF(x, 2.5f, Math.Max(1.5f, segW - 2f), Height - 5f);
                Color c;
                if (i < 15) c = Theme.Blend(Theme.Accent, Theme.Cyan, i / 15.0);
                else if (i < 21) c = Theme.Purple;
                else c = Theme.Pink;

                using (var b = new SolidBrush(i < lit ? c : Theme.WithAlpha(c, 20)))
                    g.FillRectangle(b, sr);
            }

            if (peakHold > 0.03f)
            {
                float px = 3f + peakHold * (Width - 8f);
                using (var b = new SolidBrush(Color.White))
                    g.FillRectangle(b, px, 2f, 2f, Height - 4f);
            }
        }
    }

    internal sealed class AnimatedTabBar : Control
    {
        private readonly string[] labels;
        private int selected;
        private int hovered = -1;
        private float indicatorX;
        private readonly Timer anim;

        public event Action<int> TabChanged;

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                if (value < 0 || value >= labels.Length || value == selected) return;
                selected = value;
                anim.Start();
                Invalidate();
                var h = TabChanged;
                if (h != null) h(selected);
            }
        }

        public AnimatedTabBar(string[] labels)
        {
            this.labels = labels;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = Theme.Small;
            Cursor = Cursors.Hand;
            Size = new Size(344, 38);

            anim = new Timer { Interval = 16 };
            anim.Tick += (s, e) =>
            {
                float target = selected * (Width / (float)labels.Length);
                indicatorX += (target - indicatorX) * 0.24f;
                if (Math.Abs(indicatorX - target) < 0.4f) { indicatorX = target; anim.Stop(); }
                Invalidate();
            };
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int idx = Math.Max(0, Math.Min(labels.Length - 1, (int)(e.X / (Width / (float)labels.Length))));
            if (idx != hovered) { hovered = idx; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hovered = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                int idx = Math.Max(0, Math.Min(labels.Length - 1, (int)(e.X / (Width / (float)labels.Length))));
                SelectedIndex = idx;
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var bg = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.DrawGlassCard(g, bg, 19, Theme.Border);

            float tabW = Width / (float)labels.Length;
            var pill = new Rectangle((int)indicatorX + 3, 3, Math.Max(10, (int)tabW - 6), Height - 6);
            Color c1 = selected == 1 ? Theme.Warn : (selected == 2 ? Theme.Pink : (selected == 3 ? Theme.Cyan : Theme.Accent));
            Color c2 = selected == 1 ? Theme.Pink : Theme.Purple;
            Theme.FillRoundGradient(g, pill, 16, Theme.WithAlpha(c1, 105), Theme.WithAlpha(c2, 105), 0f);
            Theme.DrawRound(g, pill, 16, Theme.WithAlpha(c1, 210), 1.2f);

            for (int i = 0; i < labels.Length; i++)
            {
                var tr = new Rectangle((int)(i * tabW), 0, (int)tabW, Height);
                Color tc = i == selected ? Color.White : (i == hovered ? Theme.Text : Theme.Muted);
                TextRenderer.DrawText(g, labels[i], Font, tr, tc,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) anim.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class DarkColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Card; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Card; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Card; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Card; } }
        public override Color MenuBorder { get { return Theme.Border; } }
        public override Color MenuItemBorder { get { return Theme.Accent; } }
        public override Color MenuItemSelected { get { return Theme.CardHover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.CardHover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.CardHover; } }
        public override Color SeparatorDark { get { return Theme.Border; } }
        public override Color SeparatorLight { get { return Theme.Border; } }
    }

    internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColors()) { RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (!e.Item.Enabled) e.TextColor = Theme.Muted;
            else if (e.Item.ForeColor != Theme.Text) e.TextColor = e.Item.ForeColor;
            else e.TextColor = Theme.Text;
            base.OnRenderItemText(e);
        }
    }
}
