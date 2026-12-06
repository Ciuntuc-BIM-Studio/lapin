/**
 * The Wall tool's shapes and picked lines (GitHub #68, forum topic 122), beside Line and the arcs: Rectangle, Rotated rectangle,
 * Circle, Ellipse and Spline drawn as on a floor's bar, then walls all round it; Pick line (a drafted line, arc or a polyline's
 * side), Pick shape (all of a drafted shape) and Between two lines (a wall centred between two parallel drafted lines, over a
 * PDF or DWG underlay). Every shape's walls are made by architecture.addWalls on the line chosen in the bar, joined to each
 * other, one undo step; ellipses and splines come as curved walls within the one rule's tolerance (Lapin.Geometry/Chords).
 */

import { create } from 'zustand';
import { BetweenHorizontalStart, Circle, MousePointerClick, PenLine, RectangleHorizontal, Spline } from 'lucide-react';
import { EllipseIcon, MethodRotatedRectangleIcon } from '../../icons';
import type { DrawMethod } from '../../platform/drawMethods';
import type { Gesture, ToolContext, ToolInput, Vec2 } from '../../platform/module';
import type { NodeDto } from '../../engine/protocol';
import type { ChainExtra } from '../core/chainTool';
import { notify } from '../../app/store';
import { useSession } from '../../engine/session';
import { fromJson, nearestOnShape } from '../../viewport/cad/shapes';
import { newWallSection } from './newWallSection';

/** The modes the Wall tool takes beside Line and the arcs. */
export const WALL_SHAPE_METHODS: readonly DrawMethod[] = [
  { id: 'rectangle', label: 'Rectangle', hint: 'Two opposite corners: four walls round it, joined', icon: RectangleHorizontal },
  { id: 'rotated', label: 'Rotated rectangle', hint: 'The start, a point giving the direction and the first side, then the width: four walls round it', icon: MethodRotatedRectangleIcon },
  { id: 'circle', label: 'Circle', hint: 'Its centre, then a point on it (or its radius typed): curved walls round it', icon: Circle },
  { id: 'ellipse', label: 'Ellipse', hint: 'Its centre, the end of one semi-axis, then the other: curved walls round it', icon: EllipseIcon },
  { id: 'spline', label: 'Spline', hint: 'The points the curve passes through, then Enter (or the first point again to close it): curved walls along it', icon: Spline },
  { id: 'pickLine', label: 'Pick line', hint: 'Click a drafted line, arc or circle, or one side of a polyline: walls along it', icon: MousePointerClick },
  { id: 'pickShape', label: 'Pick shape', hint: 'Click a drafted shape: walls along all of it, joined at its corners', icon: PenLine },
  { id: 'between', label: 'Between two lines', hint: 'Click two parallel drafted lines: a wall centred between them, where they run side by side', icon: BetweenHorizontalStart },
];

/** What becomes of a drafted shape picked once its walls are made: kept, deleted, or hidden in its view. */
export type PickedSource = 'keep' | 'delete' | 'hide';
export const usePickedSource = create<{ source: PickedSource }>(() => ({ source: 'keep' }));

/** The first line picked for Between two lines, until the second. */
let firstLine: { id: string; a: Vec2; b: Vec2 } | null = null;
/** Forgets a first line picked (the mode changed, the tool put down). */
export const forgetFirstLine = () => { firstLine = null; };

/** Drafted shapes are drawn by the drafting canvas, not picked as elements: a click, and the nearest drafted shape of the plan to it. */
const PICK: Gesture = { kind: 'point' };

/** How near a click must come to a drafted shape to pick it (m). */
const REACH = 0.3;
/** How far the second of two lines may lie from the click (m): the click snaps, maybe onto the first line beside it, so the nearest other line is taken. */
const ACROSS = 1;

