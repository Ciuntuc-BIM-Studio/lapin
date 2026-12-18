/**
 * The shell's edit mode, its later gestures (decisions 3749–3752; docs/plan-shell-volume.md): the pure helpers behind the
 * segment brush (roles on the boundaries), a side split and pushed in part (a step), a diagonal knife dragged by its ends or
 * its body, and the body in 3D (its faces by storey band, the face under a ray, a face dragged along its normal).
 */

import { ShapeUtils, Vector2 } from 'three';
import { knifeAt, outward, pushTo, type ShellKnife, type ShellRead, type ShellCell, type ShellRolePiece, type ShellSegment, type ShellStorey, type XY } from './read';

// ─── Roles (the segment brush) ─────────────────────────────────────────

/** The roles a boundary can take, as the space layout's (`ROLES`), and `default`: back to the role from code. */
export const SHELL_ROLES = ['shell', 'structural', 'partition', 'open', 'glazed', 'railing'] as const;
export type ShellRole = typeof SHELL_ROLES[number];
export type ShellBrush = ShellRole | 'default';

export const OUTSIDE = 'outside';

/** The piece under a point within `reach` (m), the nearest; null when none is. */
export function rolePieceAt(storey: ShellStorey, p: { x: number; y: number }, reach: number): ShellRolePiece | null {
  let best: ShellRolePiece | null = null, d = reach;
  for (const s of storey.roles ?? []) {
    const [ax, ay] = s.a, [bx, by] = s.b;
    const ex = bx - ax, ey = by - ay, l2 = ex * ex + ey * ey || 1;
    const t = Math.max(0, Math.min(1, ((p.x - ax) * ex + (p.y - ay) * ey) / l2));
    const dd = Math.hypot(p.x - (ax + t * ex), p.y - (ay + t * ey));
    if (dd <= d) { d = dd; best = s; }
  }
  return best;
}

/**
 * The edit the brush makes on a piece: the piece itself (`dir`, `at`, `from`, `to`), or with `whole` (Shift) every piece between
 * its two spaces (`a`, `b`); `default` takes the piece's own role away. An error when nothing would change or the line has no
 * space on either side.
 */
export function roleOp(storey: ShellStorey, piece: ShellRolePiece, brush: ShellBrush, whole: boolean): { op: Record<string, unknown> } | { error: string } {
  const role = brush === 'default' ? null : brush;
  if (whole) {
    if (piece.low === OUTSIDE && piece.high === OUTSIDE) return { error: 'That line has no space on either side.' };
    if (role && (storey.roles ?? []).filter((x) => same(x, piece)).every((x) => x.role === role && x.override)) return { error: 'The line has that role already.' };
    return { op: { op: 'edge', storeyId: storey.storeyId, a: piece.low, b: piece.high, role } };
  }
  if (role && piece.role === role) return { error: 'The line has that role already.' };
  if (!role && !piece.override) return { error: 'The line has its role from code already.' };
  const r = (v: number) => Math.round(v * 1000) / 1000;
  // A piece of a leaning line (a cut storey's leaning side or diagonal knife, decision 3773): its two points.
  if (piece.dir === 'd' || (Math.abs(piece.a[0] - piece.b[0]) > 1e-9 && Math.abs(piece.a[1] - piece.b[1]) > 1e-9))
    return { op: { op: 'edge', storeyId: storey.storeyId, p: [r(piece.a[0]), r(piece.a[1])], q: [r(piece.b[0]), r(piece.b[1])], role } };
  const dir = Math.abs(piece.a[0] - piece.b[0]) < 1e-9 ? 'x' : 'y';
  const [c, o] = dir === 'x' ? [0, 1] : [1, 0];
  return { op: { op: 'edge', storeyId: storey.storeyId, dir, at: r(piece.a[c]!), from: r(Math.min(piece.a[o]!, piece.b[o]!)), to: r(Math.max(piece.a[o]!, piece.b[o]!)), role } };
}

