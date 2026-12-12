using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SoundPadLite
{
    internal sealed class DevicePicker : Control
    {
        private readonly List<object> items = new List<object>();
        private int selected = -1;
        private bool hover;

        public event EventHandler SelectedIndexChanged;

        public DevicePicker()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Font = Theme.Body;
            ForeColor = Theme.Text;
            Cursor = Cursors.Hand;
            Size = new Size(300, 34);
        }

        public List<object> Items { get { return items; } }

        public object SelectedItem
        {
            get { return selected >= 0 && selected < items.Count ? items[selected] : null; }
        }

        public int SelectedIndex
        {
            get { return selected; }
            set
            {
                int v = value;
                if (v < -1) v = -1;
                if (v >= items.Count) v = items.Count - 1;
                if (v == selected) return;
                selected = v;
                Invalidate();
                var handler = SelectedIndexChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) ShowMenu();
        }

        private void ShowMenu()
        {
            if (items.Count == 0) return;

            var menu = new ContextMenuStrip
            {
                Renderer = new DarkMenuRenderer(),
                BackColor = Theme.Card,
                ForeColor = Theme.Text,
                Font = Theme.Body,
                ShowImageMargin = true,
                Padding = new Padding(4)
            };

            for (int i = 0; i < items.Count; i++)
            {
                int index = i;
                var text = items[i].ToString();
                var entry = new ToolStripMenuItem(text, null, (s, e) => SelectedIndex = index)
                {
                    Checked = i == selected,
                    CheckOnClick = false,
                    ForeColor = Theme.Text
                };
                menu.Items.Add(entry);
            }

            menu.Show(this, new Point(0, Height + 2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRound(g, r, 9, hover ? Theme.CardHover : Theme.Card);
            Theme.DrawRound(g, r, 9, hover ? Theme.AccentDim : Theme.Border);

            var text = SelectedItem != null ? SelectedItem.ToString() : "— не выбрано —";
            var textRect = new Rectangle(11, 0, Math.Max(0, Width - 40), Height);
            TextRenderer.DrawText(g, text, Font, textRect, Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            int cx = Width - 20;
            int cy = Height / 2;
            using (var pen = new Pen(hover ? Theme.Accent : Theme.Muted, 1.6f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                g.DrawLine(pen, cx - 4, cy - 2, cx, cy + 2);
                g.DrawLine(pen, cx, cy + 2, cx + 4, cy - 2);
            }
        }
    }
}
