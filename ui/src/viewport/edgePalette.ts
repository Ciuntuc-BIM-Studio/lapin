/**
 * The edge palette (forum topic 375, decision 1135; Archicad's pet palette for an edge or a node): a click, not a drag, on a
 * selected element's side (its middle grip, a curved side's round grip, a wall's arc grip, or anywhere along the side in a plan)
 * or on one of its corners offers what can be done there, as icons floating beside the point (shell/EdgePalette.tsx):
 *
 * - A side: Insert new node (at the point clicked; a wall or a beam is split there), Curve edge (the arc through the cursor, then
 *   a click), Edit segment using tangent (the arc kept tangent to the neighbour at the end the cursor is nearer), Make straight,
 *   Offset edge (moved parallel, by a click or a typed distance), Offset all edges (the whole outline, by a click or a typed
 *   distance).
 * - A corner: Move point, Fillet and Chamfer (the radius or distance typed; only where two straight sides meet), Remove point,
 *   Offset all edges.
 * - A corner or a point with a height of its own (a terrain's point, a hardscape's corner; forum topic 230, decisions 1171–1172):
 *   Elevation, typed; the palette writes the elevation it has now (GripLayer). A side with an on or off of its own (a hardscape
 *   edge's kerb, decision 1170): the switch, drawn pressed while it is on.
 *
 * This file says what is offered (pure, tested); GripLayer runs it. Each choice ends in one engine command, one undo step: the
 * element's own update, `element.split`, `…roundCorner` / `…chamferCorner`, `drafting.fillet` / `drafting.chamfer`.
 */

import type { Grip, GripSide, GripStep, OutlineOffsetGrip, Vec2 } from '../platform/module';
import { axisLine, riseThrough, type Arc } from './arc';
import { nearestOnLine, tangentRise } from './gripKit';

/** What a choice does: run at once, ask a length first, follow the cursor until a click (typed values too), or offset every edge. */
export type PaletteAction =
  | { kind: 'run'; step: () => GripStep | null }
  | { kind: 'ask'; title: string; label: string; initial: number; step: (v: number) => GripStep | null }
  /** `grip`: the grip itself dragged as its own drag does (Move point). Else `step` at the point, kept on `normal` through `base` when given; `preview` draws the side. */
  | { kind: 'drag'; base: Vec2; step?: (to: Vec2) => GripStep | null; grip?: Grip; normal?: Vec2; preview?: (to: Vec2) => Vec2[] }
  | { kind: 'offsetAll'; base: Vec2; grips: OutlineOffsetGrip[] }
  /** An elevation typed (its model height now offered), then the step it makes. */
  | { kind: 'level'; z: number; step: (z: number) => GripStep | null };

export interface PaletteItem {
  id: 'insert' | 'curve' | 'tangent' | 'straight' | 'offset' | 'offsetAll' | 'move' | 'fillet' | 'chamfer' | 'remove' | 'elevation' | 'switch';
  /** Its name, and what it does (the button's tooltip). */
  label: string;
  title: string;
  disabled?: boolean;
  /** A switch that is on now (drawn pressed). */
  pressed?: boolean;
  action: PaletteAction;
}

export interface Palette { kind: 'edge' | 'vertex'; target: Grip; at: Vec2; items: PaletteItem[] }

/** The grip that stands for the side a grip is on: its own `side`, else a curved outline side's round grip `…a<i>` gives its diamond `…e<i>`. */
export function sideGripOf(members: Grip[], all: Grip[]): Grip | null {
  const own = members.find((m) => m.side);
  if (own) return own;
  for (const m of members) {
    const k = m.kind === 'radius' ? /^(.*)a(\d+)$/.exec(m.key) : null;
    const e = k ? all.find((g) => g.key === `${k[1]}e${k[2]}` && g.owner === m.owner && g.side) : null;
    if (e) return e;
  }
  return null;
}

/** The arc of a side as an Arc. */
const arcOf = (s: GripSide): Arc => ({ a: s.arc.a, b: s.arc.b, rise: s.arc.rise });

/** The unit normal to the left of a side's chord. */
function leftOf(s: GripSide): Vec2 {
  const dx = s.arc.b.x - s.arc.a.x, dy = s.arc.b.y - s.arc.a.y, l = Math.hypot(dx, dy) || 1;
  return { x: -dy / l, y: dx / l };
}

/** Which end the tangent is kept at, with the cursor at `to`: the nearer one that has a neighbour. */
export function tangentEnd(s: GripSide, to: Vec2): 'start' | 'end' | null {
  if (!s.before && !s.after) return null;
  if (!s.before) return 'end';
  if (!s.after) return 'start';
  const da = Math.hypot(to.x - s.arc.a.x, to.y - s.arc.a.y), db = Math.hypot(to.x - s.arc.b.x, to.y - s.arc.b.y);
  return db < da ? 'end' : 'start';
}

