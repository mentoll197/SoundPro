using System;
using System.Drawing;
using System.Windows.Forms;

namespace SoundPadLite
{
    internal sealed class HotkeyDialog : Form
    {
        public string Result { get; private set; }
        private readonly Label preview;
        private readonly Label warning;
        private bool hasKey;

        public HotkeyDialog(string current)
        {
            Result = current ?? "";
            Text = "Горячая клавиша";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(420, 214);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            KeyPreview = true;

            var hint = new Label
            {
                Text = "Нажми сочетание клавиш — например  Ctrl + Alt + 1",
                Font = Theme.Small,
                ForeColor = Theme.Muted,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(24, 16, 372, 20)
            };
            preview = new Label
            {
                Text = string.IsNullOrEmpty(current) ? "—" : Hotkey.Display(current),
                Font = new Font("Segoe UI Semibold", 16f),
                ForeColor = Theme.Accent,
                BackColor = Theme.Card,
                TextAlign = ContentAlignment.MiddleCenter,
                Bounds = new Rectangle(24, 46, 372, 54)
            };
            warning = new Label
            {
                Text = "",
                Font = Theme.Tiny,
                ForeColor = Theme.Warn,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(24, 106, 372, 34)
            };

            var ok = new RoundButton { Text = "Сохранить", Accent = true, Bounds = new Rectangle(24, 156, 130, 36) };
            ok.Click += (s, e) =>
            {
                if (!hasKey)
                {
                    warning.Text = "Сначала нажми клавишу (или «Убрать», чтобы очистить)";
                    return;
                }
                DialogResult = DialogResult.OK;
                Close();
            };
            var clear = new RoundButton { Text = "Убрать", Bounds = new Rectangle(166, 156, 108, 36) };
            clear.Click += (s, e) => { Result = ""; DialogResult = DialogResult.OK; Close(); };
            var cancel = new RoundButton { Text = "Отмена", Subtle = true, Bounds = new Rectangle(286, 156, 110, 36) };
            cancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            Controls.AddRange(new Control[] { hint, preview, warning, ok, clear, cancel });

            HandleCreated += (s, e) => Theme.DarkTitleBar(Handle);

            hasKey = !string.IsNullOrEmpty(current);

            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                    Close();
                    return;
                }
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    if (!hasKey)
                    {
                        warning.Text = "Сначала нажми клавишу (или «Убрать», чтобы очистить)";
                        return;
                    }
                    DialogResult = DialogResult.OK;
                    Close();
                    return;
                }
                if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.ShiftKey || e.KeyCode == Keys.Menu ||
                    e.KeyCode == Keys.LWin || e.KeyCode == Keys.RWin || e.KeyCode == Keys.None)
                    return;

                e.SuppressKeyPress = true;
                e.Handled = true;

                uint mods = 0;
                var m = Control.ModifierKeys;
                if ((m & Keys.Control) != 0) mods |= Hotkey.MOD_CONTROL;
                if ((m & Keys.Alt) != 0) mods |= Hotkey.MOD_ALT;
                if ((m & Keys.Shift) != 0) mods |= Hotkey.MOD_SHIFT;

                Result = Hotkey.Format(mods, e.KeyCode);
                preview.Text = Result;

                if (Hotkey.IsReserved(mods, e.KeyCode))
                {
                    hasKey = false;
                    warning.Text = "Эта комбинация занята Windows — назначь другую (например, Ctrl+Alt+X)";
                    return;
                }

                hasKey = true;
                warning.Text = mods == 0
                    ? "Без Ctrl/Alt/Shift клавиша будет перехватываться во всех программах"
                    : "";
            };
        }
    }

    internal static class Prompt
    {
        public static string Text(IWin32Window owner, string title, string value)
        {
            using (var f = new Form
            {
                Text = title,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(440, 152),
                BackColor = Theme.Bg,
                ForeColor = Theme.Text,
                Font = Theme.Body,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                KeyPreview = true
            })
            {
                var tb = new TextBox
                {
                    Text = value ?? "",
                    Bounds = new Rectangle(22, 26, 396, 26),
                    BackColor = Theme.Card,
                    ForeColor = Theme.Text,
                    BorderStyle = BorderStyle.FixedSingle,
                    Font = Theme.Body
                };
                tb.SelectAll();

                var ok = new RoundButton { Text = "ОК", Accent = true, Bounds = new Rectangle(22, 76, 120, 34) };
                var cancel = new RoundButton { Text = "Отмена", Subtle = true, Bounds = new Rectangle(152, 76, 120, 34) };
                ok.Click += (s, e) => { f.DialogResult = DialogResult.OK; f.Close(); };
                cancel.Click += (s, e) => { f.DialogResult = DialogResult.Cancel; f.Close(); };

                f.HandleCreated += (s2, e2) => Theme.DarkTitleBar(f.Handle);
                f.Controls.AddRange(new Control[] { tb, ok, cancel });
                f.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Enter) { f.DialogResult = DialogResult.OK; f.Close(); }
                    else if (e.KeyCode == Keys.Escape) { f.DialogResult = DialogResult.Cancel; f.Close(); }
                };

                return f.ShowDialog(owner) == DialogResult.OK ? tb.Text.Trim() : null;
            }
        }

        public static double? Volume(IWin32Window owner, string title, double initial)
        {
            using (var f = new Form
            {
                Text = title,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(440, 176),
                BackColor = Theme.Bg,
                ForeColor = Theme.Text,
                Font = Theme.Body,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                KeyPreview = true
            })
            {
                int start = (int)Math.Round(Math.Max(0, Math.Min(1.5, initial)) * 100);
                var tb = new Slider
                {
                    Minimum = 0,
                    Maximum = 150,
                    Bounds = new Rectangle(20, 44, 300, 32),
                    Value = start
                };
                var val = new Label
                {
                    Text = start + "%",
                    Font = Theme.Semi,
                    ForeColor = Theme.Accent,
                    BackColor = Color.Transparent,
                    TextAlign = ContentAlignment.MiddleRight,
                    Bounds = new Rectangle(328, 48, 90, 24)
                };
                tb.ValueChanged += (s, e) => val.Text = tb.Value + "%";

                var ok = new RoundButton { Text = "ОК", Accent = true, Bounds = new Rectangle(22, 112, 120, 34) };
                var cancel = new RoundButton { Text = "Отмена", Subtle = true, Bounds = new Rectangle(152, 112, 120, 34) };
                ok.Click += (s, e) => { f.DialogResult = DialogResult.OK; f.Close(); };
                cancel.Click += (s, e) => { f.DialogResult = DialogResult.Cancel; f.Close(); };

                f.HandleCreated += (s2, e2) => Theme.DarkTitleBar(f.Handle);
                f.Controls.AddRange(new Control[] { tb, val, ok, cancel });
                f.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Enter) { f.DialogResult = DialogResult.OK; f.Close(); }
                    else if (e.KeyCode == Keys.Escape) { f.DialogResult = DialogResult.Cancel; f.Close(); }
                };

                return f.ShowDialog(owner) == DialogResult.OK ? (double?)(tb.Value / 100.0) : null;
            }
        }

        public static double? Rate(IWin32Window owner, string title, double initial)
        {
            using (var f = new Form
            {
                Text = title,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(440, 190),
                BackColor = Theme.Bg,
                ForeColor = Theme.Text,
                Font = Theme.Body,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                KeyPreview = true
            })
            {
                int start = (int)Math.Round(Math.Max(0.5, Math.Min(2.0, initial)) * 100);
                var tb = new Slider
                {
                    Minimum = 50,
                    Maximum = 200,
                    Bounds = new Rectangle(20, 48, 300, 32),
                    Value = start
                };
                var val = new Label
                {
                    Text = (start / 100.0).ToString("0.00") + "×",
                    Font = Theme.Semi,
                    ForeColor = Theme.Accent,
                    BackColor = Color.Transparent,
                    TextAlign = ContentAlignment.MiddleRight,
                    Bounds = new Rectangle(328, 52, 90, 24)
                };
                tb.ValueChanged += (s, e) => val.Text = (tb.Value / 100.0).ToString("0.00") + "×";
                if (tb.Value == 100) val.Text = "1.00×";

                var hint = new Label
                {
                    Text = "0.5× — медленнее и ниже,  2.0× — быстрее и выше",
                    Font = Theme.Tiny,
                    ForeColor = Theme.Muted,
                    BackColor = Color.Transparent,
                    Bounds = new Rectangle(22, 22, 396, 18)
                };

                var ok = new RoundButton { Text = "ОК", Accent = true, Bounds = new Rectangle(22, 126, 120, 34) };
                var cancel = new RoundButton { Text = "Отмена", Subtle = true, Bounds = new Rectangle(152, 126, 120, 34) };
                ok.Click += (s, e) => { f.DialogResult = DialogResult.OK; f.Close(); };
                cancel.Click += (s, e) => { f.DialogResult = DialogResult.Cancel; f.Close(); };

                f.HandleCreated += (s2, e2) => Theme.DarkTitleBar(f.Handle);
                f.Controls.AddRange(new Control[] { hint, tb, val, ok, cancel });
                f.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Enter) { f.DialogResult = DialogResult.OK; f.Close(); }
                    else if (e.KeyCode == Keys.Escape) { f.DialogResult = DialogResult.Cancel; f.Close(); }
                };

                return f.ShowDialog(owner) == DialogResult.OK ? (double?)(tb.Value / 100.0) : null;
            }
        }
    }
}
