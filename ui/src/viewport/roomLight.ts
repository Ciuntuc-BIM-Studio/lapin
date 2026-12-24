/**
 * Light kept to its room and light bounced in the rooms, in the live 3D view (docs/plan-render.md, the live view after
 * S4): the part with no GPU in it. The rooms are the 3D view's `IfcSpace` volumes, as for the reflection probes (probes.ts,
 * one truth: the engine's Rooms); nothing here is saved.
 *
 * - **A lamp drawn without shadows lights only its room.** WebGL draws a few lamps with shadow maps (lights3d.ts: each
 *   draws the model once more and takes two of the 16 texture units); the rest lit through walls. Each of those gets its
 *   room's box (the room its light stands in, probes.ts roomAt), widened by a couple of centimetres, and the shader lets
 *   its light fall only inside: a wall's room face is lit, its outer face 8 cm or more away is not, the floor above is not.
 *   One box test a light a pixel, no texture, no drawing: cheaper than any shadow, exact for the walls round a room
 *   (the box of an L-shaped room also covers its corner outside; a door's opening stops the light at the door's plane).
 *   Lamps outside every room light as before.
 * - **The light bounced, by irradiance probes on the rooms.** A small grid of probes in every room near the eye (one
 *   every ~1.5 m, at most 8 × 8, at 1.6 m over the floor), each a 16 px cube of the room drawn with the view's lights, its
 *   light reduced to L1 spherical harmonics (Ramamoorthi and Hanrahan: four colours give the light from every side), laid
 *   in one small 3D texture; a face reads its room's probes in between (bilinear), turned by its normal: a ceiling above
 *   downlights takes the light the floor throws back. A second pass bakes the probes again with the first's light: two
 *   bounces. Made again only when the light or the model changes, never as the camera moves (no flicker), a few probes a
 *   frame, the nearest rooms first; a room shows its light only once its probes are all baked (the old look until then).
 *   Lamps' light only by default (a project without lamps looks as it did); or everything's, the sun and the sky through
 *   the windows included, which then takes the place of the sky's light inside the rooms.
 */

import { roomAt, distanceToBox, type ProbeRoom, type Vec3 } from './probes';
import type { RenderProfile, Bounce } from './render3d';

// ─── Lamps kept to their rooms ───────────────────────────────────────────

/** How far past a room's box (m) a lamp's light still falls fully (the box is the walls' inner faces), and over how much it fades. */
export const ROOM_MARGIN = 0.02;
export const ROOM_FADE = 0.04;

/** A light as the boxes read it: where it stands, and whether it has shadows (no box then: its shadow keeps it in). */
export interface BoxedLight { position: Vec3; shadowed: boolean }

/**
 * The boxes of a pool of lights in the shader's order, as the shader reads them: per light lo (x, y, z, 1 when kept to a
 * room, 0 not) and hi (x, y, z, 0). A light with shadows, standing in no room, or an empty place in the pool: not kept.
 */
export function lightBoxes(lights: readonly (BoxedLight | null)[], rooms: readonly ProbeRoom[], lo: Float32Array, hi: Float32Array): void {
  lo.fill(0); hi.fill(0);
  const n = Math.min(lights.length, lo.length / 4, hi.length / 4);
  for (let i = 0; i < n; i++) {
    const l = lights[i];
    if (!l || l.shadowed) continue;
    const r = roomAt(rooms, l.position);
    if (r < 0) continue;
    const room = rooms[r];
    lo.set([room.min[0] - ROOM_MARGIN, room.min[1] - ROOM_MARGIN, room.min[2] - ROOM_MARGIN, 1], 4 * i);
    hi.set([room.max[0] + ROOM_MARGIN, room.max[1] + ROOM_MARGIN, room.max[2] + ROOM_MARGIN, 0], 4 * i);
  }
}

