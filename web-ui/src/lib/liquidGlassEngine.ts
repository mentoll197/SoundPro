/**
 * WebGL-движок эффекта «жидкого стекла» (Liquid Glass),
 * адаптированный из библиотеки dashersw/liquid-glass-js под TypeScript и React.
 *
 * Ключевое улучшение: вместо статического снимка html2canvas шейдер в реальном времени
 * (60 FPS) сэмплирует живой WebGL-холст ShaderGradient, вычисляя:
 *  - SDF-геометрию (rounded / pill / circle)
 *  - Нормали изогнутой стеклянной кромки
 *  - Преломление (refraction) и краевое искажение (edgeIntensity)
 *  - Хроматическую дисперсию (dispersion)
 *  - Гауссово размытие фона (blurRadius)
 *  - Зеркальный ободок / Fresnel-блик (rimIntensity) и динамический блик от курсора
 *  - Полупрозрачный тинт (tintOpacity)
 */

export type GlassShapeType = 'rounded' | 'pill' | 'circle';

export interface LiquidGlassSettings {
  /** Сила оптического искажения на краях стекла (0.0 - 0.15) */
  edgeIntensity: number;
  /** Коэффициент преломления / линзирования (0.0 - 2.0) */
  refraction: number;
  /** Радиус гауссова размытия фона (0.0 - 16.0) */
  blurRadius: number;
  /** Интенсивность зеркального блика по кромке (0.0 - 0.45) */
  rimIntensity: number;
  /** Хроматическая дисперсия RGB на гранях (0.0 - 0.04) */
  dispersion: number;
  /** Прозрачность стеклянного тинта (0.0 - 0.5) */
  tintOpacity: number;
  /** Радиус скругления углов в пикселях */
  borderRadius: number;
  /** Форма элемента: rounded | pill | circle */
  shapeType: GlassShapeType;
}

export const DEFAULT_GLASS_SETTINGS: LiquidGlassSettings = {
  edgeIntensity: 0.045,
  refraction: 1.15,
  blurRadius: 6.5,
  rimIntensity: 0.24,
  dispersion: 0.014,
  tintOpacity: 0.14,
  borderRadius: 28,
  shapeType: 'rounded',
};

const VERTEX_SHADER_SOURCE = `
  attribute vec2 a_position;
  varying vec2 v_uv;
  void main() {
    v_uv = a_position * 0.5 + 0.5;
    gl_Position = vec4(a_position, 0.0, 1.0);
  }
`;

