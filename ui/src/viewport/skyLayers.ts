/**
 * The clouds, the user's sky and the landscape laid on the realistic view's skies (sky.ts uniforms; docs/plan-render.md, the
 * sky and landscape after S7): the clouds' map baked when the cover, its seed or the sun change (clouds.ts), the landscape's
 * texture painted once per landscape and seed (skyScene.ts), the user's pictures loaded from the project's images. Both of
 * the view's skies take them (the one seen and the one that lights), so the environment, the reflection probes and the path
 * tracer, which all draw these skies, show the same clouds and hills. Nothing here is the model's: no element, no GlobalId,
 * never picked, cut or exported.
 */

import * as THREE from 'three';
import { CloudBaker } from './clouds';
import { sunColour } from './render3d';
import type { Sky } from './sky';
import {
  cloudExposureEv, cloudLookOf, DEFAULT_SKY, LAND_BOTTOM, LAND_HEIGHT, LAND_TOP, LAND_WIDTH, landLight, paintLandscape, ridgelines,
  sunThroughClouds, type SkySettings,
} from './skyScene';

const RAD = Math.PI / 180;
/** A picture of a landscape: its foot this far under the horizon, at most this tall, its top fading into the sky. */
const PHOTO_FOOT = -3;
const PHOTO_MAX_DEG = 24;
const PHOTO_STRIP_DEG = 12;
const PHOTO_FADE = 0.3;

interface Photo { sig: string; tex: THREE.Texture; ready: boolean }

export class SkyLayers {
  settings: SkySettings = { ...DEFAULT_SKY };
  /** Changes whenever what the skies draw changes (the environment is made again by it). */
  version = 0;
  /** A picture finished loading: the view draws again, its environment and probes with it. */
  onLoad: () => void = () => undefined;
  private baker: CloudBaker | null = null;
  private land: { key: string; map: THREE.DataTexture; far: THREE.DataTexture } | null = null;
  private photos = new Map<string, Photo>();
  private photoFar: THREE.DataTexture;
  private urlOf: (id: string) => string | null = () => null;
  private sun = new THREE.Vector3(0.4, -0.6, 0.7).normalize();
  private night = 0;

  constructor(private readonly renderer: THREE.WebGLRenderer, private readonly skies: readonly Sky[]) {
    // A picture's haze is the same over it (its far parts are not known): half way.
    this.photoFar = new THREE.DataTexture(new Uint8Array([128]), 1, 1, THREE.RedFormat, THREE.UnsignedByteType);
    this.photoFar.needsUpdate = true;
  }

  /** The cover's sunlight left (1 with no clouds). */
  get sunFactor(): number {
    const c = this.settings.clouds;
    if (c !== 'scattered' && c !== 'cloudy' && c !== 'overcast') return 1;
    return sunThroughClouds(cloudLookOf(c).cover, this.baker?.atSun ?? 0);
  }

  /** How bright the sun's disc is seen (1 clear, nothing behind a thick cloud), for the path tracer's backdrop. */
  get discSeen(): number {
    const c = this.settings.clouds;
    if (c === 'image') return 0;
    return c === 'clear' || !this.baker ? 1 : Math.pow(1 - this.baker.atSun, 4);
  }

  /** The exposure's opening under the cover, stops. */
  get exposureEv(): number {
    const c = this.settings.clouds;
    return c === 'image' ? 0 : cloudExposureEv(cloudLookOf(c).cover);
  }

  /** How long the clouds' last bake took, ms. */
  get bakeMs(): number { return this.baker?.lastMs ?? 0; }

  /** What to draw (the default: nothing beyond today's sky) and how the project's images are read. */
  set(settings: SkySettings, urlOf: (id: string) => string | null): void {
    this.urlOf = urlOf;
    const was = JSON.stringify(this.settings);
    this.settings = { ...settings };
    if (JSON.stringify(this.settings) === was && !this.pendingPhoto()) return;
    this.apply();
  }

