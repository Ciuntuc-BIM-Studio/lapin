/**
 * How the 3D view renders (docs/plan-visualisation.md, stage 1): as a drawing
 * (the sheet's palette and flat light, as Lapin always drew), medium (the
 * sun's shadows, ambient occlusion, light from the sky) or realistic (the sky
 * behind the model on a ground, tone mapping, glass that lets light
 * through). The viewer's choice, kept on this computer, not in the project:
 * a slower machine draws a colleague's project as well as it can.
 *
 * The passes are three's own (examples/jsm, MIT): GTAOPass, UnrealBloomPass (glow.ts) and its r182 Sky
 * (sky.ts); no other dependency. BimGo's numbers set them where they apply (an
 * occlusion radius of about 0.6 m, shadow maps by quality). The glow blooms only
 * what is far brighter than a sunlit wall (glow.ts): lamps and glowing materials
 * at night, the sun's disc and its glints; never the sky or a sunlit wall.
 */

import * as THREE from 'three';
import { create } from 'zustand';
import { EffectComposer } from 'three/examples/jsm/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/examples/jsm/postprocessing/RenderPass.js';
import { GTAOPass } from 'three/examples/jsm/postprocessing/GTAOPass.js';
import { OutputPass } from 'three/examples/jsm/postprocessing/OutputPass.js';
import { ShaderPass } from 'three/examples/jsm/postprocessing/ShaderPass.js';
import { Sky } from './sky';
import { whiteBalanceGains } from './lights3d';
import { GlowPass } from './glow';
import { SkyLayers } from './skyLayers';
import { DEFAULT_SKY, type SkySettings } from './skyScene';
import { SUN_SHADOWS, type SunShadows } from './sunCascades';

export type RenderProfile = 'drawing' | 'medium' | 'realistic' | 'diagram';
export const PROFILES: readonly RenderProfile[] = ['drawing', 'medium', 'realistic', 'diagram'];

const KEY = 'lapin.render3d';

function stored(): RenderProfile {
  try {
    const v = localStorage.getItem(KEY);
    return PROFILES.includes(v as RenderProfile) ? (v as RenderProfile) : 'drawing';
  } catch { return 'drawing'; }
}

export const useRenderProfile = create<{ profile: RenderProfile }>(() => ({ profile: stored() }));

export function setRenderProfile(profile: RenderProfile): void {
  useRenderProfile.setState({ profile });
  try { localStorage.setItem(KEY, profile); } catch { /* a private window keeps it for the session */ }
}

/** What a profile draws. */
export interface ProfileSpec {
  /** The sun always shines (the project's sun now, when no sun study says otherwise). */
  sun: boolean;
  /** The sun's shadow map (px a side). */
  shadowMap: number;
  ao: boolean;
  /** The sky behind the model (perspective views). */
  sky: boolean;
  /** The sky's light on every face (image-based), and how strong. */
  skyLight: number;
  /** A ground under the model where it has no terrain, the grid put away. */
  ground: boolean;
  /** Glass lets light through (transmission) instead of only showing what is behind it. */
  glass: boolean;
  toneMapping: THREE.ToneMapping;
  exposure: number;
  /** The diagram display (viewport/diagram.ts): soft shadows and occlusion on a light background, no lamps, no night, no tracing. */
  diagram?: boolean;
}

export const SPECS: Record<RenderProfile, ProfileSpec> = {
  drawing: { sun: false, shadowMap: 2048, ao: false, sky: false, skyLight: 0, ground: false, glass: false, toneMapping: THREE.NoToneMapping, exposure: 1 },
  medium: { sun: true, shadowMap: 2048, ao: true, sky: false, skyLight: 0.55, ground: false, glass: false, toneMapping: THREE.NeutralToneMapping, exposure: 1 },
  diagram: { sun: true, shadowMap: 2048, ao: true, sky: false, skyLight: 0, ground: false, glass: false, toneMapping: THREE.NeutralToneMapping, exposure: 1, diagram: true },
  realistic: { sun: true, shadowMap: 4096, ao: true, sky: true, skyLight: 0.5, ground: true, glass: true, toneMapping: THREE.AgXToneMapping, exposure: 0.85 },
};

/**
 * The camera's look in the medium and realistic views (docs/plan-render.md, S2), kept on this computer as the profile is:
 * an exposure compensation (EV stops over the automatic exposure, which opens up after sunset) and a white balance
 * (automatic: daylight by day, 4000 K by night, so warm lamps stay warm without turning orange; or a temperature).
 */
