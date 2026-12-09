/**
 * What a Dimension tool's point holds on (forum topic 432, decision 2340): besides the snaps as they are, the references a
 * temporary dimension measures (near face, far face, core faces, centre of core, axis) of the wall, column or beam under the
 * cursor, the lines `view.dimLines` gives. ↓ and ↑ cycle the choice while a point is asked, the bar shows it, and it is kept
 * for the next time; the point goes onto that line and the engine is told which element it holds on (`holds`), so a dimension
 * placed with the tool is the one a temporary dimension makes. Pure, but for the lines' cache and the choice's store.
 */

import type { Vec2 } from '../../platform/module';
import { coreCentreOf, distinctCore, isCurved, type DimLineInfo } from '../../viewport/lineDims';

/** The references a point may be held on; null in the cycle: the snaps as they are (today's way, the default). */
export type HoldPlace = 'near face' | 'far face' | 'near core face' | 'far core face' | 'core centre' | 'axis';
export const HOLD_CYCLE: readonly (HoldPlace | null)[] = [null, 'near face', 'far face', 'near core face', 'far core face', 'core centre', 'axis'];
export const HOLD_LABELS: Record<HoldPlace | 'snap', string> = {
  snap: 'As snapped',
  'near face': 'Near face',
  'far face': 'Far face',
  'near core face': 'Near core face',
  'far core face': 'Far core face',
  'core centre': 'Centre of core',
  axis: 'Axis',
};
/** What the cursor says it holds on (translated whole). */
export const HOLD_TIPS: Record<HoldPlace, string> = {
  'near face': 'Holds on the near face (↓ ↑ to change)',
  'far face': 'Holds on the far face (↓ ↑ to change)',
  'near core face': 'Holds on the near core face (↓ ↑ to change)',
  'far core face': 'Holds on the far core face (↓ ↑ to change)',
  'core centre': 'Holds on the centre of the core (↓ ↑ to change)',
  axis: 'Holds on the axis (↓ ↑ to change)',
};

/** The next choice in the cycle (`step` 1: on, −1: back). */
export function nextHold(cur: HoldPlace | null, step: 1 | -1): HoldPlace | null {
  const i = HOLD_CYCLE.indexOf(cur);
  const n = HOLD_CYCLE.length;
  return HOLD_CYCLE[(((i < 0 ? 0 : i) + step) % n + n) % n];
}

/** A point held: where it goes, the element it holds on, what it is there, and the line it lies on (for the cursor). */
export interface Held { point: Vec2; element: string; what: HoldPlace; line: [Vec2, Vec2] }

const sub = (p: Vec2, q: Vec2): Vec2 => ({ x: p.x - q.x, y: p.y - q.y });
const dot = (p: Vec2, q: Vec2) => p.x * q.x + p.y * q.y;

/**
 * The reference `place` of the element under `at` (within `tol` of its faces and its ends), the point on it square from `at`;
 * null when no straight wall, column or beam is there. Of two lines there (a column's two, a T), the one across the string's
 * direction `along` when there is one, else the one whose face is nearest. Near and far: toward the previous point `base` when
 * there is one beyond the element, else toward the cursor. A place the element does not have stands for the nearest it has: a
 * core face for a one-layer wall is its face, the centre of a core on the axis is the axis.
 */
export function holdAt(lines: readonly DimLineInfo[], at: Vec2, place: HoldPlace, o: { tol: number; base?: Vec2 | null; along?: Vec2 | null }): Held | null {
  let best: { w: DimLineInfo; o: Vec2; d: Vec2; n: Vec2; len: number; s: number; y: number; score: number } | null = null;
  for (const w of lines) {
    if (isCurved(w)) continue;
    const v = sub(w.b, w.a), len = Math.hypot(v.x, v.y);
    if (!(len > 1e-9)) continue;
    const d = { x: v.x / len, y: v.y / len }, n = { x: -d.y, y: d.x };
    const s = dot(sub(at, w.a), d), y = dot(sub(at, w.a), n);
    const lo = Math.min(...w.faces), hi = Math.max(...w.faces);
    // A column's line runs through its point only: its section's other faces bound it along.
    const along = w.kind === 'column' ? Math.max(Math.abs(lo), Math.abs(hi)) : 0;
    if (s < -o.tol - along || s > len + o.tol + along || y < lo - o.tol || y > hi + o.tol) continue;
    const near = Math.min(Math.abs(y - lo), Math.abs(y - hi));
    const score = o.along ? near - 10 * Math.abs(d.x * o.along.y - d.y * o.along.x) : near;
    if (!best || score < best.score - 1e-9) best = { w, o: w.a, d, n, len, s, y, score };
  }
  if (!best) return null;
  const { w, d, n, s } = best;
  // Near: toward the previous point when it lies beyond the element, else toward the cursor.
  const lo = Math.min(...w.faces), hi = Math.max(...w.faces);
  const yb = o.base ? dot(sub(o.base, w.a), n) : null;
  const ref = yb != null && (yb < lo - 1e-6 || yb > hi + 1e-6) ? yb : best.y;
  const byNear = (p: readonly number[]) => [...p].sort((a, b) => Math.abs(a - ref) - Math.abs(b - ref));
  const [nf, ff] = byNear(w.faces);
  const core = distinctCore(w.faces, w.core) ?? w.faces;
  const [nc, fc] = byNear(core);
  const off = place === 'near face' ? nf : place === 'far face' ? ff : place === 'near core face' ? nc : place === 'far core face' ? fc
    : place === 'core centre' ? coreCentreOf(w) : 0;
  const at2 = (sAt: number) => ({ x: w.a.x + d.x * sAt + n.x * off, y: w.a.y + d.y * sAt + n.y * off });
  return { point: at2(s), element: w.id, what: place, line: [at2(0), at2(best.len)] };
}
