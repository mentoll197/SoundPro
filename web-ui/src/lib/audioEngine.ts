export type SoundCategory = 'Мемы' | 'Музыка' | 'Эффекты';

export interface SoundItem {
  id: string;
  name: string;
  url: string;
  category: SoundCategory;
  hotkey: string;
  volume: number;
  rate: number;
  loop: boolean;
  favorite: boolean;
  durationSec: number;
  waveform: number[];
  isBuiltin?: boolean;
}

export type BassPreset = 'Off' | 'Light' | 'Club' | 'HardBass' | 'Nuclear' | 'Custom';
export type VoicePreset =
  | 'Normal'
  | 'Chipmunk'
  | 'Demon'
  | 'Robot'
  | 'Radio'
  | 'Cave'
  | 'Anonymous'
  | 'Custom';

export interface MixerState {
  masterVolume: number; // 0..1.5
  soundsVolume: number; // 0..1.5
  micVolume: number; // 0..2.0
  monitorVolume: number; // 0..1.5
  muteMaster: boolean;
  muteSounds: boolean;
  muteMic: boolean;
  muteMonitor: boolean;
  eqLowDb: number; // -12..12
  eqMidDb: number;
  eqHighDb: number;
}

export interface HardBassState {
  enabled: boolean;
  preset: BassPreset;
  boostDb: number; // 0..24
  subPunchDb: number; // 0..18
  freqHz: number; // 55..180
  drive: number; // 0..1
}

export interface VoiceChangerState {
  enabled: boolean;
  micActive: boolean;
  monitorSelf: boolean;
  preset: VoicePreset;
  pitchSemitones: number; // -12..12
  robotFreqHz: number; // 0..200
  robotMix: number; // 0..1
  echoMix: number; // 0..0.85
  echoDelayMs: number; // 30..450
  distortion: number; // 0..1
  radioBandpass: boolean;
}

export interface TelemetryData {
  masterL: number;
  masterR: number;
  soundsLevel: number;
  micLevel: number;
  spectrum: Float32Array; // 32 normalized bins 0..1
  energy: number;
}

function makeDriveCurve(amount: number): Float32Array {
  const n = 2048;
  const curve = new Float32Array(n);
  const k = 1 + amount * 14;
  const norm = Math.max(0.6, Math.tanh(k * 0.55));
  for (let i = 0; i < n; i++) {
    const x = (i * 2) / n - 1;
    curve[i] = Math.tanh(x * k) / norm;
  }
  return curve;
}

export function generateWaveformProfile(seedStr: string, bars = 32): number[] {
  let h = 2166136261;
  for (let i = 0; i < seedStr.length; i++) {
    h ^= seedStr.charCodeAt(i);
    h = Math.imul(h, 16777619);
  }
  const out: number[] = [];
  for (let i = 0; i < bars; i++) {
    h ^= h << 13;
    h ^= h >>> 17;
    h ^= h << 5;
    const rnd = ((h >>> 0) % 1000) / 1000;
    const env = Math.sin((i / (bars - 1)) * Math.PI);
    out.push(0.2 + rnd * 0.8 * (0.45 + 0.55 * env));
  }
  return out;
}

/**
 * Full Web Audio API Studio Engine:
 * - Real multi-voice soundboard with Exclusive Playback, Loop, Speed, Per-sound Volume
 * - Real 3-Band EQ (Low/Mid/High)
 * - Real Hard Bass Booster (Low-shelf + 58Hz Sub Punch + WaveShaper Drive + Safety Limiter)
 * - Real Microphone + Voice Changer (Ring Mod Robot, Radio Bandpass, Distortion, Echo)
 * - Real Stereo L/R Analyser + 32-band FFT Spectrum
 */
export class SoundProAudioEngine {
  private ctx: AudioContext | null = null;
  private soundsBus: GainNode | null = null;
  private micBus: GainNode | null = null;
  private masterGain: GainNode | null = null;
  private eqLow: BiquadFilterNode | null = null;
  private eqMid: BiquadFilterNode | null = null;
  private eqHigh: BiquadFilterNode | null = null;
  private bassShelf: BiquadFilterNode | null = null;
  private bassSub: BiquadFilterNode | null = null;
  private bassDrive: WaveShaperNode | null = null;
  private limiter: DynamicsCompressorNode | null = null;

  private masterAnalyser: AnalyserNode | null = null;
  private analyserL: AnalyserNode | null = null;
  private analyserR: AnalyserNode | null = null;
  private soundsAnalyser: AnalyserNode | null = null;
  private micAnalyser: AnalyserNode | null = null;

