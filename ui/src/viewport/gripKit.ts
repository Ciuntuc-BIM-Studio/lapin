/**
 * Grips the modules share: an element on an axis (walls, beams, strip
 * footings: its two ends and a middle that moves it whole) and an outline
 * (slabs, openings, roofs, platforms: its vertices, and its edge middles that
 * move an edge parallel; Ctrl/⌘ inserts or removes a vertex).
 */

import type { Grip, GripSide, GripStep, RefLine, Vec2 } from '../platform/module';
import { anticlockwise, arcsOf, edgeArc, edgeMiddles, insertVertex, moveVertex, offsetEdge, outlinePoints, removeVertex, setArc, toPairs, type Outline } from './contour';
import { arcFrame, arcLength, arcWithEndThrough, arcWithMiddleThrough, axisLine, isArc, middle, pointAt, riseThrough, tangentAt, type Arc } from './arc';
export { pt } from '../platform/vec';


/**
 * An axis from a to b. `step(start, end)` writes both ends; a dragged end
 * moves alone (its neighbours stay: the join holds while they still meet).
 */
/** The line an end of a straight element lies on, seen from its other end (decision 865); none when the two coincide. */
export function alongOf(from: Vec2, end: Vec2): { from: Vec2; dir: Vec2 } | undefined {
  const dx = end.x - from.x, dy = end.y - from.y, d = Math.hypot(dx, dy);
  return d < 1e-9 ? undefined : { from, dir: { x: dx / d, y: dy / d } };
}

/**
 * The line a vertex of an open chain (a polyline, a railing, a run, a section line) is kept on: the segment before it, the first
 * vertex's the one after it. None when that segment is curved (`arcs[i]` is the rise of segment i) or has no length.
 */
export function alongOfChain(pts: Vec2[], i: number, arcs?: number[]): { from: Vec2; dir: Vec2 } | undefined {
  if (pts.length < 2 || i < 0 || i >= pts.length) return undefined;
  const j = i > 0 ? i - 1 : 1;
  if (Math.abs(arcs?.[Math.min(i, j)] ?? 0) > 1e-6) return undefined;
  return alongOf(pts[j], pts[i]);
}

export const keepLine = (along: ReturnType<typeof alongOf>): { along?: NonNullable<ReturnType<typeof alongOf>> } => (along ? { along } : {});

export function axisGrips(a: Vec2, b: Vec2, step: (start: Vec2, end: Vec2) => GripStep): Grip[] {
  const mid = { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 };
  return [
    { key: 'start', kind: 'end', at: a, step: (to) => step(to, b), ...keepLine(alongOf(b, a)) },
    { key: 'end', kind: 'end', at: b, step: (to) => step(a, to), ...keepLine(alongOf(a, b)) },
    { key: 'move', kind: 'move', at: mid, step: (to) => { const d = { x: to.x - mid.x, y: to.y - mid.y }; return step({ x: a.x + d.x, y: a.y + d.y }, { x: b.x + d.x, y: b.y + d.y }); } },
  ];
}

export const axisRef = (a: Vec2, b: Vec2): RefLine => ({ points: [a, b], closed: false, kind: 'axis' });

/**
 * A path's grips, straight or curved (forum topic 293; issue #189, decision 1132):
 * - Straight: ends (with own-angle lock) and midpoint dragged to curve into a 3-point arc.
 * - Curved: centre (moves the element by its centre); ends moved as CAD's three-point arc moves them (the other end and the
 *   middle stay, the arc drawn again through the three); Ctrl/⌘ while dragging an end keeps it on its circle (the radius kept,
 *   the length changing), as the Extension snap on the arc's own circle does. The middle drawn through the point, both ends
 *   staying; Ctrl/⌘ keeps the centre and changes the radius (the ends keeping their angles).
 */