export interface CameraLook { ev: number; wb: 'auto' | number }
const LOOK_KEY = 'lapin.render3d.look';

function storedLook(): CameraLook {
  try {
    const v = JSON.parse(localStorage.getItem(LOOK_KEY) ?? 'null') as Partial<CameraLook> | null;
    const ev = typeof v?.ev === 'number' && Number.isFinite(v.ev) ? Math.max(-4, Math.min(4, v.ev)) : 0;
    const wb = typeof v?.wb === 'number' && v.wb >= 2000 && v.wb <= 12000 ? v.wb : 'auto';
    return { ev, wb };
  } catch { return { ev: 0, wb: 'auto' }; }
}

export const useCameraLook = create<CameraLook>(() => storedLook());

export function setCameraLook(patch: Partial<CameraLook>): void {
  useCameraLook.setState(patch);
  try { localStorage.setItem(LOOK_KEY, JSON.stringify(useCameraLook.getState())); } catch { /* kept for the session */ }
}

/**
 * The live view's light beyond the lamps themselves (docs/plan-render.md, the live view after S4), kept on this computer:
 * the glow round what is far brighter than a sunlit wall (glow.ts), and the light bouncing in the rooms (roomLight.ts):
 * off, the lamps' only (a project without lamps looks as before; the default), or everything's (the sun, the sky and the
 * lamps: a room is lit by its windows, darker away from them, instead of as much as the sky outside).
 */
export type Bounce = 'off' | 'lamps' | 'all';

/** Whether the view draws the detailed vegetation: the realistic profile, when the viewer keeps it (View → Display quality). */
export const detailedVegetation = (profile: RenderProfile, live: { vegetation: boolean }): boolean => profile === 'realistic' && live.vegetation;
/**
 * `vegetation`: the realistic view draws trees and plants detailed (vegetation.ts: trunks, limbs, cards of leaves and
 * needles, blades of grass) instead of their coloured bodies; on by default, off for a weak graphics card.
 * `shadows`: the sun's shadows in the medium and realistic views (sunCascades.ts): automatic (cascades, the single map
 * on a weak graphics chip), the single map, cascades, or sharper cascades.
 */
export interface LiveLight { glow: boolean; bounce: Bounce; vegetation: boolean; shadows: SunShadows }
export const LIVE_DEFAULT: LiveLight = { glow: true, bounce: 'lamps', vegetation: true, shadows: 'auto' };
const LIVE_KEY = 'lapin.render3d.live';

/** The live light's settings as kept, each checked (a bad or old value falls back to its default). */
export function readLiveLight(raw: unknown): LiveLight {
  const v = (raw && typeof raw === 'object' ? raw : {}) as Partial<LiveLight>;
  return {
    glow: typeof v.glow === 'boolean' ? v.glow : LIVE_DEFAULT.glow,
    bounce: v.bounce === 'off' || v.bounce === 'lamps' || v.bounce === 'all' ? v.bounce : LIVE_DEFAULT.bounce,
    vegetation: typeof v.vegetation === 'boolean' ? v.vegetation : LIVE_DEFAULT.vegetation,
    shadows: SUN_SHADOWS.includes(v.shadows as SunShadows) ? (v.shadows as SunShadows) : LIVE_DEFAULT.shadows,
  };
}

function storedLive(): LiveLight {
  try { return readLiveLight(JSON.parse(localStorage.getItem(LIVE_KEY) ?? 'null')); } catch { return { ...LIVE_DEFAULT }; }
}

export const useLiveLight = create<LiveLight>(() => storedLive());

export function setLiveLight(patch: Partial<LiveLight>): void {
  useLiveLight.setState(readLiveLight({ ...useLiveLight.getState(), ...patch }));
  try { localStorage.setItem(LIVE_KEY, JSON.stringify(useLiveLight.getState())); } catch { /* kept for the session */ }
}

/** How far into the night the sun's height (degrees) is: 0 by day (2° up and higher), 1 from nautical dusk (−10°) on, smooth between. */
export function nightOf(altitude: number | null): number {
  if (altitude == null || !Number.isFinite(altitude)) return 0;
  const t = Math.min(1, Math.max(0, (2 - altitude) / 12));
  return t * t * (3 - 2 * t);
}