  // Mic / Voice Changer chain
  private micStream: MediaStream | null = null;
  private micSource: MediaStreamAudioSourceNode | null = null;
  private voiceRadioHp: BiquadFilterNode | null = null;
  private voiceRadioLp: BiquadFilterNode | null = null;
  private voiceDrive: WaveShaperNode | null = null;
  private voiceEchoDelay: DelayNode | null = null;
  private voiceEchoFb: GainNode | null = null;
  private voiceEchoWet: GainNode | null = null;
  private voiceRingOsc: OscillatorNode | null = null;
  private voiceRingDepth: GainNode | null = null;
  private voiceRingModGain: GainNode | null = null;
  private voiceDryGain: GainNode | null = null;

  private activeSources = new Map<string, { source: AudioBufferSourceNode; gain: GainNode }>();
  private bufferCache = new Map<string, AudioBuffer>();
  private freqBuf = new Uint8Array(64);
  private timeBufL = new Uint8Array(256);
  private timeBufR = new Uint8Array(256);
  private timeBufS = new Uint8Array(256);
  private timeBufM = new Uint8Array(256);
  private spectrumOut = new Float32Array(32);

  public isInitialized(): boolean {
    return this.ctx !== null && this.ctx.state === 'running';
  }

  public getSampleRate(): number {
    return this.ctx?.sampleRate ?? 48000;
  }

  public async ensureContext(): Promise<AudioContext> {
    if (!this.ctx) {
      const ctx = new AudioContext({ latencyHint: 'interactive' });
      this.ctx = ctx;

      this.soundsBus = ctx.createGain();
      this.micBus = ctx.createGain();
      this.masterGain = ctx.createGain();

      // 3-Band EQ
      this.eqLow = ctx.createBiquadFilter();
      this.eqLow.type = 'lowshelf';
      this.eqLow.frequency.value = 120;

      this.eqMid = ctx.createBiquadFilter();
      this.eqMid.type = 'peaking';
      this.eqMid.frequency.value = 1000;
      this.eqMid.Q.value = 0.9;

      this.eqHigh = ctx.createBiquadFilter();
      this.eqHigh.type = 'highshelf';
      this.eqHigh.frequency.value = 4500;

      // Hard Bass Chain
      this.bassShelf = ctx.createBiquadFilter();
      this.bassShelf.type = 'lowshelf';
      this.bassShelf.frequency.value = 110;

      this.bassSub = ctx.createBiquadFilter();
      this.bassSub.type = 'peaking';
      this.bassSub.frequency.value = 58;
      this.bassSub.Q.value = 1.15;

      this.bassDrive = ctx.createWaveShaper();
      this.bassDrive.oversample = '2x';
      this.bassDrive.curve = makeDriveCurve(0);

      // Master Limiter
      this.limiter = ctx.createDynamicsCompressor();
      this.limiter.threshold.value = -2.0;
      this.limiter.knee.value = 6;
      this.limiter.ratio.value = 12;
      this.limiter.attack.value = 0.003;
      this.limiter.release.value = 0.12;

      // Analysers (Master FFT + Stereo L/R + Sounds + Mic)
      this.masterAnalyser = ctx.createAnalyser();
      this.masterAnalyser.fftSize = 128;
      this.masterAnalyser.smoothingTimeConstant = 0.78;

      const splitter = ctx.createChannelSplitter(2);
      this.analyserL = ctx.createAnalyser();
      this.analyserL.fftSize = 256;
      this.analyserR = ctx.createAnalyser();
      this.analyserR.fftSize = 256;

      this.soundsAnalyser = ctx.createAnalyser();
      this.soundsAnalyser.fftSize = 256;
      this.micAnalyser = ctx.createAnalyser();
      this.micAnalyser.fftSize = 256;

      // Wire graph
      this.soundsBus.connect(this.soundsAnalyser);
      this.soundsBus.connect(this.masterGain);

      this.micBus.connect(this.micAnalyser);
      this.micBus.connect(this.masterGain);

      this.masterGain.connect(this.eqLow);
      this.eqLow.connect(this.eqMid);
      this.eqMid.connect(this.eqHigh);
      this.eqHigh.connect(this.bassShelf);
      this.bassShelf.connect(this.bassSub);
      this.bassSub.connect(this.bassDrive);
      this.bassDrive.connect(this.limiter);

      this.limiter.connect(this.masterAnalyser);
      this.limiter.connect(splitter);
      splitter.connect(this.analyserL, 0);
      splitter.connect(this.analyserR, 1);
      this.limiter.connect(ctx.destination);
    }

    if (this.ctx.state === 'suspended') {
      await this.ctx.resume();
    }
    return this.ctx;
  }