/** The drafted shape of the plan nearest p, within reach (`except`: one left out, the first of two lines; the click snaps, maybe onto the line beside). */
export function draftedAt(p: Vec2, viewId: string, storeyId: string, except?: string, reach = REACH): NodeDto | null {
  let best: NodeDto | null = null, near = reach;
  for (const n of useSession.getState().nodes.values()) {
    if (n.id === except || n.type !== 'IfcAnnotation' || n.props.predefinedType !== 'DRAFT' || (n.props.viewId !== viewId && n.props.viewId !== `plan:${storeyId}`)) continue;
    const shape = n.props.shape && typeof n.props.shape === 'object' ? fromJson(n.props.shape as Parameters<typeof fromJson>[0]) : null;
    if (!shape) continue;
    const d = nearestOnShape(shape, p).dist;
    if (d < near) { near = d; best = n; }
  }
  return best;
}

function gesture(mode: string): Gesture {
  // Another mode chosen: a first line picked for Between two lines is let go.
  if (mode !== 'between') firstLine = null;
  switch (mode) {
    case 'rectangle': case 'rotated': case 'circle': case 'ellipse': return { kind: 'polygon', shapes: true, shape: mode };
    case 'spline': return { kind: 'polyline', closes: true, smooth: true };
    default: return PICK;
  }
}

const pair = (p: Vec2): [number, number] => [p.x, p.y];
const pointOf = (v: unknown): Vec2 | null => (Array.isArray(v) && typeof v[0] === 'number' && typeof v[1] === 'number' ? { x: v[0], y: v[1] } : null);

/** A closed outline the plan's polygon gesture gave (its corners, each edge's rise) as a drafted polyline: its arcs as bulges. */
export function outlineShape(points: Vec2[], arcs?: number[]): Record<string, unknown> {
  const n = points.length;
  const bulges = points.map((a, i) => {
    const b = points[(i + 1) % n];
    const chord = Math.hypot(b.x - a.x, b.y - a.y);
    // The rise is to the left of the edge when positive; a bulge, anticlockwise (bulging to the right) when positive.
    return chord > 1e-9 ? (-2 * (arcs?.[i] ?? 0)) / chord : 0;
  });
  return { type: 'polyline', pts: points.map(pair), closed: true, ...(bulges.some((b) => Math.abs(b) > 1e-12) ? { bulges } : {}) };
}

/** The points of a spline drawn (the first again last when it was closed) as a drafted spline. */
export function splineShape(points: Vec2[]): Record<string, unknown> | null {
  const closed = points.length >= 4 && Math.hypot(points[0].x - points[points.length - 1].x, points[0].y - points[points.length - 1].y) < 1e-9;
  const pts = closed ? points.slice(0, -1) : points;
  if (pts.length < 2) return null;
  return { type: 'spline', pts: pts.map(pair), ...(closed ? { closed: true } : {}) };
}

/** The distance from p to the segment a–b. */
function toSegment(p: Vec2, a: Vec2, b: Vec2): number {
  const dx = b.x - a.x, dy = b.y - a.y;
  const l2 = dx * dx + dy * dy;
  const t = l2 > 0 ? Math.max(0, Math.min(1, ((p.x - a.x) * dx + (p.y - a.y) * dy) / l2)) : 0;
  return Math.hypot(a.x + dx * t - p.x, a.y + dy * t - p.y);
}

/**
 * The piece of a drafted shape picked at p (Pick line): a line itself, a polyline's side nearest p (curved by its bulge), an arc,
 * a circle, an ellipse or a spline whole; `whole`: whether that piece is all of the shape (so it may go once walled).
 */