  /** The sun (towards it, z up) and the night: the clouds' light and shadows again, the landscape's light. */
  light(sun: readonly [number, number, number], night: number): void {
    this.sun.set(sun[0], sun[1], sun[2]).normalize();
    this.night = night;
    this.apply();
  }

  private pendingPhoto(): boolean {
    const s = this.settings;
    for (const id of [s.clouds === 'image' ? s.skyImage : null, s.landscape === 'image' ? s.landscapeImage : null]) {
      if (!id) continue;
      const url = this.urlOf(id);
      if (url && this.photos.get(id)?.sig !== signature(url)) return true;
    }
    return false;
  }

  private photo(id: string | null): Photo | null {
    if (!id) return null;
    const url = this.urlOf(id);
    if (!url) return null;
    const sig = signature(url);
    const had = this.photos.get(id);
    if (had && had.sig === sig) return had;
    had?.tex.dispose();
    const p: Photo = { sig, tex: new THREE.Texture(), ready: false };
    p.tex = new THREE.TextureLoader().load(url, () => { p.ready = true; this.apply(); this.onLoad(); });
    p.tex.colorSpace = THREE.SRGBColorSpace;
    p.tex.generateMipmaps = false;
    p.tex.minFilter = THREE.LinearFilter;
    p.tex.magFilter = THREE.LinearFilter;
    this.photos.set(id, p);
    return p;
  }