  public applyMixer(m: MixerState) {
    if (!this.ctx || !this.masterGain || !this.soundsBus || !this.micBus) return;
    const now = this.ctx.currentTime;
    this.masterGain.gain.setTargetAtTime(m.muteMaster ? 0 : m.masterVolume, now, 0.015);
    this.soundsBus.gain.setTargetAtTime(m.muteSounds ? 0 : m.soundsVolume, now, 0.015);
    this.micBus.gain.setTargetAtTime(m.muteMic ? 0 : m.micVolume, now, 0.015);
    if (this.eqLow) this.eqLow.gain.setTargetAtTime(m.eqLowDb, now, 0.02);
    if (this.eqMid) this.eqMid.gain.setTargetAtTime(m.eqMidDb, now, 0.02);
    if (this.eqHigh) this.eqHigh.gain.setTargetAtTime(m.eqHighDb, now, 0.02);
  }

  public applyHardBass(hb: HardBassState) {
    if (!this.ctx || !this.bassShelf || !this.bassSub || !this.bassDrive) return;
    const now = this.ctx.currentTime;
    if (!hb.enabled) {
      this.bassShelf.gain.setTargetAtTime(0, now, 0.02);
      this.bassSub.gain.setTargetAtTime(0, now, 0.02);
      this.bassDrive.curve = makeDriveCurve(0);
    } else {
      this.bassShelf.frequency.setTargetAtTime(hb.freqHz, now, 0.02);
      this.bassShelf.gain.setTargetAtTime(hb.boostDb, now, 0.02);
      this.bassSub.gain.setTargetAtTime(hb.subPunchDb, now, 0.02);
      this.bassDrive.curve = makeDriveCurve(hb.drive);
    }
  }

  public async setMicrophoneEnabled(enabled: boolean, deviceId?: string): Promise<void> {
    if (!enabled) {
      this.stopMicrophone();
      return;
    }
    const ctx = await this.ensureContext();
    this.stopMicrophone();

    const stream = await navigator.mediaDevices.getUserMedia({
      audio: {
        deviceId: deviceId ? { exact: deviceId } : undefined,
        echoCancellation: false,
        noiseSuppression: false,
        autoGainControl: false,
      },
    });
    this.micStream = stream;
    this.micSource = ctx.createMediaStreamSource(stream);

    // Voice Changer DSP graph
    this.voiceRadioHp = ctx.createBiquadFilter();
    this.voiceRadioHp.type = 'highpass';
    this.voiceRadioHp.frequency.value = 20;

    this.voiceRadioLp = ctx.createBiquadFilter();
    this.voiceRadioLp.type = 'lowpass';
    this.voiceRadioLp.frequency.value = 20000;

    this.voiceDrive = ctx.createWaveShaper();
    this.voiceDrive.curve = makeDriveCurve(0);

    // Ring Modulator
    this.voiceRingOsc = ctx.createOscillator();
    this.voiceRingOsc.type = 'sine';
    this.voiceRingOsc.frequency.value = 60;
    this.voiceRingDepth = ctx.createGain();
    this.voiceRingDepth.gain.value = 0;
    this.voiceRingModGain = ctx.createGain();
    this.voiceRingModGain.gain.value = 0;
    this.voiceDryGain = ctx.createGain();
    this.voiceDryGain.gain.value = 1;

    this.voiceRingOsc.connect(this.voiceRingDepth);
    this.voiceRingDepth.connect(this.voiceRingModGain.gain);
    this.voiceRingOsc.start();

    // Echo Delay
    this.voiceEchoDelay = ctx.createDelay(0.6);
    this.voiceEchoDelay.delayTime.value = 0.16;
    this.voiceEchoFb = ctx.createGain();
    this.voiceEchoFb.gain.value = 0;
    this.voiceEchoWet = ctx.createGain();
    this.voiceEchoWet.gain.value = 0;

    this.micSource.connect(this.voiceRadioHp);
    this.voiceRadioHp.connect(this.voiceRadioLp);
    this.voiceRadioLp.connect(this.voiceDrive);

    this.voiceDrive.connect(this.voiceDryGain);
    this.voiceDrive.connect(this.voiceRingModGain);

    const postVoice = ctx.createGain();
    this.voiceDryGain.connect(postVoice);
    this.voiceRingModGain.connect(postVoice);

    // Echo send
    postVoice.connect(this.voiceEchoDelay);
    this.voiceEchoDelay.connect(this.voiceEchoFb);
    this.voiceEchoFb.connect(this.voiceEchoDelay);
    this.voiceEchoDelay.connect(this.voiceEchoWet);

    if (this.micBus) {
      postVoice.connect(this.micBus);
      this.voiceEchoWet.connect(this.micBus);
    }
  }

