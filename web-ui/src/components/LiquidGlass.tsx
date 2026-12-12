import React, { useEffect, useRef, useState } from 'react';
import {
  LiquidGlassRenderer,
  type GlassShapeType,
  type LiquidGlassSettings,
} from '../lib/liquidGlassEngine';

interface LiquidGlassProps {
  /** Ссылка на живой фоновый WebGL-холст (ShaderGradient) для преломления в реальном времени */
  backgroundCanvas: HTMLCanvasElement | null;
  /** Параметры преломления, искажения, размытия и бликов */
  settings: LiquidGlassSettings;
  /** Переопределение формы для конкретного элемента */
  shapeTypeOverride?: GlassShapeType;
  /** Переопределение радиуса скругления */
  borderRadiusOverride?: number;
  /** Содержимое поверх стеклянной поверхности */
  children?: React.ReactNode;
  style?: React.CSSProperties;
  className?: string;
  onClick?: () => void;
  asButton?: boolean;
  ariaLabel?: string;
}

/**
 * Компонент панели или кнопки с эффектом «жидкого стекла» (Apple Liquid Glass),
 * построенный на WebGL-движке (адаптация dashersw/liquid-glass-js).
 */
export const LiquidGlass: React.FC<LiquidGlassProps> = ({
  backgroundCanvas,
  settings,
  shapeTypeOverride,
  borderRadiusOverride,
  children,
  style,
  className,
  onClick,
  asButton = false,
  ariaLabel,
}) => {
  const wrapperRef = useRef<HTMLDivElement>(null);
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const mouseRef = useRef({ x: 0.5, y: 0.5 });
  const settingsRef = useRef(settings);
  const bgCanvasRef = useRef(backgroundCanvas);
  const [hovered, setHovered] = useState(false);

  const effectiveShape = shapeTypeOverride ?? settings.shapeType;
  const effectiveRadius =
    effectiveShape === 'pill' || effectiveShape === 'circle'
      ? 9999
      : borderRadiusOverride ?? settings.borderRadius;

  // Храним актуальные настройки в ref, чтобы rAF-цикл не перезапускался на каждый тик слайдера
  settingsRef.current = {
    ...settings,
    shapeType: effectiveShape,
    borderRadius: borderRadiusOverride ?? settings.borderRadius,
  };
  bgCanvasRef.current = backgroundCanvas;

  useEffect(() => {
    const canvas = canvasRef.current;
    const wrapper = wrapperRef.current;
    if (!canvas || !wrapper) return;

    let renderer: LiquidGlassRenderer | null = null;
    try {
      renderer = new LiquidGlassRenderer(canvas);
    } catch (err) {
      console.warn('[LiquidGlass] Fallback к CSS backdrop-filter:', err);
      return;
    }

    let rafId = 0;

    const loop = () => {
      const rect = wrapper.getBoundingClientRect();
      if (rect.width > 0 && rect.height > 0 && renderer) {
        renderer.render(bgCanvasRef.current, rect, settingsRef.current, mouseRef.current);
      }
      rafId = requestAnimationFrame(loop);
    };

    rafId = requestAnimationFrame(loop);

    return () => {
      cancelAnimationFrame(rafId);
      renderer?.dispose();
    };
  }, []);

  const handlePointerMove = (e: React.PointerEvent<HTMLDivElement>) => {
    const rect = wrapperRef.current?.getBoundingClientRect();
    if (!rect || rect.width === 0 || rect.height === 0) return;
    mouseRef.current = {
      x: (e.clientX - rect.left) / rect.width,
      y: 1 - (e.clientY - rect.top) / rect.height,
    };
  };

  const handlePointerLeave = () => {
    setHovered(false);
    mouseRef.current = { x: 0.5, y: 0.5 };
  };

  return (
    <div
      ref={wrapperRef}
      role={asButton ? 'button' : undefined}
      tabIndex={asButton ? 0 : undefined}
      aria-label={ariaLabel}
      className={className}
      onClick={onClick}
      onKeyDown={
        asButton && onClick
          ? (e) => {
              if (e.key === 'Enter' || e.key === ' ') {
                e.preventDefault();
                onClick();
              }
            }
          : undefined
      }
      onPointerMove={handlePointerMove}
      onPointerEnter={() => setHovered(true)}
      onPointerLeave={handlePointerLeave}
      style={{
        position: 'relative',
        borderRadius: `${effectiveRadius}px`,
        overflow: 'hidden',
        cursor: asButton ? 'pointer' : 'default',
        transform: asButton && hovered ? 'translateY(-2px) scale(1.02)' : 'none',
        transition: 'transform 0.22s cubic-bezier(0.22, 1, 0.36, 1), box-shadow 0.22s ease',
        boxShadow: hovered && asButton
          ? '0 22px 48px rgba(0, 0, 0, 0.38), inset 0 1px 0 rgba(255, 255, 255, 0.45)'
          : '0 16px 40px rgba(0, 0, 0, 0.30), inset 0 1px 0 rgba(255, 255, 255, 0.35)',
        ...style,
      }}
    >
      {/* WebGL-холст эффекта «жидкого стекла» */}
      <canvas
        ref={canvasRef}
        style={{
          position: 'absolute',
          inset: 0,
          width: '100%',
          height: '100%',
          display: 'block',
          pointerEvents: 'none',
          zIndex: 0,
        }}
      />

      {/* Контент поверх стеклянного слоя */}
      <div
        style={{
          position: 'relative',
          zIndex: 1,
          width: '100%',
          height: '100%',
        }}
      >
        {children}
      </div>
    </div>
  );
};
