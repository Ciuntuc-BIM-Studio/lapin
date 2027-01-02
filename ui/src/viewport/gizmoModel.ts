/**
 * The 3D view's gizmo (in-app idea #322, forum topics 541 and 506; docs/plan-3d-modelling.md §Gizmo): three arrows, three
 * plane squares and rings on the selection, with scale handles where the selection's module can scale it. Gizmo3D.tsx draws it
 * and takes the mouse; this is its geometry and rules, kept apart to be tested.
 *
 * - **Where:** the middle of the selection's box, or a pivot the user dragged there (the centre's dot, snapped to the model).
 * - **Which way:** the world's axes, the first element's own (its plan angle: a wall's run, a part's rotation), or the Studio
 *   work plane's when one is active (Sketch on face, a reference plane).
 * - **What it does:** a move along an arrow or in a plane and a turn about an upright ring are element.transform (any element it
 *   moves and turns; one undo step); a turn about any other ring and a scale are asked of the module whose elements all are
 *   (`gizmo3d` in platform/module.ts: Studio adds a step to each solid), else that handle is not shown.
 */

import { create } from 'zustand';
import type { NodeDto } from '../engine/protocol';
import type { Vec3 } from './camera';
import type { Ray3 } from './snap3d';
import { lineNearRay } from './snap3d';
import { moveArgs } from './moveIn3d';
import type { GizmoMode } from '../app/display';

export type GizmoAxis = 'x' | 'y' | 'z';
export type GizmoHandle =
  | { kind: 'move'; axis: GizmoAxis }
  | { kind: 'plane'; normal: GizmoAxis }
  | { kind: 'turn'; axis: GizmoAxis }
  | { kind: 'scale'; axis: GizmoAxis | 'all' }
  | { kind: 'pivot' };

/** The gizmo's three unit axes in the model. */
export interface GizmoFrame { x: Vec3; y: Vec3; z: Vec3 }
export type GizmoSpace = 'world' | 'local' | 'plane';

/** The gizmo's way and its pivot (one the user dragged, for the selection `pivotFor`), for this session. */
export const useGizmo = create<{ space: GizmoSpace; pivot: Vec3 | null; pivotFor: string }>(() => ({ space: 'world', pivot: null, pivotFor: '' }));

export const AXIS_COLOR: Record<GizmoAxis, string> = { x: '#d33f2f', y: '#2f9e6a', z: '#3a6fd8' };

const dot = (a: Vec3, b: Vec3) => a.x * b.x + a.y * b.y + a.z * b.z;
const sub = (a: Vec3, b: Vec3): Vec3 => ({ x: a.x - b.x, y: a.y - b.y, z: a.z - b.z });
const addk = (a: Vec3, b: Vec3, k = 1): Vec3 => ({ x: a.x + b.x * k, y: a.y + b.y * k, z: a.z + b.z * k });
const cross = (a: Vec3, b: Vec3): Vec3 => ({ x: a.y * b.z - a.z * b.y, y: a.z * b.x - a.x * b.z, z: a.x * b.y - a.y * b.x });
const len = (a: Vec3) => Math.hypot(a.x, a.y, a.z);
const unit = (a: Vec3): Vec3 => { const l = len(a) || 1; return { x: a.x / l, y: a.y / l, z: a.z / l }; };

export const WORLD: GizmoFrame = { x: { x: 1, y: 0, z: 0 }, y: { x: 0, y: 1, z: 0 }, z: { x: 0, y: 0, z: 1 } };

/** The world's axes turned about the upright by `deg` (an element's own axes in plan). */
export function turnedFrame(deg: number): GizmoFrame {
  const a = (deg * Math.PI) / 180, c = Math.cos(a), s = Math.sin(a);
  return { x: { x: c, y: s, z: 0 }, y: { x: -s, y: c, z: 0 }, z: { x: 0, y: 0, z: 1 } };
}

/** A work plane's axes: its right, its up, its normal (made square and of unit length). */
export function planeFrame(p: { right: Vec3; normal: Vec3 }): GizmoFrame {
  const z = unit(p.normal);
  const x = unit(sub(p.right, { x: z.x * dot(p.right, z), y: z.y * dot(p.right, z), z: z.z * dot(p.right, z) }));
  return { x, y: cross(z, x), z };
}

