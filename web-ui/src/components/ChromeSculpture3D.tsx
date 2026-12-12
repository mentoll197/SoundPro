import React, { useEffect, useMemo, useRef } from 'react';
import { Canvas, useFrame, useThree } from '@react-three/fiber';
import * as THREE from 'three';

interface SculptureSceneProps {
  energyRef: React.MutableRefObject<number>;
  mouseRef: React.MutableRefObject<{ x: number; y: number }>;
  animate: boolean;
}

/**
 * Builds an exact, symmetrically balanced, C1-continuous Swiss geometric uppercase "S"
 * using 3 tangent-continuous cubic Bézier curves offset uniformly into a closed THREE.Shape,
 * then extruded with smooth multi-segment bevels (CNC-machined polished chrome look).
 */
function createPrecisionChromeSGeometry(): THREE.ExtrudeGeometry {
  const path = new THREE.CurvePath<THREE.Vector2>();

  // 1. Upper bowl: top-right terminal -> top arch -> upper-left
  path.add(
    new THREE.CubicBezierCurve(
      new THREE.Vector2(0.58, 0.68),
      new THREE.Vector2(0.54, 1.12),
      new THREE.Vector2(-0.62, 1.14),
      new THREE.Vector2(-0.6, 0.54)
    )
  );

  // 2. Diagonal spine crossing (0, 0) with exact C1 vertical tangents at both ends
  path.add(
    new THREE.CubicBezierCurve(
      new THREE.Vector2(-0.6, 0.54),
      new THREE.Vector2(-0.58, 0.05),
      new THREE.Vector2(0.58, -0.05),
      new THREE.Vector2(0.6, -0.54)
    )
  );

  // 3. Lower bowl: exact 180-degree rotational mirror of upper bowl
  path.add(
    new THREE.CubicBezierCurve(
      new THREE.Vector2(0.6, -0.54),
      new THREE.Vector2(0.62, -1.14),
      new THREE.Vector2(-0.54, -1.12),
      new THREE.Vector2(-0.58, -0.68)
    )
  );

  const steps = 140;
  const pts = path.getSpacedPoints(steps);
  const halfStroke = 0.185; // uniform 0.37 stroke weight

  const outer: THREE.Vector2[] = [];
  const inner: THREE.Vector2[] = [];

  for (let i = 0; i <= steps; i++) {
    const prev = pts[Math.max(0, i - 1)];
    const next = pts[Math.min(steps, i + 1)];
    const tx = next.x - prev.x;
    const ty = next.y - prev.y;
    const len = Math.hypot(tx, ty) || 1;
    // Unit normal perpendicular to centerline
    const nx = -ty / len;
    const ny = tx / len;

    outer.push(new THREE.Vector2(pts[i].x + nx * halfStroke, pts[i].y + ny * halfStroke));
    inner.push(new THREE.Vector2(pts[i].x - nx * halfStroke, pts[i].y - ny * halfStroke));
  }

  const shape = new THREE.Shape();
  shape.moveTo(outer[0].x, outer[0].y);
  for (let i = 1; i <= steps; i++) {
    shape.lineTo(outer[i].x, outer[i].y);
  }
  for (let i = steps; i >= 0; i--) {
    shape.lineTo(inner[i].x, inner[i].y);
  }
  shape.closePath();

  const geo = new THREE.ExtrudeGeometry(shape, {
    depth: 0.32,
    bevelEnabled: true,
    bevelThickness: 0.075,
    bevelSize: 0.052,
    bevelSegments: 14,
    curveSegments: 48,
  });
  geo.center();
  geo.computeVertexNormals();
  return geo;
}

/**
 * Custom High-Contrast Dark Studio Softbox HDRI Environment Map:
 * Dark obsidian studio walls + bright white softbox light strips.
 * This produces authentic luxury polished chrome (deep dark reflections + razor white specular bands).
 */
