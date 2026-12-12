import React, { useEffect, useState } from 'react';
import { Mic, MicOff, Volume2, VolumeX, Flame, Sparkles, RotateCcw } from 'lucide-react';
import { LiquidGlass } from './LiquidGlass';
import { SpectrumVisualizer } from './SpectrumVisualizer';
import type { LiquidGlassSettings } from '../lib/liquidGlassEngine';
import type {
  BassPreset,
  HardBassState,
  MixerState,
  SoundProAudioEngine,
  VoiceChangerState,
  VoicePreset,
} from '../lib/audioEngine';

interface MixerViewProps {
  engine: SoundProAudioEngine;
  mixer: MixerState;
  setMixer: React.Dispatch<React.SetStateAction<MixerState>>;
  hardBass: HardBassState;
  setHardBass: React.Dispatch<React.SetStateAction<HardBassState>>;
  voice: VoiceChangerState;
  setVoice: React.Dispatch<React.SetStateAction<VoiceChangerState>>;
  onToggleMic: (next: boolean) => void;
  bgCanvas: HTMLCanvasElement | null;
  glassSettings: LiquidGlassSettings;
  useLiquidGlass: boolean;
  energyRef: React.MutableRefObject<number>;
}

const BASS_PRESETS: { id: BassPreset; label: string; cfg: Partial<HardBassState> }[] = [
  { id: 'Off', label: 'OFF', cfg: { enabled: false, boostDb: 0, subPunchDb: 0, freqHz: 105, drive: 0 } },
  { id: 'Light', label: 'LIGHT +6dB', cfg: { enabled: true, boostDb: 6, subPunchDb: 3, freqHz: 105, drive: 0.1 } },
  { id: 'Club', label: 'CLUB +12dB', cfg: { enabled: true, boostDb: 12, subPunchDb: 7, freqHz: 110, drive: 0.28 } },
  { id: 'HardBass', label: 'HARD BASS', cfg: { enabled: true, boostDb: 18, subPunchDb: 12, freqHz: 115, drive: 0.58 } },
  { id: 'Nuclear', label: 'NUCLEAR', cfg: { enabled: true, boostDb: 24, subPunchDb: 18, freqHz: 125, drive: 0.92 } },
];

const VOICE_PRESETS: { id: VoicePreset; label: string; cfg: Partial<VoiceChangerState> }[] = [
  { id: 'Normal', label: 'NORMAL', cfg: { enabled: false, pitchSemitones: 0, robotFreqHz: 0, robotMix: 0, echoMix: 0, distortion: 0, radioBandpass: false } },
  { id: 'Chipmunk', label: 'CHIPMUNK', cfg: { enabled: true, pitchSemitones: 8, robotFreqHz: 0, robotMix: 0, echoMix: 0, distortion: 0, radioBandpass: false } },
  { id: 'Demon', label: 'DEMON', cfg: { enabled: true, pitchSemitones: -8.5, robotFreqHz: 28, robotMix: 0.18, echoMix: 0.28, echoDelayMs: 140, distortion: 0.36, radioBandpass: false } },
  { id: 'Robot', label: 'ROBOT', cfg: { enabled: true, pitchSemitones: -1, robotFreqHz: 75, robotMix: 0.8, echoMix: 0.22, echoDelayMs: 45, distortion: 0.2, radioBandpass: false } },
  { id: 'Radio', label: 'RADIO', cfg: { enabled: true, pitchSemitones: 0, robotFreqHz: 0, robotMix: 0, echoMix: 0.05, echoDelayMs: 80, distortion: 0.55, radioBandpass: true } },
  { id: 'Cave', label: 'CAVE', cfg: { enabled: true, pitchSemitones: -2, robotFreqHz: 0, robotMix: 0, echoMix: 0.65, echoDelayMs: 240, distortion: 0, radioBandpass: false } },
  { id: 'Anonymous', label: 'ANON', cfg: { enabled: true, pitchSemitones: -5, robotFreqHz: 42, robotMix: 0.35, echoMix: 0.1, echoDelayMs: 90, distortion: 0.22, radioBandpass: true } },
];