const same = (x: ShellRolePiece, p: ShellRolePiece) => (x.low === p.low && x.high === p.high) || (x.low === p.high && x.high === p.low);

/** The pieces a Shift-click would paint: every piece between the two spaces. */
export const wholeBoundary = (storey: ShellStorey, piece: ShellRolePiece): ShellRolePiece[] => (storey.roles ?? []).filter((x) => same(x, piece));

// ─── The boundary menu (decision 3846) ────────────────────────────────

/**
 * What a click on a boundary between two rooms offers in the Rooms step: *Wall* (the role from code: shell on the outline,
 * structural on an axis, partition elsewhere), *Open* (no wall, a separation line), *Glass* (a curtain wall), *Railing*. The wall's
 * kind set by hand (shell, structural, partition) is under Advanced, as `WALL_KINDS`.
 */
export const ROLE_MENU = [
  { id: 'wall', label: 'Wall', brush: 'default' },
  { id: 'open', label: 'Open (no wall)', brush: 'open' },
  { id: 'glass', label: 'Glass', brush: 'glazed' },
  { id: 'railing', label: 'Railing', brush: 'railing' },
] as const satisfies readonly { id: string; label: string; brush: ShellBrush }[];
export type RoleMenuItem = typeof ROLE_MENU[number]['id'];
export const WALL_KINDS = ['shell', 'structural', 'partition'] as const satisfies readonly ShellRole[];
export type WallKind = typeof WALL_KINDS[number];

/** A piece's choice in the menu: its item, the wall's kind when it is a wall, and whether it is the piece's own (not from code). */
export function roleMenuCurrent(piece: ShellRolePiece): { item: RoleMenuItem; kind: WallKind | null; own: boolean } {
  const kind = (WALL_KINDS as readonly string[]).includes(piece.role) ? piece.role as WallKind : null;
  const item = ROLE_MENU.find((m) => m.brush === piece.role)?.id ?? 'wall';
  return { item: kind ? 'wall' : item, kind, own: piece.override };
}

/**
 * The op a menu choice makes (today's `edge` op, through `roleOp`): on the piece, or with Shift on the whole boundary between its
 * two rooms. Null when nothing changes (Wall on a wall from code, the same choice again); an error when the line has no room.
 */
export function roleMenuOp(storey: ShellStorey, piece: ShellRolePiece, choice: RoleMenuItem | WallKind, whole: boolean): { op: Record<string, unknown> } | { error: string } | null {
  const brush: ShellBrush = (WALL_KINDS as readonly string[]).includes(choice) ? choice as WallKind : ROLE_MENU.find((m) => m.id === choice)!.brush;
  if (!whole && brush === 'default' && !piece.override) return null;
  const r = roleOp(storey, piece, brush, whole);
  if ('error' in r && (r.error === 'The line has that role already.' || r.error === 'The line has its role from code already.')) return null;
  return r;
}

// ─── Part of a side ───────────────────────────────────────────────────

/** A side's coordinate along itself: x for a side facing N or S, y for one facing E or W. */
const alongX = (seg: Pick<ShellSegment, 'a' | 'b'>) => Math.abs(seg.a[1] - seg.b[1]) < 1e-9;
export const along = (seg: Pick<ShellSegment, 'a' | 'b'>, p: { x: number; y: number }) => (alongX(seg) ? p.x : p.y);

/**
 * Where a click with Alt splits a side: the coordinate along it, snapped to a grid axis across it within `reach`, else to the
 * module; null when it falls within a module of either end.
 */
export function splitAt(seg: ShellSegment, p: { x: number; y: number }, axes: ShellRead['axes'], module = 0.1, reach = 0.3): number | null {
  const x = alongX(seg);
  const raw = x ? p.x : p.y;
  let at = Math.round(raw / module) * module;
  let best = reach;
  for (const a of x ? axes.x : axes.y) if (Math.abs(a.at - raw) <= best) { best = Math.abs(a.at - raw); at = a.at; }
  at = Math.round(at * 1e6) / 1e6;
  const [lo, hi] = [Math.min(along(seg, { x: seg.a[0], y: seg.a[1] }), along(seg, { x: seg.b[0], y: seg.b[1] })), Math.max(along(seg, { x: seg.a[0], y: seg.a[1] }), along(seg, { x: seg.b[0], y: seg.b[1] }))];
  return at - lo < module - 1e-9 || hi - at < module - 1e-9 ? null : at;
}