/** How much of a lamp's light falls at a point, by its box (the shader's lapinInBox): 1 inside, fading to 0 over ROOM_FADE past it. */
export function inBox(p: Vec3, lo: readonly number[], hi: readonly number[]): number {
  if (lo[3] < 0.5) return 1;
  const d = Math.max(lo[0] - p[0], p[0] - hi[0], lo[1] - p[1], p[1] - hi[1], lo[2] - p[2], p[2] - hi[2]);
  const t = Math.min(1, Math.max(0, d / ROOM_FADE));
  return 1 - t * t * (3 - 2 * t);
}

// ─── The probes ──────────────────────────────────────────────────────────

/** How many rooms hold probes, how far apart they are, how many are baked a frame and in how many passes, by the profile and the chip. */
export interface GiBudget { rooms: number; spacing: number; perFrame: number; passes: number; cube: number }

/** The most rooms a frame reads (the realistic view's); the shader's table is this long. */
export const GI_ROOMS = 16;
/** The most probes along a room's side; a room's region of the atlas is this square. */
export const GI_SIDE = 8;
/** A probe's height over its room's floor (m): over tables and worktops, under a low room's half height. */
export const GI_HEIGHT = 1.6;

export function giBudget(profile: RenderProfile, weak: boolean): GiBudget | null {
  if (profile !== 'medium' && profile !== 'realistic') return null;
  if (weak) return { rooms: 6, spacing: 2.5, perFrame: 1, passes: 1, cube: 8 };
  if (profile === 'medium') return { rooms: 10, spacing: 2, perFrame: 2, passes: 1, cube: 16 };
  return { rooms: GI_ROOMS, spacing: 1.5, perFrame: 4, passes: 2, cube: 16 };
}

/**
 * How far the night (render3d.ts nightOf: 0 day, 1 night) may move for the bounced light to be baked again over its old light
 * (shown meanwhile, read by the second pass). Past it (dusk to dark, night to day) the old light is let go and every room is
 * baked from nothing: kept, the second pass would read the first pass's old light (the day's, at night) and carry it on into
 * the new one, a room left lit as by day at night until the bounced light is turned off and on.
 */
export const NIGHT_JUMP = 0.05;
export const nightJump = (before: number, after: number): boolean => Math.abs(after - before) > NIGHT_JUMP;

/** Whether the bounced light is on: a mode, a profile with probes, and (lamps only) lamps drawn. */
export function giActive(mode: Bounce, budget: GiBudget | null, lampsDrawn: number): boolean {
  if (!budget || mode === 'off') return false;
  return mode === 'all' || lampsDrawn > 0;
}

/** A room's probes: nx × ny cells over its box, each probe in its cell's middle, baked from `at` (moved inside an L-shaped room's floor). */
export interface GiGrid { nx: number; ny: number; z: number; at: Vec3[] }

/**
 * A room's grid of probes: `spacing` apart or a little closer, at most GI_SIDE a side (a hall's probes farther apart), at
 * GI_HEIGHT over the floor (half the height in a low room). A cell whose middle is outside the floor's outline (an L's
 * corner, a wall's thickness) bakes from the nearest cell inside: its texel is read by the faces near it, which are in the room.
 */
export function giGrid(room: ProbeRoom, spacing: number): GiGrid {
  const sx = room.max[0] - room.min[0], sy = room.max[1] - room.min[1];
  const nx = Math.max(1, Math.min(GI_SIDE, Math.round(sx / spacing))), ny = Math.max(1, Math.min(GI_SIDE, Math.round(sy / spacing)));
  const z = room.min[2] + Math.min(GI_HEIGHT, (room.max[2] - room.min[2]) / 2);
  const centres: Vec3[] = [];
  for (let j = 0; j < ny; j++) for (let i = 0; i < nx; i++) centres.push([room.min[0] + ((i + 0.5) * sx) / nx, room.min[1] + ((j + 0.5) * sy) / ny, z]);
  const inside = centres.map((c) => !room.inside || room.inside(c[0], c[1]));
  const kept = centres.filter((_, k) => inside[k]);
  const fallback: Vec3 = [(room.min[0] + room.max[0]) / 2, (room.min[1] + room.max[1]) / 2, z];
  const at = centres.map((c, k) => {
    if (inside[k] || !kept.length) return inside[k] ? c : fallback;
    let best = kept[0], bestD = Infinity;
    for (const q of kept) { const d = (q[0] - c[0]) ** 2 + (q[1] - c[1]) ** 2; if (d < bestD) { best = q; bestD = d; } }
    return best;
  });
  return { nx, ny, z, at };
}