export function pathGrips(c: Arc, step: (start: Vec2, end: Vec2, rise: number) => GripStep): Grip[] {
  // The edge palette's (forum topic 375): bent through a point, or moved parallel to itself whole.
  const side: GripSide = {
    arc: c,
    bendTo: (rise) => step(c.a, c.b, rise),
    offsetTo: (to) => {
      const d = sideShift(c, to);
      return step({ x: c.a.x + d.x, y: c.a.y + d.y }, { x: c.b.x + d.x, y: c.b.y + d.y }, c.rise);
    },
  };
  if (!isArc(c)) {
    const mid = { x: (c.a.x + c.b.x) / 2, y: (c.a.y + c.b.y) / 2 };
    return [
      { key: 'start', kind: 'end', at: c.a, step: (to) => step(to, c.b, 0), ...keepLine(alongOf(c.b, c.a)) },
      { key: 'end', kind: 'end', at: c.b, step: (to) => step(c.a, to, 0), ...keepLine(alongOf(c.a, c.b)) },
      { key: 'arc', kind: 'radius', at: mid, title: 'Drag to curve into a 3-point arc', step: (to) => step(c.a, c.b, riseThrough(c.a, c.b, to)), side },
    ];
  }
  const f = arcFrame(c);
  const round = { c: f.centre, r: f.r };
  const end = (which: 'start' | 'end'): Grip => ({
    key: which, kind: 'end', at: which === 'start' ? c.a : c.b, center: f.centre, round,
    title: 'Drag: the arc through its other end and its middle · hold Ctrl/⌘ while dragging to keep its radius',
    step: (to, mods) => { const r = arcWithEndThrough(c, which, to, !!mods?.ctrl); return r ? step(r.a, r.b, r.rise) : null; },
  });
  const m = middle(c);
  const radial = { x: (m.x - f.centre.x) / f.r, y: (m.y - f.centre.y) / f.r };
  return [
    { key: 'centre', kind: 'centre', at: f.centre, title: 'Arc centre: drag to move', step: (to) => { const d = { x: to.x - f.centre.x, y: to.y - f.centre.y }; return step({ x: c.a.x + d.x, y: c.a.y + d.y }, { x: c.b.x + d.x, y: c.b.y + d.y }, c.rise); } },
    end('start'),
    end('end'),
    {
      key: 'arc', kind: 'radius', at: m,
      title: 'Drag: the arc through the point, its ends staying · hold Ctrl/⌘ while dragging to keep its centre (the radius changes)',
      // Ctrl/⌘ keeps it on the line out from the centre (the radius typed along it).
      along: { from: f.centre, dir: radial },
      step: (to, mods) => {
        const next = arcWithMiddleThrough(c, to, !!mods?.ctrl);
        return next ? step(next.a, next.b, next.rise) : step(c.a, c.b, c.rise);
      },
      menu: [{ label: 'Make straight', run: () => step(c.a, c.b, 0) }],
      side,
    },
  ];
}

/** How far across its chord a side moves to pass through `to`, as a move (along the chord's normal). */
export function sideShift(c: Arc, to: Vec2): Vec2 {
  const dx = c.b.x - c.a.x, dy = c.b.y - c.a.y, l = Math.hypot(dx, dy) || 1;
  const n = { x: -dy / l, y: dx / l };
  // Measured from the side itself: its chord's middle when straight, its arc's middle when curved.
  const m = middle(c);
  const d = (to.x - m.x) * n.x + (to.y - m.y) * n.y;
  return { x: n.x * d, y: n.y * d };
}

/**
 * The rise of the arc from a to b that leaves a along `dir` (`end` 'start') or comes into b along `dir` (`end` 'end'): Archicad's
 * "Edit segment using tangent" (forum topic 375), the side kept tangent to its neighbour there. 0 when `dir` runs along the chord;
 * null when it runs back along it (no arc).
 */
