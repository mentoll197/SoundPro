using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace SoundPadLite
{
    public sealed class SoundItem
    {
        public string Path { get; set; }
        public string Name { get; set; }
        public string Hotkey { get; set; }
        public double Volume { get; set; }
        public int DurationMs { get; set; }
        public double Rate { get; set; }
        public bool Loop { get; set; }

        public SoundItem()
        {
            Path = "";
            Name = "";
            Hotkey = "";
            Volume = 1.0;
            Rate = 1.0;
            Loop = false;
        }

        public void Normalize()
        {
            if (Path == null) Path = "";
            if (Name == null) Name = "";
            if (Hotkey == null) Hotkey = "";
            if (double.IsNaN(Volume) || double.IsInfinity(Volume)) Volume = 1.0;
            Volume = Math.Max(0.0, Math.Min(1.5, Volume));
            if (double.IsNaN(Rate) || double.IsInfinity(Rate) || Rate <= 0) Rate = 1.0;
            Rate = Math.Max(0.5, Math.Min(2.0, Rate));
            if (DurationMs < 0) DurationMs = 0;
        }

        public string RateText
        {
            get
            {
                if (Math.Abs(Rate - 1.0) < 0.001) return "";
                return Rate.ToString("0.##") + "×";
            }
        }
    }

    public sealed class MixerSettings
    {
        public double SoundsVolume { get; set; }
        public double MonitorVolume { get; set; }
        public bool MuteMaster { get; set; }
        public bool MuteSounds { get; set; }
        public bool MuteMic { get; set; }
        public bool MuteMonitor { get; set; }
        public double EqLowDb { get; set; }
        public double EqMidDb { get; set; }
        public double EqHighDb { get; set; }

        public MixerSettings()
        {
            SoundsVolume = 1.0;
            MonitorVolume = 0.75;
        }

        public void Normalize()
        {
            if (double.IsNaN(SoundsVolume) || double.IsInfinity(SoundsVolume)) SoundsVolume = 1.0;
            SoundsVolume = Math.Max(0.0, Math.Min(1.5, SoundsVolume));
            if (double.IsNaN(MonitorVolume) || double.IsInfinity(MonitorVolume)) MonitorVolume = 0.75;
            MonitorVolume = Math.Max(0.0, Math.Min(1.5, MonitorVolume));
            EqLowDb = Clamp(EqLowDb, -12.0, 12.0);
            EqMidDb = Clamp(EqMidDb, -12.0, 12.0);
            EqHighDb = Clamp(EqHighDb, -12.0, 12.0);
        }

        private static double Clamp(double v, double lo, double hi)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return 0.0;
            return Math.Max(lo, Math.Min(hi, v));
        }
    }

    public sealed class HardBassSettings
    {
        public bool Enabled { get; set; }
        public string Preset { get; set; }
        /// <summary>Master, SoundsOnly, MicOnly</summary>
        public string Target { get; set; }
        public double BoostDb { get; set; }
        public double SubPunchDb { get; set; }
        public double FreqHz { get; set; }
        public double Drive { get; set; }

        public HardBassSettings()
        {
            Enabled = false;
            Preset = "Off";
            Target = "Master";
            BoostDb = 0.0;
            SubPunchDb = 0.0;
            FreqHz = 105.0;
            Drive = 0.0;
        }

        public void ApplyPreset(string preset)
        {
            Preset = preset ?? "Off";
            switch (Preset)
            {
                case "Off":
                    Enabled = false; BoostDb = 0; SubPunchDb = 0; FreqHz = 105; Drive = 0;
                    break;
                case "Light":
                    Enabled = true; BoostDb = 6; SubPunchDb = 3; FreqHz = 105; Drive = 0.10;
                    break;
                case "Club":
                    Enabled = true; BoostDb = 12; SubPunchDb = 7; FreqHz = 110; Drive = 0.28;
                    break;
                case "HardBass":
                    Enabled = true; BoostDb = 18; SubPunchDb = 12; FreqHz = 115; Drive = 0.58;
                    break;
                case "Nuclear":
                    Enabled = true; BoostDb = 24; SubPunchDb = 18; FreqHz = 125; Drive = 0.92;
                    break;
                default:
                    Enabled = true;
                    break;
            }
        }

        public void Normalize()
        {
            if (string.IsNullOrEmpty(Preset)) Preset = "Off";
            if (string.IsNullOrEmpty(Target)) Target = "Master";
            BoostDb = Clamp(BoostDb, 0, 24);
            SubPunchDb = Clamp(SubPunchDb, 0, 18);
            FreqHz = Clamp(FreqHz <= 0 ? 105 : FreqHz, 55, 180);
            Drive = Clamp(Drive, 0, 1);
        }

        private static double Clamp(double v, double lo, double hi)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return lo;
            return Math.Max(lo, Math.Min(hi, v));
        }
    }

    public sealed class VoiceChangerSettings
    {
        public bool Enabled { get; set; }
        public bool MonitorSelf { get; set; }
        public string Preset { get; set; }
        public double PitchSemitones { get; set; }
        public double RobotFreqHz { get; set; }
        public double RobotMix { get; set; }
        public double EchoDelayMs { get; set; }
        public double EchoMix { get; set; }
        public double Distortion { get; set; }
        public bool RadioBandpass { get; set; }

        public VoiceChangerSettings()
        {
            Enabled = false;
            MonitorSelf = false;
            Preset = "Normal";
            PitchSemitones = 0;
            RobotFreqHz = 0;
            RobotMix = 0;
            EchoDelayMs = 160;
            EchoMix = 0;
            Distortion = 0;
            RadioBandpass = false;
        }

        public void ApplyPreset(string preset)
        {
            Preset = preset ?? "Normal";
            switch (Preset)
            {
                case "Normal":
                    Enabled = false; PitchSemitones = 0; RobotFreqHz = 0; RobotMix = 0;
                    EchoDelayMs = 160; EchoMix = 0; Distortion = 0; RadioBandpass = false;
                    break;
                case "Chipmunk":
                    Enabled = true; PitchSemitones = 8.0; RobotFreqHz = 0; RobotMix = 0;
                    EchoDelayMs = 120; EchoMix = 0; Distortion = 0; RadioBandpass = false;
                    break;
                case "Demon":
                    Enabled = true; PitchSemitones = -8.5; RobotFreqHz = 28; RobotMix = 0.16;
                    EchoDelayMs = 140; EchoMix = 0.28; Distortion = 0.36; RadioBandpass = false;
                    break;
                case "Robot":
                    Enabled = true; PitchSemitones = -1.0; RobotFreqHz = 75; RobotMix = 0.80;
                    EchoDelayMs = 45; EchoMix = 0.25; Distortion = 0.20; RadioBandpass = false;
                    break;
                case "Radio":
                    Enabled = true; PitchSemitones = 0; RobotFreqHz = 0; RobotMix = 0;
                    EchoDelayMs = 80; EchoMix = 0.05; Distortion = 0.55; RadioBandpass = true;
                    break;
                case "Cave":
                    Enabled = true; PitchSemitones = -2.0; RobotFreqHz = 0; RobotMix = 0;
                    EchoDelayMs = 240; EchoMix = 0.62; Distortion = 0; RadioBandpass = false;
                    break;
                case "Anonymous":
                    Enabled = true; PitchSemitones = -5.0; RobotFreqHz = 42; RobotMix = 0.34;
                    EchoDelayMs = 90; EchoMix = 0.10; Distortion = 0.22; RadioBandpass = true;
                    break;
                default:
                    Enabled = true;
                    break;
            }
        }

        public void Normalize()
        {
            if (string.IsNullOrEmpty(Preset)) Preset = "Normal";
            PitchSemitones = Clamp(PitchSemitones, -12, 12);
            RobotFreqHz = Clamp(RobotFreqHz, 0, 200);
            RobotMix = Clamp(RobotMix, 0, 1);
            EchoDelayMs = Clamp(EchoDelayMs <= 0 ? 160 : EchoDelayMs, 30, 450);
            EchoMix = Clamp(EchoMix, 0, 0.85);
            Distortion = Clamp(Distortion, 0, 1);
        }

        private static double Clamp(double v, double lo, double hi)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return lo;
            return Math.Max(lo, Math.Min(hi, v));
        }
    }

    public sealed class AppSettings
    {
        public const double DefaultMasterVolume = 0.9;
        public const double DefaultMicVolume = 1.0;
        public const string DefaultStopHotkey = "Ctrl+Alt+X";
        public const string DefaultHardBassHotkey = "Ctrl+Alt+B";
        public const string DefaultVoiceHotkey = "Ctrl+Alt+V";
        public const string DefaultMuteMicHotkey = "Ctrl+Alt+M";
        public const bool DefaultMicPassthrough = false;

        public string OutputDeviceName { get; set; }
        public string OutputDeviceId { get; set; }
        public string MicDeviceName { get; set; }
        public string MonitorDeviceName { get; set; }
        public bool MicPassthrough { get; set; }
        public bool MonitorEnabled { get; set; }
        public double MasterVolume { get; set; }
        public double MicVolume { get; set; }
        public string StopHotkey { get; set; }
        public string HardBassHotkey { get; set; }
        public string VoiceHotkey { get; set; }
        public string MuteMicHotkey { get; set; }
        /// <summary>When true, starting a new sound stops the previous sound immediately.</summary>
        public bool ExclusivePlayback { get; set; }
        public bool CallMode { get; set; }
        public bool CallModeDisabled { get; set; }
        public List<SoundItem> Sounds { get; set; }

        public MixerSettings Mixer { get; set; }
        public HardBassSettings HardBass { get; set; }
        public VoiceChangerSettings VoiceChanger { get; set; }

        public AppSettings()
        {
            OutputDeviceName = "";
            OutputDeviceId = "";
            MicDeviceName = "";
            MonitorDeviceName = "";
            MicPassthrough = DefaultMicPassthrough;
            MonitorEnabled = false;
            MasterVolume = DefaultMasterVolume;
            MicVolume = DefaultMicVolume;
            StopHotkey = DefaultStopHotkey;
            HardBassHotkey = DefaultHardBassHotkey;
            VoiceHotkey = DefaultVoiceHotkey;
            MuteMicHotkey = DefaultMuteMicHotkey;
            ExclusivePlayback = true;
            CallMode = false;
            CallModeDisabled = false;
            Sounds = new List<SoundItem>();
            Mixer = new MixerSettings();
            HardBass = new HardBassSettings();
            VoiceChanger = new VoiceChangerSettings();
        }

        public static string Dir
        {
            get { return AppDomain.CurrentDomain.BaseDirectory; }
        }

        public static string FilePath
        {
            get { return Path.Combine(Dir, "config.json"); }
        }

        public static string LegacyDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SoundPadLite"); }
        }

        public static string LegacyPath
        {
            get { return Path.Combine(LegacyDir, "settings.json"); }
        }

        public static AppSettings Load()
        {
            AppSettings s = null;
            try
            {
                if (File.Exists(FilePath))
                {
                    s = Deserialize(File.ReadAllText(FilePath));
                }
                else if (File.Exists(LegacyPath))
                {
                    s = Deserialize(File.ReadAllText(LegacyPath));
                    if (s != null)
                    {
                        Log.Write("Миграция настроек: " + LegacyPath + " -> " + FilePath);
                        s.Save();
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Write(ex);
            }

            if (s == null) s = new AppSettings();
            s.Normalize();
            return s;
        }

        private static AppSettings Deserialize(string json)
        {
            return new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 }.Deserialize<AppSettings>(json);
        }

        public void Normalize()
        {
            if (OutputDeviceName == null) OutputDeviceName = "";
            if (OutputDeviceId == null) OutputDeviceId = "";
            if (MicDeviceName == null) MicDeviceName = "";
            if (MonitorDeviceName == null) MonitorDeviceName = "";
            if (StopHotkey == null) StopHotkey = DefaultStopHotkey;
            if (HardBassHotkey == null) HardBassHotkey = DefaultHardBassHotkey;
            if (VoiceHotkey == null) VoiceHotkey = DefaultVoiceHotkey;
            if (MuteMicHotkey == null) MuteMicHotkey = DefaultMuteMicHotkey;
            if (Sounds == null) Sounds = new List<SoundItem>();
            if (Mixer == null) Mixer = new MixerSettings();
            if (HardBass == null) HardBass = new HardBassSettings();
            if (VoiceChanger == null) VoiceChanger = new VoiceChangerSettings();

            if (double.IsNaN(MasterVolume) || double.IsInfinity(MasterVolume)) MasterVolume = DefaultMasterVolume;
            MasterVolume = Math.Max(0.0, Math.Min(1.5, MasterVolume));
            if (double.IsNaN(MicVolume) || double.IsInfinity(MicVolume)) MicVolume = DefaultMicVolume;
            MicVolume = Math.Max(0.0, Math.Min(2.0, MicVolume));

            Mixer.Normalize();
            HardBass.Normalize();
            VoiceChanger.Normalize();
            foreach (var item in Sounds) item.Normalize();
        }

        public void ResetAll(string outputName, string outputId, string micName, string monitorName)
        {
            OutputDeviceName = outputName ?? "";
            OutputDeviceId = outputId ?? "";
            MicDeviceName = micName ?? "";
            MonitorDeviceName = monitorName ?? "";

            MasterVolume = DefaultMasterVolume;
            MicVolume = DefaultMicVolume;
            MicPassthrough = DefaultMicPassthrough;
            MonitorEnabled = false;
            StopHotkey = DefaultStopHotkey;
            HardBassHotkey = DefaultHardBassHotkey;
            VoiceHotkey = DefaultVoiceHotkey;
            MuteMicHotkey = DefaultMuteMicHotkey;
            ExclusivePlayback = true;
            CallMode = false;
            CallModeDisabled = false;

            Mixer = new MixerSettings();
            HardBass = new HardBassSettings();
            VoiceChanger = new VoiceChangerSettings();

            foreach (var item in Sounds)
            {
                item.Hotkey = "";
                item.Volume = 1.0;
                item.Rate = 1.0;
                item.Loop = false;
            }
        }

        public void Save()
        {
            var json = new JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 }.Serialize(this);
            try
            {
                File.WriteAllText(FilePath, json);
            }
            catch (Exception ex)
            {
                Log.Write(ex);
                try
                {
                    Directory.CreateDirectory(LegacyDir);
                    File.WriteAllText(LegacyPath, json);
                }
                catch (Exception ex2)
                {
                    Log.Write(ex2);
                }
            }
        }
    }

    internal static class Log
    {
        private static readonly object Gate = new object();

        public static string Dir { get { return AppSettings.LegacyDir; } }

        public static void Write(Exception ex)
        {
            if (ex != null) Write(ex.ToString());
        }

        public static void Write(string message)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(Dir);
                    File.AppendAllText(Path.Combine(Dir, "log.txt"),
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine);
                }
            }
            catch { }
        }
    }
}
