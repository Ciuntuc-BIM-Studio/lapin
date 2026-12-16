/**
 * The sun's cascaded shadows (GitHub issue #15, decision 1450; docs/plan-visualisation.md, stage 1, left by decision 310):
 * the medium and realistic views draw the sun's shadows in two maps, a sharp one round what the camera looks at (as the
 * single map always was: at least 30 m, 1.6 times the eye's distance) and a coarser one round it over the rest of the
 * model, so a large site's far buildings cast their shadows too instead of none.
 *
 * Built on three's own sun light (examples/jsm/lights/SunLight.js, MIT, r187): the renderer already gives every
 * material its cascades (one shadow atlas, a matrix and a vec4 per cascade), so no material's shader is set up one by
 * one, the reason CSM waited (decision 310). Two things are Lapin's:
 *  - the cascades are nested squares round the place looked at (`sunCascadeFit`), not slices of the view's frustum, so
 *    turning round the model keeps them where they are and the shadows are not drawn again (Lapin draws them again only
 *    when something changed, docs/plan-performance.md S1.6); three's slices move with every turn of the camera;
 *  - a fragment takes the sharpest cascade it lies in, fading into the coarser one near its edge (`getSunShadow`, put into
 *    three's shadow chunk once, `patchSunShadowChunk`): each cascade's vec4 is its tile in the atlas, not view depths.
 *
 * A weak graphics chip, or a three whose chunk no longer reads as expected, keeps the single map (`cascadeMode`).
 */

import * as THREE from 'three';
import { SunLight } from 'three/examples/jsm/lights/SunLight.js';
import { SunLightShadow } from 'three/examples/jsm/lights/SunLightShadow.js';

/** What the viewer chose for the sun's shadows (View → Display quality), kept on this computer. */
export type SunShadows = 'auto' | 'single' | 'cascades' | 'sharp';
export const SUN_SHADOWS: readonly SunShadows[] = ['auto', 'single', 'cascades', 'sharp'];

/** How the cascades are drawn: each map's size (px a side; the atlas is two of them side by side) and how far the coarse one reaches, in sharp ones. */
export interface CascadeMode { mapSize: number; reach: number }

/** The sharp cascade's reach: at least this much (m), and this many times the eye's distance from what it looks at. */
export const NEAR_MIN = 30;
export const NEAR_FACTOR = 1.6;
/** How much of a tile's half-width (from its edge in) a cascade fades over into the coarser one. */
export const CASCADE_FADE = 0.08;

/**
 * The cascades a choice gives, or null for the single map: the drawing and the diagram keep it (cascades are for the
 * medium and realistic views), so does a weak graphics chip unless the viewer asked for them, and so does every view
 * when three's chunk could not be patched.
 */
export function cascadeMode(choice: SunShadows, profile: string, weak: boolean, supported = chunkPatched): CascadeMode | null {
  if (!supported || choice === 'single') return null;
  if (profile !== 'medium' && profile !== 'realistic') return null;
  if (choice === 'auto' && weak) return null;
  if (choice === 'sharp') return { mapSize: 3072, reach: 12 };
  return { mapSize: 2048, reach: 8 };
}

/** One cascade: a square round `centre`, `radius` metres from its middle to an edge (and as deep each way along the sun). */
export interface Cascade { centre: THREE.Vector3; radius: number }

/** A cascade nothing falls in: a speck far under the model, its shadow camera drawing nothing. */
export const UNUSED: Readonly<Cascade> = Object.freeze({ centre: new THREE.Vector3(0, 0, -1e7), radius: 1e-3 });

/**
 * The two cascades for a model's box and a camera: the sharp one where the single map always was (the model's middle
 * when it is smaller than the reach, else the point looked at, held in the model's box), the coarse one `reach` times as
 * big round the same place, or the whole model when that is less. A model the sharp one holds whole needs no second.
 */
export function sunCascadeFit(box: THREE.Box3, target: THREE.Vector3, eyeDistance: number, reach: number): [Cascade, Cascade] {
  const whole = box.getBoundingSphere(new THREE.Sphere());
  const near = Math.max(NEAR_MIN, eyeDistance * NEAR_FACTOR);
  const sharpCentre = whole.radius <= near ? whole.center.clone() : box.clampPoint(target, new THREE.Vector3());
  const sharp = { centre: sharpCentre, radius: Math.max(Math.min(whole.radius, near), 5) };
  if (whole.radius <= sharp.radius * 1.05) return [sharp, { centre: UNUSED.centre.clone(), radius: UNUSED.radius }];
  const far = Math.max(Math.min(whole.radius, sharp.radius * reach), sharp.radius * 1.5);
  const coarseCentre = whole.radius <= far ? whole.center.clone() : sharpCentre.clone();
  return [sharp, { centre: coarseCentre, radius: far }];
}