/** A side's parts between its split points (from low to high along it). */
export function sideParts(seg: ShellSegment, splits: readonly number[] = []): [number, number][] {
  const ends = [along(seg, { x: seg.a[0], y: seg.a[1] }), along(seg, { x: seg.b[0], y: seg.b[1] })].sort((a, b) => a - b) as [number, number];
  const cuts = [...new Set(splits)].filter((v) => v > ends[0] + 1e-9 && v < ends[1] - 1e-9).sort((a, b) => a - b);
  const pts = [ends[0], ...cuts, ends[1]];
  return pts.slice(1).map((v, i) => [pts[i]!, v]);
}

/** The part of a side under a point (its from and to), or the whole side when it has no split. */
export function partAt(seg: ShellSegment, splits: readonly number[] | undefined, p: { x: number; y: number }): [number, number] {
  const parts = sideParts(seg, splits);
  const v = along(seg, p);
  return parts.find(([f, t]) => v >= f - 1e-9 && v <= t + 1e-9) ?? (v < parts[0]![0] ? parts[0]! : parts[parts.length - 1]!);
}

/** A part's two ends on the plan. */
export function partEnds(seg: ShellSegment, part: [number, number]): [XY, XY] {
  return alongX(seg) ? [[part[0], seg.a[1]], [part[1], seg.a[1]]] : [[seg.a[0], part[0]], [seg.a[0], part[1]]];
}

/** The push a part makes (the whole side when the part is all of it). */
export function pushOp(storey: ShellStorey, seg: ShellSegment, by: number, above: boolean, part?: [number, number] | null): Record<string, unknown> {
  const whole = !part || sideParts(seg).every(([f, t]) => Math.abs(f - part[0]) < 1e-9 && Math.abs(t - part[1]) < 1e-9);
  return { op: 'push', storeyId: storey.storeyId, segment: seg.id, by, above, ...(whole ? {} : { from: part![0], to: part![1] }) };
}

// ─── Diagonal knives dragged ───────────────────────────────────────────

export type DiagonalGrip = 'a' | 'b' | 'body';

/** The grip of a diagonal knife under a point: an end within `reach`, else the body when on the line. */
export function diagonalGrip(k: ShellKnife, p: { x: number; y: number }, reach: number): DiagonalGrip | null {
  if (k.dir !== 'd') return null;
  if (Math.hypot(p.x - k.pa![0], p.y - k.pa![1]) <= reach) return 'a';
  if (Math.hypot(p.x - k.pb![0], p.y - k.pb![1]) <= reach) return 'b';
  const [ax, ay] = k.a, [bx, by] = k.b, ex = bx - ax, ey = by - ay, l2 = ex * ex + ey * ey || 1;
  const t = Math.max(0, Math.min(1, ((p.x - ax) * ex + (p.y - ay) * ey) / l2));
  return Math.hypot(p.x - (ax + t * ex), p.y - (ay + t * ey)) <= reach ? 'body' : null;
}

const mod = (v: number, m = 0.1) => Math.round(Math.round(v / m) * m * 1e6) / 1e6;

/**
 * A diagonal knife dragged: an end moved to the pointer (on the module; dropped on another knife, the knife stops there, a T),
 * or the body moved by the drag (both points by the same step on the module). The op, or null when nothing moves.
 */
