/**
 * The shell (Anvelopă, docs/plan-shell-volume.md, decisions 3668–3676): what the engine reads of one (`architecture.readShell`),
 * and the pure helpers its edit mode draws and edits with: the transformation stack, a side's push snapped to the axes and the
 * module, a side found under the pointer, the shell an element was built by.
 */

import type { NodeDto } from '../../../engine/protocol';

export type XY = [number, number];
export type Facing = 'N' | 'S' | 'E' | 'W';

export interface ShellRing { points: XY[]; hole: boolean; area: number }
export interface ShellSegment { id: string; a: XY; b: XY; length: number; facing: Facing | null; hole: boolean; axis: string | null }
/** A knife on a storey (stage 3, decision 3670): a line across `dir` (`x`: at an x), with its reference. */
export interface ShellKnife {
  id: string;
  /** x: a line at an x; y: at a y; d: a diagonal through two points (stage 6). */
  dir: 'x' | 'y' | 'd';
  at: number;
  /** axis (on a grid axis), offset (an axis and a distance), value (a notebook's value), free (on the 10 cm module), ref (following another knife or a side: decision 3848). */
  kind: 'axis' | 'offset' | 'value' | 'free' | 'ref';
  axis: string | null;
  offset: number | null;
  value: string | null;
  /** As the space layout's text writes it (`B+1.2`), and as the plan shows it (`B + 1.20`). */
  ref: string;
  label: string;
  /** A grid axis: it cuts every storey by itself. */
  auto: boolean;
  every: boolean;
  from: number;
  to: number;
  fromKnife: string | null;
  toKnife: string | null;
  a: XY;
  b: XY;
  /** A diagonal's own two points (stage 6), where `a` and `b` are where it is drawn across the footprint. */
  pa?: XY;
  pb?: XY;
  /** What it is placed from (decision 3848): `ax.B`, another knife's id, `face:N`, `side:l0s2`; null when free. */
  parent?: string | null;
  /** Where that lies on this storey (its offset is measured from there). */
  parentAt?: number | null;
  /** Kept by the padlock: Adjust holds it. */
  locked?: boolean;
}
/** A piece of a boundary on a grid storey (the segment brush, decision 3749): between two spaces (or a space and `outside`), its role. */
/** A boundary's piece with its role (decision 3757); `dir` `x`, `y` or `d` (a leaning line, on a cut storey: decision 3773). */
export interface ShellRolePiece { a: XY; b: XY; low: string; high: string; role: string; override: boolean; dir?: 'x' | 'y' | 'd' }
/** A cell: a piece of the footprint between knives (§2.4). Its id names what bounds its south-west corner (`B.1`). */
export interface ShellCell {
  id: string; area: number; seed: XY; space: string | null; rects: [number, number, number, number][];
  /** A cut cell's outline and holes (stage 6). */
  rings?: XY[][] | null;
  /** Its clear heights under a sloped body and its area by band (stage 7); null at full height. */
  height?: { min: number; max: number; full: number; reduced: number; low: number } | null;
  /** Left open to the room below: a double height (stage 7). */
  void?: boolean;
}
export interface ShellStorey {
  /** The footprint's stable id: shellId/storeyId. */
  id: string;
  storeyId: string;
  name: string;
  elevation: number;
  height: number;
  cut: number;
  /** Edits of its own; else "as below", taking those of `from`. */
  own: boolean;
  from: string | null;
  edits: unknown[];
  orthogonal: boolean;
  base: ShellRing[];
  rings: ShellRing[];
  area: number;
  segments: ShellSegment[];
  terraces: ShellRing[];
  cantilevers: ShellRing[];
  problems: string[];
  knives?: ShellKnife[];
  cells?: ShellCell[];
  /** An attic's areas by clear height (stage 7). */
  attic?: { full: number; reduced: number; low: number; counted?: number } | null;
  /** Its boundaries with their roles (a grid storey; null on a cut one). */
  roles?: ShellRolePiece[] | null;
  /** What the last build made here: its rooms, floors, each side's and knife's walls, each cell's room. */
  built?: { rooms: string[]; floors: string[]; walls: Record<string, string[]>; knives?: Record<string, string[]>; cells?: Record<string, string> };
}
export interface ShellParam { key: string; label: string; kind: string; value: number | null; derived: boolean; project: boolean; own: boolean }
export interface ShellKnifeSpec { id: string; dir: 'x' | 'y'; axis?: string; offset?: number; value?: string; at?: number; storeys: 'all' | string[]; from?: string; to?: string;
  /** Following another knife (`k1`) or a side (`face:N`, `side:l0s2`), `offset` from it (decision 3848); `lock`: kept by the padlock. */
  ref?: string; lock?: boolean;
  /** Kept where it was put, to the millimetre, not on the 10 cm module (decision 3770). */
  exact?: boolean }