export function tangentRise(a: Vec2, b: Vec2, dir: Vec2, end: 'start' | 'end'): number | null {
  const vx = b.x - a.x, vy = b.y - a.y, c = Math.hypot(vx, vy);
  if (c < 1e-9 || Math.hypot(dir.x, dir.y) < 1e-12) return null;
  // The turn from the tangent to the chord at the start, from the chord to the tangent at the end: the arc turns twice that.
  const phi = end === 'start' ? Math.atan2(dir.x * vy - dir.y * vx, dir.x * vx + dir.y * vy) : Math.atan2(vx * dir.y - vy * dir.x, vx * dir.x + vy * dir.y);
  if (Math.abs(phi) > Math.PI * (179 / 180)) return null;
  // Turning left (anticlockwise) the arc bulges to the right of its chord: a negative rise, the sagitta (c/2)·tan(φ/2).
  const rise = -(c / 2) * Math.tan(phi / 2);
  return Math.abs(rise) < 1e-9 ? 0 : rise;
}

/** A path's grips whose side can take a node: the element split there (`element.split`, one undo step; the edge palette's Insert new node). */
export function withSplit(grips: Grip[], id: string): Grip[] {
  return grips.map((g) => (g.side ? { ...g, side: { ...g.side, insertAt: (at: Vec2) => ({ command: 'element.split', args: { id, at: [at.x, at.y] } }) } } : g));
}

/** A path's axis line (an arc drawn in short steps). */
export const pathRef = (c: Arc): RefLine => ({ points: axisLine(c), closed: false, kind: 'axis' });

/** The point s along a path and its left normal there. */
export function frameAt(c: Arc, s: number): { at: Vec2; along: Vec2; left: Vec2 } {
  const at = pointAt(c, s), along = tangentAt(c, s);
  return { at, along, left: { x: -along.y, y: along.x } };
}

/** A flip arrow at a path's middle, across it, pointing to the side `side` (+1 left, −1 right). */
export function flipAcross(c: Arc, side: number, title: string, click: () => GripStep): Grip {
  const f = frameAt(c, arcLength(c) / 2);
  return { key: 'flip', kind: 'flip', at: f.at, dir: { x: f.left.x * side, y: f.left.y * side }, title, click };
}

/** The point of the segment a→b nearest to p (clamped to the segment), and how far p is from it. */
export function nearestOnSegment(a: Vec2, b: Vec2, p: Vec2): { at: Vec2; dist: number; t: number } {
  const dx = b.x - a.x, dy = b.y - a.y, len2 = dx * dx + dy * dy;
  const t = len2 < 1e-18 ? 0 : Math.max(0, Math.min(1, ((p.x - a.x) * dx + (p.y - a.y) * dy) / len2));
  const at = { x: a.x + dx * t, y: a.y + dy * t };
  return { at, dist: Math.hypot(p.x - at.x, p.y - at.y), t };
}

/** What an outline whose edges may be curved and whose corners may be rounded asks the element's module (forum topic 97). */
export interface CurvedOutline {
  /** Corner i rounded by an arc of `radius` (one engine command, one undo step). */
  fillet: (i: number, radius: number) => GripStep | null;
  /** Corner i cut straight across `distance` back along each edge. */
  chamfer: (i: number, distance: number) => GripStep | null;
}

/**
 * A closed outline's grips; `save` turns the edited outline into the element's update command. Each corner takes Ctrl/⌘-click
 * to be removed (never under three), each edge's middle Ctrl/⌘-click to put a corner there; a right-click on the element
 * offers the same (GripLayer's cornerItems), where the corner goes at the point clicked. With `curved` (a floor, a floor
 * opening, a ceiling; forum topic 97, stage 2) an edge may be an arc: a curved edge has a round grip at its arc's middle,
 * dragged to bend it through the point, and its diamond at its chord's middle moves it; a right-click offers "Make arc",
 * "Make straight", "Fillet corner…" and "Chamfer corner…".
 */
