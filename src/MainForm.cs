using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace SoundPadLite
{
    internal sealed class MainForm : Form
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, int vk);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        private const int WM_HOTKEY = 0x0312;
        private const int StopHotkeyId = 991;
        private const int HardBassHotkeyId = 992;
        private const int VoiceHotkeyId = 993;
        private const int MuteMicHotkeyId = 994;
        private const int SidebarFullWidth = 376;

        private readonly AppSettings cfg;
        private readonly MMDeviceEnumerator devices;
        private readonly List<SoundTile> tiles = new List<SoundTile>();
        private readonly Dictionary<int, SoundItem> hotkeyMap = new Dictionary<int, SoundItem>();

        private AudioEngine engine;
        private bool loading = true;

        // Optimized animation timer + cached backdrop bitmap (zero CPU lag!)
        private readonly Timer uiAnimTimer;
        private Bitmap cachedBg;
        private bool sidebarOpen = true;
        private float sidebarWidthF = SidebarFullWidth;
        private double headerPhase;
        private float fadeOpacity;
        private string toastText = "";
        private Color toastColor = Theme.Purple;
        private float toastT;
        private int toastHold;
        private bool lastHadAudio;

        private Panel header;
        private Panel side;
        private Panel statusBar;
        private FlowLayoutPanel flow;
        private AnimatedTabBar tabBar;
        private Panel tabMixer, tabHardBass, tabVoice, tabBinds, tabDevices;

        private RoundButton btnAdd, btnMyInstants, btnStop, btnSettings, btnReset, btnStopHotkey, btnResetDefaults;
        private RoundButton btnBindStop, btnBindBass, btnBindVoice, btnBindMuteMic;
        private ToggleSwitch swExclusive;
        private Panel bindsSoundList;
        private RadialGauge gaugeMaster, gaugeBass, gaugeMic;
        private Label lblTitle, lblSub, lblMasterVal;
        private Slider tbMaster;

        // Mixer tab controls
        private Slider slMixMaster, slMixSounds, slMixMic, slMixMon;
        private Label lblMixMaster, lblMixSounds, lblMixMic, lblMixMon;
        private RoundButton btnMuteMaster, btnMuteSounds, btnMuteMic, btnMuteMon;
        private VuMeter vuMaster, vuSounds, vuMic, vuMon;
        private Slider slEqLow, slEqMid, slEqHigh;
        private Label lblEqLow, lblEqMid, lblEqHigh;

        // Hard Bass tab controls
        private ToggleSwitch swHardBass;
        private RoundButton btnBassMaster, btnBassSounds, btnBassMic;
        private readonly List<RoundButton> bassPresetBtns = new List<RoundButton>();
        private Slider slBassBoost, slBassSub, slBassFreq, slBassDrive;
        private Label lblBassBoost, lblBassSub, lblBassFreq, lblBassDrive;

        // Voice Changer tab controls
        private ToggleSwitch swVoice, swVoiceMon, swVoiceRadio;
        private readonly List<RoundButton> voicePresetBtns = new List<RoundButton>();
        private Slider slVoicePitch, slVoiceRobotFreq, slVoiceRobotMix, slVoiceEchoMix, slVoiceEchoDelay, slVoiceDist;
        private Label lblVoicePitch, lblVoiceRobotFreq, lblVoiceRobotMix, lblVoiceEchoMix, lblVoiceEchoDelay, lblVoiceDist;

        // Devices tab controls
        private DevicePicker cbOut, cbMic, cbMon;
        private ToggleSwitch chkMic, chkMon, chkCall;
        private Label lblCallHint;

        private string statusMessage = "Готово";
        private bool statusOk = true;

        public MainForm()
        {
            cfg = AppSettings.Load();
            devices = new MMDeviceEnumerator();

            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "SoundPro";
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(1240, 740);
            MinimumSize = new Size(980, 640);
            DoubleBuffered = true;
            Opacity = 0.0;
            AllowDrop = true;
            DragEnter += OnDragEnter;
            DragDrop += OnDragDrop;

            BuildUi();
            PopulateDevices();
            ApplySettings();
            ConfigureCallModeOnStartup();
            RebuildEngine();
            RebuildTiles();

            uiAnimTimer = new Timer { Interval = 33 };
            uiAnimTimer.Tick += OnUiAnimTick;
            uiAnimTimer.Start();
        }

        private void OnUiAnimTick(object sender, EventArgs e)
        {
            headerPhase += 0.08;

            // Smooth window fade-in on startup
            if (fadeOpacity < 1f)
            {
                fadeOpacity = Math.Min(1f, fadeOpacity + 0.12f);
                Opacity = fadeOpacity;
            }

            // Smooth toast notification slide & fade (invalidate ONLY the tiny bottom toast strip!)
            bool toastMoved = false;
            if (toastHold > 0)
            {
                toastHold--;
                if (1f - toastT > 0.01f) { toastT += (1f - toastT) * 0.28f; toastMoved = true; }
            }
            else if (toastT > 0.01f)
            {
                toastT *= 0.80f;
                if (toastT < 0.015f) toastT = 0f;
                toastMoved = true;
            }
            if (toastMoved && flow != null)
            {
                flow.Invalidate(new Rectangle(0, Math.Max(0, flow.ClientSize.Height - 64), flow.ClientSize.Width, 64), false);
            }

            // Smooth sidebar open/close slide
            float targetW = sidebarOpen ? SidebarFullWidth : 0f;
            if (Math.Abs(sidebarWidthF - targetW) > 0.8f)
            {
                sidebarWidthF += (targetW - sidebarWidthF) * 0.30f;
                int w = (int)Math.Round(sidebarWidthF);
                if (side.Width != w) side.Width = w;
            }
            else if (side.Width != (int)targetW)
            {
                sidebarWidthF = targetW;
                side.Width = (int)targetW;
            }

            // Update VU meters (dirty-checked internally -> 0 repaints when silent)
            var eng = engine;
            bool hasAudio = false;
            if (eng != null)
            {
                if (tabMixer != null && tabMixer.Visible && side.Width > 20)
                {
                    if (vuMaster != null) vuMaster.SetLevel(eng.MasterLevel);
                    if (vuSounds != null) vuSounds.SetLevel(eng.SoundsLevel);
                    if (vuMic != null) vuMic.SetLevel(eng.MicLevel);
                    if (vuMon != null) vuMon.SetLevel(eng.MonitorLevel);
                }
                hasAudio = eng.MasterLevel > 0.006f || eng.ActiveSounds > 0;
            }

            // Invalidate ONLY the center visualizer strip in header when audio is active (or just finished)
            if (header != null && (hasAudio || lastHadAudio))
            {
                int vizX = 270;
                int vizRight = lblMasterVal != null ? lblMasterVal.Left - 14 : header.Width - 520;
                if (vizRight > vizX)
                    header.Invalidate(new Rectangle(vizX, 0, vizRight - vizX, header.Height - 2), false);
            }
            lastHadAudio = hasAudio;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int one = 1;
                DwmSetWindowAttribute(Handle, 20, ref one, sizeof(int));
                int round = 2;
                DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
            }
            catch { }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            LayoutHeader();
            RegisterHotkeys();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (uiAnimTimer != null) uiAnimTimer.Stop();
            if (cachedBg != null) { cachedBg.Dispose(); cachedBg = null; }
            cfg.Save();
            if (engine != null) { engine.Dispose(); engine = null; }
            try { devices.Dispose(); } catch { }
            base.OnFormClosing(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == StopHotkeyId) { StopAll(); return; }
                if (id == HardBassHotkeyId)
                {
                    cfg.HardBass.Enabled = !cfg.HardBass.Enabled;
                    if (cfg.HardBass.Enabled && cfg.HardBass.BoostDb < 1) cfg.HardBass.ApplyPreset("HardBass");
                    RefreshHardBassUi(); SyncEngine(); cfg.Save();
                    SetStatus(cfg.HardBass.Enabled ? "Бинд: HARD BASS включён" : "Бинд: HARD BASS выключен", true);
                    return;
                }
                if (id == VoiceHotkeyId)
                {
                    cfg.VoiceChanger.Enabled = !cfg.VoiceChanger.Enabled;
                    if (cfg.VoiceChanger.Enabled && cfg.VoiceChanger.Preset == "Normal") cfg.VoiceChanger.ApplyPreset("Demon");
                    RefreshVoiceUi(); SyncEngine(); cfg.Save();
                    SetStatus(cfg.VoiceChanger.Enabled ? "Бинд: Голос включён" : "Бинд: Голос выключен", true);
                    return;
                }
                if (id == MuteMicHotkeyId)
                {
                    cfg.Mixer.MuteMic = !cfg.Mixer.MuteMic;
                    UpdateMuteBtn(btnMuteMic, cfg.Mixer.MuteMic);
                    SyncEngine(); cfg.Save();
                    SetStatus(cfg.Mixer.MuteMic ? "Бинд: Микрофон MUTE" : "Бинд: Микрофон ВКЛ", true);
                    return;
                }
                SoundItem item;
                if (hotkeyMap.TryGetValue(id, out item)) PlaySound(item);
                return;
            }
            base.WndProc(ref m);
        }

        // ---------------- UI Construction ----------------

        private void BuildUi()
        {
            SuspendLayout();

            flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Theme.Bg,
                Padding = new Padding(22, 20, 12, 20),
                AutoScroll = true,
                WrapContents = true
            };
            typeof(FlowLayoutPanel).InvokeMember("DoubleBuffered",
                System.Reflection.BindingFlags.SetProperty | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                null, flow, new object[] { true });
            flow.Resize += (s, e) =>
            {
                if (flow.ClientSize.Width > 32 && flow.ClientSize.Height > 32)
                {
                    if (cachedBg != null) cachedBg.Dispose();
                    cachedBg = Theme.RenderBackdropBitmap(flow.ClientSize.Width, flow.ClientSize.Height);
                }
            };
            flow.Paint += (s, e) =>
            {
                if (cachedBg == null && flow.ClientSize.Width > 32 && flow.ClientSize.Height > 32)
                    cachedBg = Theme.RenderBackdropBitmap(flow.ClientSize.Width, flow.ClientSize.Height);
                if (cachedBg != null)
                    e.Graphics.DrawImageUnscaled(cachedBg, 0, 0);
                else
                    e.Graphics.Clear(Theme.Bg);

                // Floating Glassmorphic Toast Notification Pill at bottom-center
                if (toastT > 0.02f && !string.IsNullOrEmpty(toastText))
                {
                    var g = e.Graphics;
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    var sz = TextRenderer.MeasureText(toastText, Theme.Semi);
                    int tw = Math.Min(flow.ClientSize.Width - 40, sz.Width + 44);
                    int th = 36;
                    int tx = (flow.ClientSize.Width - tw) / 2;
                    int ty = flow.ClientSize.Height - 16 - (int)(th * toastT);
                    var tr = new Rectangle(tx, ty, tw, th);
                    int alpha = (int)(235 * toastT);
                    Theme.FillRound(g, tr, 18, Theme.WithAlpha(Theme.CardTop, alpha));
                    Theme.DrawRound(g, tr, 18, Theme.WithAlpha(toastColor, alpha), 1.4f);
                    using (var b = new SolidBrush(Theme.WithAlpha(toastColor, alpha)))
                        g.FillEllipse(b, tx + 14, ty + 14, 8, 8);
                    TextRenderer.DrawText(g, toastText, Theme.Semi, new Rectangle(tx + 28, ty, tw - 38, th),
                        Theme.WithAlpha(Color.White, alpha),
                        TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                }
            };
            flow.AllowDrop = true;
            flow.DragEnter += OnDragEnter;
            flow.DragDrop += OnDragDrop;

            side = new Panel
            {
                Dock = DockStyle.Right,
                Width = SidebarFullWidth,
                BackColor = Theme.Panel,
                Padding = new Padding(0)
            };
            BuildSidebar();

            statusBar = new Panel { Dock = DockStyle.Bottom, Height = 36, BackColor = Theme.Panel };
            statusBar.Paint += PaintStatus;

            header = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = Theme.Bg };
            typeof(Panel).InvokeMember("DoubleBuffered",
                System.Reflection.BindingFlags.SetProperty | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                null, header, new object[] { true });
            header.Paint += PaintHeader;
            BuildHeader();
            header.Resize += (s, e) => LayoutHeader();

            Controls.Add(flow);
            Controls.Add(side);
            Controls.Add(statusBar);
            Controls.Add(header);

            Resize += (s, e) => LayoutHeader();
            LayoutHeader();
            ResumeLayout();
        }

        private void BuildHeader()
        {
            lblTitle = new Label
            {
                Text = "SoundPro",
                Font = Theme.HeaderTitle,
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(70, 12)
            };
            lblSub = new Label
            {
                Text = "микшер · hard bass · голос · бинды",
                Font = Theme.HeaderSub,
                ForeColor = Theme.Muted,
                BackColor = Color.Transparent,
                AutoSize = true,
                Location = new Point(71, 44)
            };

            btnAdd = new RoundButton { Text = "+  Звук", Accent = true, Pill = true, CustomAccent = Theme.Accent, CustomAccent2 = Theme.Purple };
            btnMyInstants = new RoundButton { Text = "MyInstants", Accent = true, Pill = true, CustomAccent = Theme.Purple, CustomAccent2 = Theme.Pink };
            btnStop = new RoundButton { Text = "Стоп", Pill = true };
            btnSettings = new RoundButton { Text = "Панель", Pill = true, Subtle = true };
            btnReset = new RoundButton { Text = "Сброс", Pill = true, Subtle = true };

            btnAdd.Click += (s, e) => AddSounds();
            btnMyInstants.Click += (s, e) => OpenMyInstants();
            btnStop.Click += (s, e) => StopAll();
            btnSettings.Click += (s, e) => { sidebarOpen = !sidebarOpen; };
            btnReset.Click += (s, e) => ResetAllSettings();

            tbMaster = new Slider { Minimum = 0, Maximum = 150, Value = 90, Height = 26 };
            lblMasterVal = new Label
            {
                Text = "90%",
                Font = Theme.Semi,
                ForeColor = Theme.Accent,
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleRight
            };
            tbMaster.ValueChanged += (s, e) =>
            {
                if (loading) return;
                cfg.MasterVolume = tbMaster.Value / 100.0;
                lblMasterVal.Text = tbMaster.Value + "%";
                if (slMixMaster != null) slMixMaster.SetValueSilent(tbMaster.Value);
                if (lblMixMaster != null) lblMixMaster.Text = tbMaster.Value + "%";
                SyncEngine();
            };

            header.Controls.AddRange(new Control[] { lblTitle, lblSub, btnAdd, btnMyInstants, btnStop, btnSettings, btnReset, tbMaster, lblMasterVal });
        }

        private void LayoutHeader()
        {
            if (header == null || btnAdd == null) return;
            int right = header.ClientSize.Width - 20;

            btnSettings.Bounds = new Rectangle(right - 88, 22, 88, 34);
            right -= 88 + 8;
            btnStop.Bounds = new Rectangle(right - 68, 22, 68, 34);
            right -= 68 + 8;
            btnMyInstants.Bounds = new Rectangle(right - 104, 22, 104, 34);
            right -= 104 + 8;
            btnAdd.Bounds = new Rectangle(right - 96, 22, 96, 34);
            right -= 96 + 8;
            btnReset.Bounds = new Rectangle(right - 66, 22, 66, 34);
            right -= 66 + 12;

            tbMaster.Bounds = new Rectangle(right - 114, 26, 114, 26);
            right -= 114 + 4;
            lblMasterVal.Bounds = new Rectangle(right - 44, 29, 44, 20);
        }

        private void PaintHeader(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var brush = new LinearGradientBrush(header.ClientRectangle,
                Color.FromArgb(10, 16, 44), Color.FromArgb(5, 9, 26), 0f))
                g.FillRectangle(brush, header.ClientRectangle);

            // Animated Nexux neon bottom accent line (Royal Blue -> Violet -> Magenta)
            using (var pen = new Pen(new LinearGradientBrush(
                new Point(0, 0), new Point(Math.Max(10, header.Width), 0),
                Theme.Accent, Theme.Pink), 1.5f))
                g.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);

            // Embedded high-res 3D SoundPro purple headphones logo on the left
            var logoBox = new Rectangle(16, 15, 46, 46);
            var logoImg = Theme.GetLogo();
            if (logoImg != null)
            {
                using (var path = Theme.Round(logoBox, 12))
                {
                    g.SetClip(path);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(logoImg, logoBox);
                    g.ResetClip();
                }
                Theme.DrawRound(g, logoBox, 12, Theme.WithAlpha(Theme.Purple, 190), 1.4f);
            }
            else
            {
                Theme.FillRoundGradient(g, logoBox, 12, Theme.Accent, Theme.Pink, 45f);
            }

            // Sleek Mirror-Reflected Wave Spectrum Visualizer in the center of the header!
            int vizX = 275;
            int vizRight = lblMasterVal != null ? lblMasterVal.Left - 18 : header.Width - 520;
            int vizW = vizRight - vizX;
            if (vizW > 90 && engine != null)
            {
                int bars = engine.Spectrum.Length;
                int barW = Math.Max(4, Math.Min(8, (vizW - (bars - 1) * 4) / bars));
                int totalW = bars * barW + (bars - 1) * 4;
                int startX = vizX + (vizW - totalW) / 2;
                int midY = 50;
                int maxH = 26;

                bool bassOn = cfg.HardBass != null && cfg.HardBass.Enabled;
                bool voiceOn = cfg.VoiceChanger != null && cfg.VoiceChanger.Enabled;

                for (int i = 0; i < bars; i++)
                {
                    float val = engine.Spectrum[i];
                    float idle = 0.10f + 0.06f * (float)Math.Sin(headerPhase * 1.3 + i * 0.48);
                    float h = Math.Max(3f, Math.Max(val, idle) * maxH);
                    int x = startX + i * (barW + 4);

                    Color c1 = bassOn ? Theme.Warn : Theme.Cyan;
                    Color c2 = voiceOn ? Theme.Pink : Theme.Purple;
                    Color barColor = Theme.Blend(c1, c2, i / (double)(bars - 1));

                    // Main rounded upper bar
                    var upper = new Rectangle(x, (int)(midY - h), barW, (int)h);
                    Theme.FillRound(g, upper, barW / 2, Theme.WithAlpha(barColor, val > 0.10f ? 240 : 120));

                    // Soft mirror reflection below baseline
                    var lower = new Rectangle(x, midY + 2, barW, Math.Max(2, (int)(h * 0.42f)));
                    Theme.FillRound(g, lower, barW / 2, Theme.WithAlpha(barColor, val > 0.10f ? 68 : 28));
                }

                // Active effect glass badges above visualizer
                int chipX = startX;
                if (bassOn)
                {
                    string txt = "HARD BASS +" + Math.Round(cfg.HardBass.BoostDb) + "dB";
                    DrawBadge(g, chipX, 6, txt, Theme.Warn, Color.FromArgb(12, 16, 22));
                    chipX += 116;
                }
                if (voiceOn)
                {
                    string txt = "ГОЛОС: " + cfg.VoiceChanger.Preset.ToUpperInvariant();
                    DrawBadge(g, chipX, 6, txt, Theme.Pink, Color.White);
                    chipX += 114;
                }
                if (cfg.CallMode)
                {
                    DrawBadge(g, chipX, 6, "ЗВОНОК", Theme.Ok, Color.FromArgb(10, 18, 14));
                }
            }
        }

        private static void DrawBadge(Graphics g, int x, int y, string text, Color bg, Color fg)
        {
            var sz = TextRenderer.MeasureText(text, Theme.Tiny);
            var r = new Rectangle(x, y, sz.Width + 10, 16);
            Theme.FillRound(g, r, 5, bg);
            TextRenderer.DrawText(g, text, Theme.Tiny, r, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        // ---------------- Sidebar with 4 Animated Tabs ----------------

        private void BuildSidebar()
        {
            tabBar = new AnimatedTabBar(new[] { "Микшер", "Бас", "Голос", "Бинды", "Звук" })
            {
                Bounds = new Rectangle(16, 14, 344, 36)
            };
            tabBar.TabChanged += SwitchSidebarTab;
            side.Controls.Add(tabBar);

            tabMixer = MakeTabPanel();
            tabHardBass = MakeTabPanel();
            tabVoice = MakeTabPanel();
            tabBinds = MakeTabPanel();
            tabDevices = MakeTabPanel();

            BuildMixerTab(tabMixer);
            BuildHardBassTab(tabHardBass);
            BuildVoiceTab(tabVoice);
            BuildBindsTab(tabBinds);
            BuildDevicesTab(tabDevices);

            side.Controls.AddRange(new Control[] { tabMixer, tabHardBass, tabVoice, tabBinds, tabDevices });
            SwitchSidebarTab(0);
        }

        private Panel MakeTabPanel()
        {
            return new Panel
            {
                Location = new Point(0, 58),
                Size = new Size(SidebarFullWidth, 620),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Theme.Panel,
                AutoScroll = true,
                Visible = false
            };
        }

        private void SwitchSidebarTab(int index)
        {
            tabMixer.Visible = index == 0;
            tabHardBass.Visible = index == 1;
            tabVoice.Visible = index == 2;
            tabBinds.Visible = index == 3;
            tabDevices.Visible = index == 4;
            if (index == 3) RebuildBindsList();
        }

        private void BuildMixerTab(Panel p)
        {
            int x = 16, w = 332, y = 4;

            // Nexux-style Glowing Radial Gauges row
            int gw = (w - 12) / 3;
            gaugeMaster = new RadialGauge { Title = "МАСТЕР", ValueText = "90%", ArcColor1 = Theme.Accent, ArcColor2 = Theme.Cyan, Bounds = new Rectangle(x, y, gw, 92) };
            gaugeBass = new RadialGauge { Title = "ХАРД БАС", ValueText = "OFF", ArcColor1 = Theme.Warn, ArcColor2 = Theme.Pink, Bounds = new Rectangle(x + gw + 6, y, gw, 92) };
            gaugeMic = new RadialGauge { Title = "МИКРОФОН", ValueText = "100%", ArcColor1 = Theme.Purple, ArcColor2 = Theme.Pink, Bounds = new Rectangle(x + (gw + 6) * 2, y, gw, 92) };
            p.Controls.AddRange(new Control[] { gaugeMaster, gaugeBass, gaugeMic });
            y += 102;

            AddLabel(p, "МИКШЕР ГРОМКОСТИ (LIVE VU)", x, y, w, Theme.Cyan); y += 20;

            y = AddMixerCard(p, "Мастер (Общая)", x, y, w, 150, Theme.Accent, Theme.Purple,
                out slMixMaster, out lblMixMaster, out btnMuteMaster, out vuMaster,
                v =>
                {
                    cfg.MasterVolume = v / 100.0;
                    tbMaster.SetValueSilent(v);
                    lblMasterVal.Text = v + "%";
                    SyncEngine();
                },
                () =>
                {
                    cfg.Mixer.MuteMaster = !cfg.Mixer.MuteMaster;
                    UpdateMuteBtn(btnMuteMaster, cfg.Mixer.MuteMaster);
                    SyncEngine(); cfg.Save();
                });

            y = AddMixerCard(p, "Звуки / Панель", x, y, w, 150, Theme.Accent, Theme.Ok,
                out slMixSounds, out lblMixSounds, out btnMuteSounds, out vuSounds,
                v => { cfg.Mixer.SoundsVolume = v / 100.0; SyncEngine(); },
                () =>
                {
                    cfg.Mixer.MuteSounds = !cfg.Mixer.MuteSounds;
                    UpdateMuteBtn(btnMuteSounds, cfg.Mixer.MuteSounds);
                    SyncEngine(); cfg.Save();
                });

            y = AddMixerCard(p, "Микрофон / Источник", x, y, w, 200, Theme.Pink, Theme.Purple,
                out slMixMic, out lblMixMic, out btnMuteMic, out vuMic,
                v => { cfg.MicVolume = v / 100.0; SyncEngine(); },
                () =>
                {
                    cfg.Mixer.MuteMic = !cfg.Mixer.MuteMic;
                    UpdateMuteBtn(btnMuteMic, cfg.Mixer.MuteMic);
                    SyncEngine(); cfg.Save();
                });

            y = AddMixerCard(p, "Мониторинг (Колонки)", x, y, w, 150, Theme.Warn, Theme.Accent,
                out slMixMon, out lblMixMon, out btnMuteMon, out vuMon,
                v => { cfg.Mixer.MonitorVolume = v / 100.0; SyncEngine(); },
                () =>
                {
                    cfg.Mixer.MuteMonitor = !cfg.Mixer.MuteMonitor;
                    UpdateMuteBtn(btnMuteMon, cfg.Mixer.MuteMonitor);
                    SyncEngine(); cfg.Save();
                });

            AddSep(p, x, y + 2, w); y += 14;

            AddLabel(p, "3-ПОЛОСНЫЙ ЭКВАЛАЙЗЕР", x, y, 200, Theme.Accent);
            var btnEqReset = new RoundButton { Text = "Сброс EQ", Subtle = true, Bounds = new Rectangle(x + w - 82, y - 6, 82, 24), Font = Theme.Tiny };
            btnEqReset.Click += (s, e) =>
            {
                cfg.Mixer.EqLowDb = 0; cfg.Mixer.EqMidDb = 0; cfg.Mixer.EqHighDb = 0;
                RefreshMixerUi(); SyncEngine(); cfg.Save();
            };
            p.Controls.Add(btnEqReset);
            y += 24;

            y = AddLabeledSlider(p, "Бас (Low)", x, y, w, -12, 12, Theme.Warn, Theme.Pink, out slEqLow, out lblEqLow, " dB",
                v => { cfg.Mixer.EqLowDb = v; SyncEngine(); });
            y = AddLabeledSlider(p, "Средние (Mid)", x, y, w, -12, 12, Theme.Accent, Theme.Purple, out slEqMid, out lblEqMid, " dB",
                v => { cfg.Mixer.EqMidDb = v; SyncEngine(); });
            y = AddLabeledSlider(p, "Высокие (High)", x, y, w, -12, 12, Theme.Ok, Theme.Accent, out slEqHigh, out lblEqHigh, " dB",
                v => { cfg.Mixer.EqHighDb = v; SyncEngine(); });
        }

        private int AddMixerCard(Panel parent, string title, int x, int y, int w, int maxPct, Color c1, Color c2,
            out Slider slider, out Label valLbl, out RoundButton muteBtn, out VuMeter vu,
            Action<int> onVal, Action onMute)
        {
            var card = new Panel { Bounds = new Rectangle(x, y, w, 80), BackColor = Color.Transparent };
            card.Paint += (s, e) => Theme.DrawGlassCard(e.Graphics, new Rectangle(0, 0, card.Width - 1, card.Height - 1), 12, Theme.Border);

            card.Controls.Add(new Label { Text = title, Font = Theme.Semi, ForeColor = Theme.Text, BackColor = Color.Transparent, Bounds = new Rectangle(10, 8, 175, 18) });

            var vl = new Label { Text = "100%", Font = Theme.Semi, ForeColor = c1, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleRight, Bounds = new Rectangle(w - 110, 8, 50, 18) };
            valLbl = vl;
            card.Controls.Add(vl);

            var mb = new RoundButton { Text = "M", Font = Theme.Tiny, Bounds = new Rectangle(w - 52, 6, 42, 22), CustomAccent = Theme.Danger, CustomAccent2 = Theme.Pink };
            mb.Click += (s, e) => onMute();
            muteBtn = mb;
            card.Controls.Add(mb);

            var sl = new Slider { Minimum = 0, Maximum = maxPct, Value = 100, Bounds = new Rectangle(8, 30, w - 16, 24), TrackColor1 = c1, TrackColor2 = c2 };
            sl.ValueChanged += (s, e) =>
            {
                if (loading) return;
                vl.Text = sl.Value + "%";
                onVal(sl.Value);
            };
            slider = sl;
            card.Controls.Add(sl);

            var vm = new VuMeter { Bounds = new Rectangle(10, 58, w - 20, 11) };
            vu = vm;
            card.Controls.Add(vm);

            parent.Controls.Add(card);
            return y + 86;
        }

        private static void UpdateMuteBtn(RoundButton btn, bool muted)
        {
            if (btn == null) return;
            btn.Active = muted;
            btn.Text = muted ? "MUTE" : "M";
            btn.Invalidate();
        }

        private void BuildHardBassTab(Panel p)
        {
            int x = 16, w = 326, y = 6;
            AddLabel(p, "ХАРД БАС (HARD BASS BOOSTER)", x, y, w, Theme.Warn); y += 24;

            swHardBass = new ToggleSwitch
            {
                Text = "Включить Hard Bass",
                Font = Theme.Semi,
                OnColor = Theme.Warn,
                OnColor2 = Theme.Pink,
                Bounds = new Rectangle(x, y, w, 28)
            };
            swHardBass.CheckedChanged += (s, e) =>
            {
                if (loading) return;
                cfg.HardBass.Enabled = swHardBass.Checked;
                if (cfg.HardBass.Enabled && cfg.HardBass.BoostDb < 1)
                {
                    cfg.HardBass.ApplyPreset("HardBass");
                    RefreshHardBassUi();
                }
                SyncEngine(); cfg.Save();
            };
            p.Controls.Add(swHardBass);
            y += 38;

            AddLabel(p, "КУДА ПРИМЕНЯТЬ БАС", x, y, w, Theme.Muted); y += 20;
            int tw = (w - 12) / 3;
            btnBassMaster = MakeChipBtn("Всё", x, y, tw, Theme.Warn, Theme.Pink, () => SetBassTarget("Master"));
            btnBassSounds = MakeChipBtn("Звуки", x + tw + 6, y, tw, Theme.Warn, Theme.Pink, () => SetBassTarget("SoundsOnly"));
            btnBassMic = MakeChipBtn("Микрофон", x + (tw + 6) * 2, y, tw, Theme.Warn, Theme.Pink, () => SetBassTarget("MicOnly"));
            p.Controls.AddRange(new Control[] { btnBassMaster, btnBassSounds, btnBassMic });
            y += 40;

            AddLabel(p, "ПРЕСЕТЫ ХАРД БАСА", x, y, w, Theme.Muted); y += 20;
            var presets = new[]
            {
                Tuple.Create("Off", "Выкл"),
                Tuple.Create("Light", "Лёгкий +6dB"),
                Tuple.Create("Club", "Клуб +12dB"),
                Tuple.Create("HardBass", "ХАРД БАС"),
                Tuple.Create("Nuclear", "ЯДЕРНЫЙ БАС")
            };
            int px = x, py = y;
            foreach (var pr in presets)
            {
                string key = pr.Item1;
                int bw = key == "Nuclear" ? 156 : (key == "Off" ? 80 : 108);
                if (px + bw > x + w) { px = x; py += 36; }
                var b = MakeChipBtn(pr.Item2, px, py, bw, key == "Nuclear" ? Theme.Danger : Theme.Warn, Theme.Pink, () =>
                {
                    cfg.HardBass.ApplyPreset(key);
                    RefreshHardBassUi();
                    SyncEngine(); cfg.Save();
                });
                b.Tag = key;
                bassPresetBtns.Add(b);
                p.Controls.Add(b);
                px += bw + 6;
            }
            y = py + 44;

            AddSep(p, x, y, w); y += 14;

            y = AddLabeledSlider(p, "Усиление баса (Boost)", x, y, w, 0, 24, Theme.Warn, Theme.Pink, out slBassBoost, out lblBassBoost, " dB",
                v => { cfg.HardBass.BoostDb = v; cfg.HardBass.Enabled = true; cfg.HardBass.Preset = "Custom"; RefreshHardBassHeader(); SyncEngine(); });
            y = AddLabeledSlider(p, "Саб-бас удар (58 Гц)", x, y, w, 0, 18, Theme.Warn, Theme.Danger, out slBassSub, out lblBassSub, " dB",
                v => { cfg.HardBass.SubPunchDb = v; cfg.HardBass.Enabled = true; cfg.HardBass.Preset = "Custom"; RefreshHardBassHeader(); SyncEngine(); });
            y = AddLabeledSlider(p, "Частота среза баса", x, y, w, 55, 180, Theme.Accent, Theme.Warn, out slBassFreq, out lblBassFreq, " Гц",
                v => { cfg.HardBass.FreqHz = v; cfg.HardBass.Preset = "Custom"; SyncEngine(); });
            y = AddLabeledSlider(p, "Перегруз / Драйв (Drive)", x, y, w, 0, 100, Theme.Pink, Theme.Danger, out slBassDrive, out lblBassDrive, "%",
                v => { cfg.HardBass.Drive = v / 100.0; cfg.HardBass.Enabled = true; cfg.HardBass.Preset = "Custom"; RefreshHardBassHeader(); SyncEngine(); });

            p.Controls.Add(new Label
            {
                Text = "Мягкий лимитер защищает драйвер WASAPI от треска даже на максимуме «ЯДЕРНЫЙ БАС».",
                Font = Theme.Tiny,
                ForeColor = Theme.Muted,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(x, y + 4, w, 34)
            });
        }

        private void SetBassTarget(string target)
        {
            cfg.HardBass.Target = target;
            RefreshHardBassHeader();
            SyncEngine();
            cfg.Save();
        }

        private void BuildVoiceTab(Panel p)
        {
            int x = 16, w = 326, y = 6;
            AddLabel(p, "ИЗМЕНЕНИЕ ГОЛОСА (VOICE CHANGER)", x, y, w, Theme.Pink); y += 24;

            swVoice = new ToggleSwitch
            {
                Text = "Включить изменение голоса",
                Font = Theme.Semi,
                OnColor = Theme.Pink,
                OnColor2 = Theme.Purple,
                Bounds = new Rectangle(x, y, w, 28)
            };
            swVoice.CheckedChanged += (s, e) =>
            {
                if (loading) return;
                cfg.VoiceChanger.Enabled = swVoice.Checked;
                if (cfg.VoiceChanger.Enabled && cfg.VoiceChanger.Preset == "Normal")
                {
                    cfg.VoiceChanger.ApplyPreset("Demon");
                    RefreshVoiceUi();
                }
                SyncEngine(); cfg.Save();
            };
            p.Controls.Add(swVoice);
            y += 32;

            swVoiceMon = new ToggleSwitch
            {
                Text = "Слышать свой голос (проверка в наушниках)",
                Font = Theme.Small,
                OnColor = Theme.Accent,
                OnColor2 = Theme.Purple,
                Bounds = new Rectangle(x, y, w, 26)
            };
            swVoiceMon.CheckedChanged += (s, e) =>
            {
                if (loading) return;
                cfg.VoiceChanger.MonitorSelf = swVoiceMon.Checked;
                SyncEngine(); cfg.Save();
                RebuildEngine();
            };
            p.Controls.Add(swVoiceMon);
            y += 36;

            AddLabel(p, "ПРЕСЕТЫ ГОЛОСА", x, y, w, Theme.Muted); y += 20;
            var presets = new[]
            {
                Tuple.Create("Normal", "Обычный"),
                Tuple.Create("Chipmunk", "Бурундук"),
                Tuple.Create("Demon", "Демон"),
                Tuple.Create("Robot", "Робот"),
                Tuple.Create("Radio", "Рация"),
                Tuple.Create("Cave", "Пещера"),
                Tuple.Create("Anonymous", "Анонимус")
            };
            int px = x, py = y;
            foreach (var pr in presets)
            {
                string key = pr.Item1;
                int bw = 104;
                if (px + bw > x + w) { px = x; py += 36; }
                var b = MakeChipBtn(pr.Item2, px, py, bw, Theme.Pink, Theme.Purple, () =>
                {
                    cfg.VoiceChanger.ApplyPreset(key);
                    RefreshVoiceUi();
                    SyncEngine(); cfg.Save();
                });
                b.Tag = key;
                voicePresetBtns.Add(b);
                p.Controls.Add(b);
                px += bw + 6;
            }
            y = py + 44;

            AddSep(p, x, y, w); y += 12;

            y = AddLabeledSlider(p, "Высота тона (Pitch)", x, y, w, -12, 12, Theme.Pink, Theme.Purple, out slVoicePitch, out lblVoicePitch, " ст.",
                v => { cfg.VoiceChanger.PitchSemitones = v; cfg.VoiceChanger.Enabled = true; cfg.VoiceChanger.Preset = "Custom"; RefreshVoiceHeader(); SyncEngine(); });
            y = AddLabeledSlider(p, "Частота робота (Ring Mod)", x, y, w, 0, 200, Theme.Accent, Theme.Pink, out slVoiceRobotFreq, out lblVoiceRobotFreq, " Гц",
                v => { cfg.VoiceChanger.RobotFreqHz = v; cfg.VoiceChanger.Enabled = true; cfg.VoiceChanger.Preset = "Custom"; RefreshVoiceHeader(); SyncEngine(); });
            y = AddLabeledSlider(p, "Сила робота", x, y, w, 0, 100, Theme.Accent, Theme.Purple, out slVoiceRobotMix, out lblVoiceRobotMix, "%",
                v => { cfg.VoiceChanger.RobotMix = v / 100.0; cfg.VoiceChanger.Enabled = true; cfg.VoiceChanger.Preset = "Custom"; RefreshVoiceHeader(); SyncEngine(); });
            y = AddLabeledSlider(p, "Эхо / Пещера", x, y, w, 0, 85, Theme.Purple, Theme.Accent, out slVoiceEchoMix, out lblVoiceEchoMix, "%",
                v => { cfg.VoiceChanger.EchoMix = v / 100.0; cfg.VoiceChanger.Enabled = true; cfg.VoiceChanger.Preset = "Custom"; RefreshVoiceHeader(); SyncEngine(); });
            y = AddLabeledSlider(p, "Задержка эха", x, y, w, 30, 450, Theme.Purple, Theme.Accent, out slVoiceEchoDelay, out lblVoiceEchoDelay, " мс",
                v => { cfg.VoiceChanger.EchoDelayMs = v; cfg.VoiceChanger.Preset = "Custom"; SyncEngine(); });
            y = AddLabeledSlider(p, "Искажение (Drive)", x, y, w, 0, 100, Theme.Warn, Theme.Pink, out slVoiceDist, out lblVoiceDist, "%",
                v => { cfg.VoiceChanger.Distortion = v / 100.0; cfg.VoiceChanger.Enabled = true; cfg.VoiceChanger.Preset = "Custom"; RefreshVoiceHeader(); SyncEngine(); });

            swVoiceRadio = new ToggleSwitch
            {
                Text = "Фильтр рации (300–2800 Гц)",
                Font = Theme.Small,
                OnColor = Theme.Warn,
                OnColor2 = Theme.Pink,
                Bounds = new Rectangle(x, y + 4, w, 26)
            };
            swVoiceRadio.CheckedChanged += (s, e) =>
            {
                if (loading) return;
                cfg.VoiceChanger.RadioBandpass = swVoiceRadio.Checked;
                cfg.VoiceChanger.Enabled = true;
                cfg.VoiceChanger.Preset = "Custom";
                RefreshVoiceHeader(); SyncEngine(); cfg.Save();
            };
            p.Controls.Add(swVoiceRadio);
        }

        private void BuildBindsTab(Panel p)
        {
            int x = 16, w = 332, y = 6;
            AddLabel(p, "РЕЖИМ ПЕРЕКЛЮЧЕНИЯ ЗВУКОВ", x, y, w, Theme.Cyan); y += 22;

            swExclusive = new ToggleSwitch
            {
                Text = "Один звук (новый выключает старый)",
                Font = Theme.Semi,
                OnColor = Theme.Accent,
                OnColor2 = Theme.Cyan,
                Bounds = new Rectangle(x, y, w, 26)
            };
            swExclusive.CheckedChanged += (s, e) =>
            {
                if (loading) return;
                cfg.ExclusivePlayback = swExclusive.Checked;
                cfg.Save();
            };
            p.Controls.Add(swExclusive);
            y += 36;

            AddSep(p, x, y, w); y += 14;
            AddLabel(p, "ГЛОБАЛЬНЫЕ БИНДЫ ЭФФЕКТОВ", x, y, w, Theme.Purple); y += 22;

            btnBindStop = new RoundButton { Text = "Стоп всё: Ctrl+Alt+X", Pill = true, Bounds = new Rectangle(x, y, w, 34), CustomAccent = Theme.Danger, CustomAccent2 = Theme.Pink };
            btnBindStop.Click += (s, e) => AssignGlobalBind("Стоп всё", cfg.StopHotkey, hk => cfg.StopHotkey = hk);
            p.Controls.Add(btnBindStop); y += 40;

            btnBindBass = new RoundButton { Text = "Hard Bass: Ctrl+Alt+B", Pill = true, Bounds = new Rectangle(x, y, w, 34), CustomAccent = Theme.Warn, CustomAccent2 = Theme.Pink };
            btnBindBass.Click += (s, e) => AssignGlobalBind("Hard Bass", cfg.HardBassHotkey, hk => cfg.HardBassHotkey = hk);
            p.Controls.Add(btnBindBass); y += 40;

            btnBindVoice = new RoundButton { Text = "Голос: Ctrl+Alt+V", Pill = true, Bounds = new Rectangle(x, y, w, 34), CustomAccent = Theme.Pink, CustomAccent2 = Theme.Purple };
            btnBindVoice.Click += (s, e) => AssignGlobalBind("Голос", cfg.VoiceHotkey, hk => cfg.VoiceHotkey = hk);
            p.Controls.Add(btnBindVoice); y += 40;

            btnBindMuteMic = new RoundButton { Text = "Микрофон MUTE: Ctrl+Alt+M", Pill = true, Bounds = new Rectangle(x, y, w, 34), CustomAccent = Theme.Accent, CustomAccent2 = Theme.Cyan };
            btnBindMuteMic.Click += (s, e) => AssignGlobalBind("Микрофон MUTE", cfg.MuteMicHotkey, hk => cfg.MuteMicHotkey = hk);
            p.Controls.Add(btnBindMuteMic); y += 44;

            AddSep(p, x, y, w); y += 14;
            AddLabel(p, "БИНДЫ НА ЗВУКИ (кликни чтобы задать)", x, y, w, Theme.Cyan); y += 22;

            bindsSoundList = new Panel
            {
                Location = new Point(x, y),
                Size = new Size(w, 260),
                BackColor = Color.Transparent
            };
            p.Controls.Add(bindsSoundList);
        }

        private void RebuildBindsList()
        {
            if (bindsSoundList == null) return;
            bindsSoundList.SuspendLayout();
            foreach (Control c in bindsSoundList.Controls) c.Dispose();
            bindsSoundList.Controls.Clear();

            int y = 0;
            int w = bindsSoundList.Width;
            foreach (var item in cfg.Sounds)
            {
                var captured = item;
                var row = new Panel { Bounds = new Rectangle(0, y, w, 34), BackColor = Theme.Card };
                row.Paint += (s, e) => Theme.DrawRound(e.Graphics, new Rectangle(0, 0, row.Width - 1, row.Height - 1), 9, Theme.Border);

                row.Controls.Add(new Label
                {
                    Text = captured.Name,
                    Font = Theme.Small,
                    ForeColor = Theme.Text,
                    BackColor = Color.Transparent,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Bounds = new Rectangle(10, 0, w - 122, 34)
                });

                string hkText = string.IsNullOrEmpty(captured.Hotkey) ? "+ бинд" : Hotkey.Display(captured.Hotkey);
                var btn = new RoundButton
                {
                    Text = hkText,
                    Font = Theme.Tiny,
                    Pill = true,
                    Active = !string.IsNullOrEmpty(captured.Hotkey),
                    Bounds = new Rectangle(w - 108, 4, 102, 26),
                    CustomAccent = Theme.Accent,
                    CustomAccent2 = Theme.Purple
                };
                btn.Click += (s, e) => { AssignHotkey(captured); RebuildBindsList(); };
                row.Controls.Add(btn);

                bindsSoundList.Controls.Add(row);
                y += 40;
            }

            if (cfg.Sounds.Count == 0)
            {
                bindsSoundList.Controls.Add(new Label
                {
                    Text = "Добавь звуки, чтобы назначить на них бинды.",
                    Font = Theme.Small,
                    ForeColor = Theme.Muted,
                    BackColor = Color.Transparent,
                    Bounds = new Rectangle(0, 4, w, 24)
                });
                y = 32;
            }

            bindsSoundList.Height = Math.Max(40, y + 10);
            bindsSoundList.ResumeLayout();
        }

        private void AssignGlobalBind(string label, string current, Action<string> setter)
        {
            using (var dlg = new HotkeyDialog(current))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                var newKey = dlg.Result ?? "";
                if (newKey.Length > 0)
                    foreach (var s in cfg.Sounds)
                        if (string.Equals(s.Hotkey, newKey, StringComparison.OrdinalIgnoreCase)) s.Hotkey = "";
                setter(newKey);
                cfg.Save();
                UpdateStopHotkeyText();
                RegisterHotkeys();
                RebuildTiles();
                RebuildBindsList();
                SetStatus("Бинд «" + label + "»: " + (string.IsNullOrEmpty(newKey) ? "убран" : Hotkey.Display(newKey)), true);
            }
        }

        private void BuildDevicesTab(Panel p)
        {
            int x = 16, w = 326, y = 6;
            AddLabel(p, "КУДА ИГРАТЬ", x, y, w, Theme.Accent); y += 20;
            cbOut = new DevicePicker { Bounds = new Rectangle(x, y, w, 34) };
            p.Controls.Add(cbOut); y += 42;

            chkCall = new ToggleSwitch { Text = "Отправлять звук и голос в звонок", OnColor = Theme.Ok, OnColor2 = Theme.Accent, Bounds = new Rectangle(x, y, w, 26) };
            p.Controls.Add(chkCall); y += 28;

            lblCallHint = new Label
            {
                Text = "Нужен VB-CABLE. В Discord выберите микрофон CABLE Output.",
                Font = Theme.Tiny,
                ForeColor = Theme.Muted,
                BackColor = Color.Transparent,
                Bounds = new Rectangle(x, y, w, 30)
            };
            p.Controls.Add(lblCallHint); y += 34;

            AddSep(p, x, y, w); y += 14;

            AddLabel(p, "МИКРОФОН / ИСТОЧНИК", x, y, w, Theme.Muted); y += 20;
            cbMic = new DevicePicker { Bounds = new Rectangle(x, y, w, 34) };
            p.Controls.Add(cbMic); y += 42;

            chkMic = new ToggleSwitch { Text = "Смешивать источник со звуками", OnColor = Theme.Pink, OnColor2 = Theme.Purple, Bounds = new Rectangle(x, y, w, 26) };
            p.Controls.Add(chkMic); y += 34;

            AddSep(p, x, y, w); y += 14;

            AddLabel(p, "МОНИТОРИНГ (ДЛЯ СЕБЯ)", x, y, w, Theme.Muted); y += 20;
            chkMon = new ToggleSwitch { Text = "Слышать звуки в колонках", OnColor = Theme.Accent, OnColor2 = Theme.Purple, Bounds = new Rectangle(x, y, w, 26) };
            p.Controls.Add(chkMon); y += 30;

            cbMon = new DevicePicker { Bounds = new Rectangle(x, y, w, 34) };
            p.Controls.Add(cbMon); y += 44;

            AddSep(p, x, y, w); y += 14;

            AddLabel(p, "ОСТАНОВИТЬ ВСЁ (ГЛОБАЛЬНО)", x, y, w, Theme.Muted); y += 20;
            btnStopHotkey = new RoundButton { Text = "Стоп: Ctrl+Alt+X", Bounds = new Rectangle(x, y, w, 34) };
            btnStopHotkey.Click += (s, e) => AssignStopHotkey();
            p.Controls.Add(btnStopHotkey); y += 44;

            btnResetDefaults = new RoundButton { Text = "Сброс настроек по умолчанию", Bounds = new Rectangle(x, y, w, 34) };
            btnResetDefaults.Click += (s, e) => ResetAllSettings();
            p.Controls.Add(btnResetDefaults);
        }

        private static void AddLabel(Panel p, string text, int x, int y, int w, Color color)
        {
            p.Controls.Add(new Label { Text = text, Font = Theme.Tiny, ForeColor = color, BackColor = Color.Transparent, Bounds = new Rectangle(x, y, w, 16) });
        }

        private static void AddSep(Panel p, int x, int y, int w)
        {
            p.Controls.Add(new Panel { BackColor = Theme.Border, Bounds = new Rectangle(x, y, w, 1) });
        }

        private static RoundButton MakeChipBtn(string text, int x, int y, int w, Color c1, Color c2, Action onClick)
        {
            var b = new RoundButton
            {
                Text = text,
                Font = Theme.Small,
                Bounds = new Rectangle(x, y, w, 30),
                CustomAccent = c1,
                CustomAccent2 = c2
            };
            b.Click += (s, e) => onClick();
            return b;
        }

        private int AddLabeledSlider(Panel p, string title, int x, int y, int w, int min, int max, Color c1, Color c2,
            out Slider slider, out Label valLbl, string suffix, Action<int> onChanged)
        {
            p.Controls.Add(new Label { Text = title, Font = Theme.Small, ForeColor = Theme.Muted, BackColor = Color.Transparent, Bounds = new Rectangle(x, y, w - 70, 18) });
            var vl = new Label { Text = "0" + suffix, Font = Theme.Semi, ForeColor = c1, BackColor = Color.Transparent, TextAlign = ContentAlignment.MiddleRight, Bounds = new Rectangle(x + w - 70, y, 70, 18) };
            valLbl = vl;
            p.Controls.Add(vl);

            var sl = new Slider { Minimum = min, Maximum = max, Value = Math.Max(min, Math.Min(max, 0)), Bounds = new Rectangle(x, y + 18, w, 24), TrackColor1 = c1, TrackColor2 = c2 };
            sl.ValueChanged += (s, e) =>
            {
                if (loading) return;
                vl.Text = sl.Value + suffix;
                onChanged(sl.Value);
                cfg.Save();
            };
            slider = sl;
            p.Controls.Add(sl);
            return y + 48;
        }

        private void PaintStatus(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var brush = new SolidBrush(statusOk ? Theme.Ok : Theme.Warn))
                g.FillEllipse(brush, 20, statusBar.Height / 2 - 4, 8, 8);

            TextRenderer.DrawText(g, statusMessage, Theme.Small,
                new Rectangle(36, 0, Math.Max(0, statusBar.Width - 260), statusBar.Height),
                statusOk ? Theme.Muted : Theme.Warn,
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

            TextRenderer.DrawText(g, "Звуков: " + cfg.Sounds.Count, Theme.Small,
                new Rectangle(statusBar.Width - 220, 0, 200, statusBar.Height), Theme.Muted,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        private void SetStatus(string message, bool ok)
        {
            statusMessage = message;
            statusOk = ok;
            if (statusBar != null) statusBar.Invalidate();

            // Show floating glass toast notification for user-facing actions
            if (!string.IsNullOrEmpty(message) && !message.StartsWith("Вывод:"))
            {
                toastText = message;
                toastColor = ok ? Theme.Cyan : Theme.Warn;
                toastHold = 78;
            }
        }

        private void SyncEngine()
        {
            if (engine != null) engine.SyncSettings(cfg);
            UpdateGauges();
            if (header != null) header.Invalidate();
        }

        private void UpdateGauges()
        {
            if (gaugeMaster != null)
            {
                int mp = (int)Math.Round(cfg.MasterVolume * 100);
                gaugeMaster.SetProgress(cfg.Mixer.MuteMaster ? 0f : (float)(cfg.MasterVolume / 1.5), cfg.Mixer.MuteMaster ? "MUTE" : mp + "%");
            }
            if (gaugeBass != null)
            {
                float bp = cfg.HardBass.Enabled ? (float)(cfg.HardBass.BoostDb / 24.0) : 0f;
                gaugeBass.SetProgress(bp, cfg.HardBass.Enabled ? ("+" + Math.Round(cfg.HardBass.BoostDb) + "dB") : "OFF");
            }
            if (gaugeMic != null)
            {
                int micp = (int)Math.Round(cfg.MicVolume * 100);
                gaugeMic.SetProgress(cfg.Mixer.MuteMic ? 0f : (float)(cfg.MicVolume / 2.0), cfg.Mixer.MuteMic ? "MUTE" : micp + "%");
            }
        }

        // ---------------- Devices & Call Mode ----------------

        private sealed class DeviceItem
        {
            public MMDevice Device { get; private set; }
            public bool IsSystemAudio { get; private set; }
            public DeviceItem(MMDevice device) { Device = device; }
            private DeviceItem() { IsSystemAudio = true; }
            public static DeviceItem SystemAudio() { return new DeviceItem(); }
            public override string ToString()
            {
                if (IsSystemAudio) return "Системный звук (WASAPI loopback)";
                return Device != null ? Device.FriendlyName : "—";
            }
        }

        private void PopulateDevices()
        {
            loading = true;
            try
            {
                cbOut.Items.Clear(); cbMon.Items.Clear(); cbMic.Items.Clear();
                foreach (var d in devices.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                {
                    var item = new DeviceItem(d);
                    cbOut.Items.Add(item);
                    cbMon.Items.Add(item);
                }
                foreach (var d in devices.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
                    cbMic.Items.Add(new DeviceItem(d));
                cbMic.Items.Add(DeviceItem.SystemAudio());

                var defOut = GetDefaultDevice(DataFlow.Render);
                var defMic = GetPreferredCaptureDevice();

                SelectSaved(cbOut, cfg.OutputDeviceName, cfg.OutputDeviceId);
                SelectSaved(cbMon, cfg.MonitorDeviceName, null);
                SelectSaved(cbMic, cfg.MicDeviceName, null);

                var savedMic = cbMic.SelectedItem as DeviceItem;
                if (savedMic == null || (savedMic.Device != null && !LooksLikeRealMicrophone(savedMic.Device)))
                {
                    if (defMic != null)
                    {
                        int idx = IndexOfDevice(cbMic, defMic.ID);
                        if (idx >= 0) cbMic.SelectedIndex = idx;
                        cfg.MicDeviceName = defMic.FriendlyName;
                    }
                }

                if (cbOut.Items.Count > 0)
                {
                    if (cbOut.SelectedIndex < 0) cbOut.SelectedIndex = IndexOfDevice(cbOut, defOut != null ? defOut.ID : null);
                    if (cbOut.SelectedIndex < 0) cbOut.SelectedIndex = 0;
                    if (cbMon.SelectedIndex < 0) cbMon.SelectedIndex = cbOut.SelectedIndex;
                }
                if (cbMic.Items.Count > 0 && cbMic.SelectedIndex < 0)
                {
                    if (defMic != null) cbMic.SelectedIndex = IndexOfDevice(cbMic, defMic.ID);
                    if (cbMic.SelectedIndex < 0) cbMic.SelectedIndex = 0;
                }
            }
            catch (Exception ex) { SetStatus("Ошибка устройств: " + ex.Message, false); }
            finally { loading = false; }
        }

        private static void SelectSaved(DevicePicker cb, string name, string id)
        {
            for (int i = 0; i < cb.Items.Count; i++)
            {
                var item = (DeviceItem)cb.Items[i];
                if (!string.IsNullOrEmpty(name) && item.IsSystemAudio && item.ToString() == name) { cb.SelectedIndex = i; return; }
                if (item.Device == null) continue;
                if (!string.IsNullOrEmpty(id) && item.Device.ID == id) { cb.SelectedIndex = i; return; }
                if (!string.IsNullOrEmpty(name) && item.Device.FriendlyName == name) { cb.SelectedIndex = i; return; }
            }
        }

        private static int IndexOfDevice(DevicePicker cb, string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < cb.Items.Count; i++)
            {
                var item = (DeviceItem)cb.Items[i];
                if (item.Device != null && item.Device.ID == id) return i;
            }
            return -1;
        }

        private MMDevice GetDefaultDevice(DataFlow flow)
        {
            Role first = flow == DataFlow.Capture ? Role.Communications : Role.Multimedia;
            Role second = flow == DataFlow.Capture ? Role.Multimedia : Role.Communications;
            try { return devices.GetDefaultAudioEndpoint(flow, first); }
            catch
            {
                try { return devices.GetDefaultAudioEndpoint(flow, second); }
                catch { return null; }
            }
        }

        private MMDevice GetPreferredCaptureDevice()
        {
            var def = GetDefaultDevice(DataFlow.Capture);
            if (def != null && LooksLikeRealMicrophone(def)) return def;
            MMDevice fb = null;
            try
            {
                foreach (var d in devices.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
                {
                    if (fb == null) fb = d;
                    if (LooksLikeRealMicrophone(d)) return d;
                }
            }
            catch { }
            return def ?? fb;
        }

        private static bool LooksLikeRealMicrophone(MMDevice d)
        {
            if (d == null) return false;
            var n = (d.FriendlyName ?? "").ToLowerInvariant();
            return n.Contains("microphone") || n.Contains("микрофон") || n.Contains("headset") || n.Contains("гарнитур");
        }

        private static bool LooksLikeVirtualCable(MMDevice d)
        {
            if (d == null) return false;
            var n = (d.FriendlyName ?? "").ToLowerInvariant();
            return n.Contains("cable") || n.Contains("vb-audio") || n.Contains("virtual") || n.Contains("voicemeeter");
        }

        private MMDevice FindCableInput()
        {
            try
            {
                foreach (var d in devices.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                {
                    var n = (d.FriendlyName ?? "").ToLowerInvariant();
                    if ((n.Contains("cable") || n.Contains("vb-audio") || n.Contains("virtual")) && n.Contains("input") && !n.Contains("16ch"))
                        return d;
                }
            }
            catch { }
            return null;
        }

        private MMDevice FindCableOutput()
        {
            try
            {
                foreach (var d in devices.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
                {
                    var n = (d.FriendlyName ?? "").ToLowerInvariant();
                    if (n.Contains("cable") && n.Contains("output")) return d;
                }
            }
            catch { }
            return null;
        }

        private MMDevice FindCallMonitor(MMDevice cableInput)
        {
            var def = GetDefaultDevice(DataFlow.Render);
            if (def != null && def.ID != cableInput.ID && !LooksLikeVirtualCable(def)) return def;
            MMDevice fb = null;
            try
            {
                foreach (var d in devices.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                {
                    if (d.ID == cableInput.ID || LooksLikeVirtualCable(d)) continue;
                    if (fb == null) fb = d;
                    var n = (d.FriendlyName ?? "").ToLowerInvariant();
                    if (n.Contains("speakers") || n.Contains("headphones") || n.Contains("наушник") || n.Contains("колонк")) return d;
                }
            }
            catch { }
            return fb;
        }

        private void ConfigureCallModeOnStartup()
        {
            var cableIn = FindCableInput();
            var cableOut = FindCableOutput();
            if (cableIn == null || cableOut == null || cfg.CallModeDisabled)
            {
                cfg.CallMode = false;
                UpdateCallHint(false);
                return;
            }
            var defCap = GetDefaultDevice(DataFlow.Capture);
            if (cfg.CallMode || (defCap != null && defCap.ID == cableOut.ID))
                EnableCallMode(false, false);
            else
                UpdateCallHint(false);
        }

        private void EnableCallMode(bool userInitiated, bool rebuild)
        {
            var cableIn = FindCableInput();
            var cableOut = FindCableOutput();
            if (cableIn == null || cableOut == null)
            {
                cfg.CallMode = false;
                cfg.CallModeDisabled = userInitiated;
                UpdateCallHint(false);
                cfg.Save();
                if (userInitiated)
                    MessageBox.Show(this, "Виртуальный кабель VB-CABLE не найден.\nУстановите VB-CABLE, чтобы отправлять звук и голос в Discord/звонок.", "Режим звонка", MessageBoxButtons.OK, MessageBoxIcon.Information);
                if (rebuild) RebuildEngine();
                return;
            }

            bool prev = loading; loading = true;
            try
            {
                SelectDeviceSilently(cbOut, cableIn);
                cfg.OutputDeviceName = cableIn.FriendlyName;
                cfg.OutputDeviceId = cableIn.ID;

                var mon = FindCallMonitor(cableIn);
                if (mon != null) { SelectDeviceSilently(cbMon, mon); cfg.MonitorDeviceName = mon.FriendlyName; }
                cfg.MonitorEnabled = mon != null;
                chkMon.SetCheckedSilent(mon != null);

                var mic = GetPreferredCaptureDevice();
                if (mic != null && LooksLikeVirtualCable(mic)) mic = null;
                if (mic != null)
                {
                    SelectDeviceSilently(cbMic, mic);
                    cfg.MicDeviceName = mic.FriendlyName;
                    cfg.MicPassthrough = true;
                    chkMic.SetCheckedSilent(true);
                }
                cfg.CallMode = true;
                cfg.CallModeDisabled = false;
                chkCall.SetCheckedSilent(true);
            }
            finally { loading = prev; }
            UpdateCallHint(true);
            cfg.Save();
            if (rebuild) RebuildEngine();
        }

        private void DisableCallMode(bool userInitiated, bool rebuild)
        {
            bool prev = loading; loading = true;
            try
            {
                cfg.CallMode = false;
                if (userInitiated) cfg.CallModeDisabled = true;
                var def = GetDefaultDevice(DataFlow.Render);
                if (def != null)
                {
                    SelectDeviceSilently(cbOut, def);
                    cfg.OutputDeviceName = def.FriendlyName;
                    cfg.OutputDeviceId = def.ID;
                }
                cfg.MonitorEnabled = false; chkMon.SetCheckedSilent(false);
                cfg.MicPassthrough = false; chkMic.SetCheckedSilent(false);
                chkCall.SetCheckedSilent(false);
            }
            finally { loading = prev; }
            UpdateCallHint(false);
            cfg.Save();
            if (rebuild) RebuildEngine();
        }

        private void SelectDeviceSilently(DevicePicker cb, MMDevice dev)
        {
            if (dev == null) return;
            int idx = IndexOfDevice(cb, dev.ID);
            if (idx >= 0) cb.SelectedIndex = idx;
        }

        private void UpdateCallHint(bool on)
        {
            if (lblCallHint != null)
            {
                lblCallHint.Text = on
                    ? "Звук и голос -> CABLE Input. В Discord: микрофон CABLE Output."
                    : "Звук только у вас. Включите для звонка (нужен VB-CABLE).";
                lblCallHint.ForeColor = on ? Theme.Ok : Theme.Muted;
            }
            if (chkCall != null) chkCall.SetCheckedSilent(on);
        }

        private void EnsureMonitorDevice()
        {
            var outItem = cbOut.SelectedItem as DeviceItem;
            var cur = cbMon.SelectedItem as DeviceItem;
            if (cur != null && cur.Device != null && (outItem == null || cur.Device.ID != outItem.Device.ID)) return;
            var mon = outItem != null && outItem.Device != null ? FindCallMonitor(outItem.Device) : null;
            if (mon != null)
            {
                bool old = loading; loading = true;
                SelectDeviceSilently(cbMon, mon);
                cfg.MonitorDeviceName = mon.FriendlyName;
                loading = old;
            }
        }

        // ---------------- Bind & Refresh Settings ----------------

        private void ApplySettings()
        {
            RefreshAllControls();
            UpdateStopHotkeyText();

            cbOut.SelectedIndexChanged += (s, e) =>
            {
                if (loading) return;
                cfg.OutputDeviceName = CurrentName(cbOut);
                cfg.OutputDeviceId = CurrentId(cbOut);
                if (cfg.CallMode) { cfg.CallMode = false; cfg.CallModeDisabled = true; UpdateCallHint(false); }
                cfg.Save(); RebuildEngine();
            };
            cbMon.SelectedIndexChanged += (s, e) => { if (loading) return; cfg.MonitorDeviceName = CurrentName(cbMon); cfg.Save(); RebuildEngine(); };
            cbMic.SelectedIndexChanged += (s, e) => { if (loading) return; cfg.MicDeviceName = CurrentName(cbMic); cfg.Save(); RebuildEngine(); };
            chkMic.CheckedChanged += (s, e) => { if (loading) return; cfg.MicPassthrough = chkMic.Checked; cfg.Save(); RebuildEngine(); };
            chkMon.CheckedChanged += (s, e) =>
            {
                if (loading) return;
                cfg.MonitorEnabled = chkMon.Checked;
                if (chkMon.Checked) EnsureMonitorDevice();
                cfg.Save(); RebuildEngine();
            };
            chkCall.CheckedChanged += (s, e) =>
            {
                if (loading) return;
                if (chkCall.Checked) EnableCallMode(true, true);
                else DisableCallMode(true, true);
            };
        }

        private void RefreshAllControls()
        {
            bool old = loading; loading = true;
            try
            {
                chkMic.SetCheckedSilent(cfg.MicPassthrough);
                chkMon.SetCheckedSilent(cfg.MonitorEnabled);
                chkCall.SetCheckedSilent(cfg.CallMode);
                if (swExclusive != null) swExclusive.SetCheckedSilent(cfg.ExclusivePlayback);

                int mPct = (int)Math.Round(cfg.MasterVolume * 100);
                tbMaster.SetValueSilent(mPct);
                lblMasterVal.Text = mPct + "%";

                RefreshMixerUi();
                RefreshHardBassUi();
                RefreshVoiceUi();
                UpdateGauges();
            }
            finally { loading = old; }
        }

        private void RefreshMixerUi()
        {
            bool old = loading; loading = true;
            try
            {
                int mPct = (int)Math.Round(cfg.MasterVolume * 100);
                int sPct = (int)Math.Round(cfg.Mixer.SoundsVolume * 100);
                int micPct = (int)Math.Round(cfg.MicVolume * 100);
                int monPct = (int)Math.Round(cfg.Mixer.MonitorVolume * 100);

                slMixMaster.SetValueSilent(mPct); lblMixMaster.Text = mPct + "%";
                slMixSounds.SetValueSilent(sPct); lblMixSounds.Text = sPct + "%";
                slMixMic.SetValueSilent(micPct); lblMixMic.Text = micPct + "%";
                slMixMon.SetValueSilent(monPct); lblMixMon.Text = monPct + "%";

                UpdateMuteBtn(btnMuteMaster, cfg.Mixer.MuteMaster);
                UpdateMuteBtn(btnMuteSounds, cfg.Mixer.MuteSounds);
                UpdateMuteBtn(btnMuteMic, cfg.Mixer.MuteMic);
                UpdateMuteBtn(btnMuteMon, cfg.Mixer.MuteMonitor);

                slEqLow.SetValueSilent((int)Math.Round(cfg.Mixer.EqLowDb)); lblEqLow.Text = (int)Math.Round(cfg.Mixer.EqLowDb) + " dB";
                slEqMid.SetValueSilent((int)Math.Round(cfg.Mixer.EqMidDb)); lblEqMid.Text = (int)Math.Round(cfg.Mixer.EqMidDb) + " dB";
                slEqHigh.SetValueSilent((int)Math.Round(cfg.Mixer.EqHighDb)); lblEqHigh.Text = (int)Math.Round(cfg.Mixer.EqHighDb) + " dB";
            }
            finally { loading = old; }
        }

        private void RefreshHardBassUi()
        {
            bool old = loading; loading = true;
            try
            {
                slBassBoost.SetValueSilent((int)Math.Round(cfg.HardBass.BoostDb)); lblBassBoost.Text = (int)Math.Round(cfg.HardBass.BoostDb) + " dB";
                slBassSub.SetValueSilent((int)Math.Round(cfg.HardBass.SubPunchDb)); lblBassSub.Text = (int)Math.Round(cfg.HardBass.SubPunchDb) + " dB";
                slBassFreq.SetValueSilent((int)Math.Round(cfg.HardBass.FreqHz)); lblBassFreq.Text = (int)Math.Round(cfg.HardBass.FreqHz) + " Гц";
                int drv = (int)Math.Round(cfg.HardBass.Drive * 100);
                slBassDrive.SetValueSilent(drv); lblBassDrive.Text = drv + "%";
                RefreshHardBassHeader();
            }
            finally { loading = old; }
        }

        private void RefreshHardBassHeader()
        {
            swHardBass.SetCheckedSilent(cfg.HardBass.Enabled);
            btnBassMaster.Active = cfg.HardBass.Target == "Master"; btnBassMaster.Invalidate();
            btnBassSounds.Active = cfg.HardBass.Target == "SoundsOnly"; btnBassSounds.Invalidate();
            btnBassMic.Active = cfg.HardBass.Target == "MicOnly"; btnBassMic.Invalidate();
            foreach (var b in bassPresetBtns)
            {
                string key = b.Tag as string;
                b.Active = cfg.HardBass.Preset == key && (key == "Off" || cfg.HardBass.Enabled);
                b.Invalidate();
            }
        }

        private void RefreshVoiceUi()
        {
            bool old = loading; loading = true;
            try
            {
                swVoiceMon.SetCheckedSilent(cfg.VoiceChanger.MonitorSelf);
                swVoiceRadio.SetCheckedSilent(cfg.VoiceChanger.RadioBandpass);
                int p = (int)Math.Round(cfg.VoiceChanger.PitchSemitones);
                slVoicePitch.SetValueSilent(p); lblVoicePitch.Text = p + " ст.";
                int rf = (int)Math.Round(cfg.VoiceChanger.RobotFreqHz);
                slVoiceRobotFreq.SetValueSilent(rf); lblVoiceRobotFreq.Text = rf + " Гц";
                int rm = (int)Math.Round(cfg.VoiceChanger.RobotMix * 100);
                slVoiceRobotMix.SetValueSilent(rm); lblVoiceRobotMix.Text = rm + "%";
                int em = (int)Math.Round(cfg.VoiceChanger.EchoMix * 100);
                slVoiceEchoMix.SetValueSilent(em); lblVoiceEchoMix.Text = em + "%";
                int ed = (int)Math.Round(cfg.VoiceChanger.EchoDelayMs);
                slVoiceEchoDelay.SetValueSilent(ed); lblVoiceEchoDelay.Text = ed + " мс";
                int ds = (int)Math.Round(cfg.VoiceChanger.Distortion * 100);
                slVoiceDist.SetValueSilent(ds); lblVoiceDist.Text = ds + "%";
                RefreshVoiceHeader();
            }
            finally { loading = old; }
        }

        private void RefreshVoiceHeader()
        {
            swVoice.SetCheckedSilent(cfg.VoiceChanger.Enabled);
            foreach (var b in voicePresetBtns)
            {
                string key = b.Tag as string;
                b.Active = cfg.VoiceChanger.Preset == key && (key == "Normal" || cfg.VoiceChanger.Enabled);
                b.Invalidate();
            }
        }

        private static string CurrentName(DevicePicker cb)
        {
            var item = cb.SelectedItem as DeviceItem;
            if (item == null) return "";
            if (item.IsSystemAudio) return item.ToString();
            return item.Device != null ? item.Device.FriendlyName : "";
        }

        private static string CurrentId(DevicePicker cb)
        {
            var item = cb.SelectedItem as DeviceItem;
            return item != null && item.Device != null ? item.Device.ID : "";
        }

        private void RebuildEngine() { RebuildEngine(true); }

        private void RebuildEngine(bool allowFallback)
        {
            if (loading) return;
            var prev = cbOut.SelectedItem as DeviceItem;
            try
            {
                if (engine != null) { engine.Dispose(); engine = null; }
                var outItem = cbOut.SelectedItem as DeviceItem;
                if (outItem == null || outItem.Device == null) { SetStatus("Нет устройств вывода", false); return; }

                if (chkMon.Checked) EnsureMonitorDevice();
                var monItem = chkMon.Checked ? cbMon.SelectedItem as DeviceItem : null;
                var micItem = (chkMic.Checked || cfg.VoiceChanger.MonitorSelf) ? cbMic.SelectedItem as DeviceItem : null;
                bool sysAudio = micItem != null && micItem.IsSystemAudio;
                MMDevice micDev = micItem != null && !micItem.IsSystemAudio ? micItem.Device : null;
                MMDevice loopback = sysAudio ? GetDefaultDevice(DataFlow.Render) : null;

                engine = new AudioEngine();
                engine.SyncSettings(cfg);
                engine.Status += msg =>
                {
                    try { if (IsHandleCreated) BeginInvoke(new Action(() => SetStatus(msg, false))); }
                    catch { }
                };
                engine.Start(outItem.Device, monItem != null ? monItem.Device : null, micDev, chkMic.Checked, sysAudio, loopback);

                string extra = "";
                if (engine.SystemAudioActive) extra = " · системный звук";
                else if (engine.MicActive && micDev != null) extra = " · микрофон: " + micDev.FriendlyName;
                SetStatus("Вывод: " + outItem.Device.FriendlyName + extra, true);
            }
            catch (Exception ex)
            {
                if (engine != null) { try { engine.Dispose(); } catch { } engine = null; }
                if (allowFallback)
                {
                    var def = GetDefaultDevice(DataFlow.Render);
                    if (def != null && (prev == null || prev.Device == null || prev.Device.ID != def.ID))
                    {
                        bool old = loading; loading = true;
                        SelectDeviceSilently(cbOut, def);
                        cfg.OutputDeviceName = def.FriendlyName; cfg.OutputDeviceId = def.ID;
                        loading = old;
                        RebuildEngine(false);
                        return;
                    }
                }
                SetStatus("Ошибка аудио: " + ex.Message, false);
            }
        }

        // ---------------- Sounds & Hotkeys ----------------

        private void RebuildTiles()
        {
            flow.SuspendLayout();
            foreach (var t in tiles) t.Dispose();
            tiles.Clear();
            flow.Controls.Clear();

            foreach (var item in cfg.Sounds)
            {
                var tile = new SoundTile(item);
                tile.PlayRequested += t => PlaySound(t.Item);
                tile.MenuRequested += ShowTileMenu;
                tile.HotkeyRequested += t => { AssignHotkey(t.Item); RebuildBindsList(); };
                tile.LoopRequested += t =>
                {
                    t.Item.Loop = !t.Item.Loop;
                    cfg.Save();
                    t.Invalidate();
                    SetStatus((t.Item.Loop ? "Повтор включён: " : "Повтор выключен: ") + t.Item.Name, true);
                };
                tiles.Add(tile);
                flow.Controls.Add(tile);
            }

            var add = new AddTile();
            add.Click += (s, e) => AddSounds();
            flow.Controls.Add(add);

            flow.ResumeLayout();
            if (statusBar != null) statusBar.Invalidate();
        }

        private void AddSounds()
        {
            using (var dlg = new OpenFileDialog
            {
                Multiselect = true,
                Filter = "Аудио|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.wma;*.aif;*.aiff;*.ogg|Все файлы|*.*",
                Title = "Добавить звуки"
            })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK) AddFiles(dlg.FileNames);
            }
        }

        private void OpenMyInstants()
        {
            using (var dlg = new MyInstantsDialog(
                (savedPath, title) => AddSingleFileWithTitle(savedPath, title),
                previewPath => PreviewFile(previewPath)))
            {
                dlg.ShowDialog(this);
            }
        }

        private void AddSingleFileWithTitle(string file, string title)
        {
            if (string.IsNullOrWhiteSpace(file) || !File.Exists(file)) return;
            if (cfg.Sounds.Any(x => string.Equals(x.Path, file, StringComparison.OrdinalIgnoreCase))) return;
            try
            {
                int ms;
                using (var r = new AudioFileReader(file)) ms = (int)r.TotalTime.TotalMilliseconds;
                cfg.Sounds.Add(new SoundItem
                {
                    Path = file,
                    Name = string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(file) : title,
                    Volume = 1.0,
                    DurationMs = ms
                });
                cfg.Save();
                RebuildTiles();
                SetStatus("Скачано с MyInstants: " + title, true);
            }
            catch (Exception ex)
            {
                Log.Write(ex);
                SetStatus("Не удалось добавить звук: " + ex.Message, false);
            }
        }

        private void PreviewFile(string path)
        {
            if (engine == null || !engine.IsRunning) RebuildEngine();
            if (engine == null || !engine.IsRunning) return;
            if (!File.Exists(path)) return;
            try { engine.PlayFile(path, 1.0, 1.0, false, "__preview__", true); }
            catch (Exception ex) { Log.Write(ex); }
        }

        private void AddFiles(IEnumerable<string> files)
        {
            int added = 0;
            foreach (var file in files)
            {
                if (string.IsNullOrWhiteSpace(file) || !File.Exists(file)) continue;
                if (cfg.Sounds.Any(x => string.Equals(x.Path, file, StringComparison.OrdinalIgnoreCase))) continue;
                try
                {
                    int ms;
                    using (var r = new AudioFileReader(file)) ms = (int)r.TotalTime.TotalMilliseconds;
                    cfg.Sounds.Add(new SoundItem { Path = file, Name = Path.GetFileNameWithoutExtension(file), Volume = 1.0, DurationMs = ms });
                    added++;
                }
                catch (Exception ex) { Log.Write(ex); }
            }
            cfg.Save();
            RebuildTiles();
            if (added > 0) SetStatus("Добавлено звуков: " + added, true);
        }

        private void PlaySound(SoundItem item)
        {
            if (engine == null || !engine.IsRunning) RebuildEngine();
            if (engine == null || !engine.IsRunning) return;
            if (!File.Exists(item.Path)) { SetStatus("Файл не найден: " + Path.GetFileName(item.Path), false); return; }
            try
            {
                if (cfg.ExclusivePlayback)
                {
                    foreach (var t in tiles) t.SetPlaying(0, false);
                }
                engine.PlayFile(item.Path, item.Volume, item.Rate, item.Loop, item, cfg.ExclusivePlayback);
                var tile = tiles.FirstOrDefault(t => ReferenceEquals(t.Item, item));
                if (tile != null) tile.SetPlaying(item.DurationMs > 0 ? item.DurationMs : 1500, item.Loop);
            }
            catch (Exception ex) { SetStatus("Ошибка воспроизведения: " + ex.Message, false); }
        }

        private void StopAll()
        {
            if (engine != null) engine.StopAll();
            foreach (var t in tiles) t.SetPlaying(0, false);
        }

        private void ShowTileMenu(SoundTile tile, Point screen)
        {
            var item = tile.Item;
            var menu = new ContextMenuStrip
            {
                Renderer = new DarkMenuRenderer(),
                BackColor = Theme.Card,
                ForeColor = Theme.Text,
                Font = Theme.Body,
                ShowImageMargin = false,
                Padding = new Padding(4)
            };
            menu.Items.Add("▶   Играть", null, (s, e) => PlaySound(item));
            menu.Items.Add("Назначить клавишу…", null, (s, e) => AssignHotkey(item));
            menu.Items.Add("Скорость: " + item.Rate.ToString("0.##") + "×…", null, (s, e) =>
            {
                var v = Prompt.Rate(this, "Скорость: " + item.Name, item.Rate);
                if (v.HasValue) { item.Rate = v.Value; cfg.Save(); RebuildTiles(); }
            });
            var loopItem = new ToolStripMenuItem("Повторять по кругу") { Checked = item.Loop, ForeColor = Theme.Text };
            loopItem.Click += (s, e) => { item.Loop = !item.Loop; cfg.Save(); RebuildTiles(); };
            menu.Items.Add(loopItem);
            menu.Items.Add("Громкость: " + (int)Math.Round(item.Volume * 100) + "%…", null, (s, e) =>
            {
                var v = Prompt.Volume(this, "Громкость: " + item.Name, item.Volume);
                if (v.HasValue) { item.Volume = v.Value; cfg.Save(); RebuildTiles(); }
            });
            menu.Items.Add("Переименовать…", null, (s, e) =>
            {
                var name = Prompt.Text(this, "Переименовать звук", item.Name);
                if (!string.IsNullOrEmpty(name)) { item.Name = name; cfg.Save(); RebuildTiles(); }
            });
            menu.Items.Add("Показать файл", null, (s, e) =>
            {
                if (File.Exists(item.Path)) Process.Start("explorer.exe", "/select,\"" + item.Path + "\"");
            });
            menu.Items.Add(new ToolStripSeparator());
            var rem = menu.Items.Add("Удалить", null, (s, e) =>
            {
                if (MessageBox.Show(this, "Удалить «" + item.Name + "» из списка?", "Удалить", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    cfg.Sounds.Remove(item); cfg.Save(); RegisterHotkeys(); RebuildTiles();
                }
            });
            rem.ForeColor = Theme.Danger;
            menu.Show(screen);
        }

        private void AssignHotkey(SoundItem item)
        {
            using (var dlg = new HotkeyDialog(item.Hotkey))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                var newKey = dlg.Result ?? "";
                if (newKey.Length > 0)
                {
                    foreach (var s in cfg.Sounds)
                        if (!ReferenceEquals(s, item) && string.Equals(s.Hotkey, newKey, StringComparison.OrdinalIgnoreCase)) s.Hotkey = "";
                    if (string.Equals(cfg.StopHotkey, newKey, StringComparison.OrdinalIgnoreCase)) { cfg.StopHotkey = ""; UpdateStopHotkeyText(); }
                }
                item.Hotkey = newKey;
                cfg.Save(); RegisterHotkeys(); RebuildTiles();
            }
        }

        private void AssignStopHotkey()
        {
            using (var dlg = new HotkeyDialog(cfg.StopHotkey))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                var newKey = dlg.Result ?? "";
                if (newKey.Length > 0)
                    foreach (var s in cfg.Sounds)
                        if (string.Equals(s.Hotkey, newKey, StringComparison.OrdinalIgnoreCase)) s.Hotkey = "";
                cfg.StopHotkey = newKey;
                cfg.Save(); UpdateStopHotkeyText(); RegisterHotkeys(); RebuildTiles();
            }
        }

        private void UpdateStopHotkeyText()
        {
            string stopTxt = string.IsNullOrEmpty(cfg.StopHotkey) ? "Стоп: не задан" : "Стоп: " + Hotkey.Display(cfg.StopHotkey);
            if (btnStopHotkey != null) btnStopHotkey.Text = stopTxt;
            if (btnBindStop != null) btnBindStop.Text = "Стоп всё: " + (string.IsNullOrEmpty(cfg.StopHotkey) ? "—" : Hotkey.Display(cfg.StopHotkey));
            if (btnBindBass != null) btnBindBass.Text = "Hard Bass: " + (string.IsNullOrEmpty(cfg.HardBassHotkey) ? "—" : Hotkey.Display(cfg.HardBassHotkey));
            if (btnBindVoice != null) btnBindVoice.Text = "Голос: " + (string.IsNullOrEmpty(cfg.VoiceHotkey) ? "—" : Hotkey.Display(cfg.VoiceHotkey));
            if (btnBindMuteMic != null) btnBindMuteMic.Text = "Микрофон MUTE: " + (string.IsNullOrEmpty(cfg.MuteMicHotkey) ? "—" : Hotkey.Display(cfg.MuteMicHotkey));
        }

        private void ResetAllSettings()
        {
            if (MessageBox.Show(this, "Сбросить все настройки звука, микшера, Hard Bass, голоса и устройств?\nСами звуки останутся в списке.", "Сброс настроек", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            var defOut = GetDefaultDevice(DataFlow.Render);
            var defMic = GetPreferredCaptureDevice();
            cfg.ResetAll(defOut != null ? defOut.FriendlyName : "", defOut != null ? defOut.ID : "", defMic != null ? defMic.FriendlyName : "", defOut != null ? defOut.FriendlyName : "");
            PopulateDevices();
            RefreshAllControls();
            ConfigureCallModeOnStartup();
            cfg.Save();
            UpdateStopHotkeyText();
            RegisterHotkeys();
            RebuildEngine();
            RebuildTiles();
            SetStatus("Настройки сброшены по умолчанию", true);
        }

        private void RegisterHotkeys()
        {
            for (int id = 1; id < 512; id++) UnregisterHotKey(Handle, id);
            UnregisterHotKey(Handle, StopHotkeyId);
            UnregisterHotKey(Handle, HardBassHotkeyId);
            UnregisterHotKey(Handle, VoiceHotkeyId);
            UnregisterHotKey(Handle, MuteMicHotkeyId);
            hotkeyMap.Clear();

            RegisterOneGlobal(StopHotkeyId, cfg.StopHotkey);
            RegisterOneGlobal(HardBassHotkeyId, cfg.HardBassHotkey);
            RegisterOneGlobal(VoiceHotkeyId, cfg.VoiceHotkey);
            RegisterOneGlobal(MuteMicHotkeyId, cfg.MuteMicHotkey);

            int nextId = 1;
            foreach (var item in cfg.Sounds)
            {
                if (string.IsNullOrWhiteSpace(item.Hotkey)) continue;
                uint m; Keys k;
                if (!Hotkey.TryParse(item.Hotkey, out m, out k)) continue;
                if (RegisterHotKey(Handle, nextId, m | Hotkey.MOD_NOREPEAT, (int)k))
                {
                    hotkeyMap[nextId] = item;
                    nextId++;
                }
            }
        }

        private void RegisterOneGlobal(int id, string hk)
        {
            if (string.IsNullOrWhiteSpace(hk)) return;
            uint m; Keys k;
            if (Hotkey.TryParse(hk, out m, out k))
                RegisterHotKey(Handle, id, m | Hotkey.MOD_NOREPEAT, (int)k);
        }

        private void OnDragEnter(object sender, DragEventArgs e)
        {
            e.Effect = (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop)) ? DragDropEffects.Copy : DragDropEffects.None;
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            if (e.Data == null) return;
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null) AddFiles(files);
        }
    }
}