export interface ShellSpec {
  source: Record<string, unknown>;
  storeys?: Record<string, { edits: unknown[] }>;
  rules?: Record<string, unknown>;
  knives?: ShellKnifeSpec[];
  axes?: boolean;
  inputs?: Record<string, number>;
  [key: string]: unknown;
}
/** A programme entry with the cells' area it has (gross), stage 4. */
/** A room's areas by clear height on an attic storey (decision 3772): at the higher limit or more, between the limits, under the lower; what its net area counts. */
export interface ShellBands { full: number; reduced: number; low: number; counted?: number }
export interface ShellRoom {
  id: string; kind: 'room' | 'stair' | 'outdoor'; function: string | null; name: string; target: number | null; area: number; storeys: Record<string, number>; style?: string | null;
  /** What its net area counts (an attic's bands by their shares). */
  counted?: number;
  /** Its cells' areas by band, by storey (attic storeys only). */
  bands?: Record<string, ShellBands>;
}

/**
 * A line of areas by clear height (decision 3772): "12.96 m² ≥ 2.20 · 17.28 m² 1.80–2.20 · 25.92 m² < 1.80", the bands with
 * nothing left out (a room all at full height says only its full band).
 */
export function bandsLine(b: ShellBands, limits: { low: number; high: number }): string {
  const parts = [`${b.full.toFixed(1)} m² ≥ ${limits.high.toFixed(2)}`];
  if (b.reduced > 0.005) parts.push(`${b.reduced.toFixed(1)} m² ${limits.low.toFixed(2)}–${limits.high.toFixed(2)}`);
  if (b.low > 0.005) parts.push(`${b.low.toFixed(1)} m² < ${limits.low.toFixed(2)}`);
  return parts.join(' · ');
}
/** A check of the shell (the cells no room is given, the needs, targets, stair, indicative minimums). */
export interface ShellCheck { need: string; kind: string; ok: boolean; why: string; level: string; spaces: string[]; storeys: string[] }
export interface ShellRead {
  id: string | null;
  programme?: ShellRoom[];
  checks?: ShellCheck[];
  /** The roof the body's sloped faces propose (stage 7). */
  roof?: { kind: string; pitch: number; faces: number; why: string } | null;
  /** The clear heights an attic is counted by, and the share of each band a room's net area counts (decisions 3755, 3772); `own`: the user's, else Lapin's indicative. */
  atticLimits?: { low: number; high: number; own: boolean; count?: { low: number; reduced: number; own: boolean } };
  name: string;
  ok: boolean;
  problems: string[];
  spec: ShellSpec;
  params: ShellParam[];
  axes: { x: { name: string; at: number }[]; y: { name: string; at: number }[] };
  storeys: ShellStorey[];
  layout: string | null;
  builtCount: number;
  upToDate: boolean;
  /** The source solid's key (decision 3785): its mesh (`architecture.shellBody`) is asked for only when this changes; null when it builds nothing. */
  bodyKey?: string | null;
}

/** The class a shell is kept in (the engine's `ShellModel.Class`). */
export const SHELL_CLASS = 'LapinShell';