/** The rise "Edit segment using tangent" gives with the cursor at `to` (null: none there). */
export function tangentRiseAt(s: GripSide, to: Vec2): number | null {
  const end = tangentEnd(s, to);
  const dir = end === 'start' ? s.before : end === 'end' ? s.after : undefined;
  return end && dir ? tangentRise(s.arc.a, s.arc.b, dir, end) : null;
}

/** What a click on a side offers, `at` the point clicked on it. */
export function edgeItems(g: Grip, at: Vec2): PaletteItem[] {
  const s = g.side;
  if (!s) return [];
  const { a, b, rise } = s.arc;
  const items: PaletteItem[] = [];
  const line = (r: number) => axisLine({ a, b, rise: r });
  if (s.insertAt) items.push({ id: 'insert', label: 'Insert new node', title: 'Insert new node: a corner where you clicked (a wall or a beam is split there)', action: { kind: 'run', step: () => s.insertAt!(at) } });
  if (s.bendTo) {
    const bend = s.bendTo;
    items.push({
      id: 'curve', label: 'Curve edge', title: 'Curve edge: the arc goes through the cursor; click to set it',
      action: { kind: 'drag', base: at, step: (to) => bend(riseThrough(a, b, to)), preview: (to) => line(riseThrough(a, b, to)) },
    });
    if (s.before || s.after) {
      items.push({
        id: 'tangent', label: 'Edit segment using tangent', title: 'Edit segment using tangent: an arc tangent to the side before or after it, at the end the cursor is nearer; click to set it',
        action: { kind: 'drag', base: at, step: (to) => { const r = tangentRiseAt(s, to); return r == null ? null : bend(r); }, preview: (to) => line(tangentRiseAt(s, to) ?? rise) },
      });
    }
    if (Math.abs(rise) > 1e-6) items.push({ id: 'straight', label: 'Make straight', title: 'Make straight', action: { kind: 'run', step: () => bend(0) } });
  }
  if (s.offsetTo) {
    const n = leftOf(s);
    items.push({
      id: 'offset', label: 'Offset edge', title: 'Offset edge: moved parallel to itself; click where it goes, or type the distance',
      action: {
        kind: 'drag', base: at, normal: n, step: s.offsetTo,
        preview: (to) => { const d = (to.x - at.x) * n.x + (to.y - at.y) * n.y; return axisLine(arcOf(s)).map((p) => ({ x: p.x + n.x * d, y: p.y + n.y * d })); },
      },
    });
  }
  if (g.offsetAll) items.push({ id: 'offsetAll', label: 'Offset all edges', title: 'Offset all edges: the whole outline offset; click where it goes, or type the distance', action: { kind: 'offsetAll', base: at, grips: [g.offsetAll] } });
  if (g.edgeSwitch) {
    const w = g.edgeSwitch;
    items.push({ id: 'switch', label: w.label, title: w.title, pressed: w.on, action: { kind: 'run', step: w.toggle } });
  }
  return items;
}

/** "Elevation" on a corner or a point with a height of its own (forum topic 230): typed, its present one offered. */
const elevationItem = (g: Grip): PaletteItem[] => (g.elevation
  ? [{ id: 'elevation', label: 'Elevation', title: 'Elevation: type a new one, relative to ±0.00 or as an altitude', action: { kind: 'level', z: g.elevation.z, step: g.elevation.set } }]
  : []);

const near = (p: Vec2, q: Vec2, tol = 1e-6) => Math.hypot(p.x - q.x, p.y - q.y) <= tol;

/** The outline offset a corner lends: its owner's, measured out along the bisector of the two sides that meet there. */
export function cornerOffset(g: Grip, all: Grip[]): OutlineOffsetGrip | null {
  const sides = all.filter((m) => m.owner === g.owner && m.offsetAll && m.side && (near(m.side.arc.a, g.at) || near(m.side.arc.b, g.at)));
  if (!sides.length) return null;
  const sum = sides.reduce((s, m) => ({ x: s.x + m.offsetAll!.normal.x, y: s.y + m.offsetAll!.normal.y }), { x: 0, y: 0 });
  const l = Math.hypot(sum.x, sum.y);
  return { ...sides[0].offsetAll!, normal: l > 1e-9 ? { x: sum.x / l, y: sum.y / l } : sides[0].offsetAll!.normal };
}

