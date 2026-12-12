import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  Play,
  Square,
  Plus,
  Search,
  Star,
  Repeat,
  Trash2,
  Sliders,
  Globe,
  Settings as SettingsIcon,
  LayoutGrid,
  List,
  Github,
  Volume2,
  Keyboard,
  AudioWaveform,
  Cpu,
  Upload,
} from 'lucide-react';
import { ShaderBackground, GRADIENT_PRESETS } from './components/ShaderBackground';
import { LiquidChromeLogo } from './components/LiquidChromeLogo';
import { ChromeSculpture3D } from './components/ChromeSculpture3D';
import { LiquidGlass } from './components/LiquidGlass';
import { SpectrumVisualizer } from './components/SpectrumVisualizer';
import { MixerView } from './components/MixerView';
import { MyInstantsView } from './components/MyInstantsView';
import { DEFAULT_GLASS_SETTINGS, type LiquidGlassSettings } from './lib/liquidGlassEngine';
import {
  SoundProAudioEngine,
  generateWaveformProfile,
  type HardBassState,
  type MixerState,
  type SoundCategory,
  type SoundItem,
  type VoiceChangerState,
} from './lib/audioEngine';

type NavTab = 'overview' | 'soundboard' | 'mixer' | 'myinstants' | 'settings';

const INITIAL_SOUNDS: SoundItem[] = [];

function formatCombo(e: KeyboardEvent): string | null {
  const key = e.key;
  if (['Control', 'Alt', 'Shift', 'Meta'].includes(key)) return null;
  const parts: string[] = [];
  if (e.ctrlKey) parts.push('Ctrl');
  if (e.altKey) parts.push('Alt');
  if (e.shiftKey) parts.push('Shift');
  const k = key.length === 1 ? key.toUpperCase() : key;
  parts.push(k);
  return parts.join('+');
}