/**
 * The edit mode's three steps (docs/plan-shell-simple.md §2.6, decision 3845): *Shape* (the body, storeys, setbacks, cantilevers,
 * its parameters), *Rooms* (split, name and join rooms, double heights, the boundaries' walls), *Look* (the style and the roof). The
 * needs, checks and Improve (Adjust) are a panel always shown under them. `was`: the old steps each takes in. Rooms (decision
 * 3847): a line drawn splits a room, a click on an area names it, a drag from one area into another joins them (rooms.ts).
 */
export const STACK = [
  { id: 'shape', label: 'Shape', was: ['body'] },
  { id: 'rooms', label: 'Rooms', was: ['knives', 'rooms', 'roles'] },
  { id: 'look', label: 'Look', was: ['style', 'roof', 'build'] },
] as const;
export type StackStep = typeof STACK[number]['id'];

/**
 * Where a step's name opens edit mode, the eight old names mapped onto the three (so `Shell.show("knives")` and scenes naming
 * them keep working): `body` → Shape; `knives` → Rooms with *Show cells and lines* on (decision 3847: the knives' list and the
 * cells' ids are there, under Advanced); `rooms`, `roles` → Rooms; `style`, `roof`, `build` → Look; `adjust` → the checks panel's
 * Improve. Null for a name it does not know.
 */
export function stepOf(name: string): { step: StackStep | null; cells?: boolean; improve?: boolean } | null {
  switch (name) {
    case 'shape': case 'body': return { step: 'shape' };
    case 'knives': return { step: 'rooms', cells: true };
    case 'rooms': case 'roles': return { step: 'rooms' };
    case 'look': case 'style': case 'roof': case 'build': return { step: 'look' };
    case 'adjust': return { step: null, improve: true };
    default: return null;
  }
}

/** The shell a built element came from (its `spaceLayout.layout` is `shell:<id>`), or whose group this is (decision 3811), or null. */
export function shellOf(node: NodeDto | null | undefined): string | null {
  if (node?.type === 'IfcGroup') return shellGroupShell(node);
  const layout = (node?.props.spaceLayout as { layout?: unknown } | undefined)?.layout;
  return typeof layout === 'string' && layout.startsWith('shell:') ? layout.slice(6) : null;
}

/** A side's outward normal (the building on its left). */
export function outward(s: Pick<ShellSegment, 'a' | 'b'>): XY {
  const dx = s.b[0] - s.a[0], dy = s.b[1] - s.a[1];
  const l = Math.hypot(dx, dy) || 1;
  return [dy / l, -dx / l];
}

/** The side nearest to a point within `reach` (m), on a storey; null when none is. */
export function segmentAt(storey: ShellStorey, p: { x: number; y: number }, reach: number): ShellSegment | null {
  let best: ShellSegment | null = null;
  let bestD = reach;
  for (const s of storey.segments) {
    const [ax, ay] = s.a, [bx, by] = s.b;
    const dx = bx - ax, dy = by - ay;
    const l2 = dx * dx + dy * dy || 1;
    const t = Math.max(0, Math.min(1, ((p.x - ax) * dx + (p.y - ay) * dy) / l2));
    const d = Math.hypot(p.x - (ax + t * dx), p.y - (ay + t * dy));
    if (d <= bestD) { bestD = d; best = s; }
  }
  return best;
}

/**
 * A side dragged to a point: how far it moves along its outward normal (positive out), its line snapped to a grid axis within
 * `reach` (m) and else to the module. `at` is the line's new coordinate (x for a side facing E or W, else y).
 */
export function pushTo(seg: ShellSegment, p: { x: number; y: number }, axes: ShellRead['axes'], module = 0.1, reach = 0.3): { by: number; at: number; axis: string | null } {
  const [nx, ny] = outward(seg);
  const alongX = Math.abs(nx) > Math.abs(ny);
  const from = alongX ? seg.a[0] : seg.a[1];
  const raw = alongX ? p.x : p.y;
  const lines = alongX ? axes.x : axes.y;
  let at = Math.round(raw / module) * module;
  let axis: string | null = null;
  let best = reach;
  for (const ax of lines) if (Math.abs(ax.at - raw) <= best) { best = Math.abs(ax.at - raw); at = ax.at; axis = ax.name; }
  at = Math.round(at * 1e6) / 1e6;
  const sign = alongX ? Math.sign(nx) : Math.sign(ny);
  return { by: Math.round((at - from) * sign * 1e6) / 1e6, at, axis };
}

