using System;
using NAudio.Wave;

namespace SoundPadLite
{
    /// <summary>
    /// Standard RBJ Biquad filter (Direct Form II Transposed) for real-time audio EQ, Hard Bass, and Radio voice.
    /// </summary>
    internal struct Biquad
    {
        private float b0, b1, b2, a1, a2;
        private float z1, z2;

        public void SetBypass()
        {
            b0 = 1f; b1 = 0f; b2 = 0f; a1 = 0f; a2 = 0f;
        }

        public void Reset()
        {
            z1 = 0f; z2 = 0f;
        }

        public float Process(float x)
        {
            float y = b0 * x + z1;
            z1 = b1 * x - a1 * y + z2;
            z2 = b2 * x - a2 * y;
            if (z1 > -1e-20f && z1 < 1e-20f) z1 = 0f;
            if (z2 > -1e-20f && z2 < 1e-20f) z2 = 0f;
            return y;
        }

        public void SetLowShelf(float sr, float freqHz, float q, float gainDb)
        {
            if (Math.Abs(gainDb) < 0.05f) { SetBypass(); return; }
            double a = Math.Pow(10.0, gainDb / 40.0);
            double w0 = 2.0 * Math.PI * Clamp(freqHz, 20f, sr * 0.45f) / sr;
            double cosW = Math.Cos(w0);
            double sinW = Math.Sin(w0);
            double alpha = sinW / (2.0 * Math.Max(0.1, q));
            double twoSqrtAAlpha = 2.0 * Math.Sqrt(a) * alpha;

            double nb0 = a * ((a + 1.0) - (a - 1.0) * cosW + twoSqrtAAlpha);
            double nb1 = 2.0 * a * ((a - 1.0) - (a + 1.0) * cosW);
            double nb2 = a * ((a + 1.0) - (a - 1.0) * cosW - twoSqrtAAlpha);
            double na0 = (a + 1.0) + (a - 1.0) * cosW + twoSqrtAAlpha;
            double na1 = -2.0 * ((a - 1.0) + (a + 1.0) * cosW);
            double na2 = (a + 1.0) + (a - 1.0) * cosW - twoSqrtAAlpha;
            SetCoeffs(nb0, nb1, nb2, na0, na1, na2);
        }

        public void SetHighShelf(float sr, float freqHz, float q, float gainDb)
        {
            if (Math.Abs(gainDb) < 0.05f) { SetBypass(); return; }
            double a = Math.Pow(10.0, gainDb / 40.0);
            double w0 = 2.0 * Math.PI * Clamp(freqHz, 20f, sr * 0.45f) / sr;
            double cosW = Math.Cos(w0);
            double sinW = Math.Sin(w0);
            double alpha = sinW / (2.0 * Math.Max(0.1, q));
            double twoSqrtAAlpha = 2.0 * Math.Sqrt(a) * alpha;

            double nb0 = a * ((a + 1.0) + (a - 1.0) * cosW + twoSqrtAAlpha);
            double nb1 = -2.0 * a * ((a - 1.0) + (a + 1.0) * cosW);
            double nb2 = a * ((a + 1.0) + (a - 1.0) * cosW - twoSqrtAAlpha);
            double na0 = (a + 1.0) - (a - 1.0) * cosW + twoSqrtAAlpha;
            double na1 = 2.0 * ((a - 1.0) - (a + 1.0) * cosW);
            double na2 = (a + 1.0) - (a - 1.0) * cosW - twoSqrtAAlpha;
            SetCoeffs(nb0, nb1, nb2, na0, na1, na2);
        }

        public void SetPeaking(float sr, float freqHz, float q, float gainDb)
        {
            if (Math.Abs(gainDb) < 0.05f) { SetBypass(); return; }
            double a = Math.Pow(10.0, gainDb / 40.0);
            double w0 = 2.0 * Math.PI * Clamp(freqHz, 20f, sr * 0.45f) / sr;
            double cosW = Math.Cos(w0);
            double sinW = Math.Sin(w0);
            double alpha = sinW / (2.0 * Math.Max(0.1, q));

            double nb0 = 1.0 + alpha * a;
            double nb1 = -2.0 * cosW;
            double nb2 = 1.0 - alpha * a;
            double na0 = 1.0 + alpha / a;
            double na1 = -2.0 * cosW;
            double na2 = 1.0 - alpha / a;
            SetCoeffs(nb0, nb1, nb2, na0, na1, na2);
        }