/**
 * How much of the day's sky light is left at a night (0 day, 1 night) under its exposure's gain: all of it by day, at night a
 * moonless glow (its own radiance falls, the opened exposure brings it up). The sky's light takes it, and so does what stands
 * for the surroundings outside the rooms (the soft room glossy faces reflect, probes3d.ts): at full strength it would glow.
 */
export const skyLightShare = (night: number, gain: number): number => (1 - night) + (night * 0.15) / gain;

/** The automatic exposure's gain over the day's: 1 by day, NIGHT_GAIN at night (about nine and a half stops, a room under lamps instead of the sun), in stops between. */
export const NIGHT_GAIN = 768;
export const exposureGain = (night: number): number => Math.pow(NIGHT_GAIN, Math.min(1, Math.max(0, night)));

/** The white balance's temperature: the user's, else daylight by day and 4000 K at night. */
export function whiteBalanceKelvin(wb: CameraLook['wb'], night: number): number {
  if (typeof wb === 'number') return wb;
  return 6504 + (4000 - 6504) * Math.min(1, Math.max(0, night));
}

/** The sun's light by its height (degrees): warm and low at sunrise and sunset, white at noon (BimGo's two ends). */
export function sunColour(altitude: number, out = new THREE.Color()): THREE.Color {
  const t = THREE.MathUtils.smoothstep(altitude, 2, 30);
  return out.setRGB(1, 0.62 + (0.97 - 0.62) * t, 0.36 + (0.92 - 0.36) * t, THREE.SRGBColorSpace);
}

/** The occlusion's reach in the model (BimGo's 0.6 m) and how far it spreads on screen at most, in device pixels. */
export const AO_RADIUS = 0.6;
export const AO_MAX_PX = 96;

/**
 * The occlusion's reach for a camera (forum topic 162): 0.6 m, but never more than AO_MAX_PX device pixels on screen at
 * the distance looked at. The pass samples its depth within that reach round every pixel: zoomed in close, 0.6 m covered
 * the whole screen and every sample missed the GPU's texture cache, so a frame took several times as long as at a
 * building's width (a slower graphics chip could barely turn the view). `pxPerMetre` is the screen's device pixels a
 * metre covers there.
 */
export function aoRadius(pxPerMetre: number): number {
  if (!Number.isFinite(pxPerMetre) || pxPerMetre <= 0) return AO_RADIUS;
  return Math.min(AO_RADIUS, AO_MAX_PX / pxPerMetre);
}

/** The device pixels a metre covers at `distance` from a perspective camera (fov in degrees) or in an orthographic one (`metresHigh`). */
export function devicePxPerMetre(heightPx: number, view: { fovDeg: number; distance: number } | { metresHigh: number }): number {
  if ('metresHigh' in view) return heightPx / Math.max(view.metresHigh, 1e-9);
  return heightPx / (2 * Math.max(view.distance, 1e-6) * Math.tan((view.fovDeg * Math.PI) / 360));
}

/**
 * The occlusion pass, made blind to what is seen through (glass, faded phases): it would darken what is behind
 * them. GTAOPass hides lines and points from its depth and normals by a method three renamed between releases
 * (overrideVisibility, then _overrideVisibility); whichever it has is replaced by `hideFromOcclusion`.
 */
function occlusion(scene: THREE.Scene, camera: THREE.Camera, w: number, h: number): GTAOPass {
  const pass = new GTAOPass(scene, camera, w, h);
  const p = pass as unknown as Record<string, unknown> & { _visibilityCache: THREE.Object3D[] };
  const name = typeof p._overrideVisibility === 'function' ? '_overrideVisibility' : 'overrideVisibility';
  const back = typeof p._restoreVisibility === 'function' ? '_restoreVisibility' : 'restoreVisibility';
  const restore = (p[back] as () => void).bind(pass);
  const ordered: Ordered = [];
  p[name] = () => hideFromOcclusion(scene, p._visibilityCache, ordered);
  p[back] = () => { restore(); restoreOrder(ordered); };
  return pass;
}

/** The groups of instanced draws given a later order for the occlusion's normals, with the order each had. */
export type Ordered = [THREE.Object3D, number][];