/** What a storey's tab says of where its footprint comes from: its own edits, as below (and from which storey), or the body alone. */
export function inheritance(read: ShellRead, i: number): { kind: 'own' | 'below' | 'body'; from?: string } {
  const s = read.storeys[i];
  if (!s) return { kind: 'body' };
  if (s.own) return { kind: 'own' };
  if (s.from) return { kind: 'below', from: read.storeys.find((x) => x.storeyId === s.from)?.name ?? '' };
  return { kind: i === 0 ? 'body' : 'below' };
}

/** Whether the draft differs from what the shell holds (edit mode applies it on leaving). */
export const changed = (draft: ShellSpec | null, kept: string): boolean => !!draft && JSON.stringify(draft) !== kept;

// ─── Knives (stage 3) ─────────────────────────────────────────────────

type Axes = ShellRead['axes'];

/** A line's position snapped: to a grid axis within `reach` (m), else to the module. */
export function snapLine(dir: 'x' | 'y', raw: number, axes: Axes, module = 0.1, reach = 0.3): { at: number; axis: string | null } {
  let at = Math.round(Math.round(raw / module) * module * 1e6) / 1e6;
  let axis: string | null = null;
  let best = reach;
  for (const a of dir === 'x' ? axes.x : axes.y) if (Math.abs(a.at - raw) <= best) { best = Math.abs(a.at - raw); at = a.at; axis = a.name; }
  return { at, axis };
}

/**
 * A knife drawn by a stroke from `p` to `q` (m): across x when the stroke runs north–south, else across y; placed where the
 * stroke started, on an axis when one is within reach (its reference), else free on the module; each end that stops at a
 * perpendicular knife within reach is a T (`from`/`to`), else it runs to the footprint. Null when the stroke is too short.
 */
export function knifeFromStroke(p: { x: number; y: number }, q: { x: number; y: number }, storey: ShellStorey, axes: Axes, reach = 0.3, min = 0.5):
  { dir: 'x' | 'y' | 'd'; axis?: string; at?: number; a?: XY; b?: XY; from?: string; to?: string } | null {
  const dx = q.x - p.x, dy = q.y - p.y;
  if (Math.hypot(dx, dy) < min) return null;
  // Far from both axes (more than 15°): a diagonal knife through the stroke's ends, on the module (stage 6).
  const angle = Math.atan2(Math.abs(dy), Math.abs(dx)) * 180 / Math.PI;
  if (angle > 15 && angle < 75) {
    const m = (v: number) => Math.round(Math.round(v / 0.1) * 0.1 * 1e6) / 1e6;
    const out: { dir: 'd'; a: XY; b: XY; from?: string; to?: string } = { dir: 'd', a: [m(p.x), m(p.y)], b: [m(q.x), m(q.y)] };
    // An end on another knife: the diagonal stops there (a T), else it runs to the footprint.
    const near = (pt: { x: number; y: number }) => knifeAt(storey, pt, reach);
    const f = near(p), t = near(q);
    if (f && f !== t) out.from = f.id;
    if (t && f !== t) out.to = t.id;
    return out;
  }
  const dir: 'x' | 'y' = Math.abs(dy) >= Math.abs(dx) ? 'x' : 'y';
  const snap = snapLine(dir, dir === 'x' ? (p.x + q.x) / 2 : (p.y + q.y) / 2, axes, 0.1, reach);
  const out: { dir: 'x' | 'y'; axis?: string; at?: number; from?: string; to?: string } = snap.axis ? { dir, axis: snap.axis } : { dir, at: snap.at };
  const along = (pt: { x: number; y: number }) => (dir === 'x' ? pt.y : pt.x);
  const [lo, hi] = [Math.min(along(p), along(q)), Math.max(along(p), along(q))];
  const across = (storey.knives ?? []).filter((k) => k.dir !== dir);
  const near = (v: number) => {
    let best: ShellKnife | null = null, d = reach;
    for (const k of across) if (Math.abs(k.at - v) <= d) { d = Math.abs(k.at - v); best = k; }
    return best;
  };
  const f = near(lo), t = near(hi);
  if (f && f !== t) out.from = f.id;
  if (t && f !== t) out.to = t.id;
  return out;
}

