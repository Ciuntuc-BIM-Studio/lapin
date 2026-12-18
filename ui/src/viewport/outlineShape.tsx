/**
 * How an outline tool draws (forum topic 97, stage 2; one gesture for every outline tool, audit S4): a floor, a floor opening, a
 * ceiling, a drawn room or balcony, a platform, a parcel, a hole. Its bar offers Polygon (corners clicked; with Arcs on, or Space,
 * the next edges are arcs going on tangent from the edge before), Rectangle (two corners), Rotated rectangle (three clicks: the
 * start, a point giving the direction and the first side's length, then the width; forum topic 353), Circle (its centre, then a point on it
 * or its radius typed), and three sources a click takes the whole outline from: Inside walls, From drawn shape, From room. The plan's polygon gesture with `shapes` reads it; the outline comes to the tool as its corners and, when an edge is
 * curved, their rises (`arcs`, as the engine keeps them).
 */

import { create } from 'zustand';
import type { Vec2 } from '../platform/module';
import type { NodeDto } from '../engine/protocol';
import { pt } from '../platform/vec';
import { tangentAt, arcLength, type Arc } from './arc';
import { useSession, query, engine } from '../engine/session';
import { arcsOf, fromPairs, outlinePoints } from './contour';
import { Building2, Circle, MousePointerClick, PenLine, Pentagon, RectangleHorizontal, Spline } from 'lucide-react';
import { EllipseIcon, MethodRotatedRectangleIcon, RoomIcon } from '../icons';
import { barMethods, type DrawMethod, type DrawMethods, type MethodState } from '../platform/drawMethods';

/**
 * The outline's source (audit S4, one gesture for every outline tool): drawn (a polygon whose edges may be arcs, a rectangle, a
 * circle) or taken with a click: inside the walls that close round it, from a closed drafted shape, from a room.
 */
export type OutlineShape = 'polygon' | 'rectangle' | 'rotated' | 'circle' | 'ellipse' | 'inside' | 'drawn' | 'room' | 'building';
/** The sources a click takes the whole outline from. */
export const PICKED: readonly OutlineShape[] = ['inside', 'drawn', 'room', 'building'];

export const useOutlineShape = create<{ shape: OutlineShape; arcs: boolean }>(() => ({ shape: 'polygon', arcs: false }));

export const setOutlineShape = (shape: OutlineShape) => useOutlineShape.setState({ shape });
/** Space while drawing a polygon: the next edges arcs, or lines again. */
export const toggleOutlineArcs = () => useOutlineShape.setState((s) => ({ arcs: !s.arcs, shape: 'polygon' }));

/** The rectangle with corners a and b, anticlockwise. */
export function rectangleOutline(a: Vec2, b: Vec2): Vec2[] {
  const pts = [a, { x: b.x, y: a.y }, b, { x: a.x, y: b.y }];
  const area = (b.x - a.x) * (b.y - a.y);
  return area >= 0 ? pts : [pts[0], pts[3], pts[2], pts[1]];
}

/**
 * The width of a rotated rectangle (forum topic 353, decision 1055) whose first side goes from a to b, at the third point c: the
 * signed distance of c from that side (positive to its left), or the length typed with the side the cursor is on. 0 when the side
 * has no length.
 */
export function rotatedWidth(a: Vec2, b: Vec2, c: Vec2, typed?: number | null): number {
  const l = Math.hypot(b.x - a.x, b.y - a.y);
  if (!(l > 1e-9)) return 0;
  const d = ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) / l;
  return typed != null && typed > 0 ? (d < 0 ? -typed : typed) : d;
}

/**
 * A rotated rectangle (forum topic 353, decision 1055): its first side from a to b (the direction and the length), the opposite
 * side at the width given (signed: positive to the left of a → b); anticlockwise. Null when a side has no length.
 */
export function rotatedRectangleOutline(a: Vec2, b: Vec2, width: number): Vec2[] | null {
  const l = Math.hypot(b.x - a.x, b.y - a.y);
  if (!(l > 1e-4) || !(Math.abs(width) > 1e-4)) return null;
  const n = { x: (-(b.y - a.y) / l) * width, y: ((b.x - a.x) / l) * width };
  const pts = [a, b, { x: b.x + n.x, y: b.y + n.y }, { x: a.x + n.x, y: a.y + n.y }];
  return width > 0 ? pts : [pts[0], pts[3], pts[2], pts[1]];
}

