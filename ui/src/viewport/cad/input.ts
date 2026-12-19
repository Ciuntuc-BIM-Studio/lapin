/**
 * Typed input on the command line (the old Lapin's forms): x,y absolute;
 * @dx,dy relative to the last point; @d<deg relative polar; d<deg absolute
 * polar; @ the last point; a bare number is a distance toward the cursor.
 * Numbers are in the project's unit (mm, cm, m, feet or inches), as the live
 * length beside the cursor reads them: @4000,4000 is 4 m by 4 m in a project in
 * millimetres. Ortho squares a point to its base; polar tracking rounds its angle.
 */

import type { Vec2 } from '../../platform/module';
import { parseLength, unit } from '../../engine/unitsStore';
import { fromFrame, isIdentity, toFrame, type Frame } from '../../app/frame';

export type Parsed = { kind: 'point'; pt: Vec2 } | { kind: 'distance'; d: number };

const NUM = String.raw`[-+]?(?:\d+\.?\d*|\.\d+)`;
const CART = new RegExp(String.raw`^(${NUM})\s*,\s*(${NUM})$`);
const POLAR = new RegExp(String.raw`^(${NUM})\s*<\s*(${NUM})$`);
const BARE = new RegExp(String.raw`^${NUM}$`);

/**
 * In a UCS (decision 445), x,y and d<deg are in its axes from its origin, and @dx,dy and @d<deg turn with them;
 * the point comes back in the plan.
 */
export function parseCoordinateInput(text: string, o: { last: Vec2 | null; frame?: Frame | null }): Parsed | null {
  const f = o.frame && !isIdentity(o.frame) ? o.frame : null;
  if (!f) return parseInPlan(text, o.last);
  const r = parseInPlan(text, o.last ? toFrame(f, o.last) : null);
  return r?.kind === 'point' ? { kind: 'point', pt: fromFrame(f, r.pt) } : r;
}

function parseInPlan(text: string, last: Vec2 | null): Parsed | null {
  const o = { last };
  let t = text.trim();
  if (!t) return null;
  const abs = t.startsWith('#');
  const rel = !abs && t.startsWith('@');
  if (abs) t = t.slice(1).trim();
  if (rel) {
    if (!o.last) return null;
    t = t.slice(1).trim();
    if (!t) return { kind: 'point', pt: { ...o.last } };
  }
  const base = rel && o.last ? o.last : { x: 0, y: 0 };
  // Feet and inches (3'6", 42", 3'-4 1/2") or a fraction in an imperial project (5 3/8, 1/2; forum topic 547): a distance,
  // x,y of them, or d<deg; in an imperial project a bare number is feet (inches in a project in inches).
  const feet = unit() === 'ft-in' || unit() === 'in';
  const imperial = /['"″′]/.test(t) || (feet && t.includes('/'));
  const metric = unit() === 'mm' ? 0.001 : unit() === 'cm' ? 0.01 : 1;
  const len = (s: string): number | null => (feet ? parseLength(s) : Number(s) * metric);
  if (imperial) {
    const polar = t.split('<');
    if (polar.length === 2) {
      const d = parseLength(polar[0]), deg = polar[1].trim();
      if (d == null || !BARE.test(deg)) return null;
      const a = (Number(deg) * Math.PI) / 180;
      return { kind: 'point', pt: { x: base.x + d * Math.cos(a), y: base.y + d * Math.sin(a) } };
    }
    const parts = t.split(',');
    if (parts.length === 2) { const x = parseLength(parts[0]), y = parseLength(parts[1]); return x != null && y != null ? { kind: 'point', pt: { x: base.x + x, y: base.y + y } } : null; }
    const d = parts.length === 1 && polar.length === 1 ? parseLength(t) : null;
    return d != null && !rel ? { kind: 'distance', d } : null;
  }
  let m = CART.exec(t);
  if (m) return { kind: 'point', pt: { x: base.x + (len(m[1]) ?? 0), y: base.y + (len(m[2]) ?? 0) } };
  m = POLAR.exec(t);
  if (m) {
    const d = len(m[1]) ?? 0, a = (Number(m[2]) * Math.PI) / 180;
    return { kind: 'point', pt: { x: base.x + d * Math.cos(a), y: base.y + d * Math.sin(a) } };
  }
  if (!rel && BARE.test(t)) return { kind: 'distance', d: len(t) ?? 0 };
  return null;
}

/** A plain number typed (an angle, a factor, a count): never read in the project's unit; a comma may be the decimal mark (not where x,y could be meant). */
export function parseScalar(text: string, comma = true): number | null {
  let t = text.trim().replace(/°$/, '');
  if (comma) t = t.replace(',', '.');
  return BARE.test(t) ? Number(t) : null;
}

/** The point squared to its base: along the dominant axis (the UCS's, when one is given). */
export function applyOrtho(base: Vec2, p: Vec2, frame?: Frame | null): Vec2 {
  if (frame && !isIdentity(frame)) return fromFrame(frame, applyOrtho(toFrame(frame, base), toFrame(frame, p)));
  return Math.abs(p.x - base.x) >= Math.abs(p.y - base.y) ? { x: p.x, y: base.y } : { x: base.x, y: p.y };
}

/** The point at the same distance from its base, its angle rounded to the step (degrees). */
export function applyPolar(base: Vec2, p: Vec2, stepDeg: number): Vec2 {
  const d = Math.hypot(p.x - base.x, p.y - base.y);
  const step = (stepDeg * Math.PI) / 180;
  const a = Math.round(Math.atan2(p.y - base.y, p.x - base.x) / step) * step;
  return { x: base.x + d * Math.cos(a), y: base.y + d * Math.sin(a) };
}

/** A distance from a point toward a target (+x when they coincide). */
export function pointAlong(from: Vec2, toward: Vec2, d: number): Vec2 {
  const dx = toward.x - from.x, dy = toward.y - from.y, l = Math.hypot(dx, dy);
  return l < 1e-12 ? { x: from.x + d, y: from.y } : { x: from.x + (dx / l) * d, y: from.y + (dy / l) * d };
}
