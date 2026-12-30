/**
 * A curved wall's temporary dimensions in plan (forum topic 399), as a straight wall's lengths (forum topic 240, lineDims.ts):
 * its length along each face (or core face, centre of core or axis, as the dimension reference says) as the arc runs, from the
 * face of the straight wall joined at each end that the face really runs to (a T: its near face; a corner: the near face inside,
 * the far face outside), else from its own end; and its radius, from the centre to its reference line (the line it keeps, else
 * its axis; to its axis or centre of core when the reference is that). Each witness end cycles on a click, as a straight
 * wall's; a length typed turns its free end (else its end) about the centre, the radius kept; a radius typed keeps the centre
 * and the angles; and its angle (GitHub #387), the arc's sweep about the centre, typed as the engine's
 * `architecture.setWallArcAngle` (the centre and the radius kept, the end that turns chosen as a length's: `angleEndMoves`).
 * Pure: WallTempDims draws and commits what this works out.
 */

import type { Vec2 } from '../platform/module';
import { arcFrame, arcWithEndAngle, arcWithRadius, tangentAt, arcLength, type Arc } from './arc';
import { coreCentreOf, distinctCore, isCurved, type DimLineInfo, type DimPick, type DimRef, type Joins } from './lineDims';

/** A curved wall measured: its axis, its reference `ref` metres left of it, its faces, core faces and joins. */
export interface ArcHost { id: string; axis: Arc; ref: number; faces: [number, number]; core?: [number, number]; coreCentre?: number; joins: Joins }

/**
 * One dimension of a curved wall: a length (`a`, `b` metres along the line `y` left of the axis, from the arc's start, on the
 * circle of radius `radius`), its radius (`a` 0 at the centre, `b` the radius to the line `y`), or its angle (`a`, `b` the
 * ends' directions from the centre, radians in the plan; `value` in degrees).
 */
export interface ArcDim {
  key: string; kind: 'arcLength' | 'radius' | 'angle';
  /** A length's side (1: the wall's left, −1: its right). */
  side?: 1 | -1;
  /** The line measured, metres left of the axis, and its radius. */
  y: number; radius: number;
  options: { what: string; at: number }[]; opt: number;
  ownOptions: { what: string; at: number }[]; own: number; ownWhat: string;
  a: number; b: number; value: number;
}

const sub = (p: Vec2, q: Vec2): Vec2 => ({ x: p.x - q.x, y: p.y - q.y });
const dot = (p: Vec2, q: Vec2) => p.x * q.x + p.y * q.y;
const unit = (p: Vec2): Vec2 => { const l = Math.hypot(p.x, p.y) || 1; return { x: p.x / l, y: p.y / l }; };
const pickOf = (n: number, i: number) => ((i % n) + n) % n;

/** The arc's circle: its centre, its axis's radius, which way it turns (1 anticlockwise), the start's angle and its sweep. */
export function circleOf(h: ArcHost) {
  const f = arcFrame(h.axis);
  // `y` left of the axis lies on the circle of radius r + k·y: k = 1 when the arc bulges to its left (the centre on its right).
  const k = Math.sign(h.axis.rise);
  return { centre: f.centre, r: f.r, sense: f.sense, start: f.start, sweep: f.sweep, radiusAt: (y: number) => f.r + k * y };
}

/** A point `y` left of the axis at `phi` radians along it from the start (`out` metres further from the centre). */
export function arcPoint(h: ArcHost, y: number, phi: number, out = 0): Vec2 {
  const c = circleOf(h), R = c.radiusAt(y) + out, t = c.start + c.sense * phi;
  return { x: c.centre.x + Math.cos(t) * R, y: c.centre.y + Math.sin(t) * R };
}

/** The radian along the arc from its start where the circle of radius `R` meets the line `yw` left of a straight wall's axis, nearest `near`. */
function meet(h: ArcHost, R: number, w: DimLineInfo, yw: number, near: number): number | null {
  const c = circleOf(h);
  const dw = unit(sub(w.b, w.a)), nw = { x: -dw.y, y: dw.x };
  const p0 = { x: w.a.x + nw.x * yw, y: w.a.y + nw.y * yw };
  const q = sub(p0, c.centre), bq = dot(dw, q), disc = bq * bq - (dot(q, q) - R * R);
  if (disc < 0) return null;
  let best: number | null = null;
  for (const l of [-bq - Math.sqrt(disc), -bq + Math.sqrt(disc)]) {
    const p = { x: p0.x + dw.x * l, y: p0.y + dw.y * l };
    let phi = c.sense * (Math.atan2(p.y - c.centre.y, p.x - c.centre.x) - c.start);
    phi -= 2 * Math.PI * Math.round((phi - near) / (2 * Math.PI));
    if (best == null || Math.abs(phi - near) < Math.abs(best - near)) best = phi;
  }
  return best;
}