/** A circle as an outline: four corners a quarter turn apart from the point clicked on it, each edge a quarter arc bulging out. */
export function circleOutline(c: Vec2, on: Vec2): { pts: Vec2[]; arcs: number[] } | null {
  const r = Math.hypot(on.x - c.x, on.y - c.y);
  if (!(r > 1e-4)) return null;
  const a0 = Math.atan2(on.y - c.y, on.x - c.x);
  const pts = [0, 1, 2, 3].map((k) => ({ x: c.x + r * Math.cos(a0 + (k * Math.PI) / 2), y: c.y + r * Math.sin(a0 + (k * Math.PI) / 2) }));
  const rise = -r * (1 - Math.cos(Math.PI / 4));
  return { pts, arcs: [rise, rise, rise, rise] };
}

/**
 * The rise of the arc from p to q leaving p along `dir` (tangent to the edge before): to the left of p → q positive, as
 * the engine keeps it; 0 when q lies (nearly) on the tangent or behind it.
 */
export function tangentRise(p: Vec2, dir: Vec2, q: Vec2): number {
  const v = { x: q.x - p.x, y: q.y - p.y };
  const len = Math.hypot(v.x, v.y);
  if (len < 1e-9 || Math.hypot(dir.x, dir.y) < 1e-12) return 0;
  const phi = Math.atan2(dir.x * v.y - dir.y * v.x, dir.x * v.x + dir.y * v.y);
  if (Math.abs(phi) < 1e-6 || Math.abs(phi) > Math.PI * 0.95) return 0;
  return -(len / 2) * Math.tan(phi / 2);
}

/** The direction an outline being drawn arrives at its last point: along its last edge, or its arc's tangent there. */
export function arrivingDir(pts: Vec2[], rises: number[]): Vec2 | null {
  const n = pts.length;
  if (n < 2) return null;
  const arc: Arc = { a: pts[n - 2], b: pts[n - 1], rise: rises[n - 2] ?? 0 };
  return tangentAt(arc, arcLength(arc));
}

/** An elliptical edge as the engine takes it (`ellipses`): centre, major semi-axis, ratio, way round. */
export interface EllipseEdgeJson { c: [number, number]; m: [number, number]; ratio: number; ccw: boolean }

/**
 * A whole ellipse as an outline (audit S4): its centre, the end of one semi-axis, and a point giving the other's length (the longer
 * kept as the major axis); four corners at its axes' ends, each edge a quarter of it, anticlockwise.
 */
export function ellipseOutline(c: Vec2, a: Vec2, q: Vec2): { pts: Vec2[]; ellipses: EllipseEdgeJson[] } | null {
  const la = Math.hypot(a.x - c.x, a.y - c.y);
  if (!(la > 1e-4)) return null;
  const n = { x: -(a.y - c.y) / la, y: (a.x - c.x) / la };
  const b = Math.abs((q.x - c.x) * n.x + (q.y - c.y) * n.y);
  if (!(b > 1e-4)) return null;
  const m = b <= la ? { x: a.x - c.x, y: a.y - c.y } : { x: n.x * b, y: n.y * b };
  const ratio = b <= la ? b / la : la / b;
  return wholeEllipse(c, m, ratio);
}

/** A whole ellipse (centre, major semi-axis, ratio) as an outline of four quarter edges. */
export function wholeEllipse(c: Vec2, m: Vec2, ratio: number): { pts: Vec2[]; ellipses: EllipseEdgeJson[] } {
  const nn = { x: -m.y * ratio, y: m.x * ratio };
  const pts = [0, 1, 2, 3].map((k) => { const t = (k * Math.PI) / 2; return { x: c.x + m.x * Math.cos(t) + nn.x * Math.sin(t), y: c.y + m.y * Math.cos(t) + nn.y * Math.sin(t) }; });
  const e: EllipseEdgeJson = { c: [c.x, c.y], m: [m.x, m.y], ratio, ccw: true };
  return { pts, ellipses: [e, e, e, e] };
}