export function outlineGrips<E>(o: Outline<E>, save: (next: Outline<E>) => GripStep, curved?: CurvedOutline, prefix = ''): Grip[] {
  const n = o.pts.length;
  const straightAt = (i: number) => Math.abs(o.arcs?.[i] ?? 0) <= 1e-6;
  // Stretch (decision 1370): the corners a crossing window takes move together, the edges' bends kept.
  const stretch = { set: `${prefix}outline`, move: (keys: string[], by: Vec2) => save({ ...o, pts: o.pts.map((q, i) => (keys.includes(`${prefix}v${i}`) ? { x: q.x + by.x, y: q.y + by.y } : q)) }) };
  const grips: Grip[] = o.pts.map((p, i) => ({
    key: `${prefix}v${i}`, kind: 'vertex' as const, at: p, stretch,
    // Held horizontal or vertical to either neighbour while dragged (decision 1790).
    square: [o.pts[(i - 1 + n) % n], o.pts[(i + 1) % n]],
    title: o.pts.length > 3 ? 'Drag to move the corner · Ctrl/⌘-click: remove this corner' : 'Drag to move the corner (an outline keeps three corners at least)',
    step: (to: Vec2, mods?: { ctrl?: boolean }) => save(moveVertex(o, i, to, !!mods?.ctrl)),
    // Ctrl/⌘ held while dragging keeps it on the edge before it (decision 865), on its circle when that edge is an arc (issue #189).
    ...(isArc(edgeArc(o, (i - 1 + n) % n))
      ? { round: (() => { const f = arcFrame(edgeArc(o, (i - 1 + n) % n)); return { c: f.centre, r: f.r }; })() }
      : keepLine(alongOf(o.pts[(i - 1 + n) % n], p))),
    remove: () => { const next = removeVertex(o, i); return next ? save(next) : null; },
    ...(curved ? { corner: { straight: straightAt(i) && straightAt((i - 1 + n) % n), fillet: (r: number) => curved.fillet(i, r), chamfer: (d: number) => curved.chamfer(i, d) } } : {}),
  }));
  // Outward is to the right of the edges of an anticlockwise outline.
  const out = anticlockwise(o.pts) ? 1 : -1;
  edgeMiddles(o.pts).forEach((m, i) => {
    const a = o.pts[i], b = o.pts[(i + 1) % n];
    const c = edgeArc(o, i);
    const bent = isArc(c);
    const len = Math.hypot(b.x - a.x, b.y - a.y) || 1;
    grips.push({
      key: `${prefix}e${i}`, kind: 'edgeMid', at: m,
      title: 'Drag to move the edge · Shift-drag: offset the whole outline · Ctrl/⌘-click: add a corner',
      step: (to: Vec2) => { const next = offsetEdge(o, i, to); return next ? save(next) : null; },
      offsetAll: { outline: o as Outline<unknown>, normal: { x: (out * (b.y - a.y)) / len, y: (-out * (b.x - a.x)) / len }, save: (next) => save(next as Outline<E>) },
      insert: () => save(insertVertex(o, i)),
      edge: bent ? axisLine(c) : [a, b],
      addCornerAt: (to: Vec2) => save(insertVertex(o, i, bent ? to : nearestOnSegment(a, b, to).at)),
      // The edge palette's (forum topic 375): the edge, the way its neighbours run into and out of it, and what bends it.
      side: {
        arc: c,
        before: tangentAt(edgeArc(o, (i - 1 + n) % n), arcLength(edgeArc(o, (i - 1 + n) % n))),
        after: tangentAt(edgeArc(o, (i + 1) % n), 0),
        ...(curved ? { bendTo: (rise: number) => save(setArc(o, i, rise)) } : {}),
        insertAt: (to: Vec2) => save(insertVertex(o, i, bent ? to : nearestOnSegment(a, b, to).at)),
        offsetTo: (to: Vec2) => { const next = offsetEdge(o, i, to); return next ? save(next) : null; },
      },
      ...(curved ? bent
        ? { straighten: () => save(setArc(o, i, 0)) }
        // Bulging out of the outline by an eighth of its length.
        : { bend: () => save(setArc(o, i, (anticlockwise(o.pts) ? -1 : 1) * Math.hypot(b.x - a.x, b.y - a.y) / 8)) } : {}),
    });
    if (curved && bent) grips.push({ key: `${prefix}a${i}`, kind: 'radius', at: middle(c), title: 'Drag to bend the edge through the point', step: (to: Vec2) => save(setArc(o, i, riseThrough(a, b, to))) });
  });
  return grips;
}

