/**
 * The clouds' map (docs/plan-render.md, the sky and landscape after S7): the upper half of the sky baked once into a
 * texture (Lambert's equal-area projection round the zenith, as sky.ts reads it) whenever the cover, its seed or the sun
 * changes, so a frame only looks the clouds up. Each texel: how opaque the clouds are there, how much sunlight comes
 * through them to their side facing the camera (a few steps towards the sun through the layer), how thick they are.
 *
 * The clouds lie on a flat layer above the eye (its distance growing towards the horizon, so they shrink and crowd there),
 * their shapes a domain-warped sum of value noise, its finer octaves let go where a texel covers more than they hold (no
 * flicker on the horizon). Our own shader (MIT); the idea of noise clouds on a sky dome is common to three's own newer Sky.
 */

import * as THREE from 'three';
import { FullScreenQuad } from 'three/examples/jsm/postprocessing/Pass.js';
import type { CloudLook } from './skyScene';
import { createUsableRenderer, release } from './glContext';

/** The map's side, texels: 0.06° round the horizon, finer overhead. */
export const CLOUD_MAP_SIZE = 2048;

const FRAGMENT = /* glsl */`
  uniform float cover;
  uniform float scale;
  uniform float sharp;
  uniform float thick;
  uniform vec2 offset;
  uniform vec3 sun;
  varying vec2 vUv;

  float hash( vec2 p ) { p = fract( p * vec2( 123.34, 456.21 ) ); p += dot( p, p + 45.32 ); return fract( p.x * p.y ); }
  float noise( vec2 p ) {
    vec2 i = floor( p ), f = fract( p );
    vec2 u = f * f * ( 3.0 - 2.0 * f );
    return mix( mix( hash( i ), hash( i + vec2( 1.0, 0.0 ) ), u.x ), mix( hash( i + vec2( 0.0, 1.0 ) ), hash( i + vec2( 1.0, 1.0 ) ), u.x ), u.y );
  }
  // A sum of octaves, each let go (to its mean) where a texel spans more than half its wave.
  float fbm( vec2 p, float fw, int octaves ) {
    float s = 0.0, a = 0.5, f = 1.0;
    for ( int i = 0; i < 7; i ++ ) {
      if ( i >= octaves ) break;
      float keep = 1.0 - smoothstep( 0.25, 0.6, f * fw );
      s += a * mix( 0.5, noise( p * f ), keep );
      f *= 2.03; a *= 0.5; p += vec2( 17.13, 9.71 );
    }
    return s / ( 1.0 - pow( 0.5, float( octaves ) ) );
  }

  void main() {
    // The direction this texel stands for (the inverse of sky.ts's projection); outside the half sphere nothing.
    vec2 q = ( vUv - 0.5 ) * 2.8284271;
    float r2 = dot( q, q );
    if ( r2 > 2.0 ) { gl_FragColor = vec4( 0.0 ); return; }
    vec3 d = vec3( q * sqrt( max( 0.0, 1.0 - r2 / 4.0 ) ), 1.0 - r2 / 2.0 );
    // On the cloud layer (its height 1), a little lifted at the horizon so the clouds there stay a band, not a line.
    vec2 c = d.xy / ( d.z + 0.1 ) * scale + offset;
    float fw = length( fwidth( c ) );
    vec2 warp = vec2( fbm( c * 0.45 + 3.1, fw * 0.45, 5 ), fbm( c * 0.45 + 7.7, fw * 0.45, 5 ) ) - 0.5;
    vec2 p = c + warp * 1.1;
    float n = fbm( p, fw, 7 );
    float t = 0.67 - 0.45 * cover;
    float soft = mix( 0.03, 0.2, 1.0 - sharp );
    float dens = clamp( ( n - t ) / soft, 0.0, 1.0 );
    float alpha = 1.0 - exp( - 3.5 * dens );
    // Overcast: the layer closed, its thinner parts still a little lighter.
    alpha = max( alpha, smoothstep( 0.85, 1.0, cover ) * ( 0.93 + 0.07 * smoothstep( 0.3, 0.6, n ) ) );
    float thickness = clamp( ( n - t ) / 0.3, 0.0, 1.0 ) * thick;
    // Sunlight through the layer: a few steps towards the sun, their density summed.
    vec2 toSun = normalize( sun.xy + vec2( 1e-5 ) ) * min( 0.5, 0.05 / max( sun.z, 0.08 ) ) * scale;
    float shadow = 0.0;
    for ( int k = 1; k <= 4; k ++ ) {
      float m = fbm( p + toSun * float( k ), fw, 5 );
      shadow += clamp( ( m - t ) / ( soft + 0.1 ), 0.0, 1.0 );
    }
    float light = exp( - shadow * ( 0.12 + 0.3 * thick ) ) * ( 1.0 - 0.3 * thickness );
    gl_FragColor = vec4( alpha, light, thickness, 1.0 );
  }`;