/** The outline methods (decision 1021: one list for the bar and the methods palette): the shapes drawn, then the sources a click takes. */
export function outlineChoices({ ellipse = false, building = false }: { ellipse?: boolean; building?: boolean } = {}): DrawMethod[] {
  return [
    { id: 'polygon', label: 'Polygon', hint: 'Click the corners, then the first one again (or Enter)', icon: Pentagon },
    { id: 'rectangle', label: 'Rectangle', hint: 'Two opposite corners', icon: RectangleHorizontal },
    { id: 'rotated', label: 'Rotated rectangle', hint: 'The start, a point giving the direction and the first side, then the width', icon: MethodRotatedRectangleIcon },
    { id: 'circle', label: 'Circle', hint: 'Its centre, then a point on it (or its radius typed)', icon: Circle },
    ...(ellipse ? [{ id: 'ellipse', label: 'Ellipse', hint: 'Its centre, the end of one semi-axis, then the other semi-axis', icon: EllipseIcon }] : []),
    { id: 'inside', label: 'Inside walls', hint: 'Click inside the walls that close round it', icon: MousePointerClick },
    { id: 'drawn', label: 'From drawn shape', hint: 'Click inside a closed drafted shape: a polyline, a rectangle, a circle', icon: PenLine },
    { id: 'room', label: 'From room', hint: 'Click inside a room: its outline', icon: RoomIcon },
    ...(building ? [{ id: 'building', label: 'Trace building', hint: 'Click anywhere on the storey: the exterior face of the core of the walls that enclose the building (stubs, fences and finishes left out)', icon: Building2 }] : []),
  ];
}

/** A polygon's Arcs switch (Space), offered while the shape is a polygon. */
export const ARCS_METHOD: DrawMethod = { id: 'arcs', label: 'Arcs', hint: 'The next edges are arcs, each going on tangent from the edge before', icon: Spline, key: 'Space' };

/** An outline bar's methods: its shapes, and Arcs while drawing a polygon. */
export function outlineMethods(opts: { ellipse?: boolean; building?: boolean } = {}): DrawMethods {
  const choices = outlineChoices(opts);
  const withArcs = [...choices, ARCS_METHOD];
  const state = ({ shape, arcs }: { shape: OutlineShape; arcs: boolean }): MethodState => shape === 'polygon'
    ? { items: withArcs, on: arcs ? [shape, 'arcs'] : [shape] }
    : { items: choices, on: [shape] };
  return {
    use: () => state(useOutlineShape()),
    get: () => state(useOutlineShape.getState()),
    choose: (id) => {
      if (id === 'arcs') toggleOutlineArcs();
      else if (choices.some((c) => c.id === id)) setOutlineShape(id as OutlineShape);
    },
  };
}

/** The tool's bar: the shape it draws, and in a polygon whether the next edges are arcs (Space); or where a click takes it from. */
export function OutlineShapeBar({ ellipse = false, building = false }: { ellipse?: boolean; building?: boolean }) {
  const { shape, arcs } = useOutlineShape();
  return (
    <span className="outline-shape" data-testid="outline-shape">
      {outlineChoices({ ellipse, building }).map(({ id, label, hint }) => (
        <button key={id} type="button" className={`cad-toggle${shape === id ? ' on' : ''}`} data-shape={id} aria-pressed={shape === id} title={hint} onClick={() => setOutlineShape(id as OutlineShape)}>{label}</button>
      ))}
      {shape === 'polygon' && <button type="button" className={`cad-toggle${arcs ? ' on' : ''}`} data-shape="arcs" aria-pressed={arcs} title={ARCS_METHOD.hint} onClick={toggleOutlineArcs}>{arcs ? 'Arcs (Space)' : 'Lines (Space)'}</button>}
    </span>
  );
}
export const PlainShapeBar = () => <OutlineShapeBar />;
/** The bar of the tools whose outline may be an ellipse (a floor, a floor opening, a ceiling, a room by outline). */
export const EllipseShapeBar = () => <OutlineShapeBar ellipse />;
/** The Floor tool's bar: an ellipse too, and the whole building traced (forum topic 158). */
export const FloorShapeBar = () => <OutlineShapeBar ellipse building />;
// The palette finds a tool's methods by its bar (decision 1021).
/** The plain bar's methods, for a tool whose bar holds it beside its own choices (a hardscape, a balcony by outline). */
export const PLAIN_OUTLINE_METHODS = outlineMethods();
barMethods(PlainShapeBar, PLAIN_OUTLINE_METHODS);
barMethods(EllipseShapeBar, outlineMethods({ ellipse: true }));
barMethods(FloorShapeBar, outlineMethods({ ellipse: true, building: true }));