const DarkStudioSoftboxEnv: React.FC = () => {
  const { gl, scene } = useThree();

  useEffect(() => {
    const pmrem = new THREE.PMREMGenerator(gl);
    const envScene = new THREE.Scene();
    envScene.background = new THREE.Color('#040406');

    const addLightStrip = (
      w: number,
      h: number,
      pos: [number, number, number],
      rot: [number, number, number],
      color: string,
      intensity: number
    ) => {
      const geo = new THREE.PlaneGeometry(w, h);
      const mat = new THREE.MeshBasicMaterial({
        color: new THREE.Color(color).multiplyScalar(intensity),
        side: THREE.DoubleSide,
      });
      const mesh = new THREE.Mesh(geo, mat);
      mesh.position.set(...pos);
      mesh.rotation.set(...rot);
      envScene.add(mesh);
    };

    // Overhead main studio softbox strip
    addLightStrip(14, 2.8, [0, 7.5, 2], [Math.PI / 2.2, 0, 0], '#ffffff', 3.4);
    // Left angled key light panel
    addLightStrip(3.2, 11, [-8, 1.5, 3], [0, Math.PI / 2.4, 0], '#f0f4ff', 2.6);
    // Right rim specular strip
    addLightStrip(2.2, 10, [8.5, -0.5, 2.5], [0, -Math.PI / 2.3, 0], '#ffffff', 2.9);
    // Subtle lower silver bounce card
    addLightStrip(10, 3.0, [0, -7, 3], [-Math.PI / 2.1, 0, 0], '#a0a6b4', 1.1);
    // Back diagonal specular ribbon for crisp bevel highlights
    addLightStrip(12, 1.4, [0, 3, -7], [0, 0, 0.25], '#ffffff', 2.2);

    const envRT = pmrem.fromScene(envScene, 0.03);
    scene.environment = envRT.texture;

    return () => {
      scene.environment = null;
      envRT.dispose();
      envScene.traverse((obj) => {
        if (obj instanceof THREE.Mesh) {
          obj.geometry.dispose();
          if (Array.isArray(obj.material)) obj.material.forEach((m) => m.dispose());
          else obj.material.dispose();
        }
      });
      pmrem.dispose();
    };
  }, [gl, scene]);

  return null;
};

const ChromeLetterSMesh: React.FC<SculptureSceneProps> = ({ energyRef, mouseRef, animate }) => {
  const groupRef = useRef<THREE.Group>(null);
  const movingLightRef = useRef<THREE.PointLight>(null);
  const entranceRef = useRef(0);

  const sGeo = useMemo(() => createPrecisionChromeSGeometry(), []);

  const chromeMat = useMemo(
    () =>
      new THREE.MeshPhysicalMaterial({
        color: '#e8eaef',
        metalness: 1.0,
        roughness: 0.16,
        clearcoat: 1.0,
        clearcoatRoughness: 0.08,
        envMapIntensity: 2.15,
      }),
    []
  );

  useEffect(() => {
    return () => {
      sGeo.dispose();
      chromeMat.dispose();
    };
  }, [sGeo, chromeMat]);

  useFrame(({ clock }, delta) => {
    const t = clock.getElapsedTime();
    const energy = energyRef.current;
    const mx = mouseRef.current.x;
    const my = mouseRef.current.y;
    const dt = Math.min(1, delta * 4.5);

    // Smooth startup entrance
    if (entranceRef.current < 1) {
      entranceRef.current = Math.min(1, entranceRef.current + delta * 1.4);
    }
    const easeOut = 1 - Math.pow(1 - entranceRef.current, 3);

    if (groupRef.current) {
      // Restrained luxury tilt: slow gentle oscillation + subtle cursor parallax (no wild 360 spin)
      const idleY = animate ? Math.sin(t * 0.42) * 0.24 : 0.08;
      const idleX = animate ? Math.cos(t * 0.34) * 0.09 : 0.04;
      const targetY = idleY + mx * 0.38;
      const targetX = idleX + my * 0.24;

      groupRef.current.rotation.y += (targetY - groupRef.current.rotation.y) * dt;
      groupRef.current.rotation.x += (targetX - groupRef.current.rotation.x) * dt;
      groupRef.current.position.y = animate ? Math.sin(t * 0.7) * 0.05 : 0;

      const targetScale = (0.86 + 0.14 * easeOut) * (1 + energy * 0.06);
      groupRef.current.scale.setScalar(
        groupRef.current.scale.x + (targetScale - groupRef.current.scale.x) * Math.min(1, delta * 10)
      );
    }

    // Gliding studio highlight across metallic bevels
    if (movingLightRef.current && animate) {
      movingLightRef.current.position.x = Math.sin(t * 0.55) * 4.2;
      movingLightRef.current.position.y = Math.cos(t * 0.42) * 2.6 + 1.2;
    }
  });

  return (
    <>
      <pointLight ref={movingLightRef} position={[3, 2, 4]} intensity={1.8} color="#ffffff" />
      <group ref={groupRef} scale={0.86}>
        <mesh geometry={sGeo} material={chromeMat} />
      </group>
    </>
  );
};