export function diagonalDrop(k: ShellKnife, grip: DiagonalGrip, p0: { x: number; y: number }, p: { x: number; y: number }, storey: ShellStorey, reach: number):
  { op: Record<string, unknown>; a: XY; b: XY } | null {
  const pa = k.pa ?? k.a, pb = k.pb ?? k.b;
  if (grip === 'body') {
    const dx = mod(p.x - p0.x), dy = mod(p.y - p0.y);
    if (dx === 0 && dy === 0) return null;
    const a: XY = [mod(pa[0] + dx), mod(pa[1] + dy)], b: XY = [mod(pb[0] + dx), mod(pb[1] + dy)];
    return { op: { op: 'setKnife', id: k.id, a, b }, a, b };
  }
  const others: ShellStorey = { ...storey, knives: (storey.knives ?? []).filter((x) => x.id !== k.id) };
  const near = knifeAt(others, p, reach);
  let to: XY = [mod(p.x), mod(p.y)];
  // Snapped onto an orthogonal knife's line (it lies on the module); a diagonal's crossing is left to the engine's T.
  if (near && near.dir === 'x') to = [near.at, mod(p.y)];
  if (near && near.dir === 'y') to = [mod(p.x), near.at];
  const a: XY = grip === 'a' ? to : pa, b: XY = grip === 'b' ? to : pb;
  if (Math.hypot(a[0] - b[0], a[1] - b[1]) < 0.1) return null;
  if (Math.abs(a[0] - pa[0]) < 1e-9 && Math.abs(a[1] - pa[1]) < 1e-9 && Math.abs(b[0] - pb[0]) < 1e-9 && Math.abs(b[1] - pb[1]) < 1e-9) return null;
  const end = grip === 'a' ? 'from' : 'to';
  return { op: { op: 'setKnife', id: k.id, a, b, [end]: near ? near.id : null }, a, b };
}

// ─── The body in 3D ───────────────────────────────────────────────────

/** A face of the body: one side of one storey's footprint, between the storey's level and the next. */
export interface BodyFace { storey: number; seg: ShellSegment; z0: number; z1: number }

/** The body's side faces, storey by storey (each storey's band: its level to its level plus its height). */
export function bodyFaces(read: ShellRead): BodyFace[] {
  return read.storeys.flatMap((s, i) => s.segments.map((seg) => ({ storey: i, seg, z0: s.elevation, z1: s.elevation + s.height })));
}

type V3 = { x: number; y: number; z: number };

/** The nearest face a ray meets (from the camera, `dir` need not be unit), with the point it meets it at; null when none. */
export function faceAtRay(faces: readonly BodyFace[], origin: V3, dir: V3): { face: BodyFace; point: V3; t: number } | null {
  let best: { face: BodyFace; point: V3; t: number } | null = null;
  for (const f of faces) {
    const [ax, ay] = f.seg.a, [bx, by] = f.seg.b;
    const [nx, ny] = outward(f.seg);
    const den = dir.x * nx + dir.y * ny;
    if (Math.abs(den) < 1e-12) continue;
    const t = ((ax - origin.x) * nx + (ay - origin.y) * ny) / den;
    if (t <= 0 || (best && t >= best.t)) continue;
    const q = { x: origin.x + dir.x * t, y: origin.y + dir.y * t, z: origin.z + dir.z * t };
    if (q.z < f.z0 - 1e-9 || q.z > f.z1 + 1e-9) continue;
    const ex = bx - ax, ey = by - ay, l2 = ex * ex + ey * ey || 1;
    const u = ((q.x - ax) * ex + (q.y - ay) * ey) / l2;
    if (u < -1e-9 || u > 1 + 1e-9) continue;
    best = { face: f, point: q, t };
  }
  return best;
}

/**
 * Where a face dragged from `hit` lies when the pointer's ray is (origin, dir): the point of the line through the hit along the
 * face's outward normal nearest to the ray, read in plan, then snapped as the plan's drag snaps it (`pushTo`). Null when the ray
 * runs along that line.
 */
/**
 * A face's part in 3D (decision 3774): the part of its side the plan's splits cut it into under the point hit, or null for the
 * whole face (no split); the splits are kept by `storeyId:sideId`, the same as the plan's Alt-click.
 */
