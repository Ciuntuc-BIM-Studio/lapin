/**
 * The live view's glow (bloom), the medium and realistic views only (docs/plan-render.md, the live view after S4): what
 * is far brighter than a sunlit white wall spreads a soft halo, as a camera's lens does. Lamps and glowing materials at
 * night (the exposure opened ~9.5 stops: a diffuser of strength 1 is hundreds of times paper white), the sun's disc and
 * its glints on metal; never a sunlit wall or the sky, which only blooming the whole picture would haze (the reason it
 * waited, render3d.ts).
 *
 * Selective by brightness, not by a second drawing of the model: the picture before its tone mapping is linear light, so
 * a threshold in the exposed picture's units (paper white is about 1) picks exactly what a camera would bloom, at the
 * cost of a few small full-screen passes (three's UnrealBloomPass: its blur chain at half size and below, MIT), not of the
 * model drawn again with every material black but the glowing ones. Its bright pass is Lapin's: the exposure applied
 * before the threshold (the composer's picture is the scene's light, the exposure comes in the output pass), a soft knee,
 * and a ceiling so a lamp 700 times paper white does not wash the picture; its sum comes back divided by the exposure.
 */

import * as THREE from 'three';
import { UnrealBloomPass } from 'three/examples/jsm/postprocessing/UnrealBloomPass.js';

/** Where the glow starts, in the exposed picture's linear units (a sunlit white wall is about 0.85 in the realistic view). */
export const GLOW_THRESHOLD = 2.5;
/** The knee: the glow fades in over this much past the threshold. */
export const GLOW_KNEE = 1.5;
/** The most a pixel gives to the glow (exposed units): a bare lamp's 700 does not wash the picture white. */
export const GLOW_CEILING = 12;
/** How strong the halo is, and how wide (UnrealBloomPass's radius, 0–1). */
export const GLOW_STRENGTH = 0.32;
export const GLOW_RADIUS = 0.55;

/**
 * How much of a pixel's light goes to the glow: its brightest channel `peak` (exposed units; in the shader the dimmest
 * of the pixel and four round it, so thin lines and glints stay out) past the threshold, eased in over the knee
 * (quadratic, as engines' soft thresholds are), at most the ceiling; as a share of the pixel (0 below the threshold).
 */
export function glowShare(peak: number, threshold = GLOW_THRESHOLD, knee = GLOW_KNEE, ceiling = GLOW_CEILING): number {
  if (!(peak > threshold)) return 0;
  const over = peak - threshold;
  const eased = over < knee ? (over * over) / (2 * knee) : over - knee / 2;
  return Math.min(eased, ceiling) / peak;
}

const BRIGHT = /* glsl */ `
uniform sampler2D tDiffuse;
uniform float luminosityThreshold;
uniform float exposure;
uniform float knee;
uniform float ceiling;
uniform vec2 texel;
varying vec2 vUv;
float peakAt( vec2 uv ) { vec3 c = texture2D( tDiffuse, uv ).rgb; return max( c.r, max( c.g, c.b ) ); }
void main() {
  vec3 c = texture2D( tDiffuse, vUv ).rgb * exposure;
  // The dimmest of the pixel and four round it, 4 px away across and along: a line or a glint a few pixels thin (an edge
  // drawn white at night, its colour opened with the exposure) does not glow; a lamp, a diffuser, the sun's disc do.
  float peak = exposure * min( min( peakAt( vUv ), min( peakAt( vUv + texel * vec2( 4.0, 0.0 ) ), peakAt( vUv - texel * vec2( 4.0, 0.0 ) ) ) ),
    min( peakAt( vUv + texel * vec2( 0.0, 4.0 ) ), peakAt( vUv - texel * vec2( 0.0, 4.0 ) ) ) );
  float over = max( peak - luminosityThreshold, 0.0 );
  float eased = over < knee ? over * over / ( 2.0 * knee ) : over - 0.5 * knee;
  float share = peak > luminosityThreshold ? min( eased, ceiling ) / max( c.r, max( c.g, max( c.b, 1e-6 ) ) ) : 0.0;
  gl_FragColor = vec4( c * share, 1.0 );
}`;

/**
 * The glow pass: three's bloom with Lapin's bright pass. `exposure` is the renderer's tone-mapping exposure now (set
 * each frame: at night it is hundreds of times the day's); off, the pass costs nothing.
 */
export class GlowPass extends UnrealBloomPass {
  exposure = 1;

  /** `scale`: the size the glow is made at, of the picture's (the view's half, a weak graphics chip's quarter; its blur chain halves again from there). */
  constructor(width: number, height: number, private readonly scale = 1) {
    super(new THREE.Vector2(width, height), GLOW_STRENGTH, GLOW_RADIUS, GLOW_THRESHOLD);
    const u = this.highPassUniforms as Record<string, THREE.IUniform>;
    u.exposure = { value: 1 };
    u.knee = { value: GLOW_KNEE };
    u.ceiling = { value: GLOW_CEILING };
    u.texel = { value: new THREE.Vector2(1 / width, 1 / height) };
    this.materialHighPassFilter.dispose();
    this.materialHighPassFilter = new THREE.ShaderMaterial({
      uniforms: u,
      vertexShader: 'varying vec2 vUv; void main() { vUv = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4( position, 1.0 ); }',
      fragmentShader: BRIGHT,
    });
  }

  override setSize(width: number, height: number): void {
    ((this.highPassUniforms as Record<string, THREE.IUniform>).texel.value as THREE.Vector2).set(1 / Math.max(1, width), 1 / Math.max(1, height));
    super.setSize(Math.max(2, Math.round(width * this.scale)), Math.max(2, Math.round(height * this.scale)));
  }

  override render(renderer: THREE.WebGLRenderer, writeBuffer: THREE.WebGLRenderTarget, readBuffer: THREE.WebGLRenderTarget, delta: number, mask: boolean): void {
    const e = Math.max(1e-6, this.exposure);
    (this.highPassUniforms as Record<string, THREE.IUniform>).exposure.value = e;
    // The halo is made in exposed units and added to the scene's light: back by the exposure.
    this.strength = GLOW_STRENGTH / e;
    super.render(renderer, writeBuffer, readBuffer, delta, mask);
  }
}