        public void SetHighPass(float sr, float freqHz, float q)
        {
            double w0 = 2.0 * Math.PI * Clamp(freqHz, 20f, sr * 0.45f) / sr;
            double cosW = Math.Cos(w0);
            double sinW = Math.Sin(w0);
            double alpha = sinW / (2.0 * Math.Max(0.1, q));

            double nb0 = (1.0 + cosW) * 0.5;
            double nb1 = -(1.0 + cosW);
            double nb2 = (1.0 + cosW) * 0.5;
            double na0 = 1.0 + alpha;
            double na1 = -2.0 * cosW;
            double na2 = 1.0 - alpha;
            SetCoeffs(nb0, nb1, nb2, na0, na1, na2);
        }

        public void SetLowPass(float sr, float freqHz, float q)
        {
            double w0 = 2.0 * Math.PI * Clamp(freqHz, 20f, sr * 0.45f) / sr;
            double cosW = Math.Cos(w0);
            double sinW = Math.Sin(w0);
            double alpha = sinW / (2.0 * Math.Max(0.1, q));

            double nb0 = (1.0 - cosW) * 0.5;
            double nb1 = 1.0 - cosW;
            double nb2 = (1.0 - cosW) * 0.5;
            double na0 = 1.0 + alpha;
            double na1 = -2.0 * cosW;
            double na2 = 1.0 - alpha;
            SetCoeffs(nb0, nb1, nb2, na0, na1, na2);
        }

        private void SetCoeffs(double nb0, double nb1, double nb2, double na0, double na1, double na2)
        {
            double inv = 1.0 / na0;
            b0 = (float)(nb0 * inv);
            b1 = (float)(nb1 * inv);
            b2 = (float)(nb2 * inv);
            a1 = (float)(na1 * inv);
            a2 = (float)(na2 * inv);
        }

        private static float Clamp(float v, float lo, float hi)
        {
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }
    }

    internal static class DspMath
    {
        public static float SoftLimit(float x)
        {
            float ax = x >= 0f ? x : -x;
            if (ax <= 0.85f) return x;
            float sign = x >= 0f ? 1f : -1f;
            return sign * (0.85f + 0.15f * (float)Math.Tanh((ax - 0.85f) / 0.15f));
        }
    }

    internal sealed class ThreeBandEq
    {
        private readonly float sr;
        private readonly int ch;
        private readonly Biquad[] low, mid, high;
        private float lastLow = float.NaN, lastMid = float.NaN, lastHigh = float.NaN;

        public ThreeBandEq(int sampleRate, int channels)
        {
            sr = sampleRate;
            ch = Math.Max(1, channels);
            low = new Biquad[ch];
            mid = new Biquad[ch];
            high = new Biquad[ch];
            for (int i = 0; i < ch; i++) { low[i].SetBypass(); mid[i].SetBypass(); high[i].SetBypass(); }
        }

        public void Process(float[] buffer, int offset, int count, float lowDb, float midDb, float highDb)
        {
            if (Math.Abs(lowDb - lastLow) > 0.05f)
            {
                lastLow = lowDb;
                for (int c = 0; c < ch; c++) low[c].SetLowShelf(sr, 120f, 0.707f, lowDb);
            }
            if (Math.Abs(midDb - lastMid) > 0.05f)
            {
                lastMid = midDb;
                for (int c = 0; c < ch; c++) mid[c].SetPeaking(sr, 1000f, 0.9f, midDb);
            }
            if (Math.Abs(highDb - lastHigh) > 0.05f)
            {
                lastHigh = highDb;
                for (int c = 0; c < ch; c++) high[c].SetHighShelf(sr, 4500f, 0.707f, highDb);
            }

            if (Math.Abs(lowDb) < 0.05f && Math.Abs(midDb) < 0.05f && Math.Abs(highDb) < 0.05f) return;

            for (int i = 0; i < count; i++)
            {
                int c = i % ch;
                float x = buffer[offset + i];
                x = low[c].Process(x);
                x = mid[c].Process(x);
                x = high[c].Process(x);
                buffer[offset + i] = x;
            }
        }
    }

    internal sealed class HardBassProcessor
    {
        private readonly float sr;
        private readonly int ch;
        private readonly Biquad[] shelf, subPunch, dcBlock;
        private float lastBoost = -1f, lastSub = -1f, lastFreq = -1f;