/**
 * The order the occlusion's normals draw the instanced draws in: after everything else (orbiting, step 4). The pass draws the
 * scene with one material in place of each object's, and three sorts what it draws by the objects' own materials: instanced
 * and plain draws came one after the other, and at each change three looked that one material's program up again (an
 * instanced and a plain one) and switched to it, hundreds of times a frame on the stress tower. A group of instances
 * (`userData.instances`, mergedInstances.ts) sorts its draws by its own render order first (three's group order), so given a
 * later one for this pass only, the plain draws come first and the instanced ones after: two programs, one change.
 */
export const INSTANCED_AO_ORDER = 1;

/** The groups' orders as they were before the occlusion's normals. */
export function restoreOrder(ordered: Ordered): void {
  for (const [o, order] of ordered) o.renderOrder = order;
  ordered.length = 0;
}

/**
 * What the occlusion's normals and depth leave out, hidden (and put in `hidden`, which the pass shows again): lines, points,
 * see-through meshes and alpha-cut foliage (`userData.noAo`: the pass's own material would draw its cards as squares).
 * Only what is drawn is looked at: a hidden object's subtree is passed by. three's own and the wrapper before it went over the
 * whole scene, twice a frame: a tower of 16,000 elements and 60,000 meshes and line sets spent 27 ms of every frame there in
 * the Diagram, Medium and Realistic displays (forum topic 391), though the merged elements are hidden for the frame
 * (MergedLayer.begin) and only their batches are drawn. `ordered`: the groups of instanced draws met on the way are given
 * INSTANCED_AO_ORDER (their orders before kept there, put back by restoreOrder).
 */
export function hideFromOcclusion(scene: THREE.Object3D, hidden: THREE.Object3D[], ordered?: Ordered): void {
  const through = (x: THREE.Material) => x.transparent || ((x as THREE.MeshPhysicalMaterial).transmission ?? 0) > 0;
  const stack: THREE.Object3D[] = [scene];
  while (stack.length) {
    const o = stack.pop()!;
    if (!o.visible) continue;
    const x = o as THREE.Object3D & { isPoints?: boolean; isLine?: boolean; isLine2?: boolean; isMesh?: boolean; material?: THREE.Material | THREE.Material[] };
    if (x.isPoints || x.isLine || x.isLine2) { o.visible = false; hidden.push(o); continue; }
    if (x.isMesh && x.material) {
      const m = x.material;
      if (o.userData.noAo || (Array.isArray(m) ? m.every(through) : through(m))) { o.visible = false; hidden.push(o); continue; }
    }
    // A group of instanced draws: drawn after the plain ones (INSTANCED_AO_ORDER).
    if (ordered && o.userData.instances && (o as THREE.Group).isGroup && o.renderOrder !== INSTANCED_AO_ORDER) { ordered.push([o, o.renderOrder]); o.renderOrder = INSTANCED_AO_ORDER; }
    const k = o.children;
    for (let i = 0; i < k.length; i++) stack.push(k[i]);
  }
}

/**
 * The renderer's passes for a profile: the drawing renders straight, the others through a composer (the
 * scene, its occlusion, its glow, the tone mapping), with the sky in the scene and its light as the
 * environment. Made once per 3D view; a profile change only switches what runs.
 */
export class Realism {
  profile: RenderProfile = 'drawing';
  readonly sky = new Sky();
  private composer: EffectComposer | null = null;
  private renderPass: RenderPass | null = null;
  private occlusion: GTAOPass | null = null;
  private balance: ShaderPass | null = null;
  private glow: GlowPass | null = null;
  /** A weak graphics chip (probes.ts weakGpu): the glow made at a quarter of the size (else half). */
  weak = false;
  private size = new THREE.Vector2(1, 1);
  private envSky = new Sky();
  private envScene = new THREE.Scene();
  private env: THREE.WebGLRenderTarget | null = null;
  private envKey = '';
  private pmrem: THREE.PMREMGenerator | null = null;
  /** The clouds, the user's sky and the landscape on both skies (skyLayers.ts): the project's choice, shown where the profile shows the sky. */
  readonly layers: SkyLayers;
  private chosenSky: SkySettings = { ...DEFAULT_SKY };
  private imageUrl: (id: string) => string | null = () => null;
  private sunDir: readonly [number, number, number] = [0.4, -0.6, 0.7];