const FRAGMENT_SHADER_SOURCE = `
  precision highp float;

  varying vec2 v_uv;

  uniform sampler2D u_background;
  uniform vec2 u_resolution;      // Размер стеклянного элемента в px
  uniform vec2 u_viewport;        // Размер окна браузера в px
  uniform vec4 u_rect;            // [left, top, width, height] элемента в px
  uniform vec2 u_mouse;           // Нормализованная позиция курсора внутри элемента (0..1)
  uniform float u_time;

  uniform float u_borderRadius;
  uniform float u_edgeIntensity;
  uniform float u_refraction;
  uniform float u_blurRadius;
  uniform float u_rimIntensity;
  uniform float u_dispersion;
  uniform float u_tintOpacity;

  // SDF для скруглённого прямоугольника (в пикселях относительно центра)
  float sdRoundedBox(vec2 p, vec2 b, float r) {
    vec2 q = abs(p) - b + r;
    return min(max(q.x, q.y), 0.0) + length(max(q, 0.0)) - r;
  }

  // Перевод локальной координаты внутри элемента в UV-координату фонового WebGL-холста
  vec2 localToScreenUV(vec2 localUV) {
    float sx = (u_rect.x + localUV.x * u_rect.z) / max(u_viewport.x, 1.0);
    // WebGL текстура перевёрнута по Y относительно DOM
    float sy = 1.0 - (u_rect.y + (1.0 - localUV.y) * u_rect.w) / max(u_viewport.y, 1.0);
    return clamp(vec2(sx, sy), vec2(0.002), vec2(0.998));
  }

  // Компактное 13-tap радиальное размытие для плавного матового стекла
  vec3 sampleBlurred(vec2 screenUV, float radiusPx) {
    if (radiusPx < 0.25) {
      return texture2D(u_background, screenUV).rgb;
    }
    vec2 texel = radiusPx / max(u_viewport, vec2(1.0));
    vec3 sum = texture2D(u_background, screenUV).rgb * 0.20;

    // Внутреннее кольцо
    sum += texture2D(u_background, clamp(screenUV + vec2( 0.5,  0.0) * texel, 0.002, 0.998)).rgb * 0.08;
    sum += texture2D(u_background, clamp(screenUV + vec2(-0.5,  0.0) * texel, 0.002, 0.998)).rgb * 0.08;
    sum += texture2D(u_background, clamp(screenUV + vec2( 0.0,  0.5) * texel, 0.002, 0.998)).rgb * 0.08;
    sum += texture2D(u_background, clamp(screenUV + vec2( 0.0, -0.5) * texel, 0.002, 0.998)).rgb * 0.08;

    // Внешнее кольцо (8 направлений)
    float diag = 0.7071;
    sum += texture2D(u_background, clamp(screenUV + vec2( 1.0,  0.0) * texel, 0.002, 0.998)).rgb * 0.06;
    sum += texture2D(u_background, clamp(screenUV + vec2(-1.0,  0.0) * texel, 0.002, 0.998)).rgb * 0.06;
    sum += texture2D(u_background, clamp(screenUV + vec2( 0.0,  1.0) * texel, 0.002, 0.998)).rgb * 0.06;
    sum += texture2D(u_background, clamp(screenUV + vec2( 0.0, -1.0) * texel, 0.002, 0.998)).rgb * 0.06;
    sum += texture2D(u_background, clamp(screenUV + vec2( diag,  diag) * texel, 0.002, 0.998)).rgb * 0.06;
    sum += texture2D(u_background, clamp(screenUV + vec2(-diag,  diag) * texel, 0.002, 0.998)).rgb * 0.06;
    sum += texture2D(u_background, clamp(screenUV + vec2( diag, -diag) * texel, 0.002, 0.998)).rgb * 0.06;
    sum += texture2D(u_background, clamp(screenUV + vec2(-diag, -diag) * texel, 0.002, 0.998)).rgb * 0.06;

    return sum;
  }

  void main() {
    vec2 halfSize = u_resolution * 0.5;
    vec2 pos = (v_uv - 0.5) * u_resolution;
    float radius = min(u_borderRadius, min(halfSize.x, halfSize.y));

    float dist = sdRoundedBox(pos, halfSize, radius);
    // Сглаженная альфа-маска контура
    float alpha = 1.0 - smoothstep(-1.0, 1.0, dist);
    if (alpha <= 0.001) {
      discard;
    }

    // Градиент SDF даёт нормаль, направленную к ближайшей границе стекла
    float eps = 1.5;
    vec2 normal = normalize(vec2(
      sdRoundedBox(pos + vec2(eps, 0.0), halfSize, radius) - sdRoundedBox(pos - vec2(eps, 0.0), halfSize, radius),
      sdRoundedBox(pos + vec2(0.0, eps), halfSize, radius) - sdRoundedBox(pos - vec2(0.0, eps), halfSize, radius)
    ) + 0.0001);

    // Глубина от края внутрь элемента (0 у границы -> 1 в глубине)
    float bevelWidth = max(min(u_resolution.x, u_resolution.y) * 0.28, 22.0);
    float edgeFactor = 1.0 - clamp(-dist / bevelWidth, 0.0, 1.0);
    // Кривая профиля выпуклой линзы (сильнее у самого края)
    float lensCurve = pow(edgeFactor, 2.2);

    // Лёгкая «жидкая» микро-рябь на стекле
    float ripple = sin(v_uv.x * 9.0 + u_time * 1.1) * cos(v_uv.y * 9.0 - u_time * 0.8) * 0.0025;

    // Вектор преломления вдоль нормали края
    vec2 refractOffset = normal * (lensCurve * u_edgeIntensity * u_refraction + ripple);
    vec2 baseScreenUV = localToScreenUV(v_uv);
    vec2 refractedUV = clamp(baseScreenUV - refractOffset, vec2(0.002), vec2(0.998));

    // Хроматическая дисперсия (разделение R/G/B каналов на изогнутых краях)
    vec2 dispVec = normal * (lensCurve * u_dispersion * u_refraction);
    float r = sampleBlurred(clamp(refractedUV - dispVec, 0.002, 0.998), u_blurRadius).r;
    float g = sampleBlurred(refractedUV, u_blurRadius).g;
    float b = sampleBlurred(clamp(refractedUV + dispVec, 0.002, 0.998), u_blurRadius).b;
    vec3 refractedColor = vec3(r, g, b);

    // Лёгкое повышение насыщенности и яркости внутри стекла (эффект Apple Liquid Glass)
    float luma = dot(refractedColor, vec3(0.299, 0.587, 0.114));
    refractedColor = mix(vec3(luma), refractedColor, 1.18);
    refractedColor *= 1.06;

    // Белый полупрозрачный тинт стекла
    vec3 glassTint = vec3(0.94, 0.97, 1.0);
    vec3 color = mix(refractedColor, glassTint, u_tintOpacity);

    // Зеркальный ободок (Fresnel rim lighting) по верхнему-левому и нижнему-правому краям
    float rimMask = smoothstep(0.65, 1.0, edgeFactor);
    vec2 lightDir = normalize(vec2(-0.6, 0.8));
    float directionalRim = max(dot(normal, lightDir), 0.0) * 0.85 + max(dot(normal, -lightDir), 0.0) * 0.35;
    float innerStroke = smoothstep(-2.5, -0.5, dist);
    color += vec3(1.0) * (rimMask * directionalRim * u_rimIntensity * 1.4 + innerStroke * u_rimIntensity * 1.1);

    // Динамический блик от положения курсора
    float mouseDist = distance(v_uv, u_mouse);
    float specular = exp(-mouseDist * mouseDist * 10.0) * (0.12 + u_rimIntensity * 0.35);
    color += vec3(0.95, 0.98, 1.0) * specular;

    gl_FragColor = vec4(color, alpha);
  }
`;