/** The angle an element runs at in plan (degrees): its own `rotation`, a wall's or a beam's start to end; 0 otherwise. */
export function planAngleOf(n: NodeDto | undefined): number {
  if (!n) return 0;
  const r = n.props.rotation;
  if (typeof r === 'number' && Number.isFinite(r)) return r;
  const s = n.props.start, e = n.props.end;
  if (Array.isArray(s) && Array.isArray(e) && s.length >= 2 && e.length >= 2) {
    const dx = Number(e[0]) - Number(s[0]), dy = Number(e[1]) - Number(s[1]);
    if (Math.hypot(dx, dy) > 1e-9) return (Math.atan2(dy, dx) * 180) / Math.PI;
  }
  return 0;
}

/** The gizmo's frame for its space; the world's when the space has nothing to go by. */
export function frameFor(space: GizmoSpace, first: NodeDto | undefined, plane: { right: Vec3; normal: Vec3 } | null): GizmoFrame {
  if (space === 'local') return turnedFrame(planAngleOf(first));
  if (space === 'plane' && plane) return planeFrame(plane);
  return WORLD;
}

/** Whether a direction stands upright (a turn about it is a turn in plan, which every element takes). */
export const upright = (d: Vec3): boolean => Math.abs(unit(d).z) > 1 - 1e-6;

/** How far along the axis through `at` the cursor's ray goes (null when they run together). */
export function alongAxis(at: Vec3, dir: Vec3, ray: Ray3): number | null { return lineNearRay(at, dir, ray); }

/** Where the ray meets the plane through `at` square to `n` (null when it runs along it or away). */
export function rayOnPlane(at: Vec3, n: Vec3, ray: Ray3): Vec3 | null {
  const den = dot(ray.dir, n);
  if (Math.abs(den) < 1e-9) return null;
  const t = dot(sub(at, ray.origin), n) / den;
  return t < 0 ? null : addk(ray.origin, ray.dir, t);
}

/** The angle (degrees, counter-clockwise seen from the axis' tip) from `a` to `b` about `axis` through `c`. */
export function angleAbout(c: Vec3, axis: Vec3, a: Vec3, b: Vec3): number {
  const n = unit(axis);
  const u = sub(a, c), v = sub(b, c);
  const pu = addk(u, n, -dot(u, n)), pv = addk(v, n, -dot(v, n));
  if (len(pu) < 1e-12 || len(pv) < 1e-12) return 0;
  return (Math.atan2(dot(n, cross(pu, pv)), dot(pu, pv)) * 180) / Math.PI;
}

/** A value kept to its step (none: as it is). */
export const toStep = (v: number, step: number): number => (step > 0 ? Math.round(Math.round(v / step) * step * 1e9) / 1e9 : v);

/** The displacement in the model of `a` along the frame's `u` and `b` along its `v`. */
export const inFrame = (f: GizmoFrame, d: Partial<Record<GizmoAxis, number>>): Vec3 =>
  addk(addk(addk({ x: 0, y: 0, z: 0 }, f.x, d.x ?? 0), f.y, d.y ?? 0), f.z, d.z ?? 0);

/** The other two axes of a plane handle. */
export const planeAxes = (normal: GizmoAxis): [GizmoAxis, GizmoAxis] => (normal === 'x' ? ['y', 'z'] : normal === 'y' ? ['x', 'z'] : ['x', 'y']);

/**
 * A value typed for a handle: a length (the project's unit) for an arrow, `a,b` for a plane (its two axes), degrees for a ring,
 * a factor (or a percentage, `150%`) for a scale; null when it does not read.
 */
