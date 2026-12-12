import React from 'react';

interface LiquidChromeLogoProps {
  text?: string;
  compact?: boolean;
  iconOnly?: boolean;
  size?: number;
  speed?: number;
  enabled?: boolean;
}

/**
 * Unified SoundPro geometric Chrome "S" monogram SVG — exact same cubic Bézier proportions
 * as the 3D ExtrudeGeometry Letter S, ensuring 100% brand consistency across Main, Compact, and App Icon.
 */
export const ChromeSIcon: React.FC<{ size?: number }> = ({ size = 34 }) => {
  const gradId = `chrome-s-grad-${size}`;
  return (
    <div
      style={{
        width: size,
        height: size,
        borderRadius: Math.round(size * 0.28),
        background: 'linear-gradient(160deg, #1a1a1f 0%, #070709 100%)',
        border: '1px solid rgba(255,255,255,0.18)',
        display: 'inline-flex',
        alignItems: 'center',
        justifyContent: 'center',
        boxShadow: 'inset 0 1px 0 rgba(255,255,255,0.28), 0 6px 16px rgba(0,0,0,0.65)',
        flexShrink: 0,
      }}
    >
      <svg
        width={Math.round(size * 0.62)}
        height={Math.round(size * 0.62)}
        viewBox="-1 -1.35 2 2.7"
        fill="none"
        aria-hidden="true"
      >
        <defs>
          <linearGradient id={gradId} x1="0" y1="0" x2="1" y2="1">
            <stop offset="0%" stopColor="#ffffff" />
            <stop offset="38%" stopColor="#d8dce4" />
            <stop offset="68%" stopColor="#848894" />
            <stop offset="100%" stopColor="#eceef4" />
          </linearGradient>
        </defs>
        <path
          d="M 0.58 -0.68 C 0.54 -1.12, -0.62 -1.14, -0.60 -0.54 C -0.58 -0.05, 0.58 0.05, 0.60 0.54 C 0.62 1.14, -0.54 1.12, -0.58 0.68"
          stroke={`url(#${gradId})`}
          strokeWidth="0.37"
          strokeLinecap="butt"
          fill="none"
        />
      </svg>
    </div>
  );
};

/**
 * Three cohesive SoundPro Brand Logo variants:
 * 1. iconOnly -> App Icon (only the recognizable chrome S inside a square icon)
 * 2. compact  -> Compact Logo for Top Navigation Bar (S icon + Geist SOUNDPRO)
 * 3. default  -> Main Hero Wordmark (refined Geist display typography with optical tracking)
 */
export const LiquidChromeLogo: React.FC<LiquidChromeLogoProps> = ({
  text = 'SOUNDPRO',
  compact = false,
  iconOnly = false,
  size = 34,
}) => {
  if (iconOnly) {
    return <ChromeSIcon size={size} />;
  }

  if (compact) {
    return (
      <div
        style={{
          display: 'inline-flex',
          alignItems: 'center',
          gap: 11,
          userSelect: 'none',
        }}
      >
        <ChromeSIcon size={32} />
        <span
          className="font-display"
          style={{
            fontSize: 14,
            fontWeight: 500,
            letterSpacing: '0.22em',
            color: '#ffffff',
            lineHeight: 1,
          }}
        >
          {text}
        </span>
      </div>
    );
  }

  // Main Hero Brand Wordmark — refined Geist 500 with balanced optical letter-spacing
  return (
    <div
      style={{
        display: 'flex',
        alignItems: 'center',
        gap: 18,
        userSelect: 'none',
      }}
      aria-label={text}
    >
      <h1
        className="font-display chrome-text"
        style={{
          fontSize: 'clamp(44px, 5.4vw, 68px)',
          fontWeight: 500,
          letterSpacing: '0.2em',
          lineHeight: 1.04,
          margin: 0,
        }}
      >
        {text}
      </h1>
    </div>
  );
};
