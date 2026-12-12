using System;
using System.Collections.Generic;
using System.IO;
using NAudio.CoreAudioApi;
using NAudio.MediaFoundation;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace SoundPadLite
{
    internal sealed class AudioEngine : IDisposable
    {
        public event Action<string> Status;

        private MixedOutput main;
        private MixedOutput mon;
        private WasapiOut mainOut;
        private WasapiOut monOut;
        private WasapiCapture micCapture;
        private BufferedWaveProvider micBuffer;
        private BufferedWaveProvider selfMonBuffer;
        private VolumeSampleProvider micVolume;
        private float micGain = 1f;
        private bool disposed;
        private bool running;

        public WaveFormat Format { get; private set; }
        public float MasterVolume = 0.9f;
        public float SoundsVolume = 1.0f;
        public float MonitorVolume = 0.75f;
        public bool MuteMaster;
        public bool MuteSounds;
        public bool MuteMic;
        public bool MuteMonitor;

        public MixerSettings MixerConfig = new MixerSettings();
        public HardBassSettings HardBassConfig = new HardBassSettings();
        public VoiceChangerSettings VoiceConfig = new VoiceChangerSettings();

        // Live audio levels for VU meters & spectrum visualizer
        public volatile float MasterLevel;
        public volatile float SoundsLevel;
        public volatile float MicLevel;
        public volatile float MonitorLevel;
        public readonly float[] Spectrum = new float[20];

        public bool MonitorActive { get; private set; }
        public bool MicActive { get; private set; }
        public bool SystemAudioActive { get; private set; }
        public bool IsRunning { get { return running; } }

        public float MicVolume
        {
            get { return micGain; }
            set
            {
                micGain = value;
                UpdateMicGain();
            }
        }

        public void SyncSettings(AppSettings cfg)
        {
            if (cfg == null) return;
            MasterVolume = (float)cfg.MasterVolume;
            SoundsVolume = (float)cfg.Mixer.SoundsVolume;
            MonitorVolume = (float)cfg.Mixer.MonitorVolume;
            MuteMaster = cfg.Mixer.MuteMaster;
            MuteSounds = cfg.Mixer.MuteSounds;
            MuteMic = cfg.Mixer.MuteMic;
            MuteMonitor = cfg.Mixer.MuteMonitor;
            MixerConfig = cfg.Mixer;
            HardBassConfig = cfg.HardBass;
            VoiceConfig = cfg.VoiceChanger;
            MicVolume = (float)cfg.MicVolume;
        }

        private void UpdateMicGain()
        {
            var v = micVolume;
            if (v != null) v.Volume = MuteMic ? 0f : micGain;
        }

        public int ActiveSounds
        {
            get
            {
                var m = main;
                return m != null ? m.SoundCount : 0;
            }
        }

        public void Start(MMDevice output, MMDevice monitor, MMDevice micDevice,
                          bool micEnabled, bool systemAudio, MMDevice loopbackDevice)
        {
            if (output == null) throw new ArgumentNullException("output");
            DisposeAudio();
            if (disposed) throw new ObjectDisposedException("AudioEngine");

            Log.Write("Audio: запуск. Вывод: '" + SafeName(output) + "'");
            EnsureActive(output, "вывода");

            WaveFormat mix;
            try { mix = output.AudioClient.MixFormat; }
            catch (Exception ex)
            {
                throw new InvalidOperationException("Не удалось получить формат устройства вывода «" + SafeName(output) + "»: " + ex.Message, ex);
            }

            Format = WaveFormat.CreateIeeeFloatWaveFormat(mix.SampleRate, mix.Channels);

            main = new MixedOutput(Format, this, false);
            try
            {
                mainOut = OpenOutput(output, ToDeviceFormat(main, mix), 90, OnMainPlaybackStopped);
                running = true;
            }
            catch (Exception ex)
            {
                SafeDispose(mainOut); mainOut = null;
                if (main != null) { main.ClearSounds(); main = null; }
                running = false;
                throw new InvalidOperationException("Не удалось открыть устройство вывода «" + SafeName(output) + "»: " + ex.Message, ex);
            }

            if (monitor != null && monitor.ID != output.ID)
            {
                try
                {
                    EnsureActive(monitor, "мониторинга");
                    var mmix = monitor.AudioClient.MixFormat;
                    mon = new MixedOutput(Format, this, true);
                    var adapted = Adapt(mon, WaveFormat.CreateIeeeFloatWaveFormat(mmix.SampleRate, mmix.Channels));
                    monOut = OpenOutput(monitor, ToDeviceFormat(adapted, mmix), 110, OnMonitorPlaybackStopped);
                    MonitorActive = true;
                }
                catch (Exception ex)
                {
                    SafeDispose(monOut); monOut = null;
                    if (mon != null) { mon.ClearSounds(); mon = null; }
                    MonitorActive = false;
                    Emit("Мониторинг недоступен: " + ex.Message);
                }
            }
            else
            {
                MonitorActive = false;
            }

            bool needMic = micEnabled || (VoiceConfig != null && VoiceConfig.MonitorSelf);
            if (needMic)
            {
                StartInput(micDevice, systemAudio, loopbackDevice, output, monitor, micEnabled);
            }
        }

        private void StartInput(MMDevice micDevice, bool systemAudio, MMDevice loopbackDevice,
                                MMDevice output, MMDevice monitor, bool routeToMain)
        {
            try
            {
                if (systemAudio)
                {
                    if (loopbackDevice == null)
                    {
                        Emit("Системный звук: устройство вывода по умолчанию не найдено");
                        return;
                    }
                    if (output != null && loopbackDevice.ID == output.ID)
                    {
                        Emit("Системный звук: источник совпадает с выводом — отключён от петли");
                        return;
                    }
                    if (monitor != null && loopbackDevice.ID == monitor.ID)
                    {
                        Emit("Системный звук: источник совпадает с мониторингом — отключён от эха");
                        return;
                    }
                    EnsureActive(loopbackDevice, "системного звука");
                    micCapture = new WasapiLoopbackCapture(loopbackDevice);
                }
                else
                {
                    if (micDevice == null) return;
                    EnsureActive(micDevice, "микрофона");
                    micCapture = new WasapiCapture(micDevice, true, 35);
                }

                var captureFormat = NormalizeCaptureFormat(micCapture.WaveFormat);
                micBuffer = new BufferedWaveProvider(captureFormat)
                {
                    BufferDuration = TimeSpan.FromMilliseconds(350),
                    DiscardOnBufferOverflow = true,
                    ReadFully = true
                };
                micCapture.DataAvailable += OnMicData;
                micCapture.RecordingStopped += OnMicRecordingStopped;

                // Optional self-monitor buffer so user can hear their changed voice in headphones
                selfMonBuffer = new BufferedWaveProvider(Format)
                {
                    BufferDuration = TimeSpan.FromMilliseconds(300),
                    DiscardOnBufferOverflow = true,
                    ReadFully = true
                };
                if (mon != null)
                    mon.AddPersistent(selfMonBuffer.ToSampleProvider());

                var adapted = Adapt(micBuffer.ToSampleProvider(), Format);
                var voiceDsp = new VoiceChangerSampleProvider(
                    adapted,
                    () => VoiceConfig,
                    () => HardBassConfig,
                    PushSelfMonitor,
                    lvl => MicLevel = Math.Max(lvl * (MuteMic ? 0f : micGain), MicLevel * 0.85f));

                micVolume = new VolumeSampleProvider(voiceDsp) { Volume = MuteMic ? 0f : micGain };

                micCapture.StartRecording();
                if (routeToMain)
                    main.AddPersistent(micVolume);
                else if (mon == null)
                    // If no separate monitor device, route self-monitor voice to main so user can test voice
                    main.AddPersistent(micVolume);

                if (systemAudio) SystemAudioActive = true;
                else MicActive = true;
            }
            catch (Exception ex)
            {
                Log.Write("Audio: ошибка запуска источника: " + ex);
                SafeDispose(micCapture);
                micCapture = null;
                micBuffer = null;
                selfMonBuffer = null;
                micVolume = null;
                SystemAudioActive = false;
                MicActive = false;
                Emit("Источник звука недоступен: " + ex.Message);
            }
        }

        private void PushSelfMonitor(float[] floats, int offset, int count)
        {
            var buf = selfMonBuffer;
            if (buf == null) return;
            try
            {
                byte[] bytes = new byte[count * 4];
                Buffer.BlockCopy(floats, offset * 4, bytes, 0, bytes.Length);
                buf.AddSamples(bytes, 0, bytes.Length);
            }
            catch { }
        }

        public void PlayFile(string path, double volume, double rate, bool loop, object key, bool stopPrevious)
        {
            var m = main;
            if (m == null || !running)
                throw new InvalidOperationException("Аудиоустройство не запущено");

            if (stopPrevious)
                StopAll();

            float v = (float)Math.Max(0.0, Math.Min(1.5, volume));
            AddVoice(m, path, v, rate, loop, key);

            var mo = mon;
            if (mo != null) AddVoice(mo, path, v, rate, loop, key);
        }

        private void AddVoice(MixedOutput mixer, string path, float volume, double rate, bool loop, object key)
        {
            AudioFileReader reader;
            try { reader = new AudioFileReader(path); }
            catch (Exception ex)
            {
                throw new InvalidOperationException("Не удалось открыть звук «" + Path.GetFileName(path) + "»: " + ex.Message, ex);
            }

            reader.Volume = volume;
            if (reader.WaveFormat == null || reader.WaveFormat.SampleRate <= 0 || reader.WaveFormat.Channels <= 0)
            {
                reader.Dispose();
                throw new InvalidOperationException("Файл «" + Path.GetFileName(path) + "» содержит неподдерживаемый формат");
            }

            mixer.AddSound(new Voice(Prepare(reader, rate, loop), reader, key));
        }

        private ISampleProvider Prepare(AudioFileReader reader, double rate, bool loop)
        {
            ISampleProvider source = reader;
            if (loop) source = new LoopSampleProvider(reader);
            if (Math.Abs(rate - 1.0) > 0.001) source = new RateSampleProvider(source, rate);
            return Adapt(source, Format);
        }

        public void StopAll()
        {
            var m = main;
            if (m != null) m.ClearSounds();
            var mo = mon;
            if (mo != null) mo.ClearSounds();
        }

        public void Dispose()
        {
            disposed = true;
            DisposeAudio();
        }

        private void DisposeAudio()
        {
            running = false;
            SystemAudioActive = false;
            MicActive = false;
            MasterLevel = 0f; SoundsLevel = 0f; MicLevel = 0f; MonitorLevel = 0f;

            try
            {
                if (micCapture != null)
                {
                    micCapture.DataAvailable -= OnMicData;
                    micCapture.RecordingStopped -= OnMicRecordingStopped;
                    try { micCapture.StopRecording(); } catch { }
                    micCapture.Dispose();
                }
            }
            catch { }
            micCapture = null;
            micBuffer = null;
            selfMonBuffer = null;
            micVolume = null;

            try
            {
                if (mainOut != null)
                {
                    mainOut.PlaybackStopped -= OnMainPlaybackStopped;
                    mainOut.Stop();
                    mainOut.Dispose();
                }
            }
            catch { }
            try
            {
                if (monOut != null)
                {
                    monOut.PlaybackStopped -= OnMonitorPlaybackStopped;
                    monOut.Stop();
                    monOut.Dispose();
                }
            }
            catch { }
            mainOut = null;
            monOut = null;

            if (main != null) { main.ClearSounds(); main = null; }
            if (mon != null) { mon.ClearSounds(); mon = null; }
            MonitorActive = false;
        }

        private void OnMicData(object sender, WaveInEventArgs e)
        {
            var buf = micBuffer;
            if (buf == null) return;
            try { buf.AddSamples(e.Buffer, 0, e.BytesRecorded); } catch { }
        }

        private void OnMainPlaybackStopped(object sender, StoppedEventArgs e)
        {
            running = false;
            if (e != null && e.Exception != null) Emit("Устройство вывода остановлено: " + e.Exception.Message);
            else Emit("Устройство вывода отключено");
        }

        private void OnMonitorPlaybackStopped(object sender, StoppedEventArgs e) { MonitorActive = false; }
        private void OnMicRecordingStopped(object sender, StoppedEventArgs e)
        {
            if (e != null && e.Exception != null) Emit("Запись источника остановлена: " + e.Exception.Message);
        }

        private void Emit(string message)
        {
            Log.Write(message);
            var h = Status;
            if (h != null) h(message);
        }

        private static void EnsureActive(MMDevice device, string role)
        {
            if (device == null) throw new InvalidOperationException("Устройство " + role + " не выбрано");
            if (device.State != DeviceState.Active)
                throw new InvalidOperationException("Устройство " + role + " «" + SafeName(device) + "» недоступно");
        }

        private static string SafeName(MMDevice d)
        {
            if (d == null) return "—";
            try { return d.FriendlyName; } catch { return "—"; }
        }

        private static WaveFormat NormalizeCaptureFormat(WaveFormat format)
        {
            if (format == null) return WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);
            var ext = format as WaveFormatExtensible;
            if (ext != null)
            {
                if (ext.SubFormat == AudioSubtypes.MFAudioFormat_Float)
                    return WaveFormat.CreateIeeeFloatWaveFormat(ext.SampleRate, ext.Channels);
                if (ext.SubFormat == AudioSubtypes.MFAudioFormat_PCM)
                    return new WaveFormat(ext.SampleRate, ext.BitsPerSample, ext.Channels);
            }
            return format;
        }

        private static void SafeDispose(IDisposable target)
        {
            if (target == null) return;
            try { target.Dispose(); } catch { }
        }

        private static IWaveProvider ToDeviceFormat(ISampleProvider provider, WaveFormat device)
        {
            return provider.ToWaveProvider16();
        }

        private static WasapiOut OpenOutput(MMDevice device, IWaveProvider provider,
                                           int latencyMs, EventHandler<StoppedEventArgs> stopped)
        {
            WasapiOut output = null;
            try
            {
                output = new WasapiOut(device, AudioClientShareMode.Shared, false, latencyMs);
                if (stopped != null) output.PlaybackStopped += stopped;
                output.Init(provider);
                output.Play();
                return output;
            }
            catch
            {
                SafeDispose(output);
            }

            output = new WasapiOut(device, AudioClientShareMode.Shared, true, latencyMs + 40);
            if (stopped != null) output.PlaybackStopped += stopped;
            output.Init(provider);
            output.Play();
            return output;
        }

        private static ISampleProvider Adapt(ISampleProvider source, WaveFormat target)
        {
            if (source.WaveFormat.SampleRate != target.SampleRate)
                source = new WdlResamplingSampleProvider(source, target.SampleRate);
            if (source.WaveFormat.Channels != target.Channels)
                source = new ChannelMapSampleProvider(source, target.Channels);
            return source;
        }

        // ---------------- Real-Time Mixer + Hard Bass + EQ + Spectrum ----------------

        private sealed class MixedOutput : ISampleProvider
        {
            private readonly object gate = new object();
            private readonly List<ISampleProvider> persistent = new List<ISampleProvider>();
            private readonly List<Voice> transient = new List<Voice>();
            private readonly AudioEngine owner;
            private readonly bool isMonitor;
            private readonly HardBassProcessor bassSounds;
            private readonly HardBassProcessor bassMaster;
            private readonly ThreeBandEq eq;

            private float[] scratch = new float[0];
            private float[] soundsBuf = new float[0];

            public WaveFormat WaveFormat { get; private set; }

            public MixedOutput(WaveFormat format, AudioEngine owner, bool isMonitor)
            {
                WaveFormat = format;
                this.owner = owner;
                this.isMonitor = isMonitor;
                bassSounds = new HardBassProcessor(format.SampleRate, format.Channels);
                bassMaster = new HardBassProcessor(format.SampleRate, format.Channels);
                eq = new ThreeBandEq(format.SampleRate, format.Channels);
            }

            public int SoundCount { get { lock (gate) return transient.Count; } }
            public void AddPersistent(ISampleProvider provider) { lock (gate) persistent.Add(provider); }

            public void AddSound(Voice voice)
            {
                lock (gate)
                {
                    if (voice.Tag != null)
                    {
                        for (int i = transient.Count - 1; i >= 0; i--)
                        {
                            if (object.Equals(transient[i].Tag, voice.Tag))
                            {
                                DisposeQuiet(transient[i]);
                                transient.RemoveAt(i);
                            }
                        }
                    }
                    transient.Add(voice);
                }
            }

            public void ClearSounds()
            {
                lock (gate)
                {
                    foreach (var p in transient) DisposeQuiet(p);
                    transient.Clear();
                }
            }

            public int Read(float[] buffer, int offset, int count)
            {
                lock (gate)
                {
                    Array.Clear(buffer, offset, count);
                    if (scratch.Length < count) scratch = new float[count];
                    if (soundsBuf.Length < count) soundsBuf = new float[count];
                    Array.Clear(soundsBuf, 0, count);

                    // 1. Mix soundboard clips into soundsBuf
                    for (int i = transient.Count - 1; i >= 0; i--)
                    {
                        if (MixOne(transient[i], soundsBuf, 0, count) < 0)
                        {
                            DisposeQuiet(transient[i]);
                            transient.RemoveAt(i);
                        }
                    }

                    float sGain = owner.MuteSounds ? 0f : owner.SoundsVolume;
                    float sPeak = 0f;
                    for (int i = 0; i < count; i++)
                    {
                        float sv = soundsBuf[i] * sGain;
                        soundsBuf[i] = sv;
                        float a = Math.Abs(sv);
                        if (a > sPeak) sPeak = a;
                    }

                    var hb = owner.HardBassConfig;
                    if (hb != null && hb.Enabled && hb.Target == "SoundsOnly")
                        bassSounds.Process(soundsBuf, 0, count, hb);

                    // 2. Mix persistent (mic/loopback/voice) into buffer
                    for (int i = 0; i < persistent.Count; i++)
                        MixOne(persistent[i], buffer, offset, count);

                    // 3. Sum sounds + persistent and apply Master/Monitor gain
                    float busGain = isMonitor
                        ? ((owner.MuteMonitor || owner.MuteMaster) ? 0f : owner.MonitorVolume * owner.MasterVolume)
                        : (owner.MuteMaster ? 0f : owner.MasterVolume);

                    for (int i = 0; i < count; i++)
                        buffer[offset + i] = (buffer[offset + i] + soundsBuf[i]) * busGain;

                    // 4. Master 3-Band EQ
                    var mx = owner.MixerConfig;
                    if (mx != null && !isMonitor)
                        eq.Process(buffer, offset, count, (float)mx.EqLowDb, (float)mx.EqMidDb, (float)mx.EqHighDb);

                    // 5. Master Hard Bass
                    if (hb != null && hb.Enabled && hb.Target == "Master")
                        bassMaster.Process(buffer, offset, count, hb);

                    // 6. Final soft limiter + level meters + 20-band spectrum visualizer
                    float mPeak = 0f;
                    int bands = owner.Spectrum.Length;
                    int stride = Math.Max(1, count / bands);

                    for (int i = 0; i < count; i++)
                    {
                        float v = DspMath.SoftLimit(buffer[offset + i]);
                        buffer[offset + i] = v;
                        float a = Math.Abs(v);
                        if (a > mPeak) mPeak = a;
                    }

                    if (!isMonitor)
                    {
                        owner.SoundsLevel = sPeak >= owner.SoundsLevel ? sPeak : owner.SoundsLevel * 0.86f + sPeak * 0.14f;
                        owner.MasterLevel = mPeak >= owner.MasterLevel ? mPeak : owner.MasterLevel * 0.86f + mPeak * 0.14f;

                        // Fast lightweight time-band energy for smooth 60fps header visualizer
                        for (int b = 0; b < bands; b++)
                        {
                            float sum = 0f;
                            int start = b * stride;
                            int end = Math.Min(count, start + stride);
                            for (int k = start; k < end; k++)
                                sum += Math.Abs(buffer[offset + k]);
                            float avg = (end > start) ? (sum / (end - start)) * 2.4f : 0f;
                            if (hb != null && hb.Enabled && b < 6) avg *= 1.35f;
                            if (avg > 1f) avg = 1f;
                            float prev = owner.Spectrum[b];
                            owner.Spectrum[b] = avg >= prev ? avg : prev * 0.80f + avg * 0.20f;
                        }
                    }
                    else
                    {
                        owner.MonitorLevel = mPeak >= owner.MonitorLevel ? mPeak : owner.MonitorLevel * 0.86f + mPeak * 0.14f;
                    }

                    return count;
                }
            }

            private int MixOne(ISampleProvider provider, float[] destination, int offset, int count)
            {
                int n;
                try
                {
                    Array.Clear(scratch, 0, count);
                    n = provider.Read(scratch, 0, count);
                }
                catch { return -1; }
                if (n <= 0) return -1;
                for (int i = 0; i < n; i++) destination[offset + i] += scratch[i];
                return n;
            }

            private static void DisposeQuiet(object target)
            {
                var d = target as IDisposable;
                if (d != null) { try { d.Dispose(); } catch { } }
            }
        }

        private sealed class Voice : ISampleProvider, IDisposable
        {
            private readonly ISampleProvider inner;
            private readonly IDisposable source;
            public object Tag { get; private set; }
            public Voice(ISampleProvider inner, IDisposable source, object tag) { this.inner = inner; this.source = source; Tag = tag; }
            public WaveFormat WaveFormat { get { return inner.WaveFormat; } }
            public int Read(float[] buffer, int offset, int count) { return inner.Read(buffer, offset, count); }
            public void Dispose()
            {
                if (!ReferenceEquals(inner, source)) { var d = inner as IDisposable; if (d != null) { try { d.Dispose(); } catch { } } }
                if (source != null) { try { source.Dispose(); } catch { } }
            }
        }

        private sealed class RateSampleProvider : ISampleProvider
        {
            private readonly ISampleProvider source;
            public WaveFormat WaveFormat { get; private set; }
            public RateSampleProvider(ISampleProvider source, double rate)
            {
                this.source = source;
                if (rate < 0.5) rate = 0.5;
                if (rate > 2.0) rate = 2.0;
                int sampleRate = Math.Max(4000, (int)Math.Round(source.WaveFormat.SampleRate * rate));
                WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, source.WaveFormat.Channels);
            }
            public int Read(float[] buffer, int offset, int count) { return source.Read(buffer, offset, count); }
        }

        private sealed class LoopSampleProvider : ISampleProvider
        {
            private readonly AudioFileReader reader;
            public WaveFormat WaveFormat { get { return reader.WaveFormat; } }
            public LoopSampleProvider(AudioFileReader reader) { this.reader = reader; }
            public int Read(float[] buffer, int offset, int count)
            {
                int total = 0;
                for (int guard = 0; guard < 64 && total < count; guard++)
                {
                    int read = reader.Read(buffer, offset + total, count - total);
                    if (read > 0) { total += read; continue; }
                    if (reader.Length <= 0) break;
                    try { reader.Position = 0; } catch { break; }
                    if (total > 0) break;
                }
                return total;
            }
        }

        private sealed class ChannelMapSampleProvider : ISampleProvider
        {
            private readonly ISampleProvider source;
            private float[] temp = new float[0];
            public WaveFormat WaveFormat { get; private set; }
            public ChannelMapSampleProvider(ISampleProvider source, int outputChannels)
            {
                this.source = source;
                WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(source.WaveFormat.SampleRate, outputChannels);
            }
            public int Read(float[] buffer, int offset, int count)
            {
                int outCh = WaveFormat.Channels;
                int inCh = source.WaveFormat.Channels;
                if (outCh <= 0 || inCh <= 0) return 0;
                int frames = count / outCh;
                if (frames <= 0) return 0;
                int need = frames * inCh;
                if (temp.Length < need) temp = new float[need];
                int read = source.Read(temp, 0, need);
                int gotFrames = read / inCh;
                for (int f = 0; f < gotFrames; f++)
                {
                    int srcIndex = f * inCh;
                    int dstIndex = offset + f * outCh;
                    for (int c = 0; c < outCh; c++)
                        buffer[dstIndex + c] = temp[srcIndex + (c < inCh ? c : inCh - 1)];
                }
                return gotFrames * outCh;
            }
        }
    }
}