export function pickedPiece(shape: Record<string, unknown>, p: Vec2): { shape: Record<string, unknown>; whole: boolean } | null {
  if (shape.type !== 'polyline') return shape.type === 'line' || shape.type === 'arc' || shape.type === 'circle' || shape.type === 'ellipse' || shape.type === 'spline' ? { shape, whole: true } : null;
  const pts = (Array.isArray(shape.pts) ? shape.pts : []).map(pointOf).filter((q): q is Vec2 => !!q);
  const closed = shape.closed === true;
  const sides = closed ? pts.length : pts.length - 1;
  if (sides < 1) return null;
  let best = 0, dist = Infinity;
  for (let i = 0; i < sides; i++) {
    const d = toSegment(p, pts[i], pts[(i + 1) % pts.length]);
    if (d < dist) { dist = d; best = i; }
  }
  const bulge = Array.isArray(shape.bulges) && typeof shape.bulges[best] === 'number' ? shape.bulges[best] as number : 0;
  const piece = { type: 'polyline', pts: [pair(pts[best]), pair(pts[(best + 1) % pts.length])], closed: false, ...(Math.abs(bulge) > 1e-12 ? { bulges: [bulge, 0] } : {}) };
  return { shape: piece, whole: sides === 1 };
}

/** A straight piece of a drafted shape picked at p (a line, a polyline's straight side), for Between two lines; null when curved. */
export function straightPiece(shape: Record<string, unknown>, p: Vec2): { a: Vec2; b: Vec2 } | null {
  if (shape.type === 'line') { const a = pointOf(shape.a), b = pointOf(shape.b); return a && b ? { a, b } : null; }
  const piece = pickedPiece(shape, p);
  if (!piece || piece.shape.type !== 'polyline' || piece.shape.bulges) return null;
  const [a, b] = (piece.shape.pts as [number, number][]).map(([x, y]) => ({ x, y }));
  return { a, b };
}

/**
 * The axis of a wall centred between two lines (Between two lines): along the first, half way across to the second, over the length
 * where they run side by side; and how far apart they are. A string says why there is none (not parallel, not side by side).
 */
export function betweenLines(l1: { a: Vec2; b: Vec2 }, l2: { a: Vec2; b: Vec2 }): { a: Vec2; b: Vec2; gap: number } | string {
  const len = Math.hypot(l1.b.x - l1.a.x, l1.b.y - l1.a.y);
  const len2 = Math.hypot(l2.b.x - l2.a.x, l2.b.y - l2.a.y);
  if (len < 1e-6 || len2 < 1e-6) return 'A line picked has no length.';
  const d = { x: (l1.b.x - l1.a.x) / len, y: (l1.b.y - l1.a.y) / len };
  const d2 = { x: (l2.b.x - l2.a.x) / len2, y: (l2.b.y - l2.a.y) / len2 };
  // Parallel within half a degree.
  if (Math.abs(d.x * d2.y - d.y * d2.x) > Math.sin(Math.PI / 360)) return 'The two lines are not parallel: pick two lines that run side by side.';
  const n = { x: -d.y, y: d.x };
  const across = (l2.a.x - l1.a.x) * n.x + (l2.a.y - l1.a.y) * n.y;
  if (Math.abs(across) < 1e-4) return 'The two lines lie on one another: pick the second line across from the first.';
  const along = (q: Vec2) => (q.x - l1.a.x) * d.x + (q.y - l1.a.y) * d.y;
  const [t2a, t2b] = [along(l2.a), along(l2.b)].sort((x, y) => x - y);
  const from = Math.max(0, t2a), to = Math.min(len, t2b);
  if (to - from < 1e-3) return 'The two lines do not run side by side: the wall goes where both are.';
  const at = (t: number) => ({ x: l1.a.x + d.x * t + n.x * across / 2, y: l1.a.y + d.y * t + n.y * across / 2 });
  return { a: at(from), b: at(to), gap: Math.abs(across) };
}

/**
 * The Wall tool's extra modes: `args`, the arguments every wall drawn now takes (its type, the line it is drawn on, its top,
 * its lean).
 */