function compileShader(gl: WebGLRenderingContext, type: number, source: string): WebGLShader | null {
  const shader = gl.createShader(type);
  if (!shader) return null;
  gl.shaderSource(shader, source);
  gl.compileShader(shader);
  if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) {
    console.error('[LiquidGlass] Shader compile error:', gl.getShaderInfoLog(shader));
    gl.deleteShader(shader);
    return null;
  }
  return shader;
}

export class LiquidGlassRenderer {
  private gl: WebGLRenderingContext;
  private program: WebGLProgram;
  private texture: WebGLTexture;
  private uniforms: Record<string, WebGLUniformLocation | null> = {};
  private startTime: number = performance.now();

  constructor(canvas: HTMLCanvasElement) {
    const gl = canvas.getContext('webgl', {
      alpha: true,
      premultipliedAlpha: false,
      antialias: true,
    });
    if (!gl) {
      throw new Error('WebGL недоступен для LiquidGlassRenderer');
    }
    this.gl = gl;

    const vs = compileShader(gl, gl.VERTEX_SHADER, VERTEX_SHADER_SOURCE);
    const fs = compileShader(gl, gl.FRAGMENT_SHADER, FRAGMENT_SHADER_SOURCE);
    if (!vs || !fs) {
      throw new Error('Не удалось скомпилировать шейдеры LiquidGlass');
    }

    const program = gl.createProgram();
    if (!program) {
      throw new Error('Не удалось создать WebGLProgram');
    }
    gl.attachShader(program, vs);
    gl.attachShader(program, fs);
    gl.linkProgram(program);

    if (!gl.getProgramParameter(program, gl.LINK_STATUS)) {
      throw new Error(`Ошибка линковки шейдера: ${gl.getProgramInfoLog(program)}`);
    }
    this.program = program;

    // Полноэкранный квад (-1..1)
    const buffer = gl.createBuffer();
    gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
    gl.bufferData(
      gl.ARRAY_BUFFER,
      new Float32Array([-1, -1, 1, -1, -1, 1, -1, 1, 1, -1, 1, 1]),
      gl.STATIC_DRAW
    );

    const posLoc = gl.getAttribLocation(program, 'a_position');
    gl.enableVertexAttribArray(posLoc);
    gl.vertexAttribPointer(posLoc, 2, gl.FLOAT, false, 0, 0);

    // Текстура для живого сэмплирования фонового WebGL-холста
    const texture = gl.createTexture();
    if (!texture) {
      throw new Error('Не удалось создать текстуру');
    }
    this.texture = texture;
    gl.bindTexture(gl.TEXTURE_2D, texture);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
    // Инициализируем 1x1 заглушкой до появления первого кадра фона
    gl.texImage2D(
      gl.TEXTURE_2D,
      0,
      gl.RGBA,
      1,
      1,
      0,
      gl.RGBA,
      gl.UNSIGNED_BYTE,
      new Uint8Array([30, 35, 60, 255])
    );

    const uniformNames = [
      'u_background',
      'u_resolution',
      'u_viewport',
      'u_rect',
      'u_mouse',
      'u_time',
      'u_borderRadius',
      'u_edgeIntensity',
      'u_refraction',
      'u_blurRadius',
      'u_rimIntensity',
      'u_dispersion',
      'u_tintOpacity',
    ];
    for (const name of uniformNames) {
      this.uniforms[name] = gl.getUniformLocation(program, name);
    }
  }