        public HardBassProcessor(int sampleRate, int channels)
        {
            sr = sampleRate;
            ch = Math.Max(1, channels);
            shelf = new Biquad[ch];
            subPunch = new Biquad[ch];
            dcBlock = new Biquad[ch];
            for (int i = 0; i < ch; i++)
            {
                shelf[i].SetBypass();
                subPunch[i].SetBypass();
                dcBlock[i].SetHighPass(sr, 24f, 0.707f);
            }
        }

        public void Process(float[] buffer, int offset, int count, HardBassSettings cfg)
        {
            if (cfg == null || !cfg.Enabled) return;

            float boost = (float)cfg.BoostDb;
            float sub = (float)cfg.SubPunchDb;
            float freq = (float)cfg.FreqHz;
            float drive = (float)cfg.Drive;

            if (Math.Abs(boost - lastBoost) > 0.05f || Math.Abs(freq - lastFreq) > 0.5f)
            {
                lastBoost = boost;
                lastFreq = freq;
                for (int c = 0; c < ch; c++) shelf[c].SetLowShelf(sr, freq, 0.85f, boost);
            }
            if (Math.Abs(sub - lastSub) > 0.05f)
            {
                lastSub = sub;
                for (int c = 0; c < ch; c++) subPunch[c].SetPeaking(sr, 58f, 1.15f, sub);
            }

            bool doDrive = drive > 0.01f;
            float pre = 1f + drive * 6.5f;
            float norm = doDrive ? 1f / (float)Math.Max(0.65, Math.Tanh(pre * 0.55)) : 1f;

            for (int i = 0; i < count; i++)
            {
                int c = i % ch;
                float x = buffer[offset + i];
                x = shelf[c].Process(x);
                x = subPunch[c].Process(x);
                x = dcBlock[c].Process(x);
                if (doDrive) x = (float)Math.Tanh(x * pre) * norm;
                buffer[offset + i] = DspMath.SoftLimit(x);
            }
        }
    }

    /// <summary>
    /// Real-time low-latency Voice Changer: dual-tap Hanning crossfaded delay-line pitch shifter
    /// + Ring Modulator (Robot) + Radio Bandpass + Distortion + Echo/Cave.
    /// </summary>
    internal sealed class VoiceChangerSampleProvider : ISampleProvider
    {
        private readonly ISampleProvider source;
        private readonly Func<VoiceChangerSettings> getSettings;
        private readonly Func<HardBassSettings> getHardBass;
        private readonly Action<float[], int, int> onSelfMonitor;
        private readonly Action<float> onMicLevel;

        private readonly float sr;
        private readonly int ch;
        private readonly float[] pitchBuf;
        private int pitchWrite;
        private float pitchPhase;
        private float ringPhase;
        private Biquad radioHp;
        private Biquad radioLp;
        private readonly float[] echoBuf;
        private int echoPos;
        private readonly HardBassProcessor micBass;

        public WaveFormat WaveFormat { get { return source.WaveFormat; } }

        public VoiceChangerSampleProvider(
            ISampleProvider source,
            Func<VoiceChangerSettings> getSettings,
            Func<HardBassSettings> getHardBass,
            Action<float[], int, int> onSelfMonitor,
            Action<float> onMicLevel)
        {
            this.source = source;
            this.getSettings = getSettings;
            this.getHardBass = getHardBass;
            this.onSelfMonitor = onSelfMonitor;
            this.onMicLevel = onMicLevel;

            sr = source.WaveFormat.SampleRate;
            ch = Math.Max(1, source.WaveFormat.Channels);
            int pitchLen = Math.Max(512, (int)(sr * 0.042f));
            pitchBuf = new float[pitchLen];
            int echoLen = Math.Max(4096, (int)(sr * 0.50f));
            echoBuf = new float[echoLen];

            radioHp.SetHighPass(sr, 320f, 0.8f);
            radioLp.SetLowPass(sr, 2800f, 0.8f);
            micBass = new HardBassProcessor((int)sr, ch);
        }