/** A fit as text, to tell when it changed (the shadows are then drawn again). */
export const cascadeKey = (cs: readonly Cascade[], dir: readonly number[]): string =>
  `${cs.map((c) => `${c.centre.x.toFixed(1)},${c.centre.y.toFixed(1)},${c.centre.z.toFixed(1)},${c.radius.toFixed(1)}`).join(';')};${dir.join(',')}`;

/** The fitted key of the shadows drawn now (`c<map size>;` and cascadeKey), made by the view for a map size and a sun. */
export const fitKey = (mapSize: number, cs: readonly Cascade[], dir: readonly number[]): string => `c${mapSize};${cascadeKey(cs, dir)}`;

/**
 * Whether a new fit differs from the one drawn (`fitted`, fitKey's) only by where the camera looks: the same map size and sun.
 * Such a refit waits while the camera moves (orbiting, step 4); another sun or size is drawn at once.
 */
export const cameraOnlyRefit = (fitted: string, mapSize: number, dir: readonly number[]): boolean =>
  fitted.startsWith(`c${mapSize};`) && fitted.endsWith(`;${dir.join(',')}`);

const CASCADES = 2; // three's chunk: SUN_LIGHT_CASCADES
const _dir = new THREE.Vector3();
const _up = new THREE.Vector3();
const _right = new THREE.Vector3();
const _upAxis = new THREE.Vector3();
const _centre = new THREE.Vector3();

/** three's sun shadow with private parts this class fills (r187's SunLightShadow). */
interface SunShadowParts {
  _cameras: THREE.OrthographicCamera[];
  _matrices: THREE.Matrix4[];
  _frustums: THREE.Frustum[];
  _viewports: THREE.Vector4[];
  _cascadeData: THREE.Vector4[];
  _updateMatrix(camera: THREE.Camera, matrix: THREE.Matrix4, frustum: THREE.Frustum, viewport: THREE.Vector4): void;
}

/**
 * The sun's shadow in nested cascades (see the file): `cascades` set by the view, finest first. Its matrices depend on
 * them and on the sun only, never on the camera drawing the view, so a reflection probe's capture or a turn of the camera
 * leaves them as they were drawn.
 */
export class NestedSunShadow extends SunLightShadow {
  cascades: Cascade[] = [{ centre: new THREE.Vector3(), radius: 10 }, { ...UNUSED, centre: UNUSED.centre.clone() }];

  override updateMatrices(light: THREE.Light): void {
    const self = this as unknown as SunShadowParts;
    const insetX = Math.min(0.25, (Math.ceil(this.radius) + 1) / this.mapSize.x);
    const insetY = Math.min(0.25, (Math.ceil(this.radius) + 1) / this.mapSize.y);
    // Towards the sun (the light shines from its position to the origin); the cameras look the other way.
    _dir.setFromMatrixPosition(light.matrixWorld).normalize();
    if (_dir.lengthSq() === 0) _dir.set(0, 0, 1);
    _up.set(0, 0, 1);
    if (Math.abs(_up.dot(_dir)) > 0.99) _up.set(0, 1, 0);
    _right.crossVectors(_up, _dir).normalize();
    _upAxis.crossVectors(_dir, _right).normalize();
    for (let i = 0; i < CASCADES; i++) {
      const vp = self._viewports[i];
      vp.set(i + insetX, insetY, 1 - 2 * insetX, 1 - 2 * insetY);
      const { centre, radius } = this.cascades[i] ?? UNUSED;
      // Snapped to the map's texels across the sun, so the shadows' edges do not crawl as the place looked at moves.
      const texel = (2 * radius) / Math.max(1, this.mapSize.x * (1 - 2 * insetX));
      const a = Math.round(centre.dot(_right) / texel) * texel;
      const b = Math.round(centre.dot(_upAxis) / texel) * texel;
      const c = centre.dot(_dir);
      _centre.copy(_right).multiplyScalar(a).addScaledVector(_upAxis, b).addScaledVector(_dir, c);
      const cam = self._cameras[i];
      cam.position.copy(_centre).addScaledVector(_dir, radius * 2);
      cam.up.copy(_upAxis);
      cam.lookAt(_centre);
      cam.left = -radius; cam.right = radius; cam.top = radius; cam.bottom = -radius;
      cam.near = Math.min(0.1, radius * 0.01); cam.far = radius * 4;
      cam.coordinateSystem = this.camera.coordinateSystem;
      (cam as unknown as { _reversedDepth: boolean })._reversedDepth = (this.camera as unknown as { reversedDepth: boolean }).reversedDepth;
      cam.updateProjectionMatrix();
      cam.updateMatrixWorld();
      self._updateMatrix(cam, self._matrices[i], self._frustums[i], vp);
      // The tile in the atlas (0–1 both ways; the atlas is two maps wide): what the shader tests a fragment against.
      self._cascadeData[i].set(vp.x / CASCADES, vp.y, (vp.x + vp.z) / CASCADES, vp.y + vp.w);
    }
  }
}

