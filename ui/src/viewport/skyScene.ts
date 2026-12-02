/**
 * The sky and the landscape round the realistic view (docs/plan-render.md, the sky and landscape after S7): what the project
 * chose (its IfcProject's attributes, project.setSky; none: the clear sky and no landscape it always had), what the clouds do
 * to the sun's light, and the landscapes Lapin draws by code, seeded (layered ridgelines and tree lines, seamless round the
 * horizon). Pure (no WebGL): render3d.ts and sky.ts draw them, the path tracer and the reflection probes take them with the sky.
 */

import type { NodeDto } from '../engine/protocol';

export type CloudChoice = 'clear' | 'scattered' | 'cloudy' | 'overcast' | 'image';
export type LandscapeChoice = 'none' | 'hills' | 'forest' | 'mountains' | 'image';
export const CLOUD_CHOICES: readonly CloudChoice[] = ['clear', 'scattered', 'cloudy', 'overcast', 'image'];
export const LANDSCAPE_CHOICES: readonly LandscapeChoice[] = ['none', 'hills', 'forest', 'mountains', 'image'];

export interface SkySettings {
  clouds: CloudChoice;
  /** Which clouds (another seed: the same cover, other shapes). */
  cloudSeed: number;
  /** The project's image the sky is, with clouds 'image'. */
  skyImage: string | null;
  landscape: LandscapeChoice;
  landscapeSeed: number;
  landscapeImage: string | null;
  /** 0 clear air to 1 the far hills nearly gone in the haze. */
  haze: number;
  /** The landscape turned round the horizon, degrees. */
  turn: number;
}

/** What a project that never chose has: today's clear sky, no landscape. */
export const DEFAULT_SKY: SkySettings = { clouds: 'clear', cloudSeed: 0, skyImage: null, landscape: 'none', landscapeSeed: 0, landscapeImage: null, haze: 0.5, turn: 0 };

/** The settings from the project's attributes, each checked (a missing or bad one: its default). */
export function readSkySettings(props: Record<string, unknown> | undefined | null): SkySettings {
  const p = props ?? {};
  const num = (v: unknown, lo: number, hi: number, d: number) => (typeof v === 'number' && Number.isFinite(v) ? Math.min(hi, Math.max(lo, v)) : d);
  const str = (v: unknown) => (typeof v === 'string' && v ? v : null);
  const skyImage = str(p.skyImage), landscapeImage = str(p.landscapeImage);
  let clouds = CLOUD_CHOICES.includes(p.skyClouds as CloudChoice) ? p.skyClouds as CloudChoice : 'clear';
  let landscape = LANDSCAPE_CHOICES.includes(p.landscape as LandscapeChoice) ? p.landscape as LandscapeChoice : 'none';
  if (clouds === 'image' && !skyImage) clouds = 'clear';
  if (landscape === 'image' && !landscapeImage) landscape = 'none';
  return {
    clouds, cloudSeed: Math.round(num(p.skyCloudSeed, 0, 9999, 0)), skyImage,
    landscape, landscapeSeed: Math.round(num(p.landscapeSeed, 0, 9999, 0)), landscapeImage,
    haze: num(p.landscapeHaze, 0, 1, 0.5), turn: num(p.landscapeTurn, 0, 360, 0),
  };
}

/** The project's sky and landscape (its IfcProject's), or the default. */
export function skySettingsOf(nodes: ReadonlyMap<string, NodeDto>): SkySettings {
  for (const n of nodes.values()) if (n.type === 'IfcProject') return readSkySettings(n.props);
  return { ...DEFAULT_SKY };
}

/** Whether the settings draw anything beyond today's sky. */
export const skyIsPlain = (s: SkySettings): boolean => s.clouds === 'clear' && s.landscape === 'none';

// ─── The clouds ─────────────────────────────────────────────────────────

/**
 * A cloud cover's look: how much of the sky it covers (0–1), how large its clouds are (their frequency on the cloud layer:
 * smaller is larger), how sharp their edges, how thick (darker undersides, less light through).
 */
export interface CloudLook { cover: number; scale: number; sharpness: number; thickness: number }