  constructor(private readonly renderer: THREE.WebGLRenderer, private readonly scene: THREE.Scene) {
    for (const s of [this.sky, this.envSky]) {
      const u = s.material.uniforms;
      u.up.value.set(0, 0, 1);
      u.turbidity.value = 4;
      u.rayleigh.value = 1.2;
      u.mieCoefficient.value = 0.004;
      u.mieDirectionalG.value = 0.8;
    }
    // Inside a box 2 km round the eye, under the far plane (5 km); never picked, never cut by a section.
    this.sky.scale.setScalar(4000);
    this.sky.name = 'sky';
    this.sky.visible = false;
    this.sky.raycast = () => undefined;
    this.sky.renderOrder = -1;
    scene.add(this.sky);
    this.envSky.scale.setScalar(100);
    this.envScene.add(this.envSky);
    this.layers = new SkyLayers(renderer, [this.sky, this.envSky]);
  }

  /** The project's sky and landscape (skyScene.ts), and how its images are read. */
  setSkyScene(settings: SkySettings, imageUrl: (id: string) => string | null): void {
    this.chosenSky = settings;
    this.imageUrl = imageUrl;
    this.applyLayers();
  }

  /** The layers for the profile (the realistic view's only: the others keep their sky), lit by the sun, the environment again. */
  private applyLayers(): void {
    this.layers.set(this.spec.sky ? this.chosenSky : DEFAULT_SKY, this.imageUrl);
    this.layers.light(this.sunDir, this.night);
    this.applyLook();
    this.applyEnvironment();
  }

  get spec(): ProfileSpec { return SPECS[this.profile]; }

  setProfile(profile: RenderProfile): void {
    this.profile = profile;
    const spec = this.spec;
    this.renderer.toneMapping = spec.toneMapping;
    if (profile !== 'drawing' && !this.composer) this.build();
    if (this.occlusion) this.occlusion.blendIntensity = spec.diagram ? 0.45 : 0.9;
    this.applyOcclusion();
    this.applyGlow();
    this.applyLayers();
  }

  /** What a moving frame leaves out (dynamicResolution.ts MOVING_EFFECTS, decision 2347): none when still. */
  private moving: { ao: boolean; glow: boolean } = { ao: true, glow: true };

  /**
   * The effects of the frames to come while the camera moves; all of them (`{ ao: true, glow: true }`) when it is still. True
   * when such a frame is not the still one's picture (an effect this display draws is left out): the still frame is then owed.
   */
  setMovingEffects(fx: { ao: boolean; glow: boolean }): boolean {
    if (fx.ao !== this.moving.ao || fx.glow !== this.moving.glow) {
      this.moving = { ao: fx.ao, glow: fx.glow };
      this.applyOcclusion();
      this.applyGlow();
    }
    return (!!this.occlusion && this.spec.ao && !fx.ao) || (this.glowWanted() && !fx.glow);
  }

  /** Whether this display draws the glow when still: the medium and realistic views, when the viewer keeps it. */
  private glowWanted(): boolean { return !!this.glow && (this.profile === 'medium' || this.profile === 'realistic') && useLiveLight.getState().glow; }

  private applyOcclusion(): void {
    if (this.occlusion) this.occlusion.enabled = this.spec.ao && this.moving.ao;
  }

  /** The glow on or off: the medium and realistic views, when the viewer keeps it (View → Display quality). */
  applyGlow(): void {
    if (this.glow) this.glow.enabled = this.glowWanted() && this.moving.glow;
  }

  /** How far into the night it is (nightOf): the exposure opens, the sky and its light fade, the stars come out. */
  night = 0;

  setNight(night: number): void {
    this.night = this.profile === 'drawing' || this.profile === 'diagram' ? 0 : night;
    this.layers.light(this.sunDir, this.night);
    this.applyLook();
    this.applyEnvironment();
  }

  /** The exposure's gain over the day's now (the automatic exposure's, before the user's compensation). */
  get gain(): number { return exposureGain(this.night); }