export function typedValue(h: GizmoHandle, text: string, parseLength: (t: string) => number | null): number | [number, number] | null {
  const t = text.trim();
  if (!t) return null;
  switch (h.kind) {
    case 'move': return parseLength(t);
    case 'plane': {
      const parts = t.split(/[,;]/).map((x) => x.trim());
      if (parts.length !== 2) return null;
      const a = parseLength(parts[0]), b = parseLength(parts[1]);
      return a == null || b == null ? null : [a, b];
    }
    case 'turn': { const v = Number(t.replace(/°$/, '').replace(',', '.')); return Number.isFinite(v) ? v : null; }
    case 'scale': {
      const pct = /%$/.test(t);
      const v = Number(t.replace(/%$/, '').replace(/^[x×*]/i, '').replace(',', '.'));
      if (!Number.isFinite(v)) return null;
      const k = pct ? v / 100 : v;
      return k > 1e-6 ? k : null;
    }
    default: return null;
  }
}

/** A request to the engine: the command and its arguments. */
export interface GizmoRequest { command: string; args: Record<string, unknown> }

/** A move by `by` (the model's), or its copy: element.transform's, the vertical part as `up`. */
export const moveRequest = (ids: readonly string[], by: Vec3, copy: boolean): GizmoRequest => ({ command: 'element.transform', args: moveArgs(ids, copy, by) });

/**
 * A turn about the upright through `centre` (degrees about +z; an axis pointing down turns the other way): element.transform's
 * rotate, or its copy. Null when the axis does not stand upright (the module's to do, or not at all).
 */
export function turnRequest(ids: readonly string[], centre: Vec3, axis: Vec3, degrees: number, copy: boolean): GizmoRequest | null {
  if (!upright(axis)) return null;
  const angle = Math.round((axis.z > 0 ? degrees : -degrees) * 1e9) / 1e9;
  const args: Record<string, unknown> = { ids: [...ids], op: 'rotate', center: [centre.x, centre.y], angle };
  if (copy) args.copy = true;
  return { command: 'element.transform', args };
}

/** Whether an operation is worth sending: a move of more than a tenth of a millimetre, a turn of more than a thousandth of a degree, a scale off 1. */
export function worthIt(h: GizmoHandle, v: { by?: Vec3; degrees?: number; factor?: number }): boolean {
  if (h.kind === 'move' || h.kind === 'plane') return !!v.by && len(v.by) > 1e-4;
  if (h.kind === 'turn') return Math.abs(v.degrees ?? 0) > 1e-3;
  if (h.kind === 'scale') return Math.abs((v.factor ?? 1) - 1) > 1e-6;
  return false;
}

/** The middle of a box (min, max), or null when there is none. */
export const middle = (min: Vec3, max: Vec3): Vec3 => ({ x: (min.x + max.x) / 2, y: (min.y + max.y) / 2, z: (min.z + max.z) / 2 });

/** The points of a ring about `axis` through `c` of radius `r` (n points), drawn on the screen as a polyline. */
export function ringPoints(c: Vec3, f: GizmoFrame, axis: GizmoAxis, r: number, n = 48): Vec3[] {
  const [a, b] = planeAxes(axis);
  const out: Vec3[] = [];
  for (let i = 0; i <= n; i++) {
    const t = (i / n) * Math.PI * 2;
    out.push(addk(addk(c, f[a], Math.cos(t) * r), f[b], Math.sin(t) * r));
  }
  return out;
}

/** The label a handle's live value is shown with. */
export function valueLabel(h: GizmoHandle, v: { along?: number; by?: [number, number]; degrees?: number; factor?: number }, formatLength: (m: number) => string): string {
  switch (h.kind) {
    case 'move': return formatLength(v.along ?? 0);
    case 'plane': return `${formatLength(v.by?.[0] ?? 0)}, ${formatLength(v.by?.[1] ?? 0)}`;
    case 'turn': return `${(Math.round((v.degrees ?? 0) * 100) / 100).toString()}°`;
    case 'scale': return `× ${(Math.round((v.factor ?? 1) * 1000) / 1000).toString()}`;
    default: return '';
  }
}

/** The classes the gizmo never stands on (a level, the project, the site, a view). */
const NOT_MOVABLE = ['IfcBuildingStorey', 'IfcProject', 'IfcSite', 'IfcBuilding', 'LapinView'];

/** Whether the gizmo can stand on this selection: every one editable, not pinned, and none of the structure above the elements. */
export const gizmoUsable = (nodes: readonly NodeDto[], selectedCount: number): boolean =>
  nodes.length > 0 && nodes.length === selectedCount && nodes.every((n) => n.editable && n.props.pinned !== true && !NOT_MOVABLE.includes(n.type));

