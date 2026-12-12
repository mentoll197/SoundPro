using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SoundPadLite
{
    internal sealed class Slider : Control
    {
        private int minimum;
        private int maximum = 100;
        private int value = 100;
        private bool dragging;
        private bool hover;
        private float glowT;
        private readonly Timer anim;

        public Color TrackColor1 = Theme.Accent;
        public Color TrackColor2 = Theme.Purple;

        public event EventHandler ValueChanged;

        public Slider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Height = 26;
            Width = 200;
            Cursor = Cursors.Hand;

            anim = new Timer { Interval = 16 };
            anim.Tick += (s, e) =>
            {
                float target = (hover || dragging) ? 1f : 0f;
                glowT += (target - glowT) * 0.25f;
                if (Math.Abs(glowT - target) < 0.02f) { glowT = target; anim.Stop(); }
                Invalidate();
            };
        }

        public int Minimum
        {
            get { return minimum; }
            set { minimum = value; if (this.value < minimum) Value = minimum; Invalidate(); }
        }

        public int Maximum
        {
            get { return maximum; }
            set { maximum = Math.Max(minimum + 1, value); if (this.value > maximum) Value = maximum; Invalidate(); }
        }

        public int Value
        {
            get { return value; }
            set
            {
                int v = Math.Max(minimum, Math.Min(maximum, value));
                if (v == this.value) return;
                this.value = v;
                Invalidate();
                var handler = ValueChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        public void SetValueSilent(int v)
        {
            this.value = Math.Max(minimum, Math.Min(maximum, v));
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; anim.Start(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; anim.Start(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            dragging = true;
            Capture = true;
            anim.Start();
            SetFromX(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging) SetFromX(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            dragging = false;
            Capture = false;
            anim.Start();
        }

        private void SetFromX(int x)
        {
            int pad = 10;
            int width = Math.Max(1, Width - pad * 2);
            double t = (x - pad) / (double)width;
            t = Math.Max(0, Math.Min(1, t));
            Value = minimum + (int)Math.Round(t * (maximum - minimum));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int pad = 10;
            int w = Math.Max(1, Width - pad * 2);
            int cy = Height / 2;
            double t = maximum > minimum ? (value - minimum) / (double)(maximum - minimum) : 0;
            int kx = pad + (int)Math.Round(w * t);

            var track = new Rectangle(pad, cy - 2, w, 5);
            Theme.FillRound(g, track, 2, Theme.Border);
            if (kx > pad + 2)
            {
                var filled = new Rectangle(pad, cy - 2, kx - pad, 5);
                Theme.FillRoundGradient(g, filled, 2, TrackColor1, TrackColor2, 0f);
            }

            // Soft animated neon halo around knob
            if (glowT > 0.05f)
            {
                int hr = (int)(10 + glowT * 3);
                using (var b = new SolidBrush(Theme.WithAlpha(TrackColor1, (int)(55 * glowT))))
                    g.FillEllipse(b, kx - hr, cy - hr, hr * 2, hr * 2);
            }

            float r = 6f + glowT * 1.5f;
            using (var b = new SolidBrush(Theme.Blend(Color.FromArgb(230, 238, 250), TrackColor1, glowT * 0.45)))
                g.FillEllipse(b, kx - r, cy - r, r * 2, r * 2);
            using (var pen = new Pen(Color.FromArgb(25, 32, 46), 1.2f))
                g.DrawEllipse(pen, kx - r, cy - r, r * 2, r * 2);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) anim.Dispose();
            base.Dispose(disposing);
        }
    }
}