export function facePart(face: BodyFace, storeyId: string, splits: Record<string, number[]>, hit: { x: number; y: number }): [number, number] | null {
  const cuts = splits[`${storeyId}:${face.seg.id}`];
  return cuts?.length ? partAt(face.seg, cuts, hit) : null;
}

/** The splits with one more, where Alt-click hit a face in 3D (on an axis within reach, else the module); null when too near an end. */
export function splitFace(face: BodyFace, storeyId: string, splits: Record<string, number[]>, hit: { x: number; y: number }, axes: ShellRead['axes'], reach = 0.3): Record<string, number[]> | null {
  const at = splitAt(face.seg, hit, axes, 0.1, reach);
  if (at == null) return null;
  const key = `${storeyId}:${face.seg.id}`;
  return { ...splits, [key]: [...(splits[key] ?? []).filter((v) => Math.abs(v - at) > 1e-9), at] };
}

export function faceDrag(face: BodyFace, hit: V3, origin: V3, dir: V3, axes: ShellRead['axes'], reach = 0.3): { by: number; at: number; axis: string | null; plan: { x: number; y: number } } | null {
  const [nx, ny] = outward(face.seg);
  // Closest points of the line hit + s·n and the ray origin + t·dir.
  const w = { x: hit.x - origin.x, y: hit.y - origin.y, z: hit.z - origin.z };
  const a = 1, b = nx * dir.x + ny * dir.y, c = dir.x * dir.x + dir.y * dir.y + dir.z * dir.z;
  const d = nx * w.x + ny * w.y, e = dir.x * w.x + dir.y * w.y + dir.z * w.z;
  const den = a * c - b * b;
  if (den < 1e-9 * c) return null;
  const s = (b * e - c * d) / den;
  const plan = { x: hit.x + nx * s, y: hit.y + ny * s };
  return { ...pushTo(face.seg, plan, axes, 0.1, reach), plan };
}

/** The knives drawn as vertical planes on their storeys' bands: [a, b, z0, z1] (user knives and the grid's alike). */
export function knifePlanes(read: ShellRead): { id: string; a: XY; b: XY; z0: number; z1: number; storey: number }[] {
  return read.storeys.flatMap((s, i) => (s.knives ?? []).map((k) => ({ id: k.id, a: k.a, b: k.b, z0: s.elevation, z1: s.elevation + s.height, storey: i })));
}

// ─── How the body is cut, in 3D (decision 3776) ─────────────────────────

/** Whether a point is inside a ring (even–odd). */
function inside(p: XY, ring: readonly XY[]): boolean {
  let at = false;
  for (let i = 0, j = ring.length - 1; i < ring.length; j = i++) {
    const [xi, yi] = ring[i]!, [xj, yj] = ring[j]!;
    if ((yi > p[1]) !== (yj > p[1]) && p[0] < ((xj - xi) * (p[1] - yi)) / (yj - yi) + xi) at = !at;
  }
  return at;
}

/**
 * Rings (outlines and their holes, as the engine gives a footprint) as flat triangles at a height: [x, y, z, …], each outline
 * with the holes inside it. What the 3D view fills the slice at a storey's plan cut and a cell's floor with.
 */
export function ringTriangles(rings: readonly { points: readonly XY[]; hole: boolean }[], z: number): number[] {
  const out: number[] = [];
  const holes = rings.filter((r) => r.hole && r.points.length >= 3);
  for (const r of rings) {
    if (r.hole || r.points.length < 3) continue;
    const contour = r.points.map(([x, y]) => new Vector2(x, y));
    const mine = holes.filter((h) => inside(h.points[0]!, r.points)).map((h) => h.points.map(([x, y]) => new Vector2(x, y)));
    const all = [...contour, ...mine.flat()];
    for (const tri of ShapeUtils.triangulateShape(contour, mine)) for (const i of tri) out.push(all[i]!.x, all[i]!.y, z);
  }
  return out;
}