/** What a click on a corner (an outline's vertex, a polyline's point, a wall's end joined to another) offers. */
export function vertexItems(g: Grip, all: Grip[]): PaletteItem[] {
  // A point that is not dragged in plan (a terrain's survey point) but has a height: its elevation alone.
  if ((g.kind !== 'vertex' && g.kind !== 'end') || !g.step) return elevationItem(g);
  const items: PaletteItem[] = [{ id: 'move', label: 'Move point', title: 'Move point: click where it goes, or type the length and angle', action: { kind: 'drag', base: g.at, grip: g } }];
  if (g.corner) {
    const c = g.corner;
    items.push({ id: 'fillet', label: 'Fillet', title: c.straight ? 'Fillet: the corner rounded by the radius typed' : 'Fillet: only where two straight sides meet', disabled: !c.straight, action: { kind: 'ask', title: 'Fillet corner', label: 'Radius', initial: 0.5, step: c.fillet } });
    items.push({ id: 'chamfer', label: 'Chamfer', title: c.straight ? 'Chamfer: the corner cut straight by the distance typed' : 'Chamfer: only where two straight sides meet', disabled: !c.straight, action: { kind: 'ask', title: 'Chamfer corner', label: 'Distance', initial: 0.5, step: c.chamfer } });
  }
  if (g.remove && !g.removeLabel) items.push({ id: 'remove', label: 'Remove point', title: 'Remove point', disabled: !g.remove(), action: { kind: 'run', step: g.remove } });
  const off = cornerOffset(g, all);
  if (off) items.push({ id: 'offsetAll', label: 'Offset all edges', title: 'Offset all edges: the whole outline offset; click where it goes, or type the distance', action: { kind: 'offsetAll', base: g.at, grips: [off] } });
  items.push(...elevationItem(g));
  return items;
}

/**
 * The palette a click on a grip opens: its side's, else its corner's; null when it would offer nothing but the drag the grip
 * already has (a free wall end, a dimension's point).
 */
export function paletteOfGrip(members: Grip[], all: Grip[]): Palette | null {
  const side = sideGripOf(members, all);
  if (side?.side) {
    // On the side itself: a curved side's diamond stands at its chord's middle.
    const at = nearestOnLine(axisLine(arcOf(side.side)), members[0].at).at;
    const items = edgeItems(side, at);
    return items.length ? { kind: 'edge', target: side, at, items } : null;
  }
  for (const m of members) {
    const items = vertexItems(m, all);
    if (items.length > 1 || items.some((x) => x.id === 'elevation')) return { kind: 'vertex', target: m, at: m.at, items };
  }
  return null;
}

/** What a corner's palette writes before its icons: its number and its elevation (a point whose badge is its elevation: that once). */
export function paletteCaption(badge: string | undefined, elevation: string | null): string {
  if (!elevation) return '';
  return badge && badge !== elevation ? `${badge} · ${elevation}` : elevation;
}

/** Two points the same, to a micrometre. */
const same = (p: Vec2, q: Vec2) => Math.hypot(p.x - q.x, p.y - q.y) <= 1e-6;

/**
 * The outline a grip belongs to (forum topic 230, decision 1173: the one being edited is drawn in its own colour): the sides of
 * its element (`owner`) that run into one another from the side or the corner the grip stands for, each as a line (an arc in
 * steps). A terrain's parcel and its boundary are two outlines of one element: only the one under the grip. None when the
 * grip is on no side (a move grip, a slope arrow).
 */
export function outlineOfGrip(g0: Grip, all: Grip[]): Vec2[][] {
  // The grip as the element is now (forum topic 397): one kept from before an edit (hovered, or the palette's) still holds the
  // side as it was, which drew the old side beside the new ones until the pointer moved on. None when it is gone.
  const g = all.includes(g0) ? g0 : all.find((m) => m.key === g0.key && m.owner === g0.owner && m.kind === g0.kind);
  if (!g) return [];
  const sides = all.filter((m) => m.side && m.owner === g.owner);
  const start = g.side ? [g] : sides.filter((m) => same(m.side!.arc.a, g.at) || same(m.side!.arc.b, g.at));
  if (!start.length) return [];
  const taken = new Set<Grip>(start);
  const ends: Vec2[] = start.flatMap((m) => [m.side!.arc.a, m.side!.arc.b]);
  for (let k = 0; k < ends.length; k++) {
    for (const m of sides) {
      if (taken.has(m)) continue;
      const { a, b } = m.side!.arc;
      if (same(a, ends[k]) || same(b, ends[k])) { taken.add(m); ends.push(a, b); }
    }
  }
  return [...taken].map((m) => axisLine(arcOf(m.side!)));
}

/** The palette a click along a selected element's side opens (not on a grip): the nearest side within `reach` (model units), the point clicked on it. */
export function paletteAlong(all: Grip[], p: Vec2, reach: number): Palette | null {
  let best: { g: Grip; at: Vec2; dist: number } | null = null;
  for (const g of all) {
    if (!g.side) continue;
    const h = nearestOnLine(axisLine(arcOf(g.side)), p);
    // Not at its ends: a corner there has its own grip.
    if (h.t <= 1e-6 || h.t >= 1 - 1e-6) continue;
    if (h.dist <= reach && (!best || h.dist < best.dist)) best = { g, at: h.at, dist: h.dist };
  }
  if (!best) return null;
  const items = edgeItems(best.g, best.at);
  return items.length ? { kind: 'edge', target: best.g, at: best.at, items } : null;
}