/** The sun light that draws the cascades, its shadow nested (the view keeps its own DirectionalLight for everything else). */
export function cascadedSun(): SunLight {
  const light = new SunLight(0xffffff, 0);
  light.shadow = new NestedSunShadow();
  light.name = 'sun-cascades';
  light.visible = false;
  return light;
}

/** The sharpest cascade a fragment lies in, faded into the coarser one at its edge (replaces three's choice by view depth). */
export const NESTED_SUN_SHADOW = /* glsl */ `float getSunShadow(
			#if defined( SHADOWMAP_TYPE_PCF )
				sampler2DShadow shadowMap,
			#else
				sampler2D shadowMap,
			#endif
			SunLightShadow sunLightShadow,
			int shadowIndex
		) {

			// Lapin (sunCascades.ts): nested cascades, each vec4 its tile in the atlas; the sharpest one a fragment is in wins.
			// The normal offset grows with each cascade's texels (its matrix's scale against the sharp one's), or a coarse
			// cascade's faces shadow themselves (acne).
			int cascadeOffset = shadowIndex * SUN_LIGHT_CASCADES;
			mat4 sharp = sunShadowMatrix[ cascadeOffset ];
			float sharpScale = length( vec3( sharp[ 0 ][ 0 ], sharp[ 1 ][ 0 ], sharp[ 2 ][ 0 ] ) );
			float shadow = 1.0;

			for ( int i = SUN_LIGHT_CASCADES - 1; i >= 0; i -- ) {

				vec4 tile = sunShadowCascade[ cascadeOffset + i ];
				mat4 m = sunShadowMatrix[ cascadeOffset + i ];
				float texels = sharpScale / max( length( vec3( m[ 0 ][ 0 ], m[ 1 ][ 0 ], m[ 2 ][ 0 ] ) ), 1e-12 );
				vec4 shadowWorldPosition = vec4( vSunShadowWorldPosition.xyz + vSunShadowWorldNormal * sunLightShadow.shadowNormalBias * min( texels, 64.0 ), 1.0 );
				vec4 coord = m * shadowWorldPosition;
				vec2 size = max( tile.zw - tile.xy, vec2( 1e-6 ) );
				vec2 edge = min( coord.xy - tile.xy, tile.zw - coord.xy ) / size;
				float inside = min( edge.x, edge.y );

				if ( inside > 0.0 && coord.z >= 0.0 && coord.z <= 1.0 ) {

					float cascadeShadow = getShadow( shadowMap, sunLightShadow.shadowMapSize, sunLightShadow.shadowIntensity, sunLightShadow.shadowBias, sunLightShadow.shadowRadius, coord );
					shadow = mix( shadow, cascadeShadow, smoothstep( 0.0, ${CASCADE_FADE.toFixed(3)}, inside ) );

				}

			}

			return shadow;

		}`;

/**
 * Three's shadow chunk with Lapin's getSunShadow: the text from `float getSunShadow(` to the brace closing it (after its
 * `return shadow;`) replaced, only when it reads as r187's does (its cascades by view depth); else null and the view keeps the single map.
 */
export function patchedChunk(source: string): string | null {
  const start = source.indexOf('float getSunShadow(');
  if (start < 0) return null;
  const ret = source.indexOf('return shadow;', start);
  const close = ret < 0 ? -1 : source.indexOf('}', ret);
  if (close < 0) return null;
  const end = close + 1;
  const old = source.slice(start, end);
  if (!old.includes('sunShadowCascade') || !old.includes('sunShadowMatrix') || !old.includes('getShadow(')) return null;
  if (!/#define SUN_LIGHT_CASCADES 2\b/.test(source)) return null;
  return source.slice(0, start) + NESTED_SUN_SHADOW + source.slice(end);
}

function patchSunShadowChunk(): boolean {
  const chunk = THREE.ShaderChunk as unknown as Record<string, string>;
  const source = chunk.shadowmap_pars_fragment;
  if (typeof source !== 'string') return false;
  if (source.includes('Lapin (sunCascades.ts)')) return true;
  const next = patchedChunk(source);
  if (!next) return false;
  chunk.shadowmap_pars_fragment = next;
  return true;
}

/** Whether three's chunk took Lapin's cascades (patched once, when this file loads, before any shader is compiled). */
export const chunkPatched = patchSunShadowChunk();