export default function App() {
  const engineRef = useRef<SoundProAudioEngine | null>(null);
  if (!engineRef.current) engineRef.current = new SoundProAudioEngine();
  const engine = engineRef.current;

  const energyRef = useRef(0);
  const fileInputRef = useRef<HTMLInputElement>(null);

  const [tab, setTab] = useState<NavTab>('overview');
  const [bgCanvas, setBgCanvas] = useState<HTMLCanvasElement | null>(null);
  const [presetIdx, setPresetIdx] = useState(0);
  const [gpuFx, setGpuFx] = useState(true);
  const [animateBg, setAnimateBg] = useState(true);

  const [glassSettings] = useState<LiquidGlassSettings>({
    ...DEFAULT_GLASS_SETTINGS,
    edgeIntensity: 0.04,
    refraction: 1.08,
    blurRadius: 8,
    rimIntensity: 0.22,
    dispersion: 0.008,
    tintOpacity: 0.16,
    borderRadius: 18,
  });

  const [sounds, setSounds] = useState<SoundItem[]>(INITIAL_SOUNDS);
  const [playingId, setPlayingId] = useState<string | null>(null);
  const [exclusivePlayback, setExclusivePlayback] = useState(true);
  const [engineReady, setEngineReady] = useState(false);

  // Soundboard filters
  const [search, setSearch] = useState('');
  const [categoryFilter, setCategoryFilter] = useState<'All' | 'Favorites' | 'Bound' | SoundCategory>('All');
  const [sortBy, setSortBy] = useState<'default' | 'az' | 'za' | 'fav'>('default');
  const [viewMode, setViewMode] = useState<'list' | 'grid'>('list');

  // Audio DSP States
  const [mixer, setMixer] = useState<MixerState>({
    masterVolume: 0.9,
    soundsVolume: 1.0,
    micVolume: 1.0,
    monitorVolume: 0.75,
    muteMaster: false,
    muteSounds: false,
    muteMic: false,
    muteMonitor: false,
    eqLowDb: 0,
    eqMidDb: 0,
    eqHighDb: 0,
  });

  const [hardBass, setHardBass] = useState<HardBassState>({
    enabled: false,
    preset: 'Off',
    boostDb: 0,
    subPunchDb: 0,
    freqHz: 105,
    drive: 0,
  });

  const [voice, setVoice] = useState<VoiceChangerState>({
    enabled: false,
    micActive: false,
    monitorSelf: false,
    preset: 'Normal',
    pitchSemitones: 0,
    robotFreqHz: 0,
    robotMix: 0,
    echoMix: 0,
    echoDelayMs: 160,
    distortion: 0,
    radioBandpass: false,
  });

  // Global binds & modals
  const [stopHotkey, setStopHotkey] = useState('Ctrl+Alt+X');
  const [bassHotkey, setBassHotkey] = useState('Ctrl+Alt+B');
  const [bindingTarget, setBindingTarget] = useState<{ type: 'sound' | 'stop' | 'bass'; id?: string } | null>(null);
  const [toast, setToast] = useState<string | null>(null);
  const [devices, setDevices] = useState<MediaDeviceInfo[]>([]);

  const showToast = useCallback((msg: string) => {
    setToast(msg);
  }, []);

  useEffect(() => {
    if (!toast) return;
    const t = setTimeout(() => setToast(null), 2600);
    return () => clearTimeout(t);
  }, [toast]);

  // Sync audio parameters to Web Audio DSP graph
  useEffect(() => {
    engine.applyMixer(mixer);
  }, [engine, mixer]);

  useEffect(() => {
    engine.applyHardBass(hardBass);
  }, [engine, hardBass]);

  useEffect(() => {
    engine.applyVoiceChanger(voice);
  }, [engine, voice]);

  useEffect(() => {
    return () => engine.dispose();
  }, [engine]);

  // Enumerate audio devices for Settings
  useEffect(() => {
    navigator.mediaDevices?.enumerateDevices?.().then(setDevices).catch(() => {});
  }, []);

  const handlePlaySound = useCallback(
    async (item: SoundItem) => {
      try {
        await engine.ensureContext();
        setEngineReady(true);
        engine.applyMixer(mixer);
        engine.applyHardBass(hardBass);
        setPlayingId(item.id);
        await engine.playSound(item, exclusivePlayback, () => {
          setPlayingId((cur) => (cur === item.id ? null : cur));
        });
      } catch (err) {
        showToast(`Ошибка воспроизведения: ${err instanceof Error ? err.message : String(err)}`);
        setPlayingId(null);
      }
    },
    [engine, exclusivePlayback, hardBass, mixer, showToast]
  );

  const handleStopAll = useCallback(() => {
    engine.stopAll();
    setPlayingId(null);
    showToast('Воспроизведение остановлено');
  }, [engine, showToast]);

  const handleToggleMic = useCallback(
    async (next: boolean) => {
      try {
        await engine.setMicrophoneEnabled(next);
        setEngineReady(true);
        setVoice((p) => ({ ...p, micActive: next }));
        if (next) {
          engine.applyMixer(mixer);
          engine.applyHardBass(hardBass);
          engine.applyVoiceChanger(voice);
          showToast('Микрофон активирован (Live DSP)');
        } else {
          showToast('Микрофон отключён');
        }
      } catch {
        showToast('Нет доступа к микрофону в браузере');
      }
    },
    [engine, hardBass, mixer, showToast, voice]
  );

  // Import local files (Drag & Drop or Picker)
  const importFiles = useCallback(
    (files: FileList | File[]) => {
      const list = Array.from(files).filter((f) =>
        /\.(mp3|wav|ogg|flac|m4a|aac)$/i.test(f.name) || f.type.startsWith('audio/')
      );
      if (list.length === 0) return;

      const added: SoundItem[] = list.map((file) => {
        const url = URL.createObjectURL(file);
        const name = file.name.replace(/\.[^.]+$/, '');
        return {
          id: `local-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`,
          name,
          url,
          category: 'Мемы',
          hotkey: '',
          volume: 1.0,
          rate: 1.0,
          loop: false,
          favorite: false,
          durationSec: 0,
          waveform: generateWaveformProfile(name),
        };
      });

      setSounds((prev) => [...added, ...prev]);
      showToast(`Импортировано звуков: ${added.length}`);
    },
    [showToast]
  );

  // Keyboard Binds Listener (including binding modal capture)
  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if (bindingTarget) {
        if (e.key === 'Escape') {
          setBindingTarget(null);
          return;
        }
        const combo = formatCombo(e);
        if (!combo) return;
        e.preventDefault();
        if (bindingTarget.type === 'stop') {
          setStopHotkey(combo);
          showToast(`Стоп-бинд: ${combo}`);
        } else if (bindingTarget.type === 'bass') {
          setBassHotkey(combo);
          showToast(`Hard Bass бинд: ${combo}`);
        } else if (bindingTarget.type === 'sound' && bindingTarget.id) {
          setSounds((prev) =>
            prev.map((s) =>
              s.id === bindingTarget.id ? { ...s, hotkey: combo } : s.hotkey === combo ? { ...s, hotkey: '' } : s
            )
          );
          showToast(`Бинд назначен: ${combo}`);
        }
        setBindingTarget(null);
        return;
      }

      // Ignore typing inside search/url inputs
      const tag = (e.target as HTMLElement)?.tagName;
      if (tag === 'INPUT' || tag === 'TEXTAREA') return;

      const combo = formatCombo(e);
      if (!combo) return;

      if (stopHotkey && combo.toLowerCase() === stopHotkey.toLowerCase()) {
        e.preventDefault();
        handleStopAll();
        return;
      }
      if (bassHotkey && combo.toLowerCase() === bassHotkey.toLowerCase()) {
        e.preventDefault();
        setHardBass((p) => ({
          ...p,
          enabled: !p.enabled,
          ...(!p.enabled && p.boostDb < 1 ? { preset: 'HardBass', boostDb: 18, subPunchDb: 12, drive: 0.58 } : {}),
        }));
        showToast('Hard Bass переключён биндом');
        return;
      }

      const match = sounds.find((s) => s.hotkey && s.hotkey.toLowerCase() === combo.toLowerCase());
      if (match) {
        e.preventDefault();
        handlePlaySound(match);
      }
    };

    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [bassHotkey, bindingTarget, handlePlaySound, handleStopAll, showToast, sounds, stopHotkey]);

  const filteredSounds = useMemo(() => {
    let res = sounds;
    if (categoryFilter === 'Favorites') res = res.filter((s) => s.favorite);
    else if (categoryFilter === 'Bound') res = res.filter((s) => !!s.hotkey);
    else if (categoryFilter !== 'All') res = res.filter((s) => s.category === categoryFilter);

    const q = search.trim().toLowerCase();
    if (q) {
      res = res.filter(
        (s) => s.name.toLowerCase().includes(q) || s.hotkey.toLowerCase().includes(q)
      );
    }

    if (sortBy === 'az') res = [...res].sort((a, b) => a.name.localeCompare(b.name));
    else if (sortBy === 'za') res = [...res].sort((a, b) => b.name.localeCompare(a.name));
    else if (sortBy === 'fav') res = [...res].sort((a, b) => Number(b.favorite) - Number(a.favorite));
    return res;
  }, [categoryFilter, search, sortBy, sounds]);

  const handleDrop = (e: React.DragEvent) => {
    e.preventDefault();
    if (e.dataTransfer.files?.length) importFiles(e.dataTransfer.files);
  };

  const navItems: { id: NavTab; label: string; icon: React.ReactNode }[] = [
    { id: 'overview', label: 'OVERVIEW', icon: <AudioWaveform size={14} /> },
    { id: 'soundboard', label: 'SOUNDBOARD', icon: <LayoutGrid size={14} /> },
    { id: 'mixer', label: 'MIXER', icon: <Sliders size={14} /> },
    { id: 'myinstants', label: 'MY INSTANTS', icon: <Globe size={14} /> },
    { id: 'settings', label: 'SETTINGS', icon: <SettingsIcon size={14} /> },
  ];

  const topBarContent = (
    <div
      style={{
        display: 'flex',
        alignItems: 'center',
        justifyContent: 'space-between',
        padding: '0 22px',
        height: 60,
        gap: 16,
      }}
    >
      <div style={{ display: 'flex', alignItems: 'center', gap: 18 }}>
        <div style={{ cursor: 'pointer' }} onClick={() => setTab('overview')}>
          <LiquidChromeLogo compact text="SOUNDPRO" />
        </div>
        <div
          className="font-mono"
          style={{
            display: 'inline-flex',
            alignItems: 'center',
            gap: 6,
            fontSize: 10,
            padding: '4px 10px',
            borderRadius: 99,
            background: 'rgba(255,255,255,0.05)',
            border: '1px solid rgba(255,255,255,0.12)',
            color: engineReady ? '#ffffff' : '#858585',
          }}
        >
          <span
            style={{
              width: 6,
              height: 6,
              borderRadius: '50%',
              background: engineReady ? '#ffffff' : '#64646e',
              boxShadow: engineReady ? '0 0 8px #ffffff' : 'none',
            }}
          />
          {engineReady ? `ENGINE LIVE · ${(engine.getSampleRate() / 1000).toFixed(1)}kHz` : 'ENGINE STANDBY'}
        </div>
      </div>

      {/* Center Navigation */}
      <nav style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
        {navItems.map((n) => {
          const active = tab === n.id;
          return (
            <button
              key={n.id}
              onClick={() => setTab(n.id)}
              className="font-mono"
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: 7,
                padding: '7px 14px',
                borderRadius: 99,
                background: active ? '#ffffff' : 'transparent',
                color: active ? '#050505' : '#9a9aa6',
                border: active ? '1px solid #ffffff' : '1px solid transparent',
                fontSize: 11,
                fontWeight: active ? 600 : 500,
                letterSpacing: '0.08em',
                cursor: 'pointer',
                transition: 'all 0.2s cubic-bezier(0.22, 1, 0.36, 1)',
              }}
            >
              {n.icon}
              {n.label}
            </button>
          );
        })}
      </nav>

      {/* Right Global Controls */}
      <div style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 8, width: 124 }}>
          <Volume2 size={14} color="#858585" />
          <input
            type="range"
            className="studio-fader"
            min={0}
            max={150}
            value={Math.round(mixer.masterVolume * 100)}
            onChange={(e) => setMixer((p) => ({ ...p, masterVolume: Number(e.target.value) / 100 }))}
          />
        </div>
        <button
          onClick={handleStopAll}
          className="font-mono"
          style={{
            display: 'inline-flex',
            alignItems: 'center',
            gap: 6,
            padding: '7px 13px',
            borderRadius: 99,
            background: playingId ? '#ff3b30' : 'rgba(255,255,255,0.06)',
            color: '#ffffff',
            border: '1px solid rgba(255,255,255,0.14)',
            fontSize: 10,
            fontWeight: 600,
            cursor: 'pointer',
          }}
        >
          <Square size={10} fill="currentColor" /> STOP
        </button>
      </div>
    </div>
  );

  return (
    <div
      onDragOver={(e) => e.preventDefault()}
      onDrop={handleDrop}
      style={{
        position: 'relative',
        width: '100vw',
        height: '100vh',
        display: 'flex',
        flexDirection: 'column',
        overflow: 'hidden',
      }}
    >
      {/* Hidden file picker */}
      <input
        ref={fileInputRef}
        type="file"
        multiple
        accept="audio/*"
        style={{ display: 'none' }}
        onChange={(e) => {
          if (e.target.files) importFiles(e.target.files);
          e.target.value = '';
        }}
      />

      {/* 1. ShaderGradient Monochrome Background */}
      <ShaderBackground
        preset={GRADIENT_PRESETS[presetIdx]}
        enabled={gpuFx}
        animate={animateBg}
        onCanvasReady={setBgCanvas}
      />

      {/* 2. Top Liquid Glass Navigation Bar */}
      <header style={{ position: 'relative', zIndex: 10, padding: '14px 24px 0' }}>
        {gpuFx && bgCanvas ? (
          <LiquidGlass
            backgroundCanvas={bgCanvas}
            settings={{ ...glassSettings, shapeType: 'pill', borderRadius: 999, tintOpacity: 0.16 }}
            style={{ width: '100%' }}
          >
            {topBarContent}
          </LiquidGlass>
        ) : (
          <div className="glass-fallback" style={{ borderRadius: 999 }}>
            {topBarContent}
          </div>
        )}
      </header>

      {/* 3. Main Content Stage */}
      <main
        style={{
          position: 'relative',
          zIndex: 5,
          flex: 1,
          overflowY: 'auto',
          overflowX: 'hidden',
          padding: '22px 28px 18px',
        }}
      >
        {/* VIEW 1: OVERVIEW / HERO LIQUID CHROME STAGE */}
        {tab === 'overview' && (
          <div
            className="anim-enter"
            style={{
              maxWidth: 1320,
              margin: '0 auto',
              height: '100%',
              display: 'grid',
              gridTemplateColumns: 'minmax(340px, 1.05fr) minmax(320px, 0.95fr)',
              gap: 32,
              alignItems: 'center',
            }}
          >
            {/* Left Editorial Composition */}
            <div style={{ display: 'flex', flexDirection: 'column', gap: 20 }}>
              <div
                className="font-mono"
                style={{
                  fontSize: 11,
                  letterSpacing: '0.22em',
                  color: '#858585',
                  textTransform: 'uppercase',
                }}
              >
                LIQUID CHROME EDITION  ·  STUDIO AUDIO ENGINE
              </div>

              <LiquidChromeLogo text="SOUNDPRO" enabled={gpuFx} speed={animateBg ? 0.65 : 0} />

              <p style={{ fontSize: 15, lineHeight: 1.65, color: '#a0a0ae', maxWidth: 490 }}>
                Профессиональная аудио-студия с живым 3D-интерфейсом, аппаратным микшером,
                Hard Bass бустером, изменением голоса в реальном времени и каталогом MyInstants.
              </p>

              {/* Action Buttons */}
              <div style={{ display: 'flex', flexWrap: 'wrap', gap: 12, marginTop: 6 }}>
                <button
                  onClick={() => setTab('soundboard')}
                  className="font-mono"
                  style={{
                    padding: '13px 26px',
                    borderRadius: 99,
                    background: '#ffffff',
                    color: '#050505',
                    border: 'none',
                    fontWeight: 600,
                    fontSize: 12,
                    letterSpacing: '0.08em',
                    cursor: 'pointer',
                    boxShadow: '0 10px 30px rgba(255,255,255,0.18)',
                  }}
                >
                  ОТКРЫТЬ SOUNDBOARD →
                </button>

                <button
                  onClick={() => fileInputRef.current?.click()}
                  className="font-mono"
                  style={{
                    display: 'inline-flex',
                    alignItems: 'center',
                    gap: 8,
                    padding: '13px 22px',
                    borderRadius: 99,
                    background: 'rgba(255,255,255,0.05)',
                    color: '#ffffff',
                    border: '1px solid rgba(255,255,255,0.16)',
                    fontSize: 12,
                    cursor: 'pointer',
                  }}
                >
                  <Upload size={14} /> ЗАГРУЗИТЬ ЗВУК
                </button>

                <a
                  href="https://github.com/ArmenSwerMOnta/SoundPro"
                  target="_blank"
                  rel="noreferrer"
                  className="font-mono"
                  style={{
                    display: 'inline-flex',
                    alignItems: 'center',
                    gap: 8,
                    padding: '13px 20px',
                    borderRadius: 99,
                    background: 'transparent',
                    color: '#c8c8d4',
                    border: '1px solid rgba(255,255,255,0.12)',
                    fontSize: 11,
                    textDecoration: 'none',
                  }}
                >
                  <Github size={14} /> ★ ПОДДЕРЖАТЬ АВТОРА
                </a>
              </div>

              {/* Telemetry Strip */}
              <div
                style={{
                  display: 'grid',
                  gridTemplateColumns: 'repeat(3, 1fr)',
                  gap: 12,
                  marginTop: 14,
                  paddingTop: 18,
                  borderTop: '1px solid rgba(255,255,255,0.1)',
                }}
              >
                <div>
                  <div className="font-mono" style={{ fontSize: 10, color: '#858585' }}>SOUNDS</div>
                  <div className="font-display" style={{ fontSize: 22, fontWeight: 600 }}>{sounds.length}</div>
                </div>
                <div>
                  <div className="font-mono" style={{ fontSize: 10, color: '#858585' }}>HARD BASS</div>
                  <div className="font-display" style={{ fontSize: 22, fontWeight: 600 }}>
                    {hardBass.enabled ? `+${hardBass.boostDb}dB` : 'BYPASS'}
                  </div>
                </div>
                <div>
                  <div className="font-mono" style={{ fontSize: 10, color: '#858585' }}>VOICE FX</div>
                  <div className="font-display" style={{ fontSize: 22, fontWeight: 600 }}>
                    {voice.enabled ? voice.preset.toUpperCase() : 'CLEAN'}
                  </div>
                </div>
              </div>
            </div>

            {/* Right: 3D Liquid Chrome S-Wave Sculpture + Live FFT */}
            <div style={{ display: 'flex', flexDirection: 'column', height: '100%', minHeight: 420 }}>
              <div style={{ flex: 1, minHeight: 330 }}>
                <ChromeSculpture3D energyRef={energyRef} enabled={gpuFx} animate={animateBg} />
              </div>

              <div
                className="glass-fallback"
                style={{
                  borderRadius: 16,
                  padding: '12px 16px',
                  display: 'flex',
                  flexDirection: 'column',
                  gap: 8,
                }}
              >
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                  <span className="font-mono" style={{ fontSize: 10, color: '#858585', letterSpacing: '0.1em' }}>
                    LIVE AUDIO SPECTRUM
                  </span>
                  {sounds.length > 0 && (
                    <button
                      onClick={() => handlePlaySound(sounds[0])}
                      className="font-mono"
                      style={{
                        display: 'inline-flex',
                        alignItems: 'center',
                        gap: 5,
                        padding: '4px 10px',
                        borderRadius: 99,
                        background: '#ffffff',
                        color: '#050505',
                        border: 'none',
                        fontSize: 10,
                        fontWeight: 600,
                        cursor: 'pointer',
                      }}
                    >
                      <Play size={10} fill="currentColor" /> PLAY FIRST
                    </button>
                  )}
                </div>
                <SpectrumVisualizer engine={engine} height={58} energyRef={energyRef} />
              </div>
            </div>
          </div>
        )}

        {/* VIEW 2: SOUNDBOARD */}
        {tab === 'soundboard' && (
          <div className="anim-enter" style={{ maxWidth: 1320, margin: '0 auto', display: 'flex', flexDirection: 'column', gap: 16 }}>
            {/* Toolbar */}
            <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 12 }}>
              <div style={{ display: 'flex', gap: 6, flexWrap: 'wrap' }}>
                {(['All', 'Favorites', 'Мемы', 'Музыка', 'Эффекты', 'Bound'] as const).map((cat) => {
                  const active = categoryFilter === cat;
                  const label =
                    cat === 'All' ? 'ВСЕ' : cat === 'Favorites' ? '★ ИЗБРАННОЕ' : cat === 'Bound' ? '⌨ БИНДЫ' : cat.toUpperCase();
                  return (
                    <button
                      key={cat}
                      onClick={() => setCategoryFilter(cat)}
                      className="font-mono"
                      style={{
                        padding: '7px 14px',
                        borderRadius: 99,
                        background: active ? '#ffffff' : 'rgba(255,255,255,0.045)',
                        color: active ? '#050505' : '#9a9aa6',
                        border: '1px solid rgba(255,255,255,0.12)',
                        fontSize: 10,
                        fontWeight: active ? 600 : 500,
                        cursor: 'pointer',
                      }}
                    >
                      {label}
                    </button>
                  );
                })}
              </div>

              <div style={{ display: 'flex', alignItems: 'center', gap: 10, flexWrap: 'wrap' }}>
                <div
                  style={{
                    display: 'flex',
                    alignItems: 'center',
                    gap: 8,
                    padding: '0 12px',
                    height: 36,
                    borderRadius: 99,
                    background: 'rgba(255,255,255,0.045)',
                    border: '1px solid rgba(255,255,255,0.12)',
                    width: 220,
                  }}
                >
                  <Search size={13} color="#858585" />
                  <input
                    value={search}
                    onChange={(e) => setSearch(e.target.value)}
                    placeholder="Поиск звуков..."
                    style={{
                      flex: 1,
                      background: 'transparent',
                      border: 'none',
                      color: '#ffffff',
                      outline: 'none',
                      fontSize: 12,
                    }}
                  />
                </div>

                <select
                  value={sortBy}
                  onChange={(e) => setSortBy(e.target.value as typeof sortBy)}
                  className="font-mono"
                  style={{
                    height: 36,
                    padding: '0 12px',
                    borderRadius: 99,
                    background: '#121212',
                    color: '#ffffff',
                    border: '1px solid rgba(255,255,255,0.14)',
                    fontSize: 11,
                    outline: 'none',
                  }}
                >
                  <option value="default">ПО ПОРЯДКУ</option>
                  <option value="az">А → Я</option>
                  <option value="za">Я → А</option>
                  <option value="fav">ИЗБРАННЫЕ</option>
                </select>

                <button
                  onClick={() => setViewMode((v) => (v === 'list' ? 'grid' : 'list'))}
                  style={{
                    width: 36,
                    height: 36,
                    borderRadius: 99,
                    background: 'rgba(255,255,255,0.05)',
                    border: '1px solid rgba(255,255,255,0.12)',
                    color: '#ffffff',
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'center',
                    cursor: 'pointer',
                  }}
                  title="Переключить вид Список / Сетка"
                >
                  {viewMode === 'list' ? <LayoutGrid size={14} /> : <List size={14} />}
                </button>

                <button
                  onClick={() => fileInputRef.current?.click()}
                  className="font-mono"
                  style={{
                    display: 'inline-flex',
                    alignItems: 'center',
                    gap: 6,
                    height: 36,
                    padding: '0 16px',
                    borderRadius: 99,
                    background: '#ffffff',
                    color: '#050505',
                    border: 'none',
                    fontWeight: 600,
                    fontSize: 11,
                    cursor: 'pointer',
                  }}
                >
                  <Plus size={14} /> ЗВУК
                </button>
              </div>
            </div>

            {/* Sound Library */}
            {filteredSounds.length === 0 ? (
              <div
                className="glass-fallback"
                style={{
                  borderRadius: 16,
                  padding: '48px 24px',
                  textAlign: 'center',
                  display: 'flex',
                  flexDirection: 'column',
                  alignItems: 'center',
                  gap: 14,
                }}
              >
                <div style={{ fontSize: 15, fontWeight: 500, color: '#ffffff' }}>
                  {sounds.length === 0 ? 'Библиотека пуста' : 'Ничего не найдено'}
                </div>
                <div style={{ fontSize: 13, color: '#858585', maxWidth: 380 }}>
                  Перетащи аудиофайлы прямо в окно, добавь их с компьютера или скачай из MyInstants.
                </div>
                <div style={{ display: 'flex', gap: 10, marginTop: 4 }}>
                  <button
                    onClick={() => fileInputRef.current?.click()}
                    className="font-mono"
                    style={{
                      display: 'inline-flex',
                      alignItems: 'center',
                      gap: 6,
                      padding: '10px 18px',
                      borderRadius: 99,
                      background: '#ffffff',
                      color: '#050505',
                      border: 'none',
                      fontWeight: 600,
                      fontSize: 11,
                      cursor: 'pointer',
                    }}
                  >
                    <Plus size={14} /> ДОБАВИТЬ ФАЙЛЫ
                  </button>
                  <button
                    onClick={() => setTab('myinstants')}
                    className="font-mono"
                    style={{
                      display: 'inline-flex',
                      alignItems: 'center',
                      gap: 6,
                      padding: '10px 18px',
                      borderRadius: 99,
                      background: 'rgba(255,255,255,0.06)',
                      color: '#ffffff',
                      border: '1px solid rgba(255,255,255,0.14)',
                      fontSize: 11,
                      cursor: 'pointer',
                    }}
                  >
                    <Globe size={13} /> MY INSTANTS
                  </button>
                </div>
              </div>
            ) : (
            <div
              style={
                viewMode === 'list'
                  ? { display: 'flex', flexDirection: 'column', gap: 6 }
                  : { display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(260px, 1fr))', gap: 12 }
              }
            >
              {filteredSounds.map((item) => {
                const isPlaying = playingId === item.id;
                return (
                  <div
                    key={item.id}
                    onClick={() => handlePlaySound(item)}
                    style={{
                      padding: viewMode === 'list' ? '10px 16px' : '16px',
                      borderRadius: 12,
                      background: isPlaying ? 'rgba(255,255,255,0.09)' : 'rgba(14,14,17,0.78)',
                      border: isPlaying
                        ? '1px solid rgba(255,255,255,0.55)'
                        : '1px solid rgba(255,255,255,0.1)',
                      display: 'flex',
                      flexDirection: viewMode === 'list' ? 'row' : 'column',
                      alignItems: viewMode === 'list' ? 'center' : 'stretch',
                      gap: 14,
                      cursor: 'pointer',
                      transition: 'all 0.18s cubic-bezier(0.22, 1, 0.36, 1)',
                    }}
                  >
                    <div style={{ display: 'flex', alignItems: 'center', gap: 12, minWidth: 200, flex: viewMode === 'list' ? '0 0 240px' : undefined }}>
                      <div
                        style={{
                          width: 34,
                          height: 34,
                          borderRadius: '50%',
                          background: isPlaying ? '#ffffff' : 'rgba(255,255,255,0.08)',
                          color: isPlaying ? '#050505' : '#ffffff',
                          display: 'flex',
                          alignItems: 'center',
                          justifyContent: 'center',
                          flexShrink: 0,
                        }}
                      >
                        {isPlaying ? <Square size={12} fill="currentColor" /> : <Play size={13} fill="currentColor" />}
                      </div>
                      <div style={{ overflow: 'hidden' }}>
                        <div
                          style={{
                            fontSize: 13.5,
                            fontWeight: 500,
                            color: '#ffffff',
                            whiteSpace: 'nowrap',
                            overflow: 'hidden',
                            textOverflow: 'ellipsis',
                          }}
                        >
                          {item.name}
                        </div>
                        <div className="font-mono" style={{ fontSize: 10, color: '#858585' }}>
                          {item.category.toUpperCase()} {item.rate !== 1 ? `· ${item.rate.toFixed(2)}×` : ''}
                        </div>
                      </div>
                    </div>

                    {/* Inline Waveform */}
                    <div
                      style={{
                        flex: 1,
                        height: 28,
                        display: 'flex',
                        alignItems: 'center',
                        gap: 2,
                      }}
                    >
                      {item.waveform.map((h, i) => (
                        <div
                          key={i}
                          style={{
                            flex: 1,
                            height: `${Math.round(h * 100)}%`,
                            borderRadius: 1,
                            background: isPlaying ? '#ffffff' : 'rgba(255,255,255,0.22)',
                            transition: 'background 0.2s ease',
                          }}
                        />
                      ))}
                    </div>

                    {/* Actions */}
                    <div
                      style={{ display: 'flex', alignItems: 'center', gap: 8, justifyContent: 'flex-end' }}
                      onClick={(e) => e.stopPropagation()}
                    >
                      <button
                        onClick={() => setBindingTarget({ type: 'sound', id: item.id })}
                        className="font-mono"
                        style={{
                          padding: '4px 10px',
                          borderRadius: 6,
                          background: item.hotkey ? 'rgba(255,255,255,0.12)' : 'rgba(255,255,255,0.04)',
                          border: '1px solid rgba(255,255,255,0.16)',
                          color: item.hotkey ? '#ffffff' : '#858585',
                          fontSize: 10,
                          cursor: 'pointer',
                        }}
                      >
                        {item.hotkey || '+ BIND'}
                      </button>

                      <button
                        onClick={() =>
                          setSounds((prev) =>
                            prev.map((s) => (s.id === item.id ? { ...s, favorite: !s.favorite } : s))
                          )
                        }
                        style={{
                          background: 'transparent',
                          border: 'none',
                          color: item.favorite ? '#ffffff' : '#64646e',
                          cursor: 'pointer',
                          padding: 4,
                        }}
                        title="Избранное"
                      >
                        <Star size={14} fill={item.favorite ? '#ffffff' : 'none'} />
                      </button>

                      <button
                        onClick={() =>
                          setSounds((prev) =>
                            prev.map((s) => (s.id === item.id ? { ...s, loop: !s.loop } : s))
                          )
                        }
                        style={{
                          background: item.loop ? '#ffffff' : 'transparent',
                          color: item.loop ? '#050505' : '#64646e',
                          border: 'none',
                          borderRadius: 5,
                          cursor: 'pointer',
                          padding: 4,
                        }}
                        title="Повтор"
                      >
                        <Repeat size={13} />
                      </button>

                      <button
                        onClick={() => setSounds((prev) => prev.filter((s) => s.id !== item.id))}
                        style={{
                          background: 'transparent',
                          border: 'none',
                          color: '#64646e',
                          cursor: 'pointer',
                          padding: 4,
                        }}
                        title="Удалить"
                      >
                        <Trash2 size={13} />
                      </button>
                    </div>
                  </div>
                );
              })}
            </div>
            )}
          </div>
        )}

        {/* VIEW 3: PROFESSIONAL STUDIO MIXER */}
        {tab === 'mixer' && (
          <div className="anim-enter" style={{ maxWidth: 1120, margin: '0 auto' }}>
            <MixerView
              engine={engine}
              mixer={mixer}
              setMixer={setMixer}
              hardBass={hardBass}
              setHardBass={setHardBass}
              voice={voice}
              setVoice={setVoice}
              onToggleMic={handleToggleMic}
              bgCanvas={bgCanvas}
              glassSettings={glassSettings}
              useLiquidGlass={gpuFx}
              energyRef={energyRef}
            />
          </div>
        )}

        {/* VIEW 4: MY INSTANTS */}
        {tab === 'myinstants' && (
          <div className="anim-enter" style={{ maxWidth: 1120, margin: '0 auto' }}>
            <MyInstantsView
              onPreview={async (proxyUrl, title) => {
                try {
                  await engine.previewUrl(proxyUrl);
                  setEngineReady(true);
                  showToast(`Превью: ${title}`);
                } catch {
                  showToast('Не удалось воспроизвести превью');
                }
              }}
              onAddSound={(proxyUrl, title) => {
                const item: SoundItem = {
                  id: `mi-${Date.now()}-${Math.random().toString(36).slice(2, 6)}`,
                  name: title,
                  url: proxyUrl,
                  category: 'Мемы',
                  hotkey: '',
                  volume: 1.0,
                  rate: 1.0,
                  loop: false,
                  favorite: false,
                  durationSec: 0,
                  waveform: generateWaveformProfile(title),
                };
                setSounds((prev) => [item, ...prev]);
                showToast(`Добавлено в Soundboard: ${title}`);
              }}
              bgCanvas={bgCanvas}
              glassSettings={glassSettings}
              useLiquidGlass={gpuFx}
            />
          </div>
        )}

        {/* VIEW 5: SETTINGS */}
        {tab === 'settings' && (
          <div className="anim-enter" style={{ maxWidth: 920, margin: '0 auto', display: 'flex', flexDirection: 'column', gap: 18 }}>
            <div className="glass-fallback" style={{ borderRadius: 20, padding: 24, display: 'flex', flexDirection: 'column', gap: 20 }}>
              <div className="font-mono" style={{ fontSize: 11, color: '#858585', letterSpacing: '0.14em' }}>
                PLAYBACK & KEYBOARD BINDS
              </div>

              <label style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', cursor: 'pointer' }}>
                <div>
                  <div style={{ fontSize: 14, fontWeight: 500 }}>Эксклюзивное воспроизведение</div>
                  <div style={{ fontSize: 12, color: '#858585' }}>При включении нового звука предыдущий автоматически останавливается</div>
                </div>
                <input
                  type="checkbox"
                  checked={exclusivePlayback}
                  onChange={(e) => setExclusivePlayback(e.target.checked)}
                />
              </label>

              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 12 }}>
                <button
                  onClick={() => setBindingTarget({ type: 'stop' })}
                  className="font-mono"
                  style={{
                    display: 'flex',
                    justifyContent: 'space-between',
                    alignItems: 'center',
                    padding: '12px 16px',
                    borderRadius: 10,
                    background: 'rgba(255,255,255,0.04)',
                    border: '1px solid rgba(255,255,255,0.12)',
                    color: '#ffffff',
                    fontSize: 12,
                    cursor: 'pointer',
                  }}
                >
                  <span style={{ display: 'inline-flex', alignItems: 'center', gap: 8 }}>
                    <Keyboard size={14} color="#858585" /> STOP ALL
                  </span>
                  <span>{stopHotkey}</span>
                </button>

                <button
                  onClick={() => setBindingTarget({ type: 'bass' })}
                  className="font-mono"
                  style={{
                    display: 'flex',
                    justifyContent: 'space-between',
                    alignItems: 'center',
                    padding: '12px 16px',
                    borderRadius: 10,
                    background: 'rgba(255,255,255,0.04)',
                    border: '1px solid rgba(255,255,255,0.12)',
                    color: '#ffffff',
                    fontSize: 12,
                    cursor: 'pointer',
                  }}
                >
                  <span style={{ display: 'inline-flex', alignItems: 'center', gap: 8 }}>
                    <Keyboard size={14} color="#858585" /> HARD BASS TOGGLE
                  </span>
                  <span>{bassHotkey}</span>
                </button>
              </div>

              <div style={{ borderTop: '1px solid rgba(255,255,255,0.1)', paddingTop: 18 }}>
                <div className="font-mono" style={{ fontSize: 11, color: '#858585', letterSpacing: '0.14em', marginBottom: 14 }}>
                  WEBGL PERFORMANCE & SHADER PRESETS
                </div>

                <div style={{ display: 'flex', flexWrap: 'wrap', gap: 10, marginBottom: 14 }}>
                  <button
                    onClick={() => setGpuFx((v) => !v)}
                    className="font-mono"
                    style={{
                      display: 'inline-flex',
                      alignItems: 'center',
                      gap: 8,
                      padding: '8px 16px',
                      borderRadius: 99,
                      background: gpuFx ? '#ffffff' : 'rgba(255,255,255,0.06)',
                      color: gpuFx ? '#050505' : '#ffffff',
                      border: '1px solid rgba(255,255,255,0.16)',
                      fontSize: 11,
                      fontWeight: 600,
                      cursor: 'pointer',
                    }}
                  >
                    <Cpu size={13} /> 3D / LIQUID GLASS FX: {gpuFx ? 'ON' : 'LITE MODE'}
                  </button>

                  <button
                    onClick={() => setAnimateBg((v) => !v)}
                    className="font-mono"
                    style={{
                      padding: '8px 16px',
                      borderRadius: 99,
                      background: animateBg ? 'rgba(255,255,255,0.14)' : 'rgba(255,255,255,0.04)',
                      color: '#ffffff',
                      border: '1px solid rgba(255,255,255,0.14)',
                      fontSize: 11,
                      cursor: 'pointer',
                    }}
                  >
                    MOTION: {animateBg ? 'ON' : 'PAUSED'}
                  </button>

                  {GRADIENT_PRESETS.map((pr, idx) => (
                    <button
                      key={pr.id}
                      onClick={() => setPresetIdx(idx)}
                      className="font-mono"
                      style={{
                        padding: '8px 14px',
                        borderRadius: 99,
                        background: presetIdx === idx ? '#ffffff' : 'transparent',
                        color: presetIdx === idx ? '#050505' : '#858585',
                        border: '1px solid rgba(255,255,255,0.14)',
                        fontSize: 11,
                        cursor: 'pointer',
                      }}
                    >
                      {pr.name.toUpperCase()}
                    </button>
                  ))}
                </div>

                {devices.length > 0 && (
                  <div className="font-mono" style={{ fontSize: 11, color: '#858585' }}>
                    ОБНАРУЖЕНО АУДИОУСТРОЙСТВ: {devices.filter((d) => d.kind.startsWith('audio')).length}
                  </div>
                )}
              </div>

              <div
                style={{
                  borderTop: '1px solid rgba(255,255,255,0.1)',
                  paddingTop: 18,
                  display: 'flex',
                  justifyContent: 'space-between',
                  alignItems: 'center',
                  flexWrap: 'wrap',
                  gap: 12,
                }}
              >
                <div>
                  <div style={{ fontSize: 14, fontWeight: 600 }}>Поддержать автора SoundPro</div>
                  <div style={{ fontSize: 12, color: '#858585' }}>
                    Поставь ★ репозиторию на GitHub — это помогает развивать проект!
                  </div>
                </div>
                <a
                  href="https://github.com/ArmenSwerMOnta/SoundPro"
                  target="_blank"
                  rel="noreferrer"
                  className="font-mono"
                  style={{
                    display: 'inline-flex',
                    alignItems: 'center',
                    gap: 8,
                    padding: '10px 18px',
                    borderRadius: 99,
                    background: '#ffffff',
                    color: '#050505',
                    fontWeight: 600,
                    fontSize: 11,
                    textDecoration: 'none',
                  }}
                >
                  <Github size={14} /> GITHUB.COM/ARMENSWERMONTA/SOUNDPRO
                </a>
              </div>
            </div>
          </div>
        )}
      </main>

      {/* 4. Bottom Telemetry Status Bar */}
      <footer
        className="font-mono"
        style={{
          position: 'relative',
          zIndex: 10,
          height: 34,
          padding: '0 26px',
          borderTop: '1px solid rgba(255,255,255,0.08)',
          background: 'rgba(5,5,5,0.72)',
          backdropFilter: 'blur(14px)',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          fontSize: 10,
          color: '#858585',
        }}
      >
        <span>SOUNDPRO LIQUID CHROME  ·  {engineReady ? 'AUDIO ENGINE ACTIVE' : 'CLICK ANY SOUND TO START ENGINE'}</span>
        <span>
          SOUNDS: {sounds.length}  ·  MIC: {voice.micActive ? 'LIVE' : 'OFF'}  ·  HARD BASS:{' '}
          {hardBass.enabled ? `+${hardBass.boostDb}dB` : 'OFF'}
        </span>
      </footer>

      {/* 5. Keybind Capture Modal */}
      {bindingTarget && (
        <div
          onClick={() => setBindingTarget(null)}
          style={{
            position: 'fixed',
            inset: 0,
            zIndex: 50,
            background: 'rgba(0,0,0,0.72)',
            backdropFilter: 'blur(12px)',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
          }}
        >
          <div
            className="glass-fallback anim-enter"
            onClick={(e) => e.stopPropagation()}
            style={{
              width: 380,
              borderRadius: 20,
              padding: 26,
              textAlign: 'center',
              display: 'flex',
              flexDirection: 'column',
              gap: 14,
            }}
          >
            <div className="font-mono" style={{ fontSize: 11, color: '#858585', letterSpacing: '0.14em' }}>
              НАЗНАЧЕНИЕ БИНДА
            </div>
            <div style={{ fontSize: 17, fontWeight: 600 }}>Нажми сочетание клавиш</div>
            <div className="font-mono" style={{ fontSize: 12, color: '#858585' }}>
              Например: Ctrl+Alt+1  ·  Esc для отмены
            </div>
          </div>
        </div>
      )}

      {/* 6. Floating Animated Toast Notification */}
      {toast && (
        <div
          className="glass-fallback anim-enter font-mono"
          style={{
            position: 'fixed',
            bottom: 48,
            left: '50%',
            transform: 'translateX(-50%)',
            zIndex: 40,
            padding: '9px 18px',
            borderRadius: 99,
            fontSize: 11,
            color: '#ffffff',
            borderColor: 'rgba(255,255,255,0.28)',
          }}
        >
          {toast}
        </div>
      )}
    </div>
  );
}