export function wallShapes(args: (ctx: ToolContext) => Record<string, unknown>): ChainExtra {
  const walls = async (ctx: ToolContext, shape: Record<string, unknown>, label: string, source?: { node: NodeDto }) => {
    const add = { command: 'architecture.addWalls', args: { ...args(ctx), shape } };
    const what = usePickedSource.getState().source;
    const id = source?.node.id;
    const viewId = typeof source?.node.props.viewId === 'string' ? source.node.props.viewId : null;
    const after = !id || what === 'keep' ? null
      : what === 'delete' ? { command: 'element.delete', args: { ids: [id] } }
      : viewId ? { command: 'view.hideElements', args: { viewId, ids: [id] } } : null;
    // One undo step: the walls, and what becomes of the shape they follow.
    await ctx.execute('edit.batch', { steps: after ? [add, after] : [add], label });
  };
  return {
    methods: WALL_SHAPE_METHODS,
    gesture,
    complete: async (mode: string, input: ToolInput, ctx: ToolContext) => {
      const { points, arcs, ellipses } = input;
      const entity = mode === 'pickLine' || mode === 'pickShape' || mode === 'between' ? (mode === 'between' && firstLine ? draftedAt(points[0], ctx.viewId, ctx.storeyId, firstLine.id, ACROSS) : draftedAt(points[0], ctx.viewId, ctx.storeyId)) : null;
      switch (mode) {
        case 'rectangle': case 'rotated': case 'circle': {
          if (points.length >= 3) await walls(ctx, outlineShape(points, arcs), 'Walls');
          return;
        }
        case 'ellipse': {
          const e = ellipses?.find(Boolean) as { c: [number, number]; m: [number, number]; ratio: number } | undefined;
          if (e) await walls(ctx, { type: 'ellipse', c: e.c, m: e.m, ratio: e.ratio }, 'Walls');
          return;
        }
        case 'spline': {
          const s = splineShape(points);
          if (s) await walls(ctx, s, 'Walls');
          return;
        }
        case 'pickLine': case 'pickShape': {
          const shape = entity?.props.shape as Record<string, unknown> | undefined;
          if (!entity || !shape) { notify('Click a drafted line, arc, circle, ellipse, spline or polyline.'); return; }
          const piece = mode === 'pickShape' ? { shape, whole: true } : pickedPiece(shape, points[0]);
          if (!piece) { notify('Walls follow lines, polylines, arcs, circles, ellipses and splines.'); return; }
          await walls(ctx, piece.shape, 'Walls', piece.whole ? { node: entity } : undefined);
          return;
        }
        case 'between': {
          const shape = entity?.props.shape as Record<string, unknown> | undefined;
          const straight = entity && shape ? straightPiece(shape, points[0]) : null;
          if (!entity || !straight) { notify('Click a straight drafted line, or a straight side of a polyline.'); return; }
          if (!firstLine) {
            firstLine = { id: entity.id, ...straight };
            notify('Now click the second line, across from the first.');
            return;
          }
          const first = firstLine;
          firstLine = null;
          const axis = betweenLines(first, straight);
          if (typeof axis === 'string') { notify(axis); return; }
          const { bands } = newWallSection();
          const thickness = bands.length ? Math.max(...bands.map((b) => b.to)) - Math.min(...bands.map((b) => b.from)) : 0;
          // Centred between them whatever line the bar draws on: on its core's centre (still flipped by Space).
          const { reference: _r, rememberReference: _k, ...own } = args(ctx);
          await ctx.execute('architecture.addWall', { ...own, x1: axis.a.x, y1: axis.a.y, x2: axis.b.x, y2: axis.b.y });
          if (thickness > 0 && Math.abs(thickness - axis.gap) > 0.001) notify('The wall is centred between the lines, but its type is not as thick as they are apart: pick a type of that thickness to fill the gap.');
          return;
        }
      }
    },
  };
}

/** The bar's choice of what becomes of a drafted shape picked (Pick line, Pick shape), shown in those modes. */
export function PickedSourceOption() {
  const source = usePickedSource((s) => s.source);
  return (
    <select className={`cad-layer${source !== 'keep' ? ' on' : ''}`} value={source} data-testid="wall-picked-source" title="What becomes of the drafted shape once its walls are made (a polyline's one side picked keeps the polyline)"
      onChange={(e) => usePickedSource.setState({ source: e.target.value as PickedSource })}>
      <option value="keep">Keep the line</option>
      <option value="hide">Hide the line in the view</option>
      <option value="delete">Delete the line</option>
    </select>
  );
}
