using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace SoundPadLite
{
    internal static class Hotkey
    {
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_WIN = 0x0008;
        public const uint MOD_NOREPEAT = 0x4000;

        public static bool TryParse(string text, out uint mods, out Keys key)
        {
            mods = 0;
            key = Keys.None;
            if (string.IsNullOrWhiteSpace(text)) return false;

            var parts = text.Split(new[] { '+' }, StringSplitOptions.RemoveEmptyEntries);
            string last = null;
            foreach (var raw in parts)
            {
                var p = raw.Trim();
                if (p.Length == 0) continue;
                var lower = p.ToLowerInvariant();
                if (lower == "ctrl" || lower == "control") mods |= MOD_CONTROL;
                else if (lower == "alt") mods |= MOD_ALT;
                else if (lower == "shift") mods |= MOD_SHIFT;
                else if (lower == "win" || lower == "windows") mods |= MOD_WIN;
                else last = p;
            }

            if (string.IsNullOrEmpty(last)) return false;
            if (last.Length == 1 && char.IsDigit(last[0]))
            {
                key = (Keys)(0x30 + (last[0] - '0'));
                return true;
            }
            if (last.Length == 1 && char.IsLetter(last[0]))
            {
                key = (Keys)char.ToUpperInvariant(last[0]);
                return true;
            }
            return Enum.TryParse(last, true, out key);
        }

        // Системные сочетания, которые нельзя (или опасно) перехватывать.
        public static bool IsReserved(uint mods, Keys key)
        {
            bool ctrl = (mods & MOD_CONTROL) != 0;
            bool alt = (mods & MOD_ALT) != 0;
            bool shift = (mods & MOD_SHIFT) != 0;
            bool win = (mods & MOD_WIN) != 0;

            // Win + что угодно почти всё занято оболочкой Windows.
            if (win) return true;

            if (ctrl && alt && key == Keys.Delete) return true;   // Ctrl+Alt+Del
            if (ctrl && shift && key == Keys.Escape) return true; // Диспетчер задач
            if (ctrl && key == Keys.Escape) return true;          // Пуск
            if (alt && key == Keys.Tab) return true;              // Alt+Tab
            if (alt && key == Keys.Escape) return true;           // Alt+Esc
            if (alt && key == Keys.F4) return true;               // Закрыть окно
            if (alt && key == Keys.Space) return true;            // Меню окна
            if (alt && key == Keys.Enter) return true;            // Свойства
            return false;
        }

        public static string Format(uint mods, Keys key)
        {
            var parts = new List<string>();
            if ((mods & MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((mods & MOD_ALT) != 0) parts.Add("Alt");
            if ((mods & MOD_SHIFT) != 0) parts.Add("Shift");
            if ((mods & MOD_WIN) != 0) parts.Add("Win");
            parts.Add(KeyName(key));
            return string.Join("+", parts);
        }

        public static string Display(string text)
        {
            uint mods;
            Keys key;
            if (!TryParse(text, out mods, out key)) return text;
            return Format(mods, key);
        }

        public static string KeyName(Keys key)
        {
            if (key >= Keys.D0 && key <= Keys.D9) return ((int)key - 0x30).ToString();
            if (key >= Keys.NumPad0 && key <= Keys.NumPad9) return "Num" + ((int)key - (int)Keys.NumPad0);
            switch (key)
            {
                case Keys.OemMinus: return "-";
                case Keys.Oemplus: return "=";
                case Keys.Oemcomma: return ",";
                case Keys.OemPeriod: return ".";
                case Keys.OemQuestion: return "/";
                case Keys.OemSemicolon: return ";";
                case Keys.OemQuotes: return "'";
                case Keys.OemOpenBrackets: return "[";
                case Keys.OemCloseBrackets: return "]";
                case Keys.OemPipe: return "\\";
                case Keys.Oemtilde: return "`";
                case Keys.Return: return "Enter";
                case Keys.Escape: return "Esc";
                case Keys.Back: return "Backspace";
                case Keys.Space: return "Space";
                case Keys.PageUp: return "PgUp";
                case Keys.PageDown: return "PgDn";
                case Keys.Scroll: return "ScrollLock";
            }
            return key.ToString();
        }
    }
}