  private apply(): void {
    const s = this.settings;
    const values: Record<string, unknown> = {};
    // The clouds (none with the user's sky).
    const clouds = s.clouds === 'scattered' || s.clouds === 'cloudy' || s.clouds === 'overcast';
    if (clouds) {
      this.baker ??= new CloudBaker();
      this.baker.bake(this.renderer, cloudLookOf(s.clouds), s.cloudSeed, this.sun);
    }
    values.cloudOn = clouds ? 1 : 0;
    values.cloudMap = clouds ? this.baker!.target.texture : null;
    const altitude = Math.asin(Math.max(-1, Math.min(1, this.sun.z))) / RAD;
    const c = sunColour(altitude);
    const day = THREE.MathUtils.smoothstep(this.sun.z, -0.02, 0.1);
    // A cloud's sunlit side: about what a white face square to the sun sends back in the live view (its sun of 3.2).
    values.cloudSun = new THREE.Vector3(c.r, c.g, c.b).multiplyScalar((3.2 / Math.PI) * 1.3 * day);
    // The user's sky: a panorama (about 2 : 1) over the whole sphere, else a picture over the dome.
    const sky = s.clouds === 'image' ? this.photo(s.skyImage) : null;
    const skyImg = sky?.ready ? sky.tex.image as { width: number; height: number } : null;
    const aspect = skyImg ? skyImg.width / Math.max(1, skyImg.height) : 0;
    values.skyImageOn = skyImg ? (aspect > 1.7 && aspect < 2.3 ? 1 : 2) : 0;
    values.skyImage = skyImg ? sky!.tex : null;
    if (sky) sky.tex.wrapS = THREE.RepeatWrapping;
    values.skyImageGain = 0.9 * THREE.MathUtils.smoothstep(this.sun.z, -0.12, 0.12) + 0.02;
    // The landscape: Lapin's (painted once a kind and seed) or the user's picture.
    let landOn = 0;
    if (s.landscape === 'image') {
      const p = this.photo(s.landscapeImage);
      const img = p?.ready ? p.tex.image as { width: number; height: number } : null;
      if (p && img) {
        const a = img.width / Math.max(1, img.height);
        // A panorama goes once round the horizon; a narrower picture mirrored round it (an even count, so it meets itself).
        const panorama = a >= 3.5;
        const tall = panorama ? Math.min(PHOTO_MAX_DEG, 360 / a) : PHOTO_STRIP_DEG;
        const repeat = panorama ? 1 : Math.max(2, 2 * Math.round(360 / (a * PHOTO_STRIP_DEG) / 2));
        // Uploaded again only when its wrap changes (not with every move of the sun).
        const wrap = panorama ? THREE.RepeatWrapping : THREE.MirroredRepeatWrapping;
        if (p.tex.wrapS !== wrap) { p.tex.wrapS = wrap; p.tex.wrapT = THREE.ClampToEdgeWrapping; p.tex.needsUpdate = true; }
        values.landMap = p.tex; values.landFar = this.photoFar;
        values.landBand = new THREE.Vector2(PHOTO_FOOT * RAD, (PHOTO_FOOT + tall) * RAD);
        values.landRepeat = repeat; values.landFade = PHOTO_FADE;
        landOn = 1;
      }
    } else if (s.landscape !== 'none') {
      const key = `${s.landscape}:${s.landscapeSeed}`;
      if (this.land?.key !== key) {
        this.land?.map.dispose(); this.land?.far.dispose();
        const painted = paintLandscape(ridgelines(s.landscape, s.landscapeSeed));
        const map = new THREE.DataTexture(painted.colour, LAND_WIDTH, LAND_HEIGHT, THREE.RGBAFormat, THREE.UnsignedByteType);
        map.colorSpace = THREE.SRGBColorSpace;
        const far = new THREE.DataTexture(painted.far, LAND_WIDTH, LAND_HEIGHT, THREE.RedFormat, THREE.UnsignedByteType);
        for (const t of [map, far]) {
          t.wrapS = THREE.RepeatWrapping; t.wrapT = THREE.ClampToEdgeWrapping;
          t.minFilter = THREE.LinearFilter; t.magFilter = THREE.LinearFilter; t.generateMipmaps = false;
          t.needsUpdate = true;
        }
        this.land = { key, map, far };
      }
      values.landMap = this.land.map; values.landFar = this.land.far;
      values.landBand = new THREE.Vector2(LAND_BOTTOM * RAD, LAND_TOP * RAD);
      values.landRepeat = 1; values.landFade = 0;
      landOn = 1;
    }
    values.landOn = landOn;
    values.landTurn = s.turn / 360;
    values.landHaze = s.haze;
    const sunStrength = 3.2 * this.sunFactor;
    const [lr, lg, lb] = landLight(this.sun.z, [c.r, c.g, c.b], sunStrength, this.night);
    values.landLight = new THREE.Vector3(lr, lg, lb);
    for (const sk of this.skies) {
      const u = sk.material.uniforms;
      for (const [k, v] of Object.entries(values)) {
        const cur = u[k]?.value as { copy?: (x: unknown) => void } | null | undefined;
        if (cur && typeof cur.copy === 'function' && v && typeof v === 'object' && !(v as THREE.Texture).isTexture && !(cur as unknown as THREE.Texture).isTexture) cur.copy(v);
        else if (u[k]) u[k].value = v;
      }
    }
    const sig = JSON.stringify(values, (_k, v: unknown) => (v && typeof v === 'object' && (v as THREE.Texture).isTexture ? (v as THREE.Texture).uuid : v)) + (clouds ? `${this.baker!.key}|${this.baker!.atSun}` : '');
    if (sig !== this.sig) { this.sig = sig; this.version++; }
  }

  private sig = '';

  /** A key of what the skies draw now (the environment is made again when it changes). */
  get key(): string { return `${this.version}`; }

  dispose(): void {
    this.baker?.dispose();
    this.land?.map.dispose(); this.land?.far.dispose();
    for (const p of this.photos.values()) p.tex.dispose();
    this.photoFar.dispose();
  }
}

/** A short signature of a picture's data (a picture replaced under the same id is loaded again). */
function signature(url: string): string {
  let h = 0;
  const step = Math.max(1, Math.floor(url.length / 64));
  for (let i = 0; i < url.length; i += step) h = (Math.imul(h, 31) + url.charCodeAt(i)) | 0;
  return `${url.length}.${(h >>> 0).toString(36)}`;
}