/** A slot's place in the atlas: its region's corner (texels), slots in rows of eight. */
export function slotOrigin(slot: number): [number, number] {
  return [(slot % 8) * GI_SIDE, Math.floor(slot / 8) * GI_SIDE];
}

/** The atlas's size (texels) for so many slots: 3 layers deep (the L1 harmonics' twelve numbers, four a texel). */
export function atlasSize(slots: number): [number, number, number] {
  return [Math.min(8, Math.max(1, slots)) * GI_SIDE, Math.max(1, Math.ceil(slots / 8)) * GI_SIDE, 3];
}

/**
 * The rooms the shader reads, as its table: the baked slots' rooms, smallest first (where two boxes overlap, an L-shaped
 * room's corner over its neighbour, the smaller wins), each lo (x, y, z, -), hi (x, y, z, -) and grid (x0, y0, nx, ny).
 */
export function roomTable(entries: readonly { room: ProbeRoom; slot: number; grid: GiGrid }[], lo: Float32Array, hi: Float32Array, grid: Float32Array): number {
  lo.fill(0); hi.fill(0); grid.fill(0);
  const vol = (r: ProbeRoom) => (r.max[0] - r.min[0]) * (r.max[1] - r.min[1]) * (r.max[2] - r.min[2]);
  const sorted = [...entries].sort((a, b) => vol(a.room) - vol(b.room) || (a.room.id < b.room.id ? -1 : 1));
  const n = Math.min(sorted.length, lo.length / 4);
  for (let i = 0; i < n; i++) {
    const { room, slot, grid: g } = sorted[i];
    const [x0, y0] = slotOrigin(slot);
    lo.set([room.min[0], room.min[1], room.min[2], 0], 4 * i);
    hi.set([room.max[0], room.max[1], room.max[2], 0], 4 * i);
    grid.set([x0, y0, g.nx, g.ny], 4 * i);
  }
  return n;
}

/** The rooms near the eye, nearest first (their box's distance), at most `count`. */
export function nearRooms(rooms: readonly ProbeRoom[], eye: Vec3, count: number): ProbeRoom[] {
  return [...rooms].map((r) => ({ r, d: distanceToBox(eye, r) })).sort((a, b) => a.d - b.d || (a.r.id < b.r.id ? -1 : 1)).slice(0, count).map((x) => x.r);
}

/** One probe to bake: its slot and its cell (index into the slot's grid). */
export interface GiStep { slot: number; cell: number }

interface GiSlot { centre: Vec3 | null; cells: number; next: number; left: number; baked: boolean }

/**
 * The bake's order: `perFrame` probes a frame, a room at a time to its end, the nearest unbaked room first, then the
 * nearest stale one; each room `passes` times (the second reads the first's light: two bounces). A room is shown once its
 * first pass is done; made stale (the light, the model) it keeps its light until baked again.
 */
export class GiQueue {
  private slots: GiSlot[] = [];
  private current = -1;

  constructor(readonly passes = 1) {}

  /** A slot's room set (null: emptied): not baked. */
  set(slot: number, centre: Vec3 | null, cells = 0): void {
    while (this.slots.length <= slot) this.slots.push({ centre: null, cells: 0, next: 0, left: 0, baked: false });
    this.slots[slot] = { centre, cells, next: 0, left: centre ? this.passes : 0, baked: false };
    if (this.current === slot) this.current = -1;
  }