/**
 * An outline's grips with its elliptical edges (audit S4; one per corner, null where not one) lent to "Offset outline", which
 * then lays the curve at the distance from an ellipse in chords; unchanged when it has none.
 */
export function withEllipses(grips: Grip[], ellipses: unknown, corners: number): Grip[] {
  if (!Array.isArray(ellipses) || ellipses.length !== corners || !ellipses.some(Boolean)) return grips;
  return grips.map((g) => (g.offsetAll ? { ...g, offsetAll: { ...g.offsetAll, outline: { ...g.offsetAll.outline, ellipses } } } : g));
}

/**
 * The edge a right-clicked grip stands for, when it is an edge's own grip: its diamond (an outline's `edgeMid` that can be
 * bent or straightened), or a curved edge's round grip (then its edge's diamond, `…a<i>` → `…e<i>`); null otherwise. A
 * right-click on it gives the edge's menu ("Make arc", "Make straight"), not the element's.
 */
export function edgeOfGrip(members: Grip[], all: Grip[]): Grip | null {
  const mid = members.find((m) => m.kind === 'edgeMid' && (m.bend || m.straighten));
  if (mid) return mid;
  const round = members.find((m) => m.kind === 'radius')?.key.match(/^(.*)a(\d+)$/);
  return round ? all.find((m) => m.key === `${round[1]}e${round[2]}` && (m.bend || m.straighten)) ?? null : null;
}

/** The point of a line (a polyline: an arc in steps) nearest to p, how far p is from it and how far along it is (0 to 1). */
export function nearestOnLine(pts: Vec2[], p: Vec2): { at: Vec2; dist: number; t: number } {
  if (pts.length === 2) return nearestOnSegment(pts[0], pts[1], p);
  const lens = pts.slice(1).map((q, i) => Math.hypot(q.x - pts[i].x, q.y - pts[i].y));
  const total = lens.reduce((x, y) => x + y, 0) || 1;
  let best = { at: pts[0], dist: Infinity, t: 0 }, before = 0;
  for (let i = 0; i + 1 < pts.length; i++) {
    const h = nearestOnSegment(pts[i], pts[i + 1], p);
    if (h.dist < best.dist) best = { at: h.at, dist: h.dist, t: (before + h.t * lens[i]) / total };
    before += lens[i];
  }
  return best;
}

/**
 * An element's outline whose edges may be arcs (decision 589 and audit S4: a floor's, a drawn room's, a drawn balcony's, a
 * platform's, a parcel's): its grips, each edit `save`d with the corners and every edge's rise; a corner rounded or cut by the
 * module's `roundCorner` / `chamferCorner` (one engine command, one undo step).
 */
export function curvedOutlineGrips(id: string, pts: Vec2[], rawArcs: unknown, save: (pts: Vec2[], arcs: number[]) => GripStep, module = 'architecture', rawEllipses?: unknown, which?: Record<string, unknown>): Grip[] {
  if (pts.length < 3) return [];
  // `which`: the outline of the element a corner command names, when it has several (a terrain's own outline or its parcel; forum topic 230).
  return withEllipses(outlineGrips({ pts, arcs: arcsOf(rawArcs, pts.length) }, (o) => save(o.pts, o.arcs ?? o.pts.map(() => 0)), {
    fillet: (index, radius) => ({ command: `${module}.roundCorner`, args: { id, index, radius, ...which } }),
    chamfer: (index, distance) => ({ command: `${module}.chamferCorner`, args: { id, index, distance, ...which } }),
  }), rawEllipses, pts.length);
}

