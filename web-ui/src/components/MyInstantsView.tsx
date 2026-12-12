import React, { useEffect, useState } from 'react';
import { Download, Link2, Play, Search, TrendingUp, Check, Loader2 } from 'lucide-react';
import { LiquidGlass } from './LiquidGlass';
import type { LiquidGlassSettings } from '../lib/liquidGlassEngine';

export interface InstantResult {
  title: string;
  mp3Url: string;
  proxyMp3Url: string;
}

interface MyInstantsViewProps {
  onPreview: (proxyUrl: string, title: string) => void;
  onAddSound: (proxyUrl: string, title: string) => void;
  bgCanvas: HTMLCanvasElement | null;
  glassSettings: LiquidGlassSettings;
  useLiquidGlass: boolean;
}

function parseInstantsHtml(html: string): InstantResult[] {
  const out: InstantResult[] = [];
  const blocks = html.split(/<div\s+class="instant"[^>]*>/i).slice(1);
  for (const block of blocks) {
    const slice = block.slice(0, 1400);
    const mPlay = slice.match(/play\(\s*'([^']+\.(?:mp3|wav|ogg))'/i);
    if (!mPlay) continue;
    const rawPath = mPlay[1];
    const mp3Url = rawPath.startsWith('/') ? `https://www.myinstants.com${rawPath}` : rawPath;
    const proxyMp3Url = rawPath.startsWith('/') ? `/api/myinstants${rawPath}` : rawPath;

    const mLink = slice.match(/<a[^>]+class="instant-link[^"]*"[^>]*>([\s\S]*?)<\/a>/i);
    const title = (mLink ? mLink[1].replace(/<[^>]+>/g, '') : rawPath.split('/').pop() || 'Sound')
      .replace(/&amp;/g, '&')
      .replace(/&#39;/g, "'")
      .replace(/&quot;/g, '"')
      .trim();

    out.push({ title, mp3Url, proxyMp3Url });
  }
  return out;
}

export const MyInstantsView: React.FC<MyInstantsViewProps> = ({
  onPreview,
  onAddSound,
  bgCanvas,
  glassSettings,
  useLiquidGlass,
}) => {
  const [linkInput, setLinkInput] = useState('');
  const [searchInput, setSearchInput] = useState('');
  const [items, setItems] = useState<InstantResult[]>([]);
  const [loading, setLoading] = useState(false);
  const [status, setStatus] = useState('Загрузка трендов RU...');
  const [addedSet, setAddedSet] = useState<Record<string, boolean>>({});

  const fetchTrends = async () => {
    setLoading(true);
    setStatus('Загрузка трендов RU с myinstants.com...');
    try {
      const resp = await fetch('/api/myinstants/ru/index/ru/');
      const html = await resp.text();
      const parsed = parseInstantsHtml(html);
      setItems(parsed);
      setStatus(`Тренды RU: загружено ${parsed.length} звуков`);
    } catch (e) {
      setStatus(`Ошибка загрузки: ${String(e)}`);
    } finally {
      setLoading(false);
    }
  };

  const handleSearch = async () => {
    if (!searchInput.trim()) {
      fetchTrends();
      return;
    }
    setLoading(true);
    setStatus(`Поиск «${searchInput}»...`);
    try {
      const resp = await fetch(
        `/api/myinstants/ru/search/?name=${encodeURIComponent(searchInput.trim())}`
      );
      const html = await resp.text();
      const parsed = parseInstantsHtml(html);
      setItems(parsed);
      setStatus(`Найдено: ${parsed.length}`);
    } catch (e) {
      setStatus(`Ошибка поиска: ${String(e)}`);
    } finally {
      setLoading(false);
    }
  };

  const handleImportLink = async () => {
    const raw = linkInput.trim();
    if (!raw) return;
    setLoading(true);
    setStatus('Обработка ссылки...');
    try {
      if (/\.(mp3|wav|ogg)(\?|$)/i.test(raw)) {
        const proxy = raw.replace(/^https?:\/\/(www\.)?myinstants\.com/i, '/api/myinstants');
        const name = decodeURIComponent(raw.split('/').pop()?.split('?')[0] || 'MyInstant').replace(/\.[^.]+$/, '');
        onAddSound(proxy, name);
        setLinkInput('');
        setStatus(`Добавлено: ${name}`);
      } else {
        const proxyPage = raw.replace(/^https?:\/\/(www\.)?myinstants\.com/i, '/api/myinstants');
        const resp = await fetch(proxyPage);
        const html = await resp.text();
        const mPlay = html.match(/play\(\s*'([^']+\.(?:mp3|wav|ogg))'/i);
        if (!mPlay) throw new Error('MP3 не найден на этой странице');
        const mp3Path = mPlay[1];
        const proxyMp3 = mp3Path.startsWith('/') ? `/api/myinstants${mp3Path}` : mp3Path;
        const mH1 = html.match(/<h1[^>]*>([\s\S]*?)<\/h1>/i);
        const title = (mH1 ? mH1[1].replace(/<[^>]+>/g, '').trim() : 'MyInstants Sound');
        onAddSound(proxyMp3, title);
        setLinkInput('');
        setStatus(`Добавлено по ссылке: ${title}`);
      }
    } catch (e) {
      setStatus(`Ошибка ссылки: ${e instanceof Error ? e.message : String(e)}`);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchTrends();
  }, []);

  const content = (
    <div style={{ padding: 22, display: 'flex', flexDirection: 'column', gap: 16 }}>
      {/* Direct Link Import */}
      <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
        <div
          style={{
            flex: 1,
            minWidth: 240,
            display: 'flex',
            alignItems: 'center',
            gap: 10,
            background: 'rgba(255,255,255,0.04)',
            border: '1px solid rgba(255,255,255,0.12)',
            borderRadius: 10,
            padding: '0 12px',
          }}
        >
          <Link2 size={14} color="#858585" />
          <input
            value={linkInput}
            onChange={(e) => setLinkInput(e.target.value)}
            onKeyDown={(e) => e.key === 'Enter' && handleImportLink()}
            placeholder="Вставь ссылку с myinstants.com (страница или .mp3)..."
            style={{
              flex: 1,
              height: 38,
              background: 'transparent',
              border: 'none',
              color: '#ffffff',
              outline: 'none',
              fontSize: 13,
            }}
          />
        </div>
        <button
          onClick={handleImportLink}
          className="font-mono"
          style={{
            display: 'inline-flex',
            alignItems: 'center',
            gap: 8,
            padding: '0 18px',
            height: 38,
            borderRadius: 10,
            background: '#ffffff',
            color: '#050505',
            border: 'none',
            fontWeight: 600,
            fontSize: 11,
            cursor: 'pointer',
          }}
        >
          <Download size={13} /> СКАЧАТЬ ПО ССЫЛКЕ
        </button>
      </div>

      {/* Search + Trends */}
      <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
        <div
          style={{
            flex: 1,
            minWidth: 200,
            display: 'flex',
            alignItems: 'center',
            gap: 10,
            background: 'rgba(255,255,255,0.04)',
            border: '1px solid rgba(255,255,255,0.12)',
            borderRadius: 10,
            padding: '0 12px',
          }}
        >
          <Search size={14} color="#858585" />
          <input
            value={searchInput}
            onChange={(e) => setSearchInput(e.target.value)}
            onKeyDown={(e) => e.key === 'Enter' && handleSearch()}
            placeholder="Поиск по MyInstants..."
            style={{
              flex: 1,
              height: 36,
              background: 'transparent',
              border: 'none',
              color: '#ffffff',
              outline: 'none',
              fontSize: 13,
            }}
          />
        </div>
        <button
          onClick={handleSearch}
          className="font-mono"
          style={{
            padding: '0 16px',
            height: 36,
            borderRadius: 10,
            background: 'rgba(255,255,255,0.08)',
            color: '#ffffff',
            border: '1px solid rgba(255,255,255,0.14)',
            fontSize: 11,
            cursor: 'pointer',
          }}
        >
          ПОИСК
        </button>
        <button
          onClick={fetchTrends}
          className="font-mono"
          style={{
            display: 'inline-flex',
            alignItems: 'center',
            gap: 6,
            padding: '0 16px',
            height: 36,
            borderRadius: 10,
            background: 'rgba(255,255,255,0.08)',
            color: '#ffffff',
            border: '1px solid rgba(255,255,255,0.14)',
            fontSize: 11,
            cursor: 'pointer',
          }}
        >
          <TrendingUp size={13} /> ТРЕНДЫ RU
        </button>
      </div>

      <div className="font-mono" style={{ fontSize: 11, color: '#858585', display: 'flex', alignItems: 'center', gap: 8 }}>
        {loading && <Loader2 size={12} style={{ animation: 'spin 1s linear infinite' }} />}
        {status}
      </div>

      {/* Results List */}
      <div
        style={{
          display: 'grid',
          gridTemplateColumns: 'repeat(auto-fill, minmax(230px, 1fr))',
          gap: 10,
          maxHeight: '46vh',
          overflowY: 'auto',
          paddingRight: 4,
        }}
      >
        {items.map((it) => {
          const added = !!addedSet[it.mp3Url];
          return (
            <div
              key={it.mp3Url}
              style={{
                padding: 12,
                borderRadius: 12,
                background: 'rgba(18,18,20,0.85)',
                border: '1px solid rgba(255,255,255,0.1)',
                display: 'flex',
                flexDirection: 'column',
                justifyContent: 'space-between',
                gap: 10,
              }}
            >
              <div
                style={{
                  fontSize: 13,
                  fontWeight: 500,
                  color: '#ffffff',
                  overflow: 'hidden',
                  textOverflow: 'ellipsis',
                  whiteSpace: 'nowrap',
                }}
                title={it.title}
              >
                {it.title}
              </div>
              <div style={{ display: 'flex', gap: 8 }}>
                <button
                  onClick={() => onPreview(it.proxyMp3Url, it.title)}
                  style={{
                    width: 34,
                    height: 30,
                    borderRadius: 8,
                    background: 'rgba(255,255,255,0.08)',
                    border: '1px solid rgba(255,255,255,0.14)',
                    color: '#ffffff',
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'center',
                    cursor: 'pointer',
                  }}
                  title="Прослушать"
                >
                  <Play size={13} />
                </button>
                <button
                  onClick={() => {
                    onAddSound(it.proxyMp3Url, it.title);
                    setAddedSet((p) => ({ ...p, [it.mp3Url]: true }));
                  }}
                  className="font-mono"
                  style={{
                    flex: 1,
                    height: 30,
                    borderRadius: 8,
                    background: added ? 'rgba(255,255,255,0.14)' : '#ffffff',
                    color: added ? '#ffffff' : '#050505',
                    border: 'none',
                    fontWeight: 600,
                    fontSize: 10,
                    display: 'inline-flex',
                    alignItems: 'center',
                    justifyContent: 'center',
                    gap: 5,
                    cursor: 'pointer',
                  }}
                >
                  {added ? <Check size={12} /> : <Download size={12} />}
                  {added ? 'ДОБАВЛЕН' : 'В SOUNDBOARD'}
                </button>
              </div>
            </div>
          );
        })}
      </div>
    </div>
  );

  if (useLiquidGlass && bgCanvas) {
    return (
      <LiquidGlass
        backgroundCanvas={bgCanvas}
        settings={{ ...glassSettings, borderRadius: 20, tintOpacity: 0.2 }}
        style={{ width: '100%' }}
      >
        {content}
      </LiquidGlass>
    );
  }
  return (
    <div className="glass-fallback" style={{ borderRadius: 20, width: '100%' }}>
      {content}
    </div>
  );
};