        public int Read(float[] buffer, int offset, int count)
        {
            int n = source.Read(buffer, offset, count);
            if (n <= 0) return n;

            var vc = getSettings();
            if (vc != null && vc.Enabled)
            {
                int frames = n / ch;
                float pitch = (float)vc.PitchSemitones;
                float robotFreq = (float)vc.RobotFreqHz;
                float robotMix = (float)vc.RobotMix;
                float echoDelayMs = (float)vc.EchoDelayMs;
                float echoMix = (float)vc.EchoMix;
                float dist = (float)vc.Distortion;
                bool radio = vc.RadioBandpass;

                for (int f = 0; f < frames; f++)
                {
                    int idx = offset + f * ch;
                    float mono = 0f;
                    for (int c = 0; c < ch; c++) mono += buffer[idx + c];
                    mono /= ch;

                    float x = mono;

                    // 1. Pitch Shift
                    if (Math.Abs(pitch) > 0.05f)
                    {
                        x = ProcessPitch(x, pitch);
                    }
                    else
                    {
                        pitchBuf[pitchWrite] = x;
                        pitchWrite = (pitchWrite + 1) % pitchBuf.Length;
                    }

                    // 2. Ring Modulator
                    if (robotMix > 0.01f && robotFreq > 1f)
                    {
                        ringPhase += (float)(2.0 * Math.PI * robotFreq / sr);
                        if (ringPhase >= (float)(2.0 * Math.PI)) ringPhase -= (float)(2.0 * Math.PI);
                        float carrier = (float)Math.Sin(ringPhase);
                        float modulated = x * carrier * 1.45f;
                        x = x * (1f - robotMix) + modulated * robotMix;
                    }

                    // 3. Radio Bandpass
                    if (radio)
                    {
                        x = radioLp.Process(radioHp.Process(x)) * 1.35f;
                    }

                    // 4. Distortion
                    if (dist > 0.01f)
                    {
                        float gain = 1f + dist * 12f;
                        x = (float)Math.Tanh(x * gain) / (1f + dist * 0.45f);
                    }

                    // 5. Echo
                    if (echoMix > 0.01f)
                    {
                        int delaySamples = Math.Max(64, Math.Min(echoBuf.Length - 1, (int)(echoDelayMs * 0.001f * sr)));
                        int readIdx = (echoPos + echoBuf.Length - delaySamples) % echoBuf.Length;
                        float delayed = echoBuf[readIdx];
                        float fb = Math.Min(0.72f, echoMix * 0.62f);
                        echoBuf[echoPos] = DspMath.SoftLimit(x + delayed * fb);
                        echoPos = (echoPos + 1) % echoBuf.Length;
                        x = x + delayed * echoMix * 0.75f;
                    }

                    x = DspMath.SoftLimit(x);
                    for (int c = 0; c < ch; c++) buffer[idx + c] = x;
                }
            }

            var hb = getHardBass();
            if (hb != null && hb.Enabled && hb.Target == "MicOnly")
            {
                micBass.Process(buffer, offset, n, hb);
            }

            float peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float a = Math.Abs(buffer[offset + i]);
                if (a > peak) peak = a;
            }
            if (onMicLevel != null) onMicLevel(peak);

            if (vc != null && vc.MonitorSelf && onSelfMonitor != null)
            {
                onSelfMonitor(buffer, offset, n);
            }

            return n;
        }

        private float ProcessPitch(float input, float semitones)
        {
            int len = pitchBuf.Length;
            float lenF = len;
            pitchBuf[pitchWrite] = input;

            float ratio = (float)Math.Pow(2.0, semitones / 12.0);
            float inc = (1f - ratio) / lenF;
            pitchPhase += inc;
            pitchPhase = pitchPhase - (float)Math.Floor(pitchPhase);

            float phaseA = pitchPhase;
            float phaseB = pitchPhase + 0.5f;
            if (phaseB >= 1f) phaseB -= 1f;

            float winA = 0.5f * (1f - (float)Math.Cos(2.0 * Math.PI * phaseA));
            float winB = 0.5f * (1f - (float)Math.Cos(2.0 * Math.PI * phaseB));

            float sA = ReadInterp(phaseA * (lenF - 2f) + 1f);
            float sB = ReadInterp(phaseB * (lenF - 2f) + 1f);

            pitchWrite = (pitchWrite + 1) % len;
            return sA * winA + sB * winB;
        }

        private float ReadInterp(float delay)
        {
            int len = pitchBuf.Length;
            float pos = pitchWrite - delay;
            while (pos < 0f) pos += len;
            while (pos >= len) pos -= len;
            int i0 = (int)pos % len;
            int i1 = (i0 + 1) % len;
            float frac = pos - (int)pos;
            return pitchBuf[i0] * (1f - frac) + pitchBuf[i1] * frac;
        }
    }
}
