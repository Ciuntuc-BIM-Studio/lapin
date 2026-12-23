/**
 * What the merged drawing leaves out when it is small on screen (forum topic 391, decision 1207; docs/plan-instancing.md,
 * "Distance levels for the merged drawing").
 *
 * The merged meshes and line sets (merged3d.ts) are made per chunk, material and size class: the elements of a chunk are
 * sorted by their largest dimension into small (under 2.5 m: windows, doors, furniture), medium (under 10 m: most walls,
 * partitions, stairs) and large (facades, slabs, roofs). A batch then knows the largest element in it and the sphere round
 * it, which is enough to say how many pixels its biggest element covers at its nearest point (lod.ts, pixelsPerMetre).
 *
 * - **Edges at a distance.** A batch's lines are left out when its biggest element is under EDGE_PX for its class (small
 *   24 px, medium 12 px, large 2 px): a tower seen whole keeps its walls', slabs' and facades' lines (its outline and
 *   storeys) and drops the frames and leaves of its windows and doors, which at that size are a grey blur and most of the
 *   segments. Nearer, they come back.
 * - **Tiny faces.** A batch's faces are left out under FACE_PX (small 4 px, the others 2 px), the rule That Open's
 *   Fragments uses: what is that small is a speck, and a city of towers has many. Not a glowing material's (decision 4498):
 *   a string of bulbs far away is a line of lights, not specks to drop.
 * - **Never hidden.** A selected or hovered element is drawn as itself (lit, not merged), with every edge; while elements are
 *   isolated or a section box or cut is on (`protectFaces`), no faces are left out; edges still thin far away.
 * - **Hysteresis.** Left out under the limit, back only above the limit × 1.25, so a batch at the limit does not flicker.
 * - **When.** Looked at again only when the camera has moved 16 m or a tenth of its distance to what it looks at, turned 8°,
 *   zoomed 5 % or the view changed size, or when the batches or the settings change. A pass is a few hundred spheres
 *   (the tower's ~460 batches take well under a millisecond), so it is not sliced over frames.
 * - **Quality.** The project's display quality scales the limits: Fast × 1.5, Balanced × 1, Precise draws everything.
 *
 * Picking is not changed: it goes to the elements themselves, never to the merged meshes, so an element left out because it
 * is a few pixels can still be clicked where it is. Drawings, sheets and exports never see any of this.
 */

import { pixelsPerMetre, type DisplayQuality, type LodCamera } from './lod';

export type SizeClass = 0 | 1 | 2;

let wanted: boolean | null = null;
/** On, unless turned off for this browser (localStorage `lapin.lod3d` = '0': every merged batch drawn whatever its size). */
export function lodWanted(): boolean {
  if (wanted === null) { try { wanted = globalThis.localStorage?.getItem('lapin.lod3d') !== '0'; } catch { wanted = true; } }
  return wanted;
}
/** The switch set from here (the render guard's, scripts/render-guard.mjs: null reads localStorage again). */
export function setLodWanted(on: boolean | null): void { wanted = on; }

/** The largest dimension (m) under which an element is small, and medium. */
export const SIZE_LIMITS: readonly [number, number] = [2.5, 10];

/** An element's size class by its largest dimension (m). */
export function sizeClassOf(size: number): SizeClass {
  if (!(size >= 0)) return 2; // unknown: kept like the large
  return size < SIZE_LIMITS[0] ? 0 : size < SIZE_LIMITS[1] ? 1 : 2;
}

/** The pixels, by size class, under which a batch's lines are left out. */
export const EDGE_PX: readonly [number, number, number] = [24, 12, 2];
/** The pixels, by size class, under which a batch's faces are left out. */
export const FACE_PX: readonly [number, number, number] = [4, 2, 2];
/** Back only above the limit times this. */
export const HYSTERESIS = 1.25;

/** How the project's display quality scales the limits (0: nothing left out). */
export const LOD_SCALE: Record<DisplayQuality, number> = { fast: 1.5, balanced: 1, precise: 0 };

/** What the choice needs of a batch. */
export interface LodBatch {
  key: string;
  lines: boolean;
  sizeClass: SizeClass;
  /** Its biggest element's largest dimension (m). */
  size: number;
  /** The sphere round its contents. */
  centre: readonly [number, number, number];
  radius: number;
  /** Its material glows (an emissive colour): its faces are never left out, a light is seen however small (decision 4498). */
  glows?: boolean;
}

/** Whether a material glows: an emissive colour that is not black, at a strength over 0. */
export function glows(m: unknown): boolean {
  const x = m as { emissive?: { r: number; g: number; b: number }; emissiveIntensity?: number } | null | undefined;
  const e = x?.emissive;
  return !!e && e.r + e.g + e.b > 0 && (x?.emissiveIntensity ?? 1) > 0;
}

