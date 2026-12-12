import React, { useEffect, useRef } from 'react';
import { ShaderGradient, ShaderGradientCanvas } from '@shadergradient/react';

export interface GradientPreset {
  id: string;
  name: string;
  color1: string;
  color2: string;
  color3: string;
  type: 'waterPlane' | 'sphere' | 'plane';
  uSpeed: number;
  uStrength: number;
  uDensity: number;
  uFrequency: number;
  reflection: number;
  cDistance: number;
  cPolarAngle: number;
  cAzimuthAngle: number;
}

export const GRADIENT_PRESETS: GradientPreset[] = [
  {
    id: 'obsidian-chrome',
    name: 'Obsidian Chrome',
    color1: '#050506',
    color2: '#23232b',
    color3: '#8c8c9e',
    type: 'waterPlane',
    uSpeed: 0.18,
    uStrength: 2.8,
    uDensity: 1.5,
    uFrequency: 4.2,
    reflection: 0.55,
    cDistance: 2.5,
    cPolarAngle: 92,
    cAzimuthAngle: 180,
  },
  {
    id: 'graphite-silk',
    name: 'Graphite Silk',
    color1: '#060608',
    color2: '#1a1a20',
    color3: '#b4b4c4',
    type: 'sphere',
    uSpeed: 0.16,
    uStrength: 2.2,
    uDensity: 1.7,
    uFrequency: 3.8,
    reflection: 0.65,
    cDistance: 1.65,
    cPolarAngle: 88,
    cAzimuthAngle: 175,
  },
  {
    id: 'titanium-mist',
    name: 'Titanium Mist',
    color1: '#08080a',
    color2: '#32323c',
    color3: '#d8d8e4',
    type: 'waterPlane',
    uSpeed: 0.14,
    uStrength: 2.4,
    uDensity: 1.3,
    uFrequency: 4.8,
    reflection: 0.48,
    cDistance: 2.6,
    cPolarAngle: 98,
    cAzimuthAngle: 190,
  },
];

interface ShaderBackgroundProps {
  preset: GradientPreset;
  enabled: boolean;
  animate: boolean;
  onCanvasReady: (canvas: HTMLCanvasElement | null) => void;
}

export const ShaderBackground: React.FC<ShaderBackgroundProps> = ({
  preset,
  enabled,
  animate,
  onCanvasReady,
}) => {
  const containerRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!enabled) {
      onCanvasReady(null);
      return;
    }
    const container = containerRef.current;
    if (!container) return;

    const findCanvas = () => {
      const canvas = container.querySelector('canvas');
      if (canvas) {
        onCanvasReady(canvas);
        return true;
      }
      return false;
    };

    if (findCanvas()) return;

    const observer = new MutationObserver(() => {
      if (findCanvas()) observer.disconnect();
    });
    observer.observe(container, { childList: true, subtree: true });
    return () => observer.disconnect();
  }, [enabled, onCanvasReady]);

  if (!enabled) {
    return (
      <div
        style={{
          position: 'fixed',
          inset: 0,
          background: 'radial-gradient(circle at 75% 25%, #16161b 0%, #050505 62%)',
          zIndex: 0,
          pointerEvents: 'none',
        }}
      />
    );
  }

  return (
    <div
      ref={containerRef}
      style={{
        position: 'fixed',
        inset: 0,
        width: '100vw',
        height: '100vh',
        zIndex: 0,
        pointerEvents: 'none',
      }}
    >
      <ShaderGradientCanvas
        style={{ position: 'absolute', inset: 0, width: '100%', height: '100%' }}
        pixelDensity={1}
        fov={45}
        preserveDrawingBuffer={true}
        pointerEvents="none"
      >
        <ShaderGradient
          control="props"
          animate={animate ? 'on' : 'off'}
          type={preset.type}
          color1={preset.color1}
          color2={preset.color2}
          color3={preset.color3}
          uSpeed={preset.uSpeed}
          uStrength={preset.uStrength}
          uDensity={preset.uDensity}
          uFrequency={preset.uFrequency}
          uAmplitude={0}
          reflection={preset.reflection}
          cDistance={preset.cDistance}
          cPolarAngle={preset.cPolarAngle}
          cAzimuthAngle={preset.cAzimuthAngle}
          cameraZoom={1}
          lightType="3d"
          brightness={0.82}
          envPreset="city"
          grain="on"
          grainBlending={0.08}
          enableTransition={true}
        />
      </ShaderGradientCanvas>
      {/* Subtle obsidian vignette so white typography is razor-sharp */}
      <div
        style={{
          position: 'absolute',
          inset: 0,
          background:
            'radial-gradient(ellipse at 50% 45%, rgba(5,5,5,0.28) 0%, rgba(5,5,5,0.78) 100%)',
        }}
      />
    </div>
  );
};