  /**
   * Отрисовывает один кадр «жидкого стекла», используя переданный фоновый canvas.
   */
  render(
    sourceCanvas: HTMLCanvasElement | null,
    rect: DOMRect,
    settings: LiquidGlassSettings,
    mouseUV: { x: number; y: number }
  ) {
    const gl = this.gl;
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    const targetW = Math.max(1, Math.round(rect.width * dpr));
    const targetH = Math.max(1, Math.round(rect.height * dpr));

    if (gl.canvas.width !== targetW || gl.canvas.height !== targetH) {
      gl.canvas.width = targetW;
      gl.canvas.height = targetH;
    }

    gl.viewport(0, 0, targetW, targetH);
    gl.clearColor(0, 0, 0, 0);
    gl.clear(gl.COLOR_BUFFER_BIT);

    gl.useProgram(this.program);

    // Обновляем текстуру живым кадром из ShaderGradient canvas
    if (sourceCanvas && sourceCanvas.width > 0 && sourceCanvas.height > 0) {
      gl.activeTexture(gl.TEXTURE0);
      gl.bindTexture(gl.TEXTURE_2D, this.texture);
      try {
        gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, true);
        gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, sourceCanvas);
      } catch {
        // Игнорируем возможный переходный кадр при ресайзе контекста
      }
    }

    const effectiveRadius =
      settings.shapeType === 'pill' || settings.shapeType === 'circle'
        ? Math.min(rect.width, rect.height) * 0.5
        : settings.borderRadius;

    const elapsed = (performance.now() - this.startTime) * 0.001;

    gl.uniform1i(this.uniforms.u_background, 0);
    gl.uniform2f(this.uniforms.u_resolution, rect.width, rect.height);
    gl.uniform2f(this.uniforms.u_viewport, window.innerWidth, window.innerHeight);
    gl.uniform4f(this.uniforms.u_rect, rect.left, rect.top, rect.width, rect.height);
    gl.uniform2f(this.uniforms.u_mouse, mouseUV.x, mouseUV.y);
    gl.uniform1f(this.uniforms.u_time, elapsed);

    gl.uniform1f(this.uniforms.u_borderRadius, effectiveRadius);
    gl.uniform1f(this.uniforms.u_edgeIntensity, settings.edgeIntensity);
    gl.uniform1f(this.uniforms.u_refraction, settings.refraction);
    gl.uniform1f(this.uniforms.u_blurRadius, settings.blurRadius);
    gl.uniform1f(this.uniforms.u_rimIntensity, settings.rimIntensity);
    gl.uniform1f(this.uniforms.u_dispersion, settings.dispersion);
    gl.uniform1f(this.uniforms.u_tintOpacity, settings.tintOpacity);

    gl.drawArrays(gl.TRIANGLES, 0, 6);
  }

  dispose() {
    this.gl.deleteTexture(this.texture);
    this.gl.deleteProgram(this.program);
  }
}
