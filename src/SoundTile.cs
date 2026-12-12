using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace SoundPadLite
{
    internal sealed class SoundTile : Control
    {
        public SoundItem Item { get; private set; }
        public event Action<SoundTile> PlayRequested;
        public event Action<SoundTile, Point> MenuRequested;
        public event Action<SoundTile> LoopRequested;
        public event Action<SoundTile> HotkeyRequested;

        private Rectangle LoopHit { get { return new Rectangle(Width - 40, 62, 32, 30); } }
        private Rectangle LoopBox { get { return new Rectangle(Width - 34, 68, 22, 20); } }
        private Rectangle BindHit { get { return new Rectangle(46, 65, Math.Max(40, Width - 92), 26); } }

        private readonly Timer timer;
        private DateTime playStart = DateTime.MinValue;
        private int playTotal;
        private bool playing;
        private bool looping;
        private bool hover;
        private bool pressing;
        private bool loopHover;
        private bool bindHover;

        // Next-level 60fps Nexux animations
        private float hoverT;
        private float rippleT = 1f;
        private Point rippleOrigin;
        private double animPhase;

        public SoundTile(SoundItem item)
        {
            Item = item;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(202, 108);
            Margin = new Padding(0, 0, 12, 12);
            Cursor = Cursors.Hand;

            timer = new Timer { Interval = 25 };
            timer.Tick += (s, e) =>
            {
                bool keepRunning = false;
                animPhase += 0.16;

                float targetH = hover ? 1f : 0f;
                if (Math.Abs(hoverT - targetH) > 0.015f)
                {
                    hoverT += (targetH - hoverT) * 0.22f;
                    keepRunning = true;
                }
                else hoverT = targetH;

                if (rippleT < 1f)
                {
                    rippleT = Math.Min(1f, rippleT + 0.048f);
                    keepRunning = true;
                }

                if (playing)
                {
                    if (!looping && (DateTime.UtcNow - playStart).TotalMilliseconds >= playTotal)
                    {
                        playing = false;
                    }
                    else
                    {
                        keepRunning = true;
                    }
                }

                Invalidate();
                if (!keepRunning) timer.Stop();
            };
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; timer.Start(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; loopHover = false; bindHover = false; timer.Start(); base.OnMouseLeave(e); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool lh = LoopHit.Contains(e.Location);
            bool bh = BindHit.Contains(e.Location);
            // Dirty-check: only repaint when hover target changes (eliminates mouse-move lag!)
            if (lh != loopHover || bh != bindHover)
            {
                loopHover = lh;
                bindHover = bh;
                Invalidate();
            }
            base.OnMouseMove(e);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                pressing = true;
                rippleOrigin = e.Location;
                rippleT = 0f;
                timer.Start();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            pressing = false;
            Invalidate();
            if (e.Button == MouseButtons.Right)
            {
                var h = MenuRequested;
                if (h != null) h(this, PointToScreen(e.Location));
            }
            else if (e.Button == MouseButtons.Left)
            {
                if (LoopHit.Contains(e.Location))
                {
                    var lh = LoopRequested;
                    if (lh != null) lh(this);
                    return;
                }
                if (BindHit.Contains(e.Location))
                {
                    var kh = HotkeyRequested;
                    if (kh != null) kh(this);
                    return;
                }
                var h = PlayRequested;
                if (h != null) h(this);
            }
        }

        public void SetPlaying(int ms, bool loop)
        {
            if (ms <= 0)
            {
                playing = false;
                looping = false;
                playTotal = 0;
                Invalidate();
                return;
            }
            playing = true;
            looping = loop;
            playTotal = Math.Max(200, ms);
            playStart = DateTime.UtcNow;
            rippleOrigin = new Point(28, 30);
            rippleT = 0f;
            timer.Start();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            bool missing = !File.Exists(Item.Path);
            // Smooth hover lift (-3px vertical float) + soft depth shadow underneath
            int lift = (int)Math.Round(hoverT * 3f);
            var r = new Rectangle(3, 4 - lift, Width - 7, Height - 10);

            // Soft layered drop shadow for floating depth
            var sh1 = new Rectangle(r.X + 1, r.Y + 4 + lift, r.Width - 2, r.Height);
            Theme.FillRound(g, sh1, 15, Color.FromArgb((int)(65 + hoverT * 45), 0, 2, 12));
            if (playing)
            {
                var shGlow = new Rectangle(r.X - 1, r.Y + 2, r.Width + 2, r.Height + 2);
                Theme.FillRound(g, shGlow, 16, Theme.WithAlpha(Theme.Accent, 45));
            }

            // Glassmorphic Nexux card fill
            Color cTop = pressing ? Theme.CardPressed : Theme.Blend(Theme.CardTop, Theme.CardHover, hoverT);
            Color cBot = pressing ? Theme.CardPressed : Theme.Blend(Theme.Card, Color.FromArgb(15, 22, 54), hoverT);
            Theme.FillRoundGradient(g, r, 14, cTop, cBot, 90f);

            // Clipped interior effects: playing aurora + double click ripple (fast, zero-lag)
            if (playing || rippleT < 0.99f)
            {
                using (var clipPath = Theme.Round(r, 14))
                {
                    g.SetClip(clipPath);

                    if (playing)
                    {
                        float pulse = 0.6f + 0.4f * (float)Math.Sin(animPhase * 1.4);
                        Theme.FillRoundGradient(g, r, 14,
                            Theme.WithAlpha(Theme.Purple, (int)(52 * pulse)),
                            Theme.WithAlpha(Theme.Accent, (int)(36 * pulse)), 35f);
                    }

                    if (rippleT < 0.99f)
                    {
                        float maxR = Width * 0.95f;
                        float curR = rippleT * maxR;
                        int alpha = (int)((1f - rippleT) * 115);
                        using (var pen = new Pen(Theme.WithAlpha(Theme.Purple, alpha), 2.2f))
                            g.DrawEllipse(pen, rippleOrigin.X - curR, rippleOrigin.Y - curR, curR * 2, curR * 2);
                    }

                    g.ResetClip();
                }
            }

            // Flowing gradient border + 1px top specular glass highlight
            if (playing)
            {
                using (var path = Theme.Round(r, 14))
                using (var brush = new LinearGradientBrush(r, Theme.Cyan, Theme.Pink, (float)((animPhase * 28) % 360)))
                using (var pen = new Pen(brush, 1.8f))
                    g.DrawPath(pen, path);
            }
            else
            {
                Color borderColor = Theme.Blend(Theme.Border, Theme.Accent, hoverT * 0.85);
                Theme.DrawRound(g, r, 14, borderColor, 1f + hoverT * 0.4f);
            }
            using (var rim = new Pen(Color.FromArgb((int)(34 + hoverT * 26), 255, 255, 255), 1f))
                g.DrawLine(rim, r.X + 14, r.Y + 1, r.Right - 14, r.Y + 1);

            // 3D glossy shaded Play sphere or dancing 4-bar neon equalizer
            int bx = 29, by = r.Y + 29;
            if (playing)
            {
                float ringT = (float)((animPhase * 0.22) % 1.0);
                float ringR = 13f + ringT * 11f;
                using (var ringPen = new Pen(Theme.WithAlpha(Theme.Purple, (int)((1f - ringT) * 140)), 1.5f))
                    g.DrawEllipse(ringPen, bx - ringR, by - ringR, ringR * 2, ringR * 2);

                Theme.Draw3DSphere(g, bx, by, 13f, Theme.Purple, Theme.Pink);
                using (var b = new SolidBrush(Color.White))
                {
                    for (int k = 0; k < 4; k++)
                    {
                        float h = 3.5f + 8f * (float)(0.5 + 0.5 * Math.Sin(animPhase * 2.3 + k * 1.4));
                        g.FillRectangle(b, bx - 7.5f + k * 4.2f, by + 5.5f - h, 2.6f, h);
                    }
                }
            }
            else
            {
                Color c1 = missing ? Theme.Danger : Theme.Blend(Color.FromArgb(46, 62, 120), Theme.Purple, hoverT);
                Color c2 = missing ? Theme.Danger : Theme.Blend(Color.FromArgb(24, 34, 78), Theme.Accent, hoverT);
                Theme.Draw3DSphere(g, bx, by, 12.5f, c1, c2);
                using (var b = new SolidBrush(Color.White))
                {
                    var pts = new[] { new PointF(bx - 3, by - 5.5f), new PointF(bx + 6, by), new PointF(bx - 3, by + 5.5f) };
                    g.FillPolygon(b, pts);
                }
            }

            // Rate badge
            string badges = Item.RateText;
            int badgesWidth = 0;
            if (badges.Length > 0)
            {
                badgesWidth = TextRenderer.MeasureText(g, badges, Theme.Tiny).Width + 4;
                TextRenderer.DrawText(g, badges, Theme.Tiny,
                    new Rectangle(Width - badgesWidth - 12, r.Y + 10, badgesWidth, 16),
                    playing ? Theme.Cyan : Theme.Muted,
                    TextFormatFlags.Right | TextFormatFlags.NoPrefix);
            }

            var titleRect = new Rectangle(50, r.Y + 12, Math.Max(30, Width - 62 - badgesWidth), 38);
            TextRenderer.DrawText(g, Item.Name, Theme.TileTitle, titleRect,
                missing ? Theme.Muted : Theme.Text,
                TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // One-click Bind Pill (click directly to assign hotkey!)
            bool hasBind = !string.IsNullOrEmpty(Item.Hotkey);
            string hk = hasBind ? Hotkey.Display(Item.Hotkey) : "+ бинд";
            var bindPill = new Rectangle(48, r.Y + 63, Math.Max(46, Math.Min(110, TextRenderer.MeasureText(g, hk, Theme.Tiny).Width + 14)), 22);
            Color pillBg = bindHover ? Theme.WithAlpha(Theme.Accent, 70) : (hasBind ? Theme.WithAlpha(Theme.Accent, 34) : Theme.WithAlpha(Theme.Panel, 200));
            Theme.FillRound(g, bindPill, 11, pillBg);
            Theme.DrawRound(g, bindPill, 11, bindHover ? Theme.Cyan : (hasBind ? Theme.Accent : Theme.Border));
            TextRenderer.DrawText(g, hk, Theme.Tiny, bindPill,
                hasBind || bindHover ? Color.White : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            // Loop toggle (∞)
            var lb = new Rectangle(Width - 34, r.Y + 63, 22, 22);
            if (Item.Loop)
                Theme.FillRoundGradient(g, lb, 7, Theme.Accent, Theme.Purple, 45f);
            else
                Theme.FillRound(g, lb, 7, Theme.Panel);
            Theme.DrawRound(g, lb, 7, Item.Loop || loopHover ? Theme.Cyan : Theme.Border, 1.2f);
            TextRenderer.DrawText(g, "∞", Theme.Tiny, lb,
                Item.Loop ? Color.White : (loopHover ? Theme.Cyan : Theme.Muted),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            // Glowing progress bar
            if (playing && playTotal > 0)
            {
                double elapsed = (DateTime.UtcNow - playStart).TotalMilliseconds;
                double progress = looping ? (elapsed % playTotal) / playTotal : elapsed / playTotal;
                progress = Math.Max(0, Math.Min(1, progress));
                int w = (int)Math.Round((r.Width - 24) * progress);
                if (w > 3)
                    Theme.FillRoundGradient(g, new Rectangle(13, r.Bottom - 8, w, 4), 2, Theme.Cyan, Theme.Pink, 0f);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class AddTile : Control
    {
        private bool hover;
        private float hoverT;
        private readonly Timer anim;

        public AddTile()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Size = new Size(202, 108);
            Margin = new Padding(0, 0, 12, 12);
            Cursor = Cursors.Hand;

            anim = new Timer { Interval = 16 };
            anim.Tick += (s, e) =>
            {
                float target = hover ? 1f : 0f;
                hoverT += (target - hoverT) * 0.24f;
                if (Math.Abs(hoverT - target) < 0.02f) { hoverT = target; anim.Stop(); }
                Invalidate();
            };
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; anim.Start(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; anim.Start(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int lift = (int)Math.Round(hoverT * 3f);
            var r = new Rectangle(2, 4 - lift, Width - 5, Height - 8);
            if (hoverT > 0.02f)
                Theme.FillRoundGradient(g, r, 14, Theme.WithAlpha(Theme.Accent, (int)(32 * hoverT)), Theme.WithAlpha(Theme.Purple, (int)(26 * hoverT)), 45f);

            Color c = Theme.Blend(Theme.Border, Theme.Cyan, hoverT);
            using (var pen = new Pen(c, 1.5f) { DashStyle = DashStyle.Dash })
            using (var path = Theme.Round(r, 14))
                g.DrawPath(pen, path);

            int cx = Width / 2;
            int cy = r.Y + r.Height / 2 - 9;
            Color pc = Theme.Blend(Theme.Muted, Color.White, hoverT);
            using (var pen = new Pen(pc, 2.2f))
            {
                g.DrawLine(pen, cx - 9, cy, cx + 9, cy);
                g.DrawLine(pen, cx, cy - 9, cx, cy + 9);
            }
            TextRenderer.DrawText(g, "Добавить звук", Theme.Small,
                new Rectangle(0, cy + 16, Width, 20), pc,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) anim.Dispose();
            base.Dispose(disposing);
        }
    }
}