/**
 * Whether the passive gizmo (the one on a selection, no command asking for it) shows: never in 'off'; always in 'always'; in 'studio'
 * when the Studio ribbon tab is the active one, every selected element is a Studio solid, or a Studio sub-pick (an edge, a corner) is
 * active (docs/plan-gizmo-universal.md, stage 1).
 */
export function gizmoShown(mode: GizmoMode, c: { studioTab: boolean; studioSelection: boolean; subPick: boolean }): boolean {
  if (mode === 'off') return false;
  if (mode === 'always') return true;
  return c.studioTab || c.studioSelection || c.subPick;
}

/** The commands whose handles the gizmo shows in the 3D view (docs/plan-gizmo-universal.md, stage 2). */
export type GizmoCmd = 'move' | 'copy' | 'rotate';

/** Which handles a command shows: Move and Copy the arrows and the plane squares, Rotate the rings. */
export const commandHandles = (cmd: GizmoCmd | null): { arrows: boolean; planes: boolean; rings: boolean; scale: boolean } =>
  cmd === 'rotate' ? { arrows: false, planes: false, rings: true, scale: false }
    : cmd ? { arrows: true, planes: true, rings: false, scale: false }
      : { arrows: true, planes: true, rings: true, scale: true };

/** What the first prompt of Move, Copy and Rotate in the 3D view says (the gizmo is on the selection). */
export const GIZMO_PROMPT = 'Pick an arrow, a plane or a ring, or type X, Y or Z; or click a base point';

/** A direction held by key: the axis, as a plane (Shift: the plane without that axis) or a line, in the world's frame or the gizmo's own. */
export interface GizmoHold { axis: GizmoAxis; plane: boolean; local: boolean }

/** The axis a key stands for (x, y or z, either case), or null. */
export const holdAxisOf = (key: string): GizmoAxis | null => { const k = key.toLowerCase(); return k === 'x' || k === 'y' || k === 'z' ? k : null; };

/**
 * The hold after X, Y or Z is pressed (Shift for the plane): none or another axis (or the other of line and plane) holds the world's
 * axis; the same key again holds the gizmo's Local one; a third time lets go. A turn has no plane: Shift is ignored.
 */
export function nextHold(prev: GizmoHold | null, axis: GizmoAxis, shift: boolean, cmd: GizmoCmd): GizmoHold | null {
  const plane = shift && cmd !== 'rotate';
  if (!prev || prev.axis !== axis || prev.plane !== plane) return { axis, plane, local: false };
  return prev.local ? null : { axis, plane, local: true };
}

/** The handle a hold stands for in a command: the arrow, the plane square (normal = the axis left out) or the ring. */
export const holdHandle = (h: GizmoHold, cmd: GizmoCmd): GizmoHandle =>
  cmd === 'rotate' ? { kind: 'turn', axis: h.axis } : h.plane ? { kind: 'plane', normal: h.axis } : { kind: 'move', axis: h.axis };

/**
 * Whether a key is the gizmo's to take as a held axis: no Ctrl, Cmd or Alt; the command's input box (the gizmo's own, or none) empty;
 * nothing typed on the command line. A key in any other field, or with text already typed, stays a letter of that text.
 */
export function holdKeyTaken(e: { ctrlKey: boolean; metaKey: boolean; altKey: boolean }, boxText: string, bufferText: string): boolean {
  return !e.ctrlKey && !e.metaKey && !e.altKey && boxText === '' && bufferText === '';
}

/** The direction held by key in the running command, if any (Gizmo3D.tsx sets it; the 3D click paths of Move and Draft leave a click to the gizmo while it is set). */
export const useGizmoHold = create<{ hold: GizmoHold | null }>(() => ({ hold: null }));

/**
 * The active direction (Blender's way, the owner's request of 01.01.2027): an arrow or a plane square clicked without dragging
 * stays chosen on that gizmo, drawn bright with its axis long through the pivot, until it is clicked again, Esc, or the selection
 * changes. A value typed then moves along it (Enter), and Move (M, the ribbon's, the Picked bar's) starts held on it.
 * `target`: what the gizmo stands on (the selection's ids, or a sub-pick's key), so a choice never carries over to another.
 */