  /** The camera's look: the exposure (the profile's, the night's gain, the user's stops), the white balance, the night sky. */
  applyLook(): void {
    const spec = this.spec;
    const look = useCameraLook.getState();
    const drawing = this.profile === 'drawing';
    this.renderer.toneMappingExposure = drawing ? spec.exposure : spec.exposure * this.gain * Math.pow(2, look.ev + this.layers.exposureEv);
    if (this.balance) {
      const [r, g, b] = whiteBalanceGains(whiteBalanceKelvin(look.wb, this.night));
      this.balance.uniforms.gains.value.set(r, g, b);
      this.balance.enabled = Math.abs(r - 1) + Math.abs(g - 1) + Math.abs(b - 1) > 1e-3;
    }
    const n = this.night, gain = this.gain;
    const u = this.sky.material.uniforms;
    u.skyGain.value = 1 / gain;
    u.nightAdd.value.set(0.006, 0.009, 0.022).multiplyScalar(n / gain);
    u.starLevel.value = n > 0.6 ? (0.5 * (n - 0.6)) / 0.4 / gain : 0;
  }

  /** The sun the sky and its light are made for (towards it, z up), or none (the sky's light goes). */
  setSun(dir: readonly [number, number, number] | null): void {
    const d = dir ?? [0.4, -0.6, 0.7];
    for (const s of [this.sky, this.envSky]) s.material.uniforms.sunPosition.value.set(d[0], d[1], d[2]);
    this.sunDir = d;
    this.layers.light(d, this.night);
    this.applyEnvironment(dir ? d : null);
  }

  /**
   * The sky as the path tracer takes it (pathTraceView.ts, docs/plan-render.md S4): the light-giving sky's and the backdrop's
   * uniforms as they are now (the backdrop only where the profile shows the sky), and the sky light's strength.
   */
  traceSky(): { light: Record<string, unknown>; backdrop: Record<string, unknown> | null; intensity: number; discSeen: number; layers: string } {
    const values = (s: Sky) => {
      const out: Record<string, unknown> = {};
      for (const [k, u] of Object.entries(s.material.uniforms)) {
        const v = u.value as { clone?: () => unknown; isTexture?: boolean } | number;
        // The clouds' and the landscape's textures are shared, not copied.
        out[k] = typeof v === 'object' && v && !v.isTexture && typeof v.clone === 'function' ? v.clone() : v;
      }
      return out;
    };
    return {
      light: values(this.envSky),
      backdrop: this.spec.sky ? values(this.sky) : null,
      intensity: this.scene.environment ? this.scene.environmentIntensity : 0,
      discSeen: this.layers.discSeen,
      layers: this.layers.key,
    };
  }

  private applyEnvironment(dir?: readonly [number, number, number] | null): void {
    const spec = this.spec;
    if (!spec.skyLight) { this.scene.environment = null; return; }
    const sun = this.envSky.material.uniforms.sunPosition.value as THREE.Vector3;
    const key = (dir === null ? 'none' : `${sun.x.toFixed(3)},${sun.y.toFixed(3)},${sun.z.toFixed(3)}`) + `|${this.layers.key}`;
    if (key !== this.envKey || !this.env) {
      this.pmrem ??= new THREE.PMREMGenerator(this.renderer);
      this.env?.dispose();
      this.env = this.pmrem.fromScene(this.envScene, 0, 0.1, 1000);
      this.envKey = key;
    }
    this.scene.environment = this.env.texture;
    // At night the sky's light fades with it to a moonless glow (its own radiance falls too, the exposure brings it up).
    this.scene.environmentIntensity = spec.skyLight * skyLightShare(this.night, this.gain);
  }

  private build(): void {
    const { x: w, y: h } = this.size;
    const target = new THREE.WebGLRenderTarget(w, h, { type: THREE.HalfFloatType, samples: 4 });
    const composer = new EffectComposer(this.renderer, target);
    const camera = new THREE.PerspectiveCamera();
    this.renderPass = new RenderPass(this.scene, camera);
    this.occlusion = occlusion(this.scene, camera, w, h);
    // About BimGo's 0.6 m: a corner's shade reaches a hand's breadth or two out of it.
    this.occlusion.updateGtaoMaterial({ radius: AO_RADIUS, distanceExponent: 1, thickness: 1, scale: 1, samples: 16 });
    this.occlusion.blendIntensity = 0.9;
    composer.addPass(this.renderPass);
    composer.addPass(this.occlusion);
    // The glow, on the scene's light before the white balance and the tone mapping (glow.ts).
    this.glow = new GlowPass(w, h, this.weak ? 0.25 : 0.5);
    composer.addPass(this.glow);
    // The white balance, on the linear picture before its tone mapping (off while its gains are 1).
    this.balance = new ShaderPass({
      name: 'WhiteBalance',
      uniforms: { tDiffuse: { value: null }, gains: { value: new THREE.Vector3(1, 1, 1) } },
      vertexShader: 'varying vec2 vUv; void main() { vUv = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0); }',
      fragmentShader: 'uniform sampler2D tDiffuse; uniform vec3 gains; varying vec2 vUv; void main() { vec4 c = texture2D(tDiffuse, vUv); gl_FragColor = vec4(c.rgb * gains, c.a); }',
    });
    this.balance.enabled = false;
    composer.addPass(this.balance);
    composer.addPass(new OutputPass());
    // The scene is drawn (with its 4 samples) into one of the composer's two targets only: the other is written by full-screen passes,
    // so it keeps no samples and no depth (a third of the composer's memory: decision 3977). See render().
    composer.renderTarget1.samples = 0;
    composer.renderTarget1.depthBuffer = false;
    this.composer = composer;
    this.applyGlow();
    this.resize(w, h);
  }