/** The line a length runs along on a side, metres left of the axis: its face, core face, centre of core or axis. */
function lengthLine(h: ArcHost, side: 1 | -1, mode: DimRef): number {
  if (mode === 'axis') return 0;
  if (mode === 'coreCentre') return coreCentreOf(h);
  const p = mode === 'core' ? h.core ?? h.faces : h.faces;
  return side > 0 ? Math.max(...p) : Math.min(...p);
}

/** The curved wall's dimensions: its lengths along its sides and its radius. */
export function arcDims(h: ArcHost, lines: DimLineInfo[], picks: Record<string, DimPick>, mode: DimRef): ArcDim[] {
  const c = circleOf(h);
  if (!(c.r > 1e-6) || !(c.sweep > 1e-6)) return [];
  const byId = new Map(lines.map((w) => [w.id, w]));
  const total = arcLength(h.axis);
  const out: ArcDim[] = [];
  const sides: (1 | -1)[] = mode === 'axis' || mode === 'coreCentre' ? [1] : [1, -1];
  for (const side of sides) {
    const y = lengthLine(h, side, mode), R = c.radiusAt(y);
    if (!(R > 1e-6)) continue;
    const endPlaces = (end: 'start' | 'end'): { what: string; at: number }[] & { pick?: number } => {
      const phiE = end === 'start' ? 0 : c.sweep, inward = end === 'start' ? 1 : -1;
      const w = (h.joins[end] ?? []).map((id) => byId.get(id)).find((x) => !!x && !isCurved(x));
      const own = Object.assign([{ what: 'end', at: phiE * R }], { pick: 0 });
      if (!w) return own;
      const at = (yw: number) => { const p = meet(h, R, w, yw, phiE); return p == null ? null : p * R; };
      const byInward = (p: number[]) => p.map(at).filter((v): v is number => v != null).sort((u, v) => inward * (v - u));
      const faces = byInward(w.faces);
      if (faces.length < 2) return own;
      const opts = [{ what: 'near face', at: faces[0] }, { what: 'far face', at: faces[1] }];
      const core = distinctCore(w.faces, w.core);
      if (core) { const cs = byInward(core); if (cs.length === 2) opts.push({ what: 'near core face', at: cs[0] }, { what: 'far core face', at: cs[1] }); }
      const cc = coreCentreOf(w), atCc = Math.abs(cc) > 1e-6 ? at(cc) : null;
      if (atCc != null) opts.push({ what: 'core centre', at: atCc });
      const atAxis = at(0);
      if (atAxis != null) opts.push({ what: 'axis', at: atAxis });
      // A corner (the two walls end there): the side the other turns toward runs to its near face, the outer side to its far face.
      const corner = (w.joins?.start ?? []).includes(h.id) ? 1 : (w.joins?.end ?? []).includes(h.id) ? -1 : 0;
      const dw = unit(sub(w.b, w.a));
      const t = tangentAt(h.axis, end === 'start' ? 0 : total), n = { x: -t.y, y: t.x };
      const inner = corner === 0 || dot({ x: dw.x * corner, y: dw.y * corner }, n) * side > 0;
      const find = (what: string) => opts.findIndex((x) => x.what === what);
      const face = (kind: 'face' | 'core face') => find(`${inner ? 'near' : 'far'} ${kind}`);
      const pick = mode === 'axis' ? find('axis')
        : mode === 'coreCentre' ? (find('core centre') >= 0 ? find('core centre') : find('axis'))
          : mode === 'core' && face('core face') >= 0 ? face('core face') : face('face');
      return Object.assign(opts, { pick: Math.max(0, pick) });
    };
    const key = `a:${sides.length === 1 ? 'axis' : side > 0 ? 'left' : 'right'}`;
    const options = endPlaces('start'), ownOptions = endPlaces('end');
    const opt = pickOf(options.length, picks[key]?.opt ?? options.pick ?? 0);
    const own = pickOf(ownOptions.length, picks[key]?.own ?? ownOptions.pick ?? 0);
    const a = options[opt].at, b = ownOptions[own].at;
    if (!(Math.abs(b - a) > 1e-3)) continue;
    out.push({ key, kind: 'arcLength', side, y, radius: R, options: [...options], opt, ownOptions: [...ownOptions], own, ownWhat: ownOptions[own].what, a, b, value: Math.abs(b - a) });
  }

  // The radius: to the reference line (the line kept, else the axis), the axis, the centre of core, the faces, as the dot cycles.
  const lines2: { what: string; y: number }[] = [{ what: Math.abs(h.ref) > 1e-9 ? 'reference' : 'axis', y: h.ref }];
  const [inner, outer] = [...h.faces].sort((u, v) => c.radiusAt(u) - c.radiusAt(v));
  lines2.push({ what: 'inner face', y: inner }, { what: 'outer face', y: outer });
  const core = distinctCore(h.faces, h.core);
  if (core) { const [ci, co] = [...core].sort((u, v) => c.radiusAt(u) - c.radiusAt(v)); lines2.push({ what: 'inner core face', y: ci }, { what: 'outer core face', y: co }); }
  const cc = coreCentreOf(h);
  if (Math.abs(cc) > 1e-6 && Math.abs(cc - h.ref) > 1e-6) lines2.push({ what: 'core centre', y: cc });
  if (Math.abs(h.ref) > 1e-9) lines2.push({ what: 'axis', y: 0 });
  const find = (w: string) => lines2.findIndex((x) => x.what === w);
  const byMode = mode === 'axis' ? find('axis') : mode === 'coreCentre' ? (find('core centre') >= 0 ? find('core centre') : find('axis')) : 0;
  const own = pickOf(lines2.length, picks['r']?.own ?? Math.max(0, byMode));
  const ry = lines2[own].y, rr = c.radiusAt(ry);
  const ownOptions = lines2.map((x) => ({ what: x.what, at: c.radiusAt(x.y) }));
  if (rr > 1e-6) out.push({
    key: 'r', kind: 'radius', y: ry, radius: rr, options: [{ what: 'centre', at: 0 }], opt: 0, ownOptions, own, ownWhat: lines2[own].what,
    a: 0, b: rr, value: rr,
  });
  // Its angle (GitHub #387): about the centre, from the start's direction round to the end's, as the arc turns.
  const lineR = c.radiusAt(h.ref);
  out.push({
    key: 'angle', kind: 'angle', y: h.ref, radius: lineR, options: [{ what: 'start', at: 0 }], opt: 0, ownOptions: [{ what: 'end', at: 0 }], own: 0, ownWhat: 'end',
    a: c.start, b: c.start + c.sense * c.sweep, value: (c.sweep * 180) / Math.PI,
  });
  return out;
}