export interface LodOptions {
  quality: DisplayQuality;
  /** Edges thinned far away. */
  edges: boolean;
  /** Tiny faces left out. */
  faces: boolean;
  /** Elements isolated, a section box or a cut on: faces never left out. */
  protectFaces: boolean;
}

/** The pixels a batch's biggest element covers at the batch's nearest point. */
export function batchPixels(cam: LodCamera, b: LodBatch): number {
  return b.size * pixelsPerMetre(cam, b.centre, b.radius);
}

/** Whether a batch is drawn, given whether it was and its pixels now. */
export function batchShown(wasShown: boolean, px: number, b: Pick<LodBatch, 'lines' | 'sizeClass' | 'glows'>, o: LodOptions): boolean {
  const scale = LOD_SCALE[o.quality] ?? 1;
  if (scale <= 0) return true;
  if (!b.lines && b.glows) return true;
  if (b.lines ? !o.edges : (!o.faces || o.protectFaces)) return true;
  const limit = (b.lines ? EDGE_PX : FACE_PX)[b.sizeClass] * scale;
  return wasShown ? px >= limit : px >= limit * HYSTERESIS;
}

/** Where the camera is and how it sees, for deciding when to look again. */
export interface CameraPose {
  eye: readonly [number, number, number];
  /** Where it looks (a unit vector). */
  dir: readonly [number, number, number];
  /** Its distance to what it looks at (the orbit's target), m. */
  reach: number;
  /** The field of view (°) in perspective, the metres the view is high in orthographic. */
  scale: number;
  heightPx: number;
}

export const MOVE_M = 16;
export const MOVE_SHARE = 0.1;
export const TURN_DEG = 8;
export const ZOOM_SHARE = 0.05;

/** Whether the camera changed enough since `last` for the batches to be looked at again. */
export function poseMoved(last: CameraPose | null, now: CameraPose): boolean {
  if (!last) return true;
  if (last.heightPx !== now.heightPx) return true;
  if (Math.abs(now.scale - last.scale) > ZOOM_SHARE * Math.max(Math.abs(last.scale), 1e-9)) return true;
  const d = Math.hypot(now.eye[0] - last.eye[0], now.eye[1] - last.eye[1], now.eye[2] - last.eye[2]);
  if (d > Math.min(MOVE_M, MOVE_SHARE * Math.max(Math.min(last.reach, now.reach), 0.5))) return true;
  const dot = last.dir[0] * now.dir[0] + last.dir[1] * now.dir[1] + last.dir[2] * now.dir[2];
  return dot < Math.cos((TURN_DEG * Math.PI) / 180);
}

/**
 * The batches' drawn state, kept between passes for the hysteresis. `update` returns whether anything changed (the view
 * then draws again, its shadows too).
 */
export class MergedLod {
  private readonly shown = new Map<string, boolean>();
  private pose: CameraPose | null = null;
  private optionsKey = '';
  private stale = true;
  /** The last pass: batches drawn, left out (lines, faces). */
  readonly stats = { lines: 0, faces: 0, passes: 0 };

  /** The batches or something but the camera changed: the next update looks again whatever the camera did. */
  invalidate(): void { this.stale = true; }

  /** Whether a batch is drawn (true for one not looked at yet). */
  isShown(key: string): boolean { return this.shown.get(key) ?? true; }

  update(cam: LodCamera, pose: CameraPose, batches: Iterable<LodBatch>, o: LodOptions): boolean {
    const ok = `${o.quality}|${o.edges}|${o.faces}|${o.protectFaces}`;
    // Options changed (the effects while moving at their Fast step, then still again): each batch decided afresh, not from what
    // the other limits left out (their hysteresis kept a few far lines hidden on the still frame after a move; decision 3552),
    // as the instances' levels do (mergedInstances.ts).
    const fresh = ok !== this.optionsKey;
    if (fresh) { this.optionsKey = ok; this.stale = true; }
    if (!this.stale && !poseMoved(this.pose, pose)) return false;
    this.stale = false;
    this.pose = pose;
    this.stats.passes++;
    let changed = false, lines = 0, faces = 0;
    const seen = new Set<string>();
    for (const b of batches) {
      seen.add(b.key);
      const was = this.shown.get(b.key) ?? true;
      const now = batchShown(fresh || was, batchPixels(cam, b), b, o);
      if (now !== was) changed = true;
      this.shown.set(b.key, now);
      if (!now) { if (b.lines) lines++; else faces++; }
    }
    for (const k of [...this.shown.keys()]) if (!seen.has(k)) this.shown.delete(k);
    this.stats.lines = lines;
    this.stats.faces = faces;
    return changed;
  }
}