  resize(width: number, height: number): void {
    this.size.set(Math.max(1, width), Math.max(1, height));
    if (!this.composer) return;
    this.composer.setPixelRatio(this.renderer.getPixelRatio());
    this.composer.setSize(this.size.x, this.size.y);
  }

  /** The scene drawn from a camera, by the profile; `distance`: how far the camera looks (to the orbit's target), for the occlusion's reach. */
  render(camera: THREE.PerspectiveCamera | THREE.OrthographicCamera, distance?: number): void {
    const spec = this.spec;
    this.sky.visible = spec.sky && (camera as THREE.PerspectiveCamera).isPerspectiveCamera === true;
    if (this.sky.visible) this.sky.position.copy(camera.position);
    if (this.profile === 'drawing' || !this.composer || !this.renderPass || !this.occlusion) {
      this.renderer.render(this.scene, camera);
      return;
    }
    this.renderPass.camera = camera;
    if (this.occlusion.camera !== camera) {
      this.occlusion.camera = camera;
      // The occlusion reads depth by the camera's kind, compiled in.
      const perspective = (camera as THREE.PerspectiveCamera).isPerspectiveCamera ? 1 : 0;
      for (const m of [this.occlusion.gtaoMaterial, this.occlusion.depthRenderMaterial]) {
        if (m.defines.PERSPECTIVE_CAMERA !== perspective) { m.defines.PERSPECTIVE_CAMERA = perspective; m.needsUpdate = true; }
      }
    }
    // Its reach held to a few dozen pixels on screen, its falloff with it (the shade keeps its look, only smaller when close).
    const heightPx = this.size.y * this.renderer.getPixelRatio();
    const ortho = camera as THREE.OrthographicCamera;
    const ppm = ortho.isOrthographicCamera
      ? devicePxPerMetre(heightPx, { metresHigh: (ortho.top - ortho.bottom) / ortho.zoom })
      : distance !== undefined ? devicePxPerMetre(heightPx, { fovDeg: (camera as THREE.PerspectiveCamera).fov, distance }) : NaN;
    const r = aoRadius(ppm);
    const u = this.occlusion.gtaoMaterial.uniforms;
    u.radius.value = r;
    u.thickness.value = r / AO_RADIUS;
    if (this.glow) this.glow.exposure = this.renderer.toneMappingExposure;
    // The scene's matrices worked out once for all the passes (each pass's render did it again: 3 ms each on a tower of
    // 16,000 elements, forum topic 391); nothing moves between the passes.
    const scene = this.scene, auto = scene.matrixWorldAutoUpdate;
    if (auto) scene.updateMatrixWorld();
    scene.matrixWorldAutoUpdate = false;
    // The scene always goes into the target that has the samples (renderTarget2, the composer's first read buffer): the passes
    // swap the two each frame, an odd number of times when the white balance is on, so they are put back before each.
    this.composer.readBuffer = this.composer.renderTarget2;
    this.composer.writeBuffer = this.composer.renderTarget1;
    try { this.composer.render(); } finally { scene.matrixWorldAutoUpdate = auto; }
  }

  dispose(): void {
    this.scene.remove(this.sky);
    this.sky.geometry.dispose();
    this.sky.material.dispose();
    this.envSky.geometry.dispose();
    this.envSky.material.dispose();
    this.layers.dispose();
    this.env?.dispose();
    this.pmrem?.dispose();
    this.composer?.dispose();
    this.occlusion?.dispose();
    this.glow?.dispose();
  }
}
