import React, { useEffect, useRef } from 'react';
import type { SoundProAudioEngine } from '../lib/audioEngine';

interface SpectrumVisualizerProps {
  engine: SoundProAudioEngine;
  height?: number;
  energyRef?: React.MutableRefObject<number>;
}

/**
 * High-precision monochrome 32-band FFT Frequency Analyzer rendered on a single lightweight 2D canvas.
 */
export const SpectrumVisualizer: React.FC<SpectrumVisualizerProps> = ({
  engine,
  height = 68,
  energyRef,
}) => {
  const canvasRef = useRef<HTMLCanvasElement>(null);

  useEffect(() => {
    const canvas = canvasRef.current;
    if (!canvas) return;
    const ctx = canvas.getContext('2d');
    if (!ctx) return;

    let raf = 0;
    const peaks = new Float32Array(32);

    const draw = () => {
      const rect = canvas.getBoundingClientRect();
      const dpr = Math.min(window.devicePixelRatio || 1, 2);
      const w = Math.max(100, Math.floor(rect.width * dpr));
      const h = Math.max(30, Math.floor(rect.height * dpr));
      if (canvas.width !== w || canvas.height !== h) {
        canvas.width = w;
        canvas.height = h;
      }

      const tel = engine.readTelemetry();
      if (energyRef) energyRef.current = tel.energy;

      ctx.clearRect(0, 0, w, h);

      const bars = 32;
      const gap = 3 * dpr;
      const barW = Math.max(2, (w - gap * (bars - 1)) / bars);
      const baseLine = h - 4 * dpr;

      for (let i = 0; i < bars; i++) {
        const val = tel.spectrum[i] ?? 0;
        peaks[i] = val >= peaks[i] ? val : peaks[i] * 0.94;
        const barH = Math.max(2 * dpr, val * (h - 10 * dpr));
        const x = i * (barW + gap);

        // Chrome vertical gradient bar
        const grad = ctx.createLinearGradient(0, baseLine - barH, 0, baseLine);
        grad.addColorStop(0, 'rgba(255, 255, 255, 0.95)');
        grad.addColorStop(0.55, 'rgba(180, 180, 192, 0.55)');
        grad.addColorStop(1, 'rgba(90, 90, 102, 0.18)');

        ctx.fillStyle = grad;
        ctx.fillRect(x, baseLine - barH, barW, barH);

        // Crisp floating peak cap
        if (peaks[i] > 0.04) {
          const py = baseLine - peaks[i] * (h - 10 * dpr) - 2 * dpr;
          ctx.fillStyle = 'rgba(255, 255, 255, 0.9)';
          ctx.fillRect(x, py, barW, 1.5 * dpr);
        }
      }

      raf = requestAnimationFrame(draw);
    };

    raf = requestAnimationFrame(draw);
    return () => cancelAnimationFrame(raf);
  }, [engine, energyRef]);

  return (
    <canvas
      ref={canvasRef}
      style={{ width: '100%', height, display: 'block' }}
    />
  );
};