/** An element's own holes (audit S4): each a loop of corners, and its edges' rises (none when straight). */
export function holesOf(raw: unknown, rawArcs: unknown): { pts: Vec2[]; arcs?: number[] }[] {
  if (!Array.isArray(raw)) return [];
  return raw.map((loop, k) => {
    const pts = Array.isArray(loop) ? loop.filter((p): p is [number, number] => Array.isArray(p) && typeof p[0] === 'number' && typeof p[1] === 'number').map(([x, y]) => ({ x, y })) : [];
    return { pts, arcs: arcsOf(Array.isArray(rawArcs) ? rawArcs[k] : undefined, pts.length) };
  }).filter((h) => h.pts.length >= 3);
}

/**
 * An element's own holes' grips (audit S4): each hole's corners and edges as an outline's (keys `h<k>v…`), every edit `save`d
 * with all the holes; its corners rounded or cut by the module's `roundCorner` / `chamferCorner` with `hole`; a grip in its middle
 * drags the hole and offers "Remove hole".
 */
export function holeGrips(id: string, raw: unknown, rawArcs: unknown, save: (holes: number[][][], arcs: number[][]) => GripStep, module = 'architecture', rawEllipses?: unknown): Grip[] {
  const holes = holesOf(raw, rawArcs);
  // A hole's elliptical edges go to "Offset outline" (the curve at the distance from an ellipse, in chords).
  const ellipsesOf = (k: number) => (Array.isArray(rawEllipses) ? rawEllipses[k] : undefined);
  const write = (k: number, next: { pts: Vec2[]; arcs?: number[] }) => {
    const all = holes.map((h, i) => (i === k ? next : h));
    return save(all.map((h) => toPairs(h.pts)), all.map((h) => h.arcs ?? h.pts.map(() => 0)));
  };
  // Stretch (decision 1370): every hole's corners inside the window in one command, as each edit writes all the holes.
  const stretch = {
    set: 'holes',
    move: (keys: string[], by: Vec2) => {
      const all = holes.map((h, k) => ({ pts: h.pts.map((q, i) => (keys.includes(`h${k}v${i}`) ? { x: q.x + by.x, y: q.y + by.y } : q)), arcs: h.arcs }));
      return save(all.map((h) => toPairs(h.pts)), all.map((h) => h.arcs ?? h.pts.map(() => 0)));
    },
  };
  return holes.flatMap((h, k) => {
    const c = h.pts.reduce((s, p) => ({ x: s.x + p.x / h.pts.length, y: s.y + p.y / h.pts.length }), { x: 0, y: 0 });
    const grips = withEllipses(outlineGrips({ pts: h.pts, arcs: h.arcs }, (o) => write(k, { pts: o.pts, arcs: o.arcs }), {
      fillet: (index, radius) => ({ command: `${module}.roundCorner`, args: { id, hole: k, index, radius } }),
      chamfer: (index, distance) => ({ command: `${module}.chamferCorner`, args: { id, hole: k, index, distance } }),
    }, `h${k}`), ellipsesOf(k), h.pts.length).map((g) => (g.kind === 'vertex' ? { ...g, stretch } : g));
    grips.push({
      key: `h${k}c`, kind: 'move', at: c, title: 'Drag to move the hole',
      step: (to: Vec2) => write(k, { pts: h.pts.map((p) => ({ x: p.x + to.x - c.x, y: p.y + to.y - c.y })), arcs: h.arcs }),
      remove: () => ({ command: `${module}.removeOutlineHole`, args: { id, hole: k } }), removeLabel: 'Remove hole',
    });
    return grips;
  });
}

export const holeRefs = (raw: unknown, rawArcs: unknown): RefLine[] => holesOf(raw, rawArcs).map((h) => outlineRef(h.pts, h.arcs));

export const outlineRef = (pts: Vec2[], arcs?: number[]): RefLine => ({ points: arcs ? outlinePoints({ pts, arcs }) : pts, closed: true, kind: 'outline' });
export { toPairs };