  public applyVoiceChanger(vc: VoiceChangerState) {
    if (!this.ctx || !this.voiceRadioHp || !this.voiceRadioLp || !this.voiceDrive) return;
    const now = this.ctx.currentTime;
    if (!vc.enabled) {
      this.voiceRadioHp.frequency.setTargetAtTime(20, now, 0.02);
      this.voiceRadioLp.frequency.setTargetAtTime(20000, now, 0.02);
      this.voiceDrive.curve = makeDriveCurve(0);
      this.voiceDryGain?.gain.setTargetAtTime(1, now, 0.02);
      this.voiceRingDepth?.gain.setTargetAtTime(0, now, 0.02);
      this.voiceEchoWet?.gain.setTargetAtTime(0, now, 0.02);
      this.voiceEchoFb?.gain.setTargetAtTime(0, now, 0.02);
      return;
    }

    // Radio Bandpass
    this.voiceRadioHp.frequency.setTargetAtTime(vc.radioBandpass ? 320 : 25, now, 0.02);
    this.voiceRadioLp.frequency.setTargetAtTime(vc.radioBandpass ? 2800 : 18500, now, 0.02);

    // Distortion
    this.voiceDrive.curve = makeDriveCurve(vc.distortion);

    // Robot Ring Mod
    const rm = vc.robotFreqHz > 1 ? vc.robotMix : 0;
    this.voiceRingOsc?.frequency.setTargetAtTime(Math.max(10, vc.robotFreqHz), now, 0.02);
    this.voiceRingDepth?.gain.setTargetAtTime(rm * 1.4, now, 0.02);
    this.voiceDryGain?.gain.setTargetAtTime(1 - rm * 0.75, now, 0.02);

    // Echo
    this.voiceEchoDelay?.delayTime.setTargetAtTime(vc.echoDelayMs / 1000, now, 0.03);
    this.voiceEchoWet?.gain.setTargetAtTime(vc.echoMix * 0.8, now, 0.02);
    this.voiceEchoFb?.gain.setTargetAtTime(Math.min(0.68, vc.echoMix * 0.6), now, 0.02);
  }

  public stopMicrophone() {
    try {
      this.voiceRingOsc?.stop();
    } catch {
      /* ignore */
    }
    this.micSource?.disconnect();
    this.micStream?.getTracks().forEach((t) => t.stop());
    this.micStream = null;
    this.micSource = null;
    this.voiceRingOsc = null;
  }

  /** Synthesizes punchy studio demo clips so the Soundboard works immediately on first load. */
  public async createBuiltinBuffer(kind: 'bass-drop' | 'cyber-chime' | 'sub-boom' | 'air-horn'): Promise<AudioBuffer> {
    const ctx = await this.ensureContext();
    const sr = ctx.sampleRate;
    const dur = kind === 'bass-drop' ? 2.4 : kind === 'sub-boom' ? 1.8 : 1.3;
    const len = Math.floor(sr * dur);
    const buf = ctx.createBuffer(2, len, sr);
    const chL = buf.getChannelData(0);
    const chR = buf.getChannelData(1);

    for (let i = 0; i < len; i++) {
      const t = i / sr;
      const env = Math.exp(-t * (kind === 'bass-drop' ? 1.6 : 2.5));
      let s = 0;
      if (kind === 'bass-drop') {
        const f = 140 * Math.exp(-t * 1.9) + 38;
        s = Math.sin(2 * Math.PI * f * t) * env * 0.85 + Math.sin(2 * Math.PI * f * 2 * t) * env * 0.25;
      } else if (kind === 'sub-boom') {
        const f = 82 * Math.exp(-t * 2.2) + 32;
        s = Math.tanh(Math.sin(2 * Math.PI * f * t) * 2.4) * env * 0.8;
      } else if (kind === 'cyber-chime') {
        s =
          (Math.sin(2 * Math.PI * 523.25 * t) * 0.4 +
            Math.sin(2 * Math.PI * 783.99 * t) * 0.35 +
            Math.sin(2 * Math.PI * 1046.5 * t) * 0.25) *
          Math.exp(-t * 3.1);
      } else {
        s =
          (Math.sin(2 * Math.PI * 392 * t) +
            Math.sin(2 * Math.PI * 493.88 * t) * 0.7 +
            Math.sin(2 * Math.PI * 587.33 * t) * 0.5) *
          0.32 *
          Math.min(1, t * 25) *
          Math.exp(-Math.max(0, t - 0.5) * 3.5);
      }
      chL[i] = s;
      chR[i] = s * 0.98;
    }
    return buf;
  }