/** The knife under the pointer within `reach` (m), user knives before the grid's axes. */
export function knifeAt(storey: ShellStorey, p: { x: number; y: number }, reach: number): ShellKnife | null {
  let best: ShellKnife | null = null, bestD = reach;
  for (const k of [...(storey.knives ?? [])].sort((a, b) => Number(a.auto) - Number(b.auto))) {
    if (k.dir === 'd') {
      const [ax, ay] = k.a, [bx, by] = k.b;
      const ex = bx - ax, ey = by - ay, l2 = ex * ex + ey * ey || 1;
      const u = Math.max(0, Math.min(1, ((p.x - ax) * ex + (p.y - ay) * ey) / l2));
      const d = Math.hypot(p.x - (ax + u * ex), p.y - (ay + u * ey));
      if (d < bestD - 1e-9) { bestD = d; best = k; }
      continue;
    }
    const along = k.dir === 'x' ? p.y : p.x;
    if (along < k.from - reach || along > k.to + reach) continue;
    const d = Math.abs((k.dir === 'x' ? p.x : p.y) - k.at);
    if (d < bestD - 1e-9) { bestD = d; best = k; }
  }
  return best;
}

/**
 * A knife dropped at `p`: the op that moves it as its reference allows. Dropped on an axis: bound to it. With Alt: detached
 * (free, on the module). Else the engine keeps its axis and changes its offset, or moves a free knife.
 */
export function knifeDrop(k: ShellKnife, p: { x: number; y: number }, axes: Axes, alt: boolean, reach = 0.3): Record<string, unknown> | null {
  if (k.dir === 'd') return null; // a diagonal is moved by its points, typed in the panel
  const raw = k.dir === 'x' ? p.x : p.y;
  const snap = snapLine(k.dir, raw, axes, 0.1, reach);
  if (snap.axis && !(k.kind === 'axis' && k.axis === snap.axis)) return { op: 'moveKnife', id: k.id, bind: snap.axis };
  if (Math.abs(snap.at - k.at) < 1e-6) return null;
  if (alt) return { op: 'moveKnife', id: k.id, to: snap.at, detach: true };
  // Off an axis (or the knife or side it follows, decision 3848) by an offset: the offset on the module (a typed offset may be
  // finer), the module's place otherwise.
  const axisAt = k.kind === 'ref' ? k.parentAt ?? undefined
    : k.axis && k.kind !== 'value' ? (k.dir === 'x' ? axes.x : axes.y).find((a) => a.name === k.axis)?.at : undefined;
  const to = axisAt != null ? Math.round((axisAt + Math.round((raw - axisAt) / 0.1) * 0.1) * 1e6) / 1e6 : snap.at;
  if (Math.abs(to - k.at) < 1e-6) return null;
  return { op: 'moveKnife', id: k.id, to };
}

/** The dimension a selected knife shows: from its reference axis (or the nearest parallel axis) to it, with its text. */
export function knifeDimension(k: ShellKnife, axes: Axes): { from: number; to: number; text: string; bound: boolean } | null {
  if (k.dir === 'd') return null;
  const list = k.dir === 'x' ? axes.x : axes.y;
  const ref = k.axis ? list.find((a) => a.name === k.axis) : null;
  if (ref) return { from: ref.at, to: k.at, text: k.label, bound: true };
  if (list.length === 0) return null;
  const near = list.reduce((a, b) => (Math.abs(b.at - k.at) < Math.abs(a.at - k.at) ? b : a));
  const d = k.at - near.at;
  return { from: near.at, to: k.at, text: `${near.name} ${d >= 0 ? '+' : '−'} ${Math.abs(d).toFixed(2)}`, bound: false };
}