export const CLOUD_LOOKS: Record<Exclude<CloudChoice, 'image'>, CloudLook> = {
  clear: { cover: 0, scale: 1, sharpness: 1, thickness: 0 },
  // Fair-weather cumulus: about a third of the sky, puffy and bright.
  scattered: { cover: 0.3, scale: 1.15, sharpness: 0.7, thickness: 0.55 },
  // Larger heaps, about two thirds of the sky, greyer bases.
  cloudy: { cover: 0.62, scale: 0.85, sharpness: 0.5, thickness: 0.8 },
  // A whole grey layer with soft variations; the sun's disc lost in it.
  overcast: { cover: 1, scale: 0.7, sharpness: 0.25, thickness: 1 },
};

/** The clouds' look for a choice (a sky image: none). */
export const cloudLookOf = (c: CloudChoice): CloudLook => (c === 'image' ? CLOUD_LOOKS.clear : CLOUD_LOOKS[c]);

/**
 * How much of the sun's direct light reaches the ground under a cover (1 clear): a scattered sky's clouds mostly miss the
 * sun, a cloudy one's often hide it, an overcast one lets a tenth through (soft, nearly shadowless light: the sky's grey
 * dome lights the model instead, through the environment the clouds are baked into).
 */
export function cloudSunFactor(cover: number): number {
  const c = Math.min(1, Math.max(0, Number.isFinite(cover) ? cover : 0));
  return 1 - 0.9 * Math.pow(c, 1.6);
}

/**
 * The sun's direct light under a cover with the clouds' opacity where its disc is (CloudBaker.atSun): the cover's share,
 * less again while a cloud stands before the sun (its shadows weaker, as the disc is dimmer), never quite nothing.
 */
export function sunThroughClouds(cover: number, atSun: number): number {
  const a = Math.min(1, Math.max(0, Number.isFinite(atSun) ? atSun : 0));
  return cloudSunFactor(cover) * (1 - 0.65 * a);
}

/**
 * The exposure's opening under a cover, in stops (a camera's automatic exposure brightens a grey day): none clear, about
 * a stop overcast.
 */
export function cloudExposureEv(cover: number): number {
  const c = Math.min(1, Math.max(0, Number.isFinite(cover) ? cover : 0));
  return Math.pow(c, 2) * 1.0;
}

// ─── The landscapes drawn by code ──────────────────────────────────────

/** The landscape's band round the horizon, degrees: from under the far edge of the ground to above the highest peak. */
export const LAND_BOTTOM = -10;
export const LAND_TOP = 14;
/** Its texture's size: 0.088° a column round the horizon, 0.031° a row. */
export const LAND_WIDTH = 4096;
export const LAND_HEIGHT = 768;

