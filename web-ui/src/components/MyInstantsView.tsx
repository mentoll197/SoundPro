import React, { useCallback, useEffect, useRef, useState } from 'react';
import {
  Download,
  Link2,
  Play,
  Search,
  Check,
  Loader2,
  X,
  PlusCircle,
  ChevronDown,
} from 'lucide-react';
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

interface CategoryDef {
  id: string;
  label: string;
  path: string;
}

const CATEGORIES: CategoryDef[] = [
  { id: 'sfx', label: 'ЗВУКОВЫЕ ЭФФЕКТЫ', path: '/ru/categories/sound%20effects/' },
  { id: 'trends', label: 'ТРЕНДЫ RU', path: '/ru/index/ru/' },
  { id: 'memes', label: 'МЕМЫ', path: '/ru/categories/memes/' },
  { id: 'best', label: 'ПОПУЛЯРНЫЕ', path: '/ru/best/' },
  { id: 'games', label: 'ИГРЫ', path: '/ru/categories/games/' },
  { id: 'reactions', label: 'РЕАКЦИИ', path: '/ru/categories/reactions/' },
  { id: 'pranks', label: 'ПРАНКИ', path: '/ru/categories/pranks/' },
  { id: 'anime', label: 'АНИМЕ', path: '/ru/categories/anime%20%26%20manga/' },
  { id: 'music', label: 'МУЗЫКА', path: '/ru/categories/music/' },
  { id: 'recent', label: 'НОВЫЕ', path: '/ru/recent/' },
];