export class CloudBaker {
  readonly target = new THREE.WebGLRenderTarget(CLOUD_MAP_SIZE, CLOUD_MAP_SIZE, {
    type: THREE.UnsignedByteType, minFilter: THREE.LinearFilter, magFilter: THREE.LinearFilter, generateMipmaps: false, depthBuffer: false,
  });
  private quad = new FullScreenQuad(new THREE.ShaderMaterial({
    uniforms: {
      cover: { value: 0 }, scale: { value: 1 }, sharp: { value: 1 }, thick: { value: 0 },
      offset: { value: new THREE.Vector2() }, sun: { value: new THREE.Vector3(0, 0, 1) },
    },
    vertexShader: 'varying vec2 vUv; void main() { vUv = uv; gl_Position = vec4( position.xy, 0.0, 1.0 ); }',
    fragmentShader: FRAGMENT,
    depthTest: false, depthWrite: false,
  }));
  /** What the map was last baked for. */
  key = '';
  /** The clouds' opacity where the sun is, read back after a bake (its disc and its light behind them). */
  atSun = 0;
  /** How long the last bake took, ms (the GPU waited for by the read back). */
  lastMs = 0;

  constructor() { this.target.texture.colorSpace = THREE.NoColorSpace; }

  /** The map for a cover, a seed and a sun (towards it, z up); made again only when one of them changed. Returns whether it baked. */
  bake(renderer: THREE.WebGLRenderer, look: CloudLook, seed: number, sun: THREE.Vector3): boolean {
    const key = `${look.cover}|${look.scale}|${look.sharpness}|${look.thickness}|${seed}|${sun.x.toFixed(3)},${sun.y.toFixed(3)},${sun.z.toFixed(3)}`;
    if (key === this.key) return false;
    this.key = key;
    const t0 = performance.now();
    const u = (this.quad.material as THREE.ShaderMaterial).uniforms;
    u.cover.value = look.cover; u.scale.value = look.scale; u.sharp.value = look.sharpness; u.thick.value = look.thickness;
    // A seed moves the layer far along (another part of the same noise).
    u.offset.value.set(((seed * 37.17) % 997) + 11.3, ((seed * 53.71) % 991) + 5.9);
    u.sun.value.copy(sun).normalize();
    const keep = renderer.getRenderTarget();
    const planes = renderer.clippingPlanes;
    renderer.clippingPlanes = [];
    renderer.setRenderTarget(this.target);
    this.quad.render(renderer);
    // Where the sun is (its texel by sky.ts's projection), read back: what the sun's disc and light have behind them.
    const s = u.sun.value as THREE.Vector3;
    const k = Math.sqrt(2 / (1 + Math.max(0, s.z)));
    const px = new Uint8Array(4);
    const x = Math.min(CLOUD_MAP_SIZE - 1, Math.max(0, Math.floor((s.x * k * 0.35355339 + 0.5) * CLOUD_MAP_SIZE)));
    const y = Math.min(CLOUD_MAP_SIZE - 1, Math.max(0, Math.floor((s.y * k * 0.35355339 + 0.5) * CLOUD_MAP_SIZE)));
    renderer.readRenderTargetPixels(this.target, x, y, 1, 1, px);
    this.atSun = s.z > -0.01 ? px[0] / 255 : 0;
    renderer.setRenderTarget(keep);
    renderer.clippingPlanes = planes;
    this.lastMs = performance.now() - t0;
    return true;
  }

  dispose(): void {
    this.target.dispose();
    this.quad.dispose();
    (this.quad.material as THREE.Material).dispose();
  }
}

/** The bake timed on a renderer of its own (the guide's scene measures it): ms per bake, `n` bakes of other seeds. */
export function timeBakes(look: CloudLook, n = 5): number[] {
  // No graphics context (lost, or too many live): nothing to time, rather than a thrown error.
  const made = createUsableRenderer(() => new THREE.WebGLRenderer());
  if (!made.ok) return [];
  const renderer = made.renderer;
  const baker = new CloudBaker();
  const out: number[] = [];
  try {
    for (let i = 0; i < n; i++) { baker.bake(renderer, look, i + 1, new THREE.Vector3(0.3, -0.5, 0.6)); out.push(+baker.lastMs.toFixed(1)); }
  } finally { baker.dispose(); release(renderer); }
  return out;
}
