/**
 * A selected straight wall's junction row (forum topic 509): a chain of temporary dimensions along one of its faces, broken
 * at the faces of every wall that meets it (a T, a crossing, a corner), so the clear widths between the walls it passes
 * through read at once: overhang | wall | clear width | wall | overhang. The walls meeting it are the ones a door's or a
 * window's temporary dimensions measure to (architecture.openingReferences asked with the wall's id: the same junction
 * detection, decision 511); openings are left out. Where each break stands follows the dimension reference (decision 738):
 * a wall's faces (faces, reference line), its core faces (faces of core, else its faces), its centre of core or its axis.
 * The face chosen is the one more walls meet (an outer wall's inside), the left on a tie, as an opening's dimensions choose.
 *
 * Pure: positions along the wall's axis in metres from its start, as openingReferences gives them.
 */

import type { DimRef } from '../../viewport/lineDims';
import { chooseSide, type OpeningRefs, type Side } from './openingDims';

/** Places closer than this (m) are one: a corner wall's far face where the wall ends. */
const SAME = 5e-4;

export interface JunctionRow {
  side: Side;
  /** The face's line, metres left of the axis. */
  y: number;
  /** The breaks along the face, sorted, the face's two ends first and last. */
  breaks: { s: number; what: string; wall?: string }[];
  /** The pieces between consecutive breaks. */
  segments: { a: number; b: number; value: number }[];
}

/**
 * An angled wall meeting the host (its axes on the host's two faces differ) breaks the row once, not twice: at the face on the
 * obtuse side, where its room-side face meets the host, because the width it cuts along the host's face changes with the angle
 * and nobody sets out from it (forum topic 509, post 4). A perpendicular wall's thickness is a real number and stays. `lean` is
 * where its axis moves, along the host, going away from the host on the row's side.
 */
function angledPlaces(places: { s: number; what: string }[], lean: number): { s: number; what: string }[] {
  if (places.length !== 2) return places;
  const [lo, hi] = places[0].s <= places[1].s ? [places[0], places[1]] : [places[1], places[0]];
  return [lean > 0 ? lo : hi];
}

/** Where a meeting wall breaks the row, as the reference says. */
function placesOf(on: { faces: number[]; core?: number[]; axis: number }, mode: DimRef): { s: number; what: string }[] {
  if (mode === 'axis') return [{ s: on.axis, what: 'axis' }];
  if (mode === 'coreCentre') {
    const c = on.core ?? on.faces;
    return [{ s: (Math.min(...c) + Math.max(...c)) / 2, what: 'core centre' }];
  }
  const p = mode === 'core' && on.core?.length === 2 ? on.core : on.faces;
  const what = p === on.core ? 'core face' : 'face';
  return p.map((s) => ({ s, what }));
}

/**
 * The junction row of a straight wall, or null when no wall meets it between its ends (its length already says it all) or
 * the wall is curved.
 */
export function junctionRow(r: OpeningRefs | null, mode: DimRef): JunctionRow | null {
  if (!r || r.curved || !r.walls?.length || !r.faces) return null;
  const side = chooseSide(r);
  const ends = r.ends?.[side];
  if (ends?.length !== 2) return null;
  const lo = Math.min(...ends), hi = Math.max(...ends);
  const breaks: JunctionRow['breaks'] = [{ s: lo, what: 'end' }, { s: hi, what: 'end' }];
  for (const w of r.walls) {
    if (!w.sides.includes(side)) continue;
    const other = w[side === 'left' ? 'right' : 'left'];
    const lean = Number.isFinite(other?.axis) ? w[side].axis - other.axis : 0;
    const places = placesOf(w[side], mode);
    for (const p of Math.abs(lean) > SAME ? angledPlaces(places, lean) : places) {
      if (!Number.isFinite(p.s) || p.s < lo - SAME || p.s > hi + SAME) continue;
      if (breaks.some((b) => Math.abs(b.s - p.s) < SAME)) continue;
      breaks.push({ ...p, wall: w.id });
    }
  }
  breaks.sort((a, b) => a.s - b.s);
  if (!breaks.some((b) => b.s > lo + SAME && b.s < hi - SAME)) return null;
  const segments = breaks.slice(1).map((b, i) => ({ a: breaks[i].s, b: b.s, value: b.s - breaks[i].s }));
  return { side, y: r.faces[side], breaks, segments };
}

/**
 * A wall free at both ends has the same overall length on both faces: one is enough (forum topic 509, post 4). The right's is
 * dropped when it stands where, and reads what, the left's does.
 */
export function withoutTwinLength<T extends { kind: string; side?: number; a: number; b: number; value: number }>(dims: T[]): T[] {
  const left = dims.filter((d) => d.kind === 'length' && (d.side ?? 1) > 0);
  const same = (x: T, y: T) => Math.abs(x.a - y.a) < SAME && Math.abs(x.b - y.b) < SAME && Math.abs(x.value - y.value) < SAME;
  return dims.filter((d) => !(d.kind === 'length' && (d.side ?? 1) < 0 && left.some((l) => same(l, d))));
}