const MeterBar: React.FC<{ value: number; label?: string }> = ({ value, label }) => {
  const segs = 24;
  const lit = Math.round(Math.min(1, value) * segs);
  return (
    <div style={{ display: 'flex', alignItems: 'center', gap: 6, width: '100%' }}>
      {label && (
        <span className="font-mono" style={{ fontSize: 10, color: '#858585', width: 10 }}>
          {label}
        </span>
      )}
      <div style={{ display: 'flex', gap: 2, flex: 1, height: 6 }}>
        {Array.from({ length: segs }).map((_, i) => {
          const active = i < lit;
          const color = i >= 20 ? '#ff3b30' : '#ffffff';
          return (
            <div
              key={i}
              style={{
                flex: 1,
                borderRadius: 1,
                background: active ? color : 'rgba(255,255,255,0.08)',
                transition: 'background 0.06s linear',
              }}
            />
          );
        })}
      </div>
    </div>
  );
};

export const MixerView: React.FC<MixerViewProps> = ({
  engine,
  mixer,
  setMixer,
  hardBass,
  setHardBass,
  voice,
  setVoice,
  onToggleMic,
  bgCanvas,
  glassSettings,
  useLiquidGlass,
  energyRef,
}) => {
  const [levels, setLevels] = useState({ l: 0, r: 0, s: 0, m: 0 });
  const [subTab, setSubTab] = useState<'console' | 'bass' | 'voice'>('console');

  useEffect(() => {
    let raf = 0;
    let tick = 0;
    const loop = () => {
      tick++;
      if (tick % 2 === 0) {
        const tel = engine.readTelemetry();
        setLevels({ l: tel.masterL, r: tel.masterR, s: tel.soundsLevel, m: tel.micLevel });
      }
      raf = requestAnimationFrame(loop);
    };
    raf = requestAnimationFrame(loop);
    return () => cancelAnimationFrame(raf);
  }, [engine]);

  const panelBody = (
    <div style={{ padding: 24, display: 'flex', flexDirection: 'column', gap: 20 }}>
      {/* Sub-navigation */}
      <div
        style={{
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          borderBottom: '1px solid rgba(255,255,255,0.1)',
          paddingBottom: 14,
          flexWrap: 'wrap',
          gap: 12,
        }}
      >
        <div style={{ display: 'flex', gap: 24 }}>
          {[
            { id: 'console' as const, label: 'STUDIO CONSOLE & EQ' },
            { id: 'bass' as const, label: 'HARD BASS BOOSTER' },
            { id: 'voice' as const, label: 'VOICE CHANGER' },
          ].map((t) => (
            <button
              key={t.id}
              onClick={() => setSubTab(t.id)}
              className="font-mono"
              style={{
                background: 'transparent',
                border: 'none',
                borderBottom: subTab === t.id ? '2px solid #ffffff' : '2px solid transparent',
                padding: '6px 2px',
                color: subTab === t.id ? '#ffffff' : '#858585',
                fontSize: 12,
                letterSpacing: '0.1em',
                cursor: 'pointer',
                transition: 'color 0.18s ease',
              }}
            >
              {t.label}
            </button>
          ))}
        </div>

        <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
          {hardBass.enabled && (
            <span
              className="font-mono"
              style={{
                fontSize: 10,
                padding: '4px 10px',
                borderRadius: 99,
                background: '#ffffff',
                color: '#050505',
                fontWeight: 600,
              }}
            >
              BASS +{hardBass.boostDb}dB
            </span>
          )}
          {voice.enabled && (
            <span
              className="font-mono"
              style={{
                fontSize: 10,
                padding: '4px 10px',
                borderRadius: 99,
                border: '1px solid rgba(255,255,255,0.35)',
                color: '#ffffff',
              }}
            >
              VOICE: {voice.preset.toUpperCase()}
            </span>
          )}
        </div>
      </div>

      {/* TAB 1: STUDIO CONSOLE & 3-BAND EQ */}
      {subTab === 'console' && (
        <div
          className="anim-enter"
          style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(280px, 1fr))', gap: 24 }}
        >
          {/* Left: Channels */}
          <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
            <div className="font-mono" style={{ fontSize: 11, color: '#858585', letterSpacing: '0.12em' }}>
              CHANNELS / STEREO METERING
            </div>

            {/* Master */}
            <div style={{ borderBottom: '1px solid rgba(255,255,255,0.08)', paddingBottom: 14 }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 6 }}>
                <span className="font-mono" style={{ fontSize: 12, color: '#ffffff' }}>MASTER OUT</span>
                <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
                  <span className="font-mono" style={{ fontSize: 12, color: '#ffffff' }}>
                    {Math.round(mixer.masterVolume * 100)}%
                  </span>
                  <button
                    onClick={() => setMixer((p) => ({ ...p, muteMaster: !p.muteMaster }))}
                    style={{
                      background: mixer.muteMaster ? '#ff3b30' : 'rgba(255,255,255,0.07)',
                      color: '#ffffff',
                      border: '1px solid rgba(255,255,255,0.14)',
                      borderRadius: 4,
                      padding: '3px 8px',
                      fontSize: 10,
                      cursor: 'pointer',
                    }}
                    className="font-mono"
                  >
                    {mixer.muteMaster ? 'MUTE' : 'M'}
                  </button>
                </div>
              </div>
              <input
                type="range"
                className="studio-fader"
                min={0}
                max={150}
                value={Math.round(mixer.masterVolume * 100)}
                onChange={(e) => setMixer((p) => ({ ...p, masterVolume: Number(e.target.value) / 100 }))}
              />
              <div style={{ display: 'flex', flexDirection: 'column', gap: 4, marginTop: 6 }}>
                <MeterBar value={levels.l} label="L" />
                <MeterBar value={levels.r} label="R" />
              </div>
            </div>

            {/* Soundboard */}
            <div style={{ borderBottom: '1px solid rgba(255,255,255,0.08)', paddingBottom: 14 }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 6 }}>
                <span className="font-mono" style={{ fontSize: 12, color: '#d0d0d8' }}>SOUNDBOARD</span>
                <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
                  <span className="font-mono" style={{ fontSize: 12 }}>
                    {Math.round(mixer.soundsVolume * 100)}%
                  </span>
                  <button
                    onClick={() => setMixer((p) => ({ ...p, muteSounds: !p.muteSounds }))}
                    style={{
                      background: mixer.muteSounds ? '#ff3b30' : 'rgba(255,255,255,0.07)',
                      color: '#ffffff',
                      border: '1px solid rgba(255,255,255,0.14)',
                      borderRadius: 4,
                      padding: '3px 8px',
                      fontSize: 10,
                      cursor: 'pointer',
                    }}
                    className="font-mono"
                  >
                    {mixer.muteSounds ? 'MUTE' : 'M'}
                  </button>
                </div>
              </div>
              <input
                type="range"
                className="studio-fader"
                min={0}
                max={150}
                value={Math.round(mixer.soundsVolume * 100)}
                onChange={(e) => setMixer((p) => ({ ...p, soundsVolume: Number(e.target.value) / 100 }))}
              />
              <div style={{ marginTop: 6 }}>
                <MeterBar value={levels.s} />
              </div>
            </div>

            {/* Microphone */}
            <div style={{ borderBottom: '1px solid rgba(255,255,255,0.08)', paddingBottom: 14 }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 6 }}>
                <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                  <span className="font-mono" style={{ fontSize: 12, color: '#d0d0d8' }}>MICROPHONE</span>
                  <button
                    onClick={() => onToggleMic(!voice.micActive)}
                    className="font-mono"
                    style={{
                      display: 'inline-flex',
                      alignItems: 'center',
                      gap: 5,
                      fontSize: 10,
                      padding: '3px 8px',
                      borderRadius: 99,
                      background: voice.micActive ? '#ffffff' : 'rgba(255,255,255,0.08)',
                      color: voice.micActive ? '#050505' : '#ffffff',
                      border: '1px solid rgba(255,255,255,0.15)',
                      cursor: 'pointer',
                    }}
                  >
                    {voice.micActive ? <Mic size={11} /> : <MicOff size={11} />}
                    {voice.micActive ? 'LIVE' : 'OFF'}
                  </button>
                </div>
                <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
                  <span className="font-mono" style={{ fontSize: 12 }}>
                    {Math.round(mixer.micVolume * 100)}%
                  </span>
                  <button
                    onClick={() => setMixer((p) => ({ ...p, muteMic: !p.muteMic }))}
                    style={{
                      background: mixer.muteMic ? '#ff3b30' : 'rgba(255,255,255,0.07)',
                      color: '#ffffff',
                      border: '1px solid rgba(255,255,255,0.14)',
                      borderRadius: 4,
                      padding: '3px 8px',
                      fontSize: 10,
                      cursor: 'pointer',
                    }}
                    className="font-mono"
                  >
                    {mixer.muteMic ? 'MUTE' : 'M'}
                  </button>
                </div>
              </div>
              <input
                type="range"
                className="studio-fader"
                min={0}
                max={200}
                value={Math.round(mixer.micVolume * 100)}
                onChange={(e) => setMixer((p) => ({ ...p, micVolume: Number(e.target.value) / 100 }))}
              />
              <div style={{ marginTop: 6 }}>
                <MeterBar value={levels.m} />
              </div>
            </div>

            {/* Monitoring */}
            <div>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 6 }}>
                <span className="font-mono" style={{ fontSize: 12, color: '#d0d0d8' }}>MONITORING</span>
                <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
                  <span className="font-mono" style={{ fontSize: 12 }}>
                    {Math.round(mixer.monitorVolume * 100)}%
                  </span>
                  <button
                    onClick={() => setMixer((p) => ({ ...p, muteMonitor: !p.muteMonitor }))}
                    style={{
                      background: mixer.muteMonitor ? '#ff3b30' : 'rgba(255,255,255,0.07)',
                      color: '#ffffff',
                      border: '1px solid rgba(255,255,255,0.14)',
                      borderRadius: 4,
                      padding: '3px 8px',
                      fontSize: 10,
                      cursor: 'pointer',
                    }}
                    className="font-mono"
                  >
                    {mixer.muteMonitor ? <VolumeX size={11} /> : <Volume2 size={11} />}
                  </button>
                </div>
              </div>
              <input
                type="range"
                className="studio-fader"
                min={0}
                max={150}
                value={Math.round(mixer.monitorVolume * 100)}
                onChange={(e) => setMixer((p) => ({ ...p, monitorVolume: Number(e.target.value) / 100 }))}
              />
            </div>
          </div>

          {/* Right: 3-Band EQ + Real-Time Frequency Analyzer */}
          <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <span className="font-mono" style={{ fontSize: 11, color: '#858585', letterSpacing: '0.12em' }}>
                3-BAND PARAMETRIC EQ
              </span>
              <button
                onClick={() => setMixer((p) => ({ ...p, eqLowDb: 0, eqMidDb: 0, eqHighDb: 0 }))}
                className="font-mono"
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: 5,
                  background: 'transparent',
                  border: '1px solid rgba(255,255,255,0.14)',
                  borderRadius: 6,
                  color: '#858585',
                  padding: '3px 8px',
                  fontSize: 10,
                  cursor: 'pointer',
                }}
              >
                <RotateCcw size={10} /> RESET EQ
              </button>
            </div>

            {[
              { label: 'BASS (120 HZ)', key: 'eqLowDb' as const, val: mixer.eqLowDb },
              { label: 'MID (1.0 KHZ)', key: 'eqMidDb' as const, val: mixer.eqMidDb },
              { label: 'TREBLE (4.5 KHZ)', key: 'eqHighDb' as const, val: mixer.eqHighDb },
            ].map((band) => (
              <div key={band.key}>
                <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 4 }}>
                  <span className="font-mono" style={{ fontSize: 11, color: '#b5b5c0' }}>{band.label}</span>
                  <span className="font-mono" style={{ fontSize: 11, color: '#ffffff' }}>
                    {band.val > 0 ? `+${band.val}` : band.val} dB
                  </span>
                </div>
                <input
                  type="range"
                  className="studio-fader"
                  min={-12}
                  max={12}
                  step={0.5}
                  value={band.val}
                  onChange={(e) => setMixer((p) => ({ ...p, [band.key]: Number(e.target.value) }))}
                />
              </div>
            ))}

            <div
              style={{
                marginTop: 'auto',
                padding: 14,
                borderRadius: 12,
                background: 'rgba(5,5,6,0.65)',
                border: '1px solid rgba(255,255,255,0.1)',
              }}
            >
              <div className="font-mono" style={{ fontSize: 10, color: '#858585', marginBottom: 8 }}>
                REAL-TIME FFT SPECTRUM ANALYZER
              </div>
              <SpectrumVisualizer engine={engine} height={92} energyRef={energyRef} />
            </div>
          </div>
        </div>
      )}

      {/* TAB 2: HARD BASS BOOSTER */}
      {subTab === 'bass' && (
        <div className="anim-enter" style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
            <button
              onClick={() =>
                setHardBass((p) => ({
                  ...p,
                  enabled: !p.enabled,
                  ...( !p.enabled && p.boostDb < 1 ? { preset: 'HardBass', boostDb: 18, subPunchDb: 12, drive: 0.58 } : {} ),
                }))
              }
              className="font-mono"
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: 8,
                padding: '10px 20px',
                borderRadius: 99,
                background: hardBass.enabled ? '#ffffff' : 'rgba(255,255,255,0.06)',
                color: hardBass.enabled ? '#050505' : '#ffffff',
                border: '1px solid rgba(255,255,255,0.2)',
                fontWeight: 600,
                fontSize: 12,
                cursor: 'pointer',
              }}
            >
              <Flame size={14} />
              HARD BASS: {hardBass.enabled ? 'ACTIVE' : 'BYPASS'}
            </button>

            <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8 }}>
              {BASS_PRESETS.map((pr) => {
                const active = hardBass.preset === pr.id && (pr.id === 'Off' || hardBass.enabled);
                return (
                  <button
                    key={pr.id}
                    onClick={() => setHardBass((p) => ({ ...p, preset: pr.id, ...pr.cfg }))}
                    className="font-mono"
                    style={{
                      padding: '7px 14px',
                      borderRadius: 99,
                      background: active ? '#ffffff' : 'rgba(255,255,255,0.05)',
                      color: active ? '#050505' : '#b5b5c0',
                      border: '1px solid rgba(255,255,255,0.14)',
                      fontSize: 11,
                      cursor: 'pointer',
                    }}
                  >
                    {pr.label}
                  </button>
                );
              })}
            </div>
          </div>

          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 20 }}>
            <div>
              <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 4 }}>
                <span className="font-mono" style={{ fontSize: 11, color: '#858585' }}>LOW SHELF BOOST</span>
                <span className="font-mono" style={{ fontSize: 11 }}>+{hardBass.boostDb} dB</span>
              </div>
              <input
                type="range"
                className="studio-fader"
                min={0}
                max={24}
                step={0.5}
                value={hardBass.boostDb}
                onChange={(e) => setHardBass((p) => ({ ...p, enabled: true, preset: 'Custom', boostDb: Number(e.target.value) }))}
              />
            </div>

            <div>
              <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 4 }}>
                <span className="font-mono" style={{ fontSize: 11, color: '#858585' }}>SUB PUNCH (58 HZ)</span>
                <span className="font-mono" style={{ fontSize: 11 }}>+{hardBass.subPunchDb} dB</span>
              </div>
              <input
                type="range"
                className="studio-fader"
                min={0}
                max={18}
                step={0.5}
                value={hardBass.subPunchDb}
                onChange={(e) => setHardBass((p) => ({ ...p, enabled: true, preset: 'Custom', subPunchDb: Number(e.target.value) }))}
              />
            </div>

            <div>
              <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 4 }}>
                <span className="font-mono" style={{ fontSize: 11, color: '#858585' }}>CUTOFF FREQUENCY</span>
                <span className="font-mono" style={{ fontSize: 11 }}>{hardBass.freqHz} Hz</span>
              </div>
              <input
                type="range"
                className="studio-fader"
                min={55}
                max={180}
                value={hardBass.freqHz}
                onChange={(e) => setHardBass((p) => ({ ...p, preset: 'Custom', freqHz: Number(e.target.value) }))}
              />
            </div>

            <div>
              <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 4 }}>
                <span className="font-mono" style={{ fontSize: 11, color: '#858585' }}>HARD DRIVE SATURATION</span>
                <span className="font-mono" style={{ fontSize: 11 }}>{Math.round(hardBass.drive * 100)}%</span>
              </div>
              <input
                type="range"
                className="studio-fader"
                min={0}
                max={100}
                value={Math.round(hardBass.drive * 100)}
                onChange={(e) => setHardBass((p) => ({ ...p, enabled: true, preset: 'Custom', drive: Number(e.target.value) / 100 }))}
              />
            </div>
          </div>
        </div>
      )}

      {/* TAB 3: VOICE CHANGER */}
      {subTab === 'voice' && (
        <div className="anim-enter" style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
            <div style={{ display: 'flex', gap: 10 }}>
              <button
                onClick={() => onToggleMic(!voice.micActive)}
                className="font-mono"
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: 8,
                  padding: '9px 16px',
                  borderRadius: 99,
                  background: voice.micActive ? '#ffffff' : 'rgba(255,255,255,0.06)',
                  color: voice.micActive ? '#050505' : '#ffffff',
                  border: '1px solid rgba(255,255,255,0.2)',
                  fontWeight: 600,
                  fontSize: 11,
                  cursor: 'pointer',
                }}
              >
                {voice.micActive ? <Mic size={13} /> : <MicOff size={13} />}
                MIC: {voice.micActive ? 'LIVE' : 'OFF'}
              </button>

              <button
                onClick={() =>
                  setVoice((p) => ({
                    ...p,
                    enabled: !p.enabled,
                    ...(!p.enabled && p.preset === 'Normal' ? { preset: 'Demon', robotFreqHz: 28, robotMix: 0.18, echoMix: 0.28, distortion: 0.36 } : {}),
                  }))
                }
                className="font-mono"
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: 8,
                  padding: '9px 16px',
                  borderRadius: 99,
                  background: voice.enabled ? '#ffffff' : 'rgba(255,255,255,0.06)',
                  color: voice.enabled ? '#050505' : '#ffffff',
                  border: '1px solid rgba(255,255,255,0.2)',
                  fontWeight: 600,
                  fontSize: 11,
                  cursor: 'pointer',
                }}
              >
                <Sparkles size={13} />
                VOICE FX: {voice.enabled ? 'ON' : 'OFF'}
              </button>
            </div>

            <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8 }}>
              {VOICE_PRESETS.map((pr) => {
                const active = voice.preset === pr.id && (pr.id === 'Normal' || voice.enabled);
                return (
                  <button
                    key={pr.id}
                    onClick={() => setVoice((p) => ({ ...p, preset: pr.id, ...pr.cfg }))}
                    className="font-mono"
                    style={{
                      padding: '6px 12px',
                      borderRadius: 99,
                      background: active ? '#ffffff' : 'rgba(255,255,255,0.05)',
                      color: active ? '#050505' : '#b5b5c0',
                      border: '1px solid rgba(255,255,255,0.14)',
                      fontSize: 10,
                      cursor: 'pointer',
                    }}
                  >
                    {pr.label}
                  </button>
                );
              })}
            </div>
          </div>

          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(210px, 1fr))', gap: 18 }}>
            <div>
              <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 4 }}>
                <span className="font-mono" style={{ fontSize: 11, color: '#858585' }}>RING MOD FREQ (ROBOT)</span>
                <span className="font-mono" style={{ fontSize: 11 }}>{voice.robotFreqHz} Hz</span>
              </div>
              <input
                type="range"
                className="studio-fader"
                min={0}
                max={200}
                value={voice.robotFreqHz}
                onChange={(e) => setVoice((p) => ({ ...p, enabled: true, preset: 'Custom', robotFreqHz: Number(e.target.value) }))}
              />
            </div>

            <div>
              <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 4 }}>
                <span className="font-mono" style={{ fontSize: 11, color: '#858585' }}>ROBOT MIX</span>
                <span className="font-mono" style={{ fontSize: 11 }}>{Math.round(voice.robotMix * 100)}%</span>
              </div>
              <input
                type="range"
                className="studio-fader"
                min={0}
                max={100}
                value={Math.round(voice.robotMix * 100)}
                onChange={(e) => setVoice((p) => ({ ...p, enabled: true, preset: 'Custom', robotMix: Number(e.target.value) / 100 }))}
              />
            </div>

            <div>
              <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 4 }}>
                <span className="font-mono" style={{ fontSize: 11, color: '#858585' }}>ECHO / CAVE MIX</span>
                <span className="font-mono" style={{ fontSize: 11 }}>{Math.round(voice.echoMix * 100)}%</span>
              </div>
              <input
                type="range"
                className="studio-fader"
                min={0}
                max={85}
                value={Math.round(voice.echoMix * 100)}
                onChange={(e) => setVoice((p) => ({ ...p, enabled: true, preset: 'Custom', echoMix: Number(e.target.value) / 100 }))}
              />
            </div>

            <div>
              <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 4 }}>
                <span className="font-mono" style={{ fontSize: 11, color: '#858585' }}>ECHO DELAY</span>
                <span className="font-mono" style={{ fontSize: 11 }}>{voice.echoDelayMs} ms</span>
              </div>
              <input
                type="range"
                className="studio-fader"
                min={30}
                max={450}
                value={voice.echoDelayMs}
                onChange={(e) => setVoice((p) => ({ ...p, preset: 'Custom', echoDelayMs: Number(e.target.value) }))}
              />
            </div>

            <div>
              <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 4 }}>
                <span className="font-mono" style={{ fontSize: 11, color: '#858585' }}>DRIVE DISTORTION</span>
                <span className="font-mono" style={{ fontSize: 11 }}>{Math.round(voice.distortion * 100)}%</span>
              </div>
              <input
                type="range"
                className="studio-fader"
                min={0}
                max={100}
                value={Math.round(voice.distortion * 100)}
                onChange={(e) => setVoice((p) => ({ ...p, enabled: true, preset: 'Custom', distortion: Number(e.target.value) / 100 }))}
              />
            </div>

            <div style={{ display: 'flex', alignItems: 'center' }}>
              <label style={{ display: 'flex', alignItems: 'center', gap: 10, cursor: 'pointer', fontSize: 12, color: '#d0d0d8' }}>
                <input
                  type="checkbox"
                  checked={voice.radioBandpass}
                  onChange={(e) => setVoice((p) => ({ ...p, enabled: true, preset: 'Custom', radioBandpass: e.target.checked }))}
                />
                RADIO BANDPASS (320–2800 HZ)
              </label>
            </div>
          </div>
        </div>
      )}
    </div>
  );

  if (useLiquidGlass && bgCanvas) {
    return (
      <LiquidGlass
        backgroundCanvas={bgCanvas}
        settings={{ ...glassSettings, borderRadius: 20, tintOpacity: 0.2 }}
        style={{ width: '100%' }}
      >
        {panelBody}
      </LiquidGlass>
    );
  }

  return (
    <div className="glass-fallback" style={{ borderRadius: 20, width: '100%' }}>
      {panelBody}
    </div>
  );
};