  /** Every room baked again (its light kept shown meanwhile); one in the middle of a pass finishes it, then does all its passes. */
  stale(): void {
    for (const s of this.slots) if (s.centre) s.left = this.passes + (s.next > 0 ? 1 : 0);
  }

  baked(slot: number): boolean { return this.slots[slot]?.baked ?? false; }

  get pending(): boolean { return this.slots.some((s) => s.centre && s.left > 0); }

  counts(): { baked: number; waiting: number } {
    let baked = 0, waiting = 0;
    for (const s of this.slots) { if (!s.centre) continue; if (s.baked) baked++; if (s.left > 0) waiting++; }
    return { baked, waiting };
  }

  /** This frame's probes (empty: nothing to bake); taken as done. */
  next(eye: Vec3, perFrame: number): GiStep[] {
    const out: GiStep[] = [];
    while (out.length < perFrame) {
      if (this.current < 0) {
        let best = -1, bestKey = Infinity;
        for (let i = 0; i < this.slots.length; i++) {
          const s = this.slots[i];
          if (!s.centre || s.left <= 0 || s.cells <= 0) continue;
          const key = (s.baked ? 1e9 : 0) + Math.hypot(s.centre[0] - eye[0], s.centre[1] - eye[1], s.centre[2] - eye[2]);
          if (key < bestKey) { best = i; bestKey = key; }
        }
        if (best < 0) break;
        this.current = best;
      }
      const s = this.slots[this.current];
      out.push({ slot: this.current, cell: s.next++ });
      if (s.next >= s.cells) { s.next = 0; s.left--; s.baked = true; this.current = -1; }
    }
    return out;
  }
}

// ─── The harmonics ───────────────────────────────────────────────────────

/** The real spherical harmonics' bands 0 and 1 (Y00 and the three Y1m's factor), and the cosine lobe's (π, 2π/3) folded in. */
export const SH_Y0 = 0.282095;
export const SH_Y1 = 0.488603;
export const SH_E0 = Math.PI * SH_Y0; // 0.886227
export const SH_E1 = ((2 * Math.PI) / 3) * SH_Y1; // 1.023328

/** L1 harmonics of radiance seen from a point: four colours (c0, then the y, z and x lobes). */
export type ShL1 = [Vec3, Vec3, Vec3, Vec3];

/** The harmonics of light arriving from directions (unit), each with its radiance and its solid angle. */
export function shProject(samples: readonly { dir: Vec3; rgb: Vec3; weight: number }[]): ShL1 {
  const c: ShL1 = [[0, 0, 0], [0, 0, 0], [0, 0, 0], [0, 0, 0]];
  for (const { dir: [x, y, z], rgb, weight } of samples) {
    const basis = [SH_Y0, SH_Y1 * y, SH_Y1 * z, SH_Y1 * x];
    for (let k = 0; k < 4; k++) for (let a = 0; a < 3; a++) c[k][a] += rgb[a] * basis[k] * weight;
  }
  return c;
}

/** The irradiance on a face turned to `n` (unit) from those harmonics (the shader's sum), never below 0. */
export function shIrradiance(c: ShL1, n: Vec3): Vec3 {
  const out: Vec3 = [0, 0, 0];
  for (let a = 0; a < 3; a++) out[a] = Math.max(0, SH_E0 * c[0][a] + SH_E1 * (c[1][a] * n[1] + c[2][a] * n[2] + c[3][a] * n[0]));
  return out;
}

/** The twelve numbers in the atlas's three layers (as the shader unpacks them): (c0, c1.r), (c1.gb, c2.rg), (c2.b, c3). */
export function shPack(c: ShL1): [number[], number[], number[]] {
  return [[...c[0], c[1][0]], [c[1][1], c[1][2], c[2][0], c[2][1]], [c[2][2], ...c[3]]];
}