  public async playSound(
    item: SoundItem,
    exclusive: boolean,
    onEnded?: () => void
  ): Promise<number> {
    const ctx = await this.ensureContext();
    if (!this.soundsBus) return 0;

    if (exclusive) {
      this.stopAll();
    } else {
      this.stopOne(item.id);
    }

    let buffer = this.bufferCache.get(item.id);
    if (!buffer) {
      if (item.isBuiltin && item.url.startsWith('builtin://')) {
        const kind = item.url.replace('builtin://', '') as
          | 'bass-drop'
          | 'cyber-chime'
          | 'sub-boom'
          | 'air-horn';
        buffer = await this.createBuiltinBuffer(kind);
      } else {
        const resp = await fetch(item.url);
        if (!resp.ok) throw new Error(`HTTP ${resp.status}`);
        const arr = await resp.arrayBuffer();
        buffer = await ctx.decodeAudioData(arr);
      }
      this.bufferCache.set(item.id, buffer);
    }

    const src = ctx.createBufferSource();
    src.buffer = buffer;
    src.playbackRate.value = Math.max(0.5, Math.min(2.0, item.rate));
    src.loop = item.loop;

    const gain = ctx.createGain();
    gain.gain.value = Math.max(0, Math.min(1.5, item.volume));

    src.connect(gain);
    gain.connect(this.soundsBus);

    src.onended = () => {
      if (this.activeSources.get(item.id)?.source === src) {
        this.activeSources.delete(item.id);
        onEnded?.();
      }
    };

    this.activeSources.set(item.id, { source: src, gain });
    src.start(0);
    return buffer.duration / src.playbackRate.value;
  }

  public async previewUrl(url: string): Promise<void> {
    const ctx = await this.ensureContext();
    if (!this.soundsBus) return;
    this.stopOne('__preview__');
    const resp = await fetch(url);
    if (!resp.ok) throw new Error(`HTTP ${resp.status}`);
    const arr = await resp.arrayBuffer();
    const buf = await ctx.decodeAudioData(arr);
    const src = ctx.createBufferSource();
    src.buffer = buf;
    const g = ctx.createGain();
    g.gain.value = 1.0;
    src.connect(g);
    g.connect(this.soundsBus);
    this.activeSources.set('__preview__', { source: src, gain: g });
    src.onended = () => this.activeSources.delete('__preview__');
    src.start(0);
  }

  public stopOne(id: string) {
    const entry = this.activeSources.get(id);
    if (entry) {
      try {
        entry.source.stop();
        entry.source.disconnect();
        entry.gain.disconnect();
      } catch {
        /* ignore */
      }
      this.activeSources.delete(id);
    }
  }

  public stopAll() {
    for (const [id] of Array.from(this.activeSources.entries())) {
      this.stopOne(id);
    }
  }

  private calcRms(analyser: AnalyserNode | null, buf: Uint8Array): number {
    if (!analyser) return 0;
    analyser.getByteTimeDomainData(buf);
    let peak = 0;
    for (let i = 0; i < buf.length; i++) {
      const v = Math.abs((buf[i] - 128) / 128);
      if (v > peak) peak = v;
    }
    return Math.min(1.2, peak * 1.35);
  }

  public readTelemetry(): TelemetryData {
    let energy = 0;
    if (this.masterAnalyser) {
      this.masterAnalyser.getByteFrequencyData(this.freqBuf);
      for (let i = 0; i < 32; i++) {
        const val = this.freqBuf[i] / 255;
        this.spectrumOut[i] = val;
        energy += val;
      }
      energy /= 32;
    } else {
      this.spectrumOut.fill(0);
    }

    return {
      masterL: this.calcRms(this.analyserL, this.timeBufL),
      masterR: this.calcRms(this.analyserR, this.timeBufR),
      soundsLevel: this.calcRms(this.soundsAnalyser, this.timeBufS),
      micLevel: this.calcRms(this.micAnalyser, this.timeBufM),
      spectrum: this.spectrumOut,
      energy,
    };
  }

  public dispose() {
    this.stopAll();
    this.stopMicrophone();
    this.ctx?.close();
    this.ctx = null;
  }
}