/** The cell under a point on a storey, or null. */
export function cellAt(storey: ShellStorey, p: { x: number; y: number }): ShellCell | null {
  return (storey.cells ?? []).find((c) => (c.rings ? insideRings(c.rings, p) : c.rects.some(([x1, y1, x2, y2]) => p.x >= x1 && p.x <= x2 && p.y >= y1 && p.y <= y2))) ?? null;
}

/** Even-odd: whether a point is inside an outline less its holes. */
export function insideRings(rings: XY[][], p: { x: number; y: number }): boolean {
  let inside = false;
  for (const r of rings)
    for (let i = 0, j = r.length - 1; i < r.length; j = i++) {
      const [xi, yi] = r[i]!, [xj, yj] = r[j]!;
      if ((yi > p.y) !== (yj > p.y) && p.x < (xj - xi) * (p.y - yi) / (yj - yi) + xi) inside = !inside;
    }
  return inside;
}

// ─── Rooms (stage 4) ──────────────────────────────────────────────────

/** A programme entry's colour on the plan: steady for its id, outdoor spaces green, the stair grey. */
export function roomColour(id: string, kind: ShellRoom['kind'] = 'room'): string {
  if (kind === 'outdoor') return 'hsl(120 35% 62%)';
  if (kind === 'stair') return 'hsl(220 8% 62%)';
  let h = 0;
  for (const c of id) h = (h * 31 + c.charCodeAt(0)) % 360;
  return `hsl(${h} 55% 70%)`;
}

/** The cells a paint stroke crossed, in order, each once (points along the stroke, m). */
export function cellsAlong(storey: ShellStorey, points: { x: number; y: number }[]): string[] {
  const out: string[] = [];
  for (const p of points) { const c = cellAt(storey, p); if (c && !out.includes(c.id)) out.push(c.id); }
  return out;
}

/**
 * The assignment a click or a stroke makes: the cells given to the palette's entry; a single click on a cell that already
 * has it frees it (a toggle); the eraser (`space` null) frees them all. Null when nothing changes.
 */
export function paintOp(storey: ShellStorey, cells: string[], space: string | null): Record<string, unknown> | null {
  if (cells.length === 0) return null;
  // The double-height brush (stage 7): the cells open to the room below, or closed again when they all are.
  if (space === VOID_BRUSH) {
    const all = cells.every((id) => (storey.cells ?? []).find((c) => c.id === id)?.void);
    return { op: 'void', storeyId: storey.storeyId, cells, on: !all };
  }
  const has = (id: string) => (storey.cells ?? []).find((c) => c.id === id)?.space ?? null;
  if (space && cells.length === 1 && has(cells[0]!) === space) return { op: 'assign', storeyId: storey.storeyId, cells, space: null };
  const changing = cells.filter((c) => has(c) !== space);
  return changing.length ? { op: 'assign', storeyId: storey.storeyId, cells: changing, space } : null;
}

/** The functions offered when a room is added (the space layout's words; any other may be typed in code). */
export const FUNCTIONS = ['Living', 'Kitchen', 'Dining', 'Bedroom', 'Bath', 'WC', 'Circulation', 'Storage', 'Office', 'Garage', 'Technical'] as const;

/** The Rooms step's brush that opens cells to the room below (a double height, stage 7). */
export const VOID_BRUSH = '__void';

/** The shell whose group this is (what it built is one group, marked with its id: decision 3811), or null. */
export function shellGroupShell(node: NodeDto | null | undefined): string | null {
  const id = node?.type === 'IfcGroup' ? node.props.shell : undefined;
  return typeof id === 'string' && id ? id : null;
}