export type ActiveHandle = { kind: 'move'; axis: GizmoAxis } | { kind: 'plane'; normal: GizmoAxis };
export interface ActiveAxis { target: string; handle: ActiveHandle; local: boolean; text: string }
export const useGizmoAxis = create<{ active: ActiveAxis | null }>(() => ({ active: null }));

export const handleKey = (h: GizmoHandle): string => h.kind === 'pivot' ? 'pivot' : h.kind === 'plane' ? `plane-${h.normal}` : `${h.kind}-${h.axis}`;

/** The active direction after a click on `handle`: the same one again lets it go; another (or another target's) becomes it. */
export function toggleActive(prev: ActiveAxis | null, target: string, handle: ActiveHandle, local: boolean): ActiveAxis | null {
  if (prev && prev.target === target && handleKey(prev.handle) === handleKey(handle)) return null;
  return { target, handle, local, text: '' };
}

/** The active direction of this gizmo, if it has one. */
export const activeFor = (a: ActiveAxis | null, target: string): ActiveAxis | null => (a && a.target === target ? a : null);

/** The hold a command started with an active direction begins with (the arrow's axis, or the square's plane). */
export const holdOfActive = (a: ActiveAxis): GizmoHold =>
  a.handle.kind === 'move' ? { axis: a.handle.axis, plane: false, local: a.local } : { axis: a.handle.normal, plane: true, local: a.local };

/**
 * Whether text typed for an active direction is taken: empty, or begun with a digit, a sign or a decimal mark (so a letter typed
 * first — M for Move, R — stays the shortcut it is; units come after a number).
 */
export const typedTaken = (text: string): boolean => text === '' || /^[-+0-9.,]/.test(text);

/**
 * The unit shown beside a typed value (P4 of the UI audit: "1.5" in a millimetre project moved a wall 1.5 mm): the project's
 * length unit for a distance or a square's two (a bare number in feet and inches is feet), ° for a turn, × for a scale; empty
 * once the text names its own unit (1.5m, 150 cm, 2'6", 45°, 150%) or while nothing is typed of a kind that has none.
 */
export function typedMark(h: { kind: string }, text: string, units: 'mm' | 'cm' | 'm' | 'ft-in' | 'in'): string {
  if (/[a-z'"′″°%×*]$/i.test(text.trim())) return '';
  if (h.kind === 'turn') return '°';
  if (h.kind === 'scale') return '×';
  return units === 'ft-in' ? 'ft' : units;
}

/**
 * The displacement a value typed for an active direction (or during a drag) makes along it: signed along the arrow (a negative
 * value goes the other way), `a, b` along a square's two axes; null while it does not read.
 */
export function typedBy(h: ActiveHandle, f: GizmoFrame, text: string, parseLength: (t: string) => number | null): Vec3 | null {
  const v = typedValue(h, text, parseLength);
  if (v == null) return null;
  if (h.kind === 'move') return typeof v === 'number' ? inFrame(f, { [h.axis]: v }) : null;
  if (!Array.isArray(v)) return null;
  const [a, b] = planeAxes(h.normal);
  return inFrame(f, { [a]: v[0], [b]: v[1] });
}

/** The colour word the 3D snaps use for a gizmo axis (a Studio sub-pick's move is held by it). */
export const LOCK_OF: Record<GizmoAxis, 'red' | 'green' | 'blue'> = { x: 'red', y: 'green', z: 'blue' };

/** What the gizmo's mode says when it is chosen (a notice; also the tooltip of the 3D bar's button). */
export const gizmoNotice = (m: GizmoMode): string =>
  m === 'off' ? 'The gizmo is hidden on a selection; Move, Copy and Rotate still show their own handles.'
    : m === 'studio' ? 'The gizmo shows in Studio: on its tab, or when Studio solids are selected.'
      : 'The gizmo shows on every selection in 3D: arrows and squares move it, rings turn it, small cubes scale a Studio solid.';