/** Whether a point lies inside a closed loop (even-odd). */
export function inLoop(loop: Vec2[], p: Vec2): boolean {
  let inside = false;
  for (let i = 0, j = loop.length - 1; i < loop.length; j = i++) {
    const a = loop[i], b = loop[j];
    if ((a.y > p.y) !== (b.y > p.y) && p.x < ((b.x - a.x) * (p.y - a.y)) / (b.y - a.y) + a.x) inside = !inside;
  }
  return inside;
}
const area = (loop: Vec2[]) => Math.abs(loop.reduce((s, a, i) => { const b = loop[(i + 1) % loop.length]; return s + a.x * b.y - b.x * a.y; }, 0) / 2);

/** An outline as points for the screen: its arcs in steps, its elliptical edges along their ellipses. */
export function loopOf(o: PickedOutline): Vec2[] {
  if (!o.ellipses?.some(Boolean)) return outlinePoints(o);
  const n = o.pts.length;
  return o.pts.flatMap((a, i) => {
    const e = o.ellipses?.[i];
    if (!e) return [a];
    const b = o.pts[(i + 1) % n], m = { x: e.m[0], y: e.m[1] }, nn = { x: -m.y * e.ratio, y: m.x * e.ratio };
    const param = (q: Vec2) => { const d = { x: q.x - e.c[0], y: q.y - e.c[1] }; return Math.atan2((d.x * nn.x + d.y * nn.y) / (nn.x * nn.x + nn.y * nn.y), (d.x * m.x + d.y * m.y) / (m.x * m.x + m.y * m.y)); };
    const t0 = param(a);
    let sw = param(b) - t0;
    if (e.ccw) { while (sw <= 0) sw += 2 * Math.PI; } else { while (sw >= 0) sw -= 2 * Math.PI; }
    return Array.from({ length: 16 }, (_, k) => { const t = t0 + (sw * k) / 16; return { x: e.c[0] + m.x * Math.cos(t) + nn.x * Math.sin(t), y: e.c[1] + m.y * Math.cos(t) + nn.y * Math.sin(t) }; });
  });
}

export interface PickedOutline { pts: Vec2[]; arcs?: number[]; ellipses?: (EllipseEdgeJson | null)[] }

/** A closed drafted shape as an outline: a closed polyline's corners; a circle as four quarter arcs. */
export function outlineOfDraft(shape: unknown): PickedOutline | null {
  const s = shape as { type?: string; pts?: unknown; closed?: boolean; bulges?: unknown; c?: [number, number]; r?: number } | null;
  if (!s) return null;
  if (s.type === 'polyline' && s.closed) {
    const pts = fromPairs(s.pts);
    if (pts.length < 3) return null;
    // Its arc sides kept as arcs (in-app report #349: a floor from a polyline with arcs took their chords): a CAD bulge
    // (tan ¼ of the turn, positive anticlockwise) is the engine's rise (left positive) as −bulge · chord / 2.
    const b = Array.isArray(s.bulges) ? s.bulges : [];
    const arcs = arcsOf(pts.map((p, i) => {
      const k = typeof b[i] === 'number' && Number.isFinite(b[i]) ? (b[i] as number) : 0;
      const q = pts[(i + 1) % pts.length];
      return Math.abs(k) < 1e-12 ? 0 : -k * Math.hypot(q.x - p.x, q.y - p.y) / 2;
    }), pts.length);
    return arcs ? { pts, arcs } : { pts };
  }
  if (s.type === 'circle' && Array.isArray(s.c) && typeof s.r === 'number') return circleOutline({ x: s.c[0], y: s.c[1] }, { x: s.c[0] + s.r, y: s.c[1] });
  // A whole ellipse (audit S4), its four quarter edges along it.
  const e = shape as { type?: string; c?: [number, number]; m?: [number, number]; ratio?: number; start?: number; end?: number };
  if (e.type === 'ellipse' && Array.isArray(e.c) && Array.isArray(e.m) && typeof e.ratio === 'number' && !(e.start || e.end)) return wholeEllipse({ x: e.c[0], y: e.c[1] }, { x: e.m[0], y: e.m[1] }, e.ratio);
  return null;
}