function parseInstantsHtml(html: string): InstantResult[] {
  const out: InstantResult[] = [];
  const seen = new Set<string>();
  const blocks = html.split(/<div\s+class="instant"[^>]*>/i).slice(1);
  for (const block of blocks) {
    const slice = block.slice(0, 1400);
    const mPlay = slice.match(/play\(\s*'([^']+\.(?:mp3|wav|ogg))'/i);
    if (!mPlay) continue;
    const rawPath = mPlay[1];
    const mp3Url = rawPath.startsWith('/') ? `https://www.myinstants.com${rawPath}` : rawPath;
    if (seen.has(mp3Url)) continue;
    seen.add(mp3Url);

    const proxyMp3Url = rawPath.startsWith('/') ? `/api/myinstants${rawPath}` : rawPath;
    const mLink = slice.match(/<a[^>]+class="instant-link[^"]*"[^>]*>([\s\S]*?)<\/a>/i);
    const title = (mLink ? mLink[1].replace(/<[^>]+>/g, '') : rawPath.split('/').pop() || 'Sound')
      .replace(/&amp;/g, '&')
      .replace(/&#39;/g, "'")
      .replace(/&quot;/g, '"')
      .replace(/&#x27;/g, "'")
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
  const [activeCat, setActiveCat] = useState<CategoryDef>(CATEGORIES[0]);
  const [searchInput, setSearchInput] = useState('');
  const [activeQuery, setActiveQuery] = useState('');
  const [linkInput, setLinkInput] = useState('');
  const [items, setItems] = useState<InstantResult[]>([]);
  const [page, setPage] = useState(1);
  const [hasMore, setHasMore] = useState(true);
  const [loading, setLoading] = useState(false);
  const [status, setStatus] = useState('Загрузка звуковых эффектов...');
  const [addedSet, setAddedSet] = useState<Record<string, boolean>>({});
  const debounceRef = useRef<number | null>(null);

  const loadFeed = useCallback(
    async (cat: CategoryDef, query: string, pageNum: number, append: boolean) => {
      setLoading(true);
      setStatus(
        query
          ? `Поиск «${query}» (стр. ${pageNum})...`
          : `Загрузка «${cat.label}» (стр. ${pageNum})...`
      );
      try {
        const url = query
          ? `/api/myinstants/ru/search/?name=${encodeURIComponent(query)}&page=${pageNum}`
          : `/api/myinstants${cat.path}?page=${pageNum}`;
        const resp = await fetch(url);
        const html = await resp.text();
        const parsed = parseInstantsHtml(html);

        setItems((prev) => {
          if (!append) return parsed;
          const existing = new Set(prev.map((x) => x.mp3Url));
          const unique = parsed.filter((x) => !existing.has(x.mp3Url));
          return [...prev, ...unique];
        });
        setPage(pageNum);
        setHasMore(parsed.length >= 12);
        setStatus(
          query
            ? `Поиск «${query}»: загружено ${append ? 'ещё ' : ''}${parsed.length} звуков`
            : `${cat.label}: загружено ${append ? 'ещё ' : ''}${parsed.length} звуков`
        );
      } catch (e) {
        setStatus(`Ошибка загрузки: ${String(e)}`);
        setHasMore(false);
      } finally {
        setLoading(false);
      }
    },
    []
  );

  // Initial load: Sound Effects category
  useEffect(() => {
    loadFeed(CATEGORIES[0], '', 1, false);
  }, [loadFeed]);

  // Live debounced search across all of MyInstants
  const handleSearchChange = (val: string) => {
    setSearchInput(val);
    if (debounceRef.current) window.clearTimeout(debounceRef.current);
    debounceRef.current = window.setTimeout(() => {
      const q = val.trim();
      setActiveQuery(q);
      loadFeed(activeCat, q, 1, false);
    }, 450);
  };

  const triggerSearchNow = () => {
    if (debounceRef.current) window.clearTimeout(debounceRef.current);
    const q = searchInput.trim();
    setActiveQuery(q);
    loadFeed(activeCat, q, 1, false);
  };

  const selectCategory = (cat: CategoryDef) => {
    if (debounceRef.current) window.clearTimeout(debounceRef.current);
    setActiveCat(cat);
    setSearchInput('');
    setActiveQuery('');
    loadFeed(cat, '', 1, false);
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
        const title = mH1 ? mH1[1].replace(/<[^>]+>/g, '').trim() : 'MyInstants Sound';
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

  const handleAddAllLoaded = () => {
    let count = 0;
    const nextAdded = { ...addedSet };
    for (const it of items) {
      if (!nextAdded[it.mp3Url]) {
        onAddSound(it.proxyMp3Url, it.title);
        nextAdded[it.mp3Url] = true;
        count++;
      }
    }
    setAddedSet(nextAdded);
    setStatus(`Добавлено в Soundboard: ${count} звуков`);
  };

  const content = (
    <div style={{ padding: 22, display: 'flex', flexDirection: 'column', gap: 14 }}>
      {/* Top Row: Live Search + Direct Link */}
      <div style={{ display: 'grid', gridTemplateColumns: '1.2fr 1fr', gap: 12 }}>
        {/* Live Search across entire MyInstants */}
        <div style={{ display: 'flex', gap: 8 }}>
          <div
            style={{
              flex: 1,
              display: 'flex',
              alignItems: 'center',
              gap: 10,
              background: 'rgba(255,255,255,0.05)',
              border: '1px solid rgba(255,255,255,0.14)',
              borderRadius: 10,
              padding: '0 12px',
            }}
          >
            <Search size={14} color="#858585" />
            <input
              value={searchInput}
              onChange={(e) => handleSearchChange(e.target.value)}
              onKeyDown={(e) => e.key === 'Enter' && triggerSearchNow()}
              placeholder="Живой поиск по всем мемным кнопкам и эффектам..."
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
            {searchInput && (
              <button
                onClick={() => handleSearchChange('')}
                style={{
                  background: 'transparent',
                  border: 'none',
                  color: '#858585',
                  cursor: 'pointer',
                  display: 'flex',
                }}
              >
                <X size={14} />
              </button>
            )}
          </div>
          <button
            onClick={triggerSearchNow}
            className="font-mono"
            style={{
              padding: '0 16px',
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
            НАЙТИ
          </button>
        </div>

        {/* Direct Link Importer */}
        <div style={{ display: 'flex', gap: 8 }}>
          <div
            style={{
              flex: 1,
              display: 'flex',
              alignItems: 'center',
              gap: 8,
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
              placeholder="Или вставь прямую ссылку с myinstants.com..."
              style={{
                flex: 1,
                height: 38,
                background: 'transparent',
                border: 'none',
                color: '#ffffff',
                outline: 'none',
                fontSize: 12.5,
              }}
            />
          </div>
          <button
            onClick={handleImportLink}
            className="font-mono"
            style={{
              display: 'inline-flex',
              alignItems: 'center',
              gap: 6,
              padding: '0 14px',
              height: 38,
              borderRadius: 10,
              background: 'rgba(255,255,255,0.08)',
              color: '#ffffff',
              border: '1px solid rgba(255,255,255,0.14)',
              fontSize: 11,
              cursor: 'pointer',
            }}
          >
            <Download size={13} /> ССЫЛКА
          </button>
        </div>
      </div>

      {/* Category Pills */}
      <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6 }}>
        {CATEGORIES.map((cat) => {
          const active = !activeQuery && activeCat.id === cat.id;
          return (
            <button
              key={cat.id}
              onClick={() => selectCategory(cat)}
              className="font-mono"
              style={{
                padding: '6px 12px',
                borderRadius: 99,
                background: active ? '#ffffff' : 'rgba(255,255,255,0.045)',
                color: active ? '#050505' : '#9a9aa6',
                border: '1px solid rgba(255,255,255,0.12)',
                fontSize: 10,
                fontWeight: active ? 600 : 500,
                cursor: 'pointer',
              }}
            >
              {cat.label}
            </button>
          );
        })}
      </div>

      {/* Status + Batch Add */}
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 12 }}>
        <div className="font-mono" style={{ fontSize: 11, color: '#858585', display: 'flex', alignItems: 'center', gap: 8 }}>
          {loading && <Loader2 size={12} />}
          {status} · Показано: {items.length}
        </div>
        {items.length > 0 && (
          <button
            onClick={handleAddAllLoaded}
            className="font-mono"
            style={{
              display: 'inline-flex',
              alignItems: 'center',
              gap: 6,
              padding: '6px 14px',
              borderRadius: 99,
              background: 'rgba(255,255,255,0.08)',
              color: '#ffffff',
              border: '1px solid rgba(255,255,255,0.16)',
              fontSize: 10,
              cursor: 'pointer',
            }}
          >
            <PlusCircle size={12} /> ДОБАВИТЬ ВСЕ ({items.length}) В SOUNDBOARD
          </button>
        )}
      </div>

      {/* Results Grid */}
      <div
        style={{
          display: 'grid',
          gridTemplateColumns: 'repeat(auto-fill, minmax(225px, 1fr))',
          gap: 10,
          maxHeight: '44vh',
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
                background: 'rgba(18,18,20,0.86)',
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

      {/* Load More Pagination */}
      {hasMore && items.length > 0 && (
        <div style={{ display: 'flex', justifyContent: 'center', paddingTop: 4 }}>
          <button
            disabled={loading}
            onClick={() => loadFeed(activeCat, activeQuery, page + 1, true)}
            className="font-mono"
            style={{
              display: 'inline-flex',
              alignItems: 'center',
              gap: 6,
              padding: '9px 22px',
              borderRadius: 99,
              background: 'rgba(255,255,255,0.07)',
              color: '#ffffff',
              border: '1px solid rgba(255,255,255,0.16)',
              fontSize: 11,
              cursor: loading ? 'wait' : 'pointer',
            }}
          >
            <ChevronDown size={14} /> {loading ? 'ЗАГРУЗКА...' : `ЗАГРУЗИТЬ ЕЩЁ (СТР. ${page + 1})`}
          </button>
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
