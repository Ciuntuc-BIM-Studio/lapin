/**
 * A T-wall placed by a temporary dimension (forum topic 509, post 4): a selected straight wall whose end stands on another
 * straight wall between that wall's ends (a T, the selected wall its stem) gets a dimension along the host, on the stem's
 * side, from the stem (its near face, far face, core faces, centre of core or axis, as the dimension reference says; a click on
 * its dot cycles them) to the host's nearest free end, its end face. A value typed moves the stem along the host by
 * element.transform's move, as dragging it does: its end stays on the host and the joins stay (decision 1180), one undo step.
 * A host whose two ends are joined has no free end: the walls at its corners are parallel to the stem, and the stem's own
 * dimensions across already measure to them.
 *
 * Pure: places along the host's axis in metres from its start.
 */

import type { Vec2 } from '../../platform/module';
import { defaultIndex, frameOf, isCurved, places, type DimLineInfo, type DimPick, type DimRef, type Host } from '../../viewport/lineDims';

/** One stem-to-free-end dimension: `a` the host's free end, `b` the stem's place, along the host from its start. */
export interface HostEndDim {
  key: string;
  /** The stem's end on the host. */
  end: 'start' | 'end';
  host: { id: string; name: string };
  /** The host's frame: its start, direction and left normal; the face the stem stands on, metres left of its axis, and that side. */
  o: Vec2; d: Vec2; n: Vec2; y: number; side: 1 | -1;
  /** Which end of the host is measured to. */
  hostEnd: 'start' | 'end';
  ownOptions: { what: string; at: number }[]; own: number; ownWhat: string;
  a: number; b: number; value: number;
}

const sub = (p: Vec2, q: Vec2): Vec2 => ({ x: p.x - q.x, y: p.y - q.y });
const dot = (p: Vec2, q: Vec2) => p.x * q.x + p.y * q.y;
const cross = (p: Vec2, q: Vec2) => p.x * q.y - p.y * q.x;
/** The sine of the angle below which two walls are parallel (no T). */
const PARALLEL = 0.02;
/** An end within this (m) of the host's line stands on it; a T's end further than this from the host's ends. */
const ON = 1e-3;

/** The stem's dimensions to the free ends of the walls its ends stand on. */
export function hostEndDims(stem: Host, lines: DimLineInfo[], picks: Record<string, DimPick>, mode: DimRef): HostEndDim[] {
  const fs = frameOf(stem);
  if (!(fs.length > 1e-3) || !stem.joins) return [];
  const out: HostEndDim[] = [];
  for (const end of ['start', 'end'] as const) {
    const p = end === 'start' ? stem.a : stem.b;
    const other = end === 'start' ? stem.b : stem.a;
    for (const id of stem.joins[end]) {
      const h = lines.find((w) => w.id === id);
      if (!h || h.id === stem.id || isCurved(h)) continue;
      const f = frameOf({ id: h.id, a: h.a, b: h.b, ref: 0, faces: h.faces });
      if (!(f.length > 1e-3)) continue;
      const c = cross(f.d, fs.d);
      if (Math.abs(c) <= PARALLEL) continue;
      // The stem's end between the host's ends (a T, not a corner), the stem off to one side.
      const sEnd = dot(sub(p, f.o), f.d);
      if (sEnd < ON || sEnd > f.length - ON) continue;
      const across = dot(sub(other, f.o), f.n);
      if (Math.abs(across) < ON) continue;
      const side: 1 | -1 = across > 0 ? 1 : -1;
      const joins = h.joins ?? { start: [], end: [], path: [] };
      const free = (['start', 'end'] as const).filter((e) => !joins[e].length);
      if (!free.length) continue;
      const y = side > 0 ? Math.max(...h.faces) : Math.min(...h.faces);
      // Where the line yw left of the stem's axis meets the host's face on the stem's side, metres along the host.
      const fo = { x: f.o.x + f.n.x * y, y: f.o.y + f.n.y * y };
      const ns = fs.n;
      const at = (yw: number) => { const q = { x: stem.a.x + ns.x * yw, y: stem.a.y + ns.y * yw }; return cross(sub(q, fo), fs.d) / c; };
      // The nearer free end (the start on a tie).
      const hostEnd = free.length === 1 ? free[0] : (Math.abs(sEnd) <= Math.abs(f.length - sEnd) ? 'start' : 'end');
      const sT = hostEnd === 'start' ? 0 : f.length;
      const key = `h:${end}`;
      const ownOptions = places(at, { id: stem.id ?? '', name: '', a: stem.a, b: stem.b, faces: stem.faces, core: stem.core, coreCentre: stem.coreCentre }, sT);
      const own = (((picks[key]?.own ?? defaultIndex(ownOptions, mode)) % ownOptions.length) + ownOptions.length) % ownOptions.length;
      const b = ownOptions[own].at;
      out.push({
        key, end, host: { id: h.id, name: h.name }, o: f.o, d: f.d, n: f.n, y, side, hostEnd, ownOptions, own, ownWhat: ownOptions[own].what,
        a: sT, b, value: Math.abs(b - sT),
      });
    }
  }
  return out;
}

/** A place in the dimension's frame: `s` along the host from its start, `t` metres off the face on the stem's side. */
export const hostEndPoint = (d: HostEndDim, s: number, t: number): Vec2 => {
  const off = d.y + d.side * t;
  return { x: d.o.x + d.d.x * s + d.n.x * off, y: d.o.y + d.d.y * s + d.n.y * off };
};

/**
 * The stem's displacement [x, y] (m) along the host so that the dimension reads `value`, for element.transform's move; null
 * when it already does, or cannot.
 */
export function hostEndMove(d: HostEndDim, value: number): [number, number] | null {
  if (!(value >= 0)) return null;
  const sgn = d.b - d.a >= 0 ? 1 : -1;
  const by = d.a + sgn * value - d.b;
  if (Math.abs(by) < 1e-9) return null;
  return [d.d.x * by, d.d.y * by];
}