/**
 * The outline a click takes (audit S4): inside the walls round it (the engine's), the smallest closed drafted shape of the plan
 * round it (`viewId`: the plan's own drafting; any plan's when none), or the smallest room of the storey round it (a drawn room's
 * corners and arcs; else the outline it found). A text saying why when there is none.
 */
export async function pickOutline(source: OutlineShape, p: Vec2, storeyId: string | null, viewId?: string | null): Promise<PickedOutline | string> {
  // The whole building (forum topic 158, the Floor tool's): the exterior face of the core of the walls that enclose it, the engine's.
  if (source === 'building') {
    try {
      // Asked directly, so the engine's reason (where the walls leave a gap) reaches the user.
      const r = await engine.call<{ points?: unknown; arcs?: unknown }>('doc.query', { name: 'architecture.buildingOutline', args: { ...(storeyId ? { storeyId } : {}), at: [p.x, p.y] } });
      const pts = fromPairs(r?.points);
      return pts.length >= 3 ? { pts, ...(Array.isArray(r?.arcs) ? { arcs: arcsOf(r.arcs, pts.length) } : {}) } : 'The walls do not close round the building.';
    } catch (e) {
      return e instanceof Error ? e.message : 'The walls do not close round the building.';
    }
  }
  // A curved wall's face comes back as a true arc, not its chords (issue #189, decision 1134).
  const inside = async (at: Vec2): Promise<PickedOutline | null> => {
    const r = await query<{ points?: unknown; arcs?: unknown }>('architecture.outlineInside', { ...(storeyId ? { storeyId } : {}), x: at.x, y: at.y });
    const pts = fromPairs(r?.points);
    return pts.length >= 3 ? { pts, ...(Array.isArray(r?.arcs) ? { arcs: arcsOf(r.arcs, pts.length) } : {}) } : null;
  };
  if (source === 'inside') return (await inside(p)) ?? 'No walls close round that point.';
  const { nodes, render } = useSession.getState();
  // A room the walls bound keeps its node, to be taken again from the walls (issue #189).
  const found: (PickedOutline & { room?: NodeDto })[] = [];
  for (const n of nodes.values()) {
    if (source === 'drawn') {
      if (n.props.predefinedType !== 'DRAFT' || (viewId && n.props.viewId !== viewId)) continue;
      const o = outlineOfDraft(n.props.shape);
      if (o) found.push(o);
    } else if (source === 'room' && n.type === 'IfcSpace' && (!storeyId || n.storeyId === storeyId)) {
      const corners = fromPairs(n.props.contour);
      if (n.props.auto === false && corners.length >= 3) {
        const ellipses = Array.isArray(n.props.ellipses) && n.props.ellipses.length === corners.length ? (n.props.ellipses as (EllipseEdgeJson | null)[]) : undefined;
        found.push({ pts: corners, arcs: arcsOf(n.props.arcs, corners.length), ...(ellipses ? { ellipses } : {}) });
        continue;
      }
      const item = render.get(n.id)?.plan.find((x) => x.kind === 'room');
      const pts = item ? Array.from({ length: Math.floor(item.points.length / 2) }, (_, i) => ({ x: item.points[2 * i], y: item.points[2 * i + 1] })) : corners;
      if (pts.length >= 3) found.push({ pts, room: n });
    }
  }
  const hit = found.filter((o) => inLoop(loopOf(o), p)).sort((a, b) => area(loopOf(a)) - area(loopOf(b)))[0];
  // A room the walls bound, taken again from them where it was placed: its curved walls' faces as arcs (issue #189).
  if (hit && source === 'room' && hit.room) {
    const seed = pt(hit.room.props.seed);
    const exact = seed ? await inside(seed).catch(() => null) : null;
    if (exact && inLoop(loopOf(exact), p)) return exact;
  }
  if (hit) return hit.room ? { pts: hit.pts } : hit;
  return source === 'drawn' ? 'Click inside a closed drafted shape (a closed polyline, a rectangle or a circle).' : 'Click inside a room.';
}