interface ChromeSculpture3DProps {
  energyRef: React.MutableRefObject<number>;
  enabled: boolean;
  animate: boolean;
}

export const ChromeSculpture3D: React.FC<ChromeSculpture3DProps> = ({
  energyRef,
  enabled,
  animate,
}) => {
  const mouseRef = useRef({ x: 0, y: 0 });

  const handleMove = (e: React.PointerEvent<HTMLDivElement>) => {
    const rect = e.currentTarget.getBoundingClientRect();
    mouseRef.current = {
      x: ((e.clientX - rect.left) / rect.width - 0.5) * 2,
      y: ((e.clientY - rect.top) / rect.height - 0.5) * 2,
    };
  };

  if (!enabled) {
    return (
      <div
        style={{
          width: '100%',
          height: '100%',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
        }}
      >
        <svg width="160" height="220" viewBox="-1 -1.35 2 2.7" fill="none">
          <defs>
            <linearGradient id="staticChromeS" x1="0" y1="0" x2="1" y2="1">
              <stop offset="0%" stopColor="#ffffff" />
              <stop offset="45%" stopColor="#b8bcc6" />
              <stop offset="100%" stopColor="#5c606a" />
            </linearGradient>
          </defs>
          <path
            d="M 0.58 -0.68 C 0.54 -1.12, -0.62 -1.14, -0.60 -0.54 C -0.58 -0.05, 0.58 0.05, 0.60 0.54 C 0.62 1.14, -0.54 1.12, -0.58 0.68"
            stroke="url(#staticChromeS)"
            strokeWidth="0.36"
            strokeLinecap="butt"
            fill="none"
          />
        </svg>
      </div>
    );
  }

  return (
    <div
      onPointerMove={handleMove}
      onPointerLeave={() => {
        mouseRef.current = { x: 0, y: 0 };
      }}
      style={{ width: '100%', height: '100%', position: 'relative' }}
    >
      <Canvas
        dpr={[1, 2]}
        camera={{ position: [0, 0, 4.6], fov: 36 }}
        gl={{
          antialias: true,
          alpha: true,
          toneMapping: THREE.ACESFilmicToneMapping,
          toneMappingExposure: 1.08,
          powerPreference: 'high-performance',
        }}
        style={{ background: 'transparent' }}
      >
        <DarkStudioSoftboxEnv />
        {/* Main soft studio key + side rim */}
        <directionalLight position={[5, 6, 5]} intensity={1.8} color="#ffffff" />
        <directionalLight position={[-6, -2, 3]} intensity={1.1} color="#dce2f0" />
        <ChromeLetterSMesh energyRef={energyRef} mouseRef={mouseRef} animate={animate} />
      </Canvas>
    </div>
  );
};