/**
 * Which end an angle typed turns (GitHub #387), as the engine's `WallArc.StartMoves` and a length typed here: its end, unless
 * only its start is free.
 */
export const angleEndMoves = (h: ArcHost): 'start' | 'end' => (h.joins.start.length === 0 && h.joins.end.length > 0 ? 'start' : 'end');

/** The angle typed, checked: degrees above 0 and under 360, other than what it reads; else null. */
export function angleToCommit(d: ArcDim, value: number): number | null {
  if (d.kind !== 'angle' || !Number.isFinite(value) || !(value >= 0.01 && value <= 359.99)) return null;
  return Math.abs(value - d.value) < 1e-9 ? null : value;
}

/**
 * The axis once a length reads `value` (forum topic 399): its free end turned about the centre (else its end; the start when
 * only that is free), the radius kept; null when it already reads so or the arc would close or vanish.
 */
export function commitArcLength(h: ArcHost, d: ArcDim, value: number): Arc | null {
  if (d.kind !== 'arcLength' || !(value > 0) || !(d.radius > 0)) return null;
  const c = circleOf(h);
  const by = ((value - d.value) / d.radius) * (d.b >= d.a ? 1 : -1);
  if (Math.abs(by) < 1e-9) return null;
  const sweep = c.sweep + by;
  if (!(sweep > 1e-4) || !(sweep < 2 * Math.PI - 1e-4)) return null;
  const startMoves = h.joins.start.length === 0 && h.joins.end.length > 0;
  return arcWithEndAngle(h.axis, startMoves ? 'start' : 'end', h.axis.a, (sweep * 180) / Math.PI).arc;
}

/** The axis once the radius reads `value`: the centre and the angles kept; null when it already reads so or cannot. */
export function commitRadius(h: ArcHost, d: ArcDim, value: number): Arc | null {
  if (d.kind !== 'radius' || !(value > 0)) return null;
  const c = circleOf(h);
  const r = c.r + (value - d.value);
  if (Math.abs(value - d.value) < 1e-9 || !(r > 1e-3)) return null;
  // Every face must keep a radius above zero.
  if (Math.min(...h.faces.map((y) => r + Math.sign(h.axis.rise) * y)) <= 1e-3) return null;
  return arcWithRadius(h.axis, r);
}