/** A cell's floor as rings: its own outline and holes (a cut storey), else its rectangles. */
export function cellRings(c: ShellCell): { points: XY[]; hole: boolean }[] {
  if (c.rings?.length) return c.rings.map((points, i) => ({ points, hole: i > 0 }));
  return c.rects.map(([x1, y1, x2, y2]) => ({ points: [[x1, y1], [x2, y1], [x2, y2], [x1, y2]] as XY[], hole: false }));
}

// ─── The source solid, before it is cut (decision 3785) ─────────────────

/** The source solid as `architecture.shellBody` answers: each body's triangles (positions, indices) and its fold edges. */
export interface ShellSourceBody {
  ok: boolean;
  key: string | null;
  volume: number;
  bodies: { positions: number[]; indices: number[]; edges: number[]; volume: number }[];
  message?: string;
}

/** Whether the window must ask for the source solid again: edit mode on, the read naming a body, and not the one it holds. */
export function needsSource(on: boolean, readKey: string | null | undefined, held: string | null | undefined): boolean {
  return on && !!readKey && readKey !== held;
}

/** The bodies merged into one indexed mesh and one list of edges, as the 3D view draws them. */
export function sourceMesh(body: ShellSourceBody | null): { positions: number[]; indices: number[]; edges: number[] } {
  const positions: number[] = [], indices: number[] = [], edges: number[] = [];
  for (const b of body?.bodies ?? []) {
    const base = positions.length / 3;
    positions.push(...b.positions);
    for (const i of b.indices) indices.push(i + base);
    edges.push(...b.edges);
  }
  return { positions, indices, edges };
}

// ─── The draft's own history in edit mode (decision 3844) ─────────────

/** The drafts before the one shown (newest last) and those undone (newest last), at most `DRAFT_HISTORY` each. */
export interface DraftHistory<S> { back: S[]; forward: S[] }

export const DRAFT_HISTORY = 100;

/** A gesture changed the draft from `was`: it goes on the back list, and what was undone is dropped. */
export function recordDraft<S>(h: DraftHistory<S>, was: S): DraftHistory<S> {
  return { back: [...h.back, was].slice(-DRAFT_HISTORY), forward: [] };
}

/** Undo in edit mode: the draft before `now`, or null when there is none. */
export function undoDraft<S>(h: DraftHistory<S>, now: S): { history: DraftHistory<S>; spec: S } | null {
  if (!h.back.length) return null;
  return { spec: h.back[h.back.length - 1]!, history: { back: h.back.slice(0, -1), forward: [...h.forward, now].slice(-DRAFT_HISTORY) } };
}

/** Redo in edit mode: the draft undone last, or null. */
export function redoDraft<S>(h: DraftHistory<S>, now: S): { history: DraftHistory<S>; spec: S } | null {
  if (!h.forward.length) return null;
  return { spec: h.forward[h.forward.length - 1]!, history: { back: [...h.back, now].slice(-DRAFT_HISTORY), forward: h.forward.slice(0, -1) } };
}

// ─── Add storey above (decision 3885) ──────────────────────────────────

/** A storey edit mode made in this session (*Add storey above*): what remaking it after a restart needs. */
export interface AddedStorey { id: string; name: string; elevation: number; height: number }

/** The top storey can be removed when this session made it (and none it made above it is left). */
export function removableTop(read: ShellRead | null, added: AddedStorey[]): AddedStorey | null {
  const top = read?.storeys.at(-1);
  const last = added.at(-1);
  return top && last && top.storeyId === last.id ? last : null;
}

/** Ids renamed through a spec (the storeys made again after a restart take new ids): every string equal to one is replaced. */
export function remapIds<T>(spec: T, map: Record<string, string>): T {
  if (Object.keys(map).length === 0) return spec;
  const walk = (v: unknown): unknown => {
    if (typeof v === 'string') return map[v] ?? v;
    if (Array.isArray(v)) return v.map(walk);
    if (v && typeof v === 'object') return Object.fromEntries(Object.entries(v).map(([k, x]) => [map[k] ?? k, walk(x)]));
    return v;
  };
  return walk(spec) as T;
}