/** A seeded random number generator (mulberry32): the same seed, the same numbers. */
export function seeded(seed: number): () => number {
  let a = (Math.floor(seed) * 2654435761 + 0x9e3779b9) >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/** One ridge of a landscape: its height round the horizon (degrees), what it is and how far. */
export interface Ridge {
  /** Its top at each column (degrees above the horizon), the last column meeting the first. */
  heights: Float32Array;
  /** Its colour (sRGB 0–1, as lit by day before the haze). */
  colour: [number, number, number];
  /** Its colour lower down (a hill's foot, the fields before a tree line). */
  foot: [number, number, number];
  /** How far it is, 0 near to 1 the farthest: the haze takes it by this. */
  far: number;
  /** Trees on it: their crowns' speckle. */
  trees: boolean;
}

interface RidgeSpec { base: number; amp: number; fLo: number; fHi: number; sharp?: boolean; colour: [number, number, number]; foot: [number, number, number]; far: number; trees?: { height: number; width: number; density: number; conifer: number } }

const RIDGES: Record<Exclude<LandscapeChoice, 'none' | 'image'>, RidgeSpec[]> = {
  hills: [
    { base: 1.7, amp: 1.3, fLo: 2, fHi: 40, colour: [0.42, 0.49, 0.47], foot: [0.40, 0.47, 0.45], far: 0.95 },
    { base: 0.9, amp: 0.8, fLo: 3, fHi: 60, colour: [0.33, 0.43, 0.27], foot: [0.36, 0.44, 0.29], far: 0.6, trees: { height: 0.18, width: 0.22, density: 0.35, conifer: 0.1 } },
    { base: 0.25, amp: 0.25, fLo: 4, fHi: 80, colour: [0.20, 0.30, 0.15], foot: [0.55, 0.58, 0.40], far: 0.25, trees: { height: 0.6, width: 0.75, density: 0.9, conifer: 0.15 } },
  ],
  forest: [
    { base: 1.1, amp: 0.7, fLo: 2, fHi: 30, colour: [0.40, 0.48, 0.46], foot: [0.40, 0.47, 0.45], far: 0.9 },
    { base: 0.3, amp: 0.2, fLo: 3, fHi: 50, colour: [0.13, 0.22, 0.11], foot: [0.50, 0.54, 0.36], far: 0.3, trees: { height: 0.9, width: 0.9, density: 1.8, conifer: 0.4 } },
  ],
  mountains: [
    { base: 3.2, amp: 3.6, fLo: 3, fHi: 90, sharp: true, colour: [0.50, 0.55, 0.60], foot: [0.42, 0.48, 0.52], far: 0.85 },
    { base: 1.6, amp: 1.5, fLo: 3, fHi: 70, sharp: true, colour: [0.30, 0.38, 0.32], foot: [0.33, 0.41, 0.33], far: 0.7, trees: { height: 0.12, width: 0.15, density: 0.5, conifer: 0.9 } },
    { base: 0.3, amp: 0.3, fLo: 4, fHi: 80, colour: [0.18, 0.27, 0.14], foot: [0.55, 0.58, 0.40], far: 0.25, trees: { height: 0.5, width: 0.4, density: 1, conifer: 0.7 } },
  ],
};

/**
 * A landscape's ridges, back to front, for a seed: each a sum of waves of whole periods round the horizon (so the last column
 * meets the first: no seam), the nearer ones with a tree line of crowns (round or pointed) on top.
 */
export function ridgelines(kind: Exclude<LandscapeChoice, 'none' | 'image'>, seed: number, width = LAND_WIDTH): Ridge[] {
  const rnd = seeded(seed * 7919 + kind.length * 104729);
  const degPerCol = 360 / width;
  return RIDGES[kind].map((spec) => {
    const h = new Float32Array(width);
    // Waves of whole periods, each 1/f as strong (a ridge's long shape and its smaller folds).
    const waves: [number, number, number][] = [];
    let norm = 0;
    for (let f = spec.fLo; f <= spec.fHi; f = Math.ceil(f * 1.35 + 0.5)) {
      const a = (1 / Math.pow(f, spec.sharp ? 0.8 : 1.05)) * (0.55 + 0.9 * rnd());
      waves.push([f, a, rnd() * Math.PI * 2]);
      norm += a;
    }
    for (let i = 0; i < width; i++) {
      const u = i / width;
      let s = 0;
      for (const [f, a, ph] of waves) {
        const w = Math.sin(2 * Math.PI * f * u + ph);
        // Mountains: crests folded sharp (1 − |sin|), valleys round.
        s += a * (spec.sharp ? 1 - 2 * Math.abs(w) : w);
      }
      h[i] = Math.max(0.02, spec.base + spec.amp * (s / norm));
    }
    if (spec.trees) {
      // Crowns along the ridge, each a half ellipse (broadleaf) or a cone (conifer), wrapped round the horizon.
      const t = spec.trees;
      const count = Math.round((360 / t.width) * t.density);
      const tops = new Float32Array(h);
      for (let k = 0; k < count; k++) {
        const centre = rnd() * width;
        const w = (t.width * (0.6 + 0.8 * rnd())) / degPerCol;
        const ht = t.height * (0.5 + 0.8 * rnd());
        const cone = rnd() < t.conifer;
        const half = Math.max(1, w / 2);
        for (let dx = -Math.ceil(half); dx <= Math.ceil(half); dx++) {
          const x = (((Math.round(centre) + dx) % width) + width) % width;
          const r = Math.abs(dx + Math.round(centre) - centre) / half;
          if (r >= 1) continue;
          const crown = cone ? ht * (1 - r) : ht * Math.sqrt(1 - r * r);
          tops[x] = Math.max(tops[x], h[x] + crown);
        }
      }
      // A forest's crowns stand on the ridge everywhere: between them the canopy's own height.
      for (let i = 0; i < width; i++) h[i] = Math.max(tops[i], h[i] + t.height * 0.35 * t.density / (1 + t.density));
    }
    return { heights: h, colour: spec.colour, foot: spec.foot, far: spec.far, trees: !!spec.trees };
  });
}

/** A small hash of a texel (0–1), for the crowns' and fields' speckle. */
const hash2 = (x: number, y: number) => {
  let h = Math.imul(x, 374761393) + Math.imul(y, 668265263);
  h = Math.imul(h ^ (h >>> 13), 1274126177);
  return ((h ^ (h >>> 16)) >>> 0) / 4294967296;
};

/**
 * A landscape painted: its colour (sRGB, RGBA bytes, alpha what it covers, rows from the band's bottom up) and how far each
 * texel is (one byte, 0 near to 255 far), round the whole horizon.
 */
export function paintLandscape(ridges: readonly Ridge[], width = LAND_WIDTH, height = LAND_HEIGHT): { colour: Uint8Array; far: Uint8Array } {
  const colour = new Uint8Array(width * height * 4);
  const far = new Uint8Array(width * height);
  const rowOf = (deg: number) => ((deg - LAND_BOTTOM) / (LAND_TOP - LAND_BOTTOM)) * height;
  const horizon = rowOf(0);
  const rgb = [0, 0, 0];
  for (let x = 0; x < width; x++) {
    for (const ridge of ridges) {
      const top = rowOf(ridge.heights[x]);
      const yEnd = Math.min(height, Math.ceil(top));
      for (let y = 0; y < yEnd; y++) {
        const cov = Math.min(1, Math.max(0, top - y));
        if (cov <= 0) continue;
        // From its foot (at and under the horizon) to its colour up the slope.
        const up = Math.min(1, Math.max(0, (y - horizon + 4) / Math.max(4, top - horizon + 4)));
        const k = ridge.trees ? Math.min(1, Math.max(0, (top - y) / 18)) : 0;
        const crown = ridge.trees && y > top - 40 ? 1 : 0;
        for (let c = 0; c < 3; c++) {
          const base = ridge.foot[c] + (ridge.colour[c] - ridge.foot[c]) * (ridge.trees ? Math.max(up, crown) : up);
          rgb[c] = base;
        }
        // The crowns' speckle and a light on the ridges' tops; fields a gentle patchwork.
        const n = hash2(x >> (ridge.trees ? 0 : 3), y >> (ridge.trees ? 0 : 2));
        const shade = ridge.trees && crown ? 0.82 + 0.3 * n - 0.12 * k : 0.94 + 0.12 * n;
        const i = y * width + x;
        const a0 = colour[4 * i + 3] / 255;
        const a = cov + a0 * (1 - cov);
        for (let c = 0; c < 3; c++) {
          const v = Math.min(1, rgb[c] * shade);
          const prev = colour[4 * i + c] / 255;
          colour[4 * i + c] = Math.round(255 * (a > 0 ? (v * cov + prev * a0 * (1 - cov)) / a : 0));
        }
        colour[4 * i + 3] = Math.round(255 * a);
        far[i] = Math.round(ridge.far * 255 * cov + far[i] * (1 - cov));
      }
    }
  }
  return { colour, far };
}

/** The landscape's light (linear, as the live view's units: what a face of albedo 1 sends back) from its sun and sky. */
export function landLight(sunUp: number, sunColour: readonly [number, number, number], sunStrength: number, night: number): [number, number, number] {
  // The sun on hillsides turned every way (about half of a face towards it), and the sky's light from above.
  const sun = Math.max(0, sunUp) > 0.005 ? sunStrength * (0.25 + 0.45 * Math.min(1, Math.max(0, sunUp) * 1.6)) / Math.PI : 0;
  const sky = 0.55 * (1 - night) + 0.02 * night;
  return [sunColour[0] * sun + 0.33 * sky, sunColour[1] * sun + 0.37 * sky, sunColour[2] * sun + 0.45 * sky];
}
