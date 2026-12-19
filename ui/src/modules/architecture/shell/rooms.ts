/**
 * Rooms first (docs/plan-shell-simple.md §2.8, decision 3847): the Rooms step's gestures, pure. The user handles rooms, not knives
 * and cells: a line drawn splits a room (a knife underneath, `knifeFromStroke`), a click on an area names it (a programme entry
 * made or changed, and the area's cells given to it, in one draft step), a drag from one area into another joins them into one
 * room. The cells stay the engine's (their ids, which notebooks' `assign` lines name); the plan labels rooms by their name, area
 * and target, never by a cell's id.
 */

import { cellAt, cellsAlong, insideRings, knifeAt, knifeFromStroke, segmentAt, type ShellCell, type ShellCheck, type ShellRead, type ShellRoom, type ShellStorey, type XY } from './read';

type P = { x: number; y: number };
type Op = Record<string, unknown>;

/** An area of a storey: a named room's cells there, or one cell no room is given. */
export interface ShellArea { space: string | null; cells: string[]; area: number }

/** The area a cell belongs to on its storey: every cell of its room there, or the cell alone when no room is given it. */
export function areaOf(storey: ShellStorey, cellId: string): ShellArea | null {
  const all = storey.cells ?? [];
  const c = all.find((x) => x.id === cellId);
  if (!c) return null;
  const cells = c.space ? all.filter((x) => x.space === c.space) : [c];
  return { space: c.space, cells: cells.map((x) => x.id), area: cells.reduce((a, x) => a + x.area, 0) };
}

/** The area several cells make (the name box opened on a join of unnamed areas): their room when they all have the same one. */
export function areaOfCells(storey: ShellStorey, ids: readonly string[]): ShellArea | null {
  const cells = (storey.cells ?? []).filter((c) => ids.includes(c.id));
  if (cells.length === 0) return null;
  const space = cells.every((c) => c.space && c.space === cells[0]!.space) ? cells[0]!.space : null;
  return { space, cells: cells.map((c) => c.id), area: cells.reduce((a, c) => a + c.area, 0) };
}

/** What makes two cells one area: the room they are given, else the cell itself. */
const areaKey = (c: ShellCell) => (c.space ? `room:${c.space}` : `cell:${c.id}`);

/** Whether a point is inside a cell by more than `margin` (m) from every edge: the cell holds the point and its eight neighbours at that distance. */
export function insideBy(storey: ShellStorey, c: ShellCell, p: P, margin: number): boolean {
  for (let i = 0; i < 8; i++) {
    const a = (i * Math.PI) / 4;
    if (cellAt(storey, { x: p.x + margin * Math.cos(a), y: p.y + margin * Math.sin(a) })?.id !== c.id) return false;
  }
  return cellAt(storey, p)?.id === c.id;
}

/** What a press-and-release on the storey does in Rooms (points in metres; `min` the length under which it is a click, `reach` how
 * near a line an end counts as on it):
 * - `click`: on an area, its name box opens (`cell` the one clicked);
 * - `join`: from inside one area into another, both ends clear of every line: the areas crossed become one room;
 * - `split`: a line drawn (from a wall line, from outside, or within one area): a knife, as `knifeFromStroke` makes it.
 * Null when nothing happens (a click off the footprint, a stroke that makes no knife).
 */
export type RoomsGesture =
  | { kind: 'click'; cell: string }
  | { kind: 'join'; cells: string[] }
  | { kind: 'split'; knife: NonNullable<ReturnType<typeof knifeFromStroke>> };

export function roomsGesture(storey: ShellStorey, points: readonly P[], axes: ShellRead['axes'], reach: number, min: number, margin = reach / 3): RoomsGesture | null {
  const p0 = points[0], p1 = points[points.length - 1];
  if (!p0 || !p1) return null;
  if (Math.hypot(p1.x - p0.x, p1.y - p0.y) < min) {
    const c = cellAt(storey, p0);
    return c ? { kind: 'click', cell: c.id } : null;
  }
  const c0 = cellAt(storey, p0), c1 = cellAt(storey, p1);
  const clear = (p: P) => !knifeAt(storey, p, reach) && !segmentAt(storey, p, reach);
  // A join starts clear of every line, in an area, and ends well inside another area: its end may be within `reach` of a line
  // (the area it is in decides), but not within `margin` of the area's own edge.
  if (c0 && c1 && !c0.void && !c1.void && areaKey(c0) !== areaKey(c1) && clear(p0) && insideBy(storey, c1, p1, margin)) {
    const crossed = cellsAlong(storey, [...points]).filter((id) => !(storey.cells ?? []).find((c) => c.id === id)?.void);
    return { kind: 'join', cells: crossed };
  }
  const k = knifeFromStroke(p0, p1, storey, axes, reach, min);
  return k ? { kind: 'split', knife: k } : null;
}

/**
 * A join's edits: every area the drag crossed made one room. The room is the first named area's (where the drag started when it
 * is named); the other rooms' cells on this storey and the unnamed cells crossed are given to it (the other rooms stay in the
 * programme, with no area here). `pick` when no area crossed is named: the name box opens for them all.
 */
export function joinOps(storey: ShellStorey, cells: readonly string[]): { ops: Op[] } | { pick: string[] } | null {
  const all = storey.cells ?? [];
  const crossed = cells.map((id) => all.find((c) => c.id === id)).filter((c): c is ShellCell => !!c && !c.void);
  if (crossed.length === 0) return null;
  const keys = new Set(crossed.map(areaKey));
  if (keys.size < 2) return null;
  const target = crossed.find((c) => c.space)?.space ?? null;
  const spaces = new Set(crossed.map((c) => c.space).filter((s): s is string => !!s));
  const take = all.filter((c) => !c.void && (crossed.includes(c) || (c.space && spaces.has(c.space))));
  if (!target) return { pick: take.map((c) => c.id) };
  const moving = take.filter((c) => c.space !== target).map((c) => c.id);
  return moving.length ? { ops: [{ op: 'assign', storeyId: storey.storeyId, cells: moving, space: target }] } : null;
}

/** What the name box sets: a function (or a stair, an outdoor space), a name, a target area (m², null for none). */
export interface RoomNaming { use: string; name: string; target: number | null }

/** The name box's kinds beside the functions: a stair and an outdoor space. */
export const STAIR_USE = 'stair', OUTDOOR_USE = 'outdoor';

/** How a choice of the name box is kept in the programme: its kind and function. */
export function usageOf(use: string): { kind: ShellRoom['kind']; function: string | null } {
  if (use === STAIR_USE) return { kind: 'stair', function: null };
  if (use === OUTDOOR_USE) return { kind: 'outdoor', function: 'terrace' };
  return { kind: 'room', function: use };
}

/** The name box's choice for a programme entry (its function, or stair / outdoor). */
export function usageOfRoom(r: Pick<ShellRoom, 'kind' | 'function'>): string {
  if (r.kind === 'stair') return STAIR_USE;
  if (r.kind === 'outdoor') return OUTDOOR_USE;
  return r.function ?? 'Living';
}

/**
 * The rooms of the programme listed on a storey in edit mode (the Rooms panel, the name box's list): those with cells on it, and
 * those with cells nowhere (just added, still to be painted), so a copied storey (`hall_2` beside `hall`, decision 3885) does not
 * list each name twice. `stairs`: a stair of another storey too (given cells here, it goes on up). The programme is not changed.
 */
export function roomsOnStorey(programme: readonly ShellRoom[], storeyId: string, o: { stairs?: boolean } = {}): ShellRoom[] {
  const has = (p: ShellRoom, id?: string) => Object.entries(p.storeys ?? {}).some(([k, v]) => (id == null || k === id) && v > 0.005);
  return programme.filter((p) => has(p, storeyId) || !has(p) || (o.stairs === true && p.kind === 'stair'));
}

/** A new programme entry's id, as the engine makes one (`ShellRooms.NextId`): the word in lower case, numbered when taken. */
export function nextRoomId(programme: readonly { id: string }[], word: string): string {
  let stem = word.toLowerCase().replace(/[^a-z0-9_]/g, '');
  if (!stem || !/^[a-z]/.test(stem)) stem = 'room';
  const taken = new Set(programme.map((p) => p.id));
  if (!taken.has(stem) && stem !== 'room') return stem;
  for (let i = 1; ; i++) if (!taken.has(stem + i)) return stem + i;
}

/**
 * The name box's edits for an area, as one draft step: a named area's room changed (only what differs); an unnamed one gets a
 * new room (its id made here, so the cells are given to it in the same step). Null when nothing changes.
 */
export function nameOps(storey: ShellStorey, programme: readonly ShellRoom[], area: ShellArea, n: RoomNaming): Op[] | null {
  const { kind, function: fn } = usageOf(n.use);
  const name = n.name.trim();
  const target = n.target != null && Number.isFinite(n.target) && n.target > 0 ? n.target : null;
  const room = area.space ? programme.find((p) => p.id === area.space) : undefined;
  if (room) {
    const op: Op = { op: 'room', id: room.id };
    if (kind !== room.kind) op.kind = kind;
    if ((fn ?? null) !== (room.function ?? null)) op.function = fn;
    if (name !== (room.name ?? '') && !(name === '' && !room.name)) op.name = name || null;
    if (target !== (room.target ?? null)) op.target = target;
    return Object.keys(op).length > 2 ? [op] : null;
  }
  const id = nextRoomId(programme, kind === 'stair' ? 'stair' : fn ?? kind);
  const op: Op = { op: 'room', id, kind, ...(fn ? { function: fn } : {}), ...(name ? { name } : {}), ...(target != null ? { target } : {}) };
  return [op, { op: 'assign', storeyId: storey.storeyId, cells: [...area.cells], space: id }];
}

/** An area given to a room already in the programme (the name box's list): its cells moved there. Null when they are already its. */
export function giveOps(storey: ShellStorey, area: ShellArea, space: string | null): Op[] | null {
  if (area.space === space) return null;
  return [{ op: 'assign', storeyId: storey.storeyId, cells: [...area.cells], space }];
}

/**
 * A room's target met on a storey, from the checks (✓, ✗), or null when it has no target there. The checks name a storey by the
 * shell's layout label (`L1`, `L2`… from the lowest, `ShellLayout.Label`), so the storey is given by its name and that label.
 */
export function targetMet(checks: readonly ShellCheck[] | undefined, room: string, storey: string | readonly string[]): boolean | null {
  const names = typeof storey === 'string' ? [storey] : storey;
  const all = (checks ?? []).filter((x) => x.level === 'target' && x.spaces[0] === room);
  const c = all.find((x) => x.storeys.length === 0 || x.storeys.some((n) => names.includes(n)));
  return c ? c.ok : null;
}

/** The shell's layout label of a storey (its index from the lowest): `L1`, `L2`… */
export const layoutLabel = (index: number) => `L${index + 1}`;

/** A label the plan draws on a storey in Rooms: one per room there, one per unnamed area, one per double height. */
export interface RoomLabel { key: string; at: XY; space: string | null; name: string | null; area: number; target: number | null; ok: boolean | null; void: boolean; cells: string[] }

/** The storey's labels: a room's at its largest cell, its area the sum of its cells there; a cell no room is given labelled alone. */
export function roomLabels(storey: ShellStorey, read: Pick<ShellRead, 'programme' | 'checks'>, label?: string): RoomLabel[] {
  const out: RoomLabel[] = [];
  const cells = storey.cells ?? [];
  const seen = new Set<string>();
  for (const c of cells) {
    if (c.void) { out.push({ key: `v:${c.id}`, at: c.seed, space: null, name: null, area: c.area, target: null, ok: null, void: true, cells: [c.id] }); continue; }
    if (!c.space) { out.push({ key: `c:${c.id}`, at: c.seed, space: null, name: null, area: c.area, target: null, ok: null, void: false, cells: [c.id] }); continue; }
    if (seen.has(c.space)) continue;
    seen.add(c.space);
    const mine = cells.filter((x) => x.space === c.space && !x.void);
    const big = mine.reduce((a, b) => (b.area > a.area ? b : a));
    const room = (read.programme ?? []).find((p) => p.id === c.space);
    out.push({ key: `r:${c.space}`, at: big.seed, space: c.space, name: room?.name ?? c.space, area: mine.reduce((a, x) => a + x.area, 0),
      target: room?.target ?? null, ok: targetMet(read.checks, c.space, label ? [storey.name, label] : storey.name), void: false, cells: mine.map((x) => x.id) });
  }
  return out;
}

/** A label's two lines: the room's name (or *unnamed*, *double height*), then its area with its target and ✓ / ✗. */
export function labelLines(l: RoomLabel, words: { unnamed: string; doubleHeight: string }): [string, string] {
  const area = `${l.area.toFixed(1)} m²`;
  if (l.void) return [words.doubleHeight, area];
  if (!l.space) return [words.unnamed, area];
  const target = l.target != null ? ` / ${l.target} m²${l.ok == null ? '' : l.ok ? ' ✓' : ' ✗'}` : '';
  return [l.name ?? '', `${area}${target}`];
}

/** The storey's areas no room is given (not double heights): how many and their area together. */
export function unnamedAreas(storey: ShellStorey): { count: number; area: number } {
  const free = (storey.cells ?? []).filter((c) => !c.space && !c.void);
  return { count: free.length, area: free.reduce((a, c) => a + c.area, 0) };
}

/** The free width and height (m) of a cell through a point: the run of its area, along x and along y, that holds the point. */
export function spanAt(cell: Pick<ShellCell, 'rects' | 'rings'>, p: P): { w: number; h: number } {
  const run = (alongX: boolean): number => {
    const fixed = alongX ? p.y : p.x, at = alongX ? p.x : p.y;
    const ivs: [number, number][] = [];
    if (cell.rings) {
      const xs: number[] = [];
      for (const r of cell.rings) for (let i = 0, j = r.length - 1; i < r.length; j = i++) {
        const [xi, yi] = r[i]!, [xj, yj] = r[j]!;
        const [fi, fj, ai, aj] = alongX ? [yi, yj, xi, xj] : [xi, xj, yi, yj];
        if ((fi > fixed) !== (fj > fixed)) xs.push(ai + (fixed - fi) * (aj - ai) / (fj - fi));
      }
      xs.sort((a, b) => a - b);
      for (let i = 0; i + 1 < xs.length; i += 2) ivs.push([xs[i]!, xs[i + 1]!]);
      if (!insideRings(cell.rings, p)) return 0;
    } else {
      for (const [x1, y1, x2, y2] of cell.rects) {
        const [f0, f1, a0, a1] = alongX ? [y1, y2, x1, x2] : [x1, x2, y1, y2];
        if (fixed >= f0 && fixed <= f1) ivs.push([a0, a1]);
      }
    }
    ivs.sort((a, b) => a[0] - b[0]);
    let lo = at, hi = at, grown = true;
    while (grown) { grown = false; for (const [a, b] of ivs) if (a <= hi + 1e-9 && b >= lo - 1e-9 && (a < lo - 1e-9 || b > hi + 1e-9)) { lo = Math.min(lo, a); hi = Math.max(hi, b); grown = true; } }
    return hi - lo;
  };
  return { w: run(true), h: run(false) };
}

/** A label as drawn: its lines, the font size (px), and whether it is turned to read along a tall area. */
export interface FittedLabel { lines: string[]; font: number; rotate: boolean }

/**
 * A room's label made to fit its area (`w` × `h` px free at the label point), never drawn outside it. In order: the two lines at
 * the full size, shrunk down to `minFont`; the area line wrapped onto two ("6.8 m²" / "/ 9 m² ✗"); the target left out; then the
 * same turned a quarter (for a tall, narrow area); else null (no label rather than one spilling over its neighbours).
 * Widths are estimated from the characters (no DOM measuring), so it is cheap enough to ask for every room at every redraw.
 */
export function fitLabel(name: string, area: string, target: string, w: number, h: number, base = 11, minFont = 8, pad = 3): FittedLabel | null {
  const layouts = [target ? [name, `${area} ${target}`] : [name, area], ...(target ? [[name, area, target], [name, area]] : [])];
  const width = (ls: string[], f: number) => Math.max(...ls.map((l, i) => l.length * f * (i === 0 ? 0.62 : 0.56)));
  for (const rotate of [false, true]) {
    const [aw, ah] = rotate ? [h, w] : [w, h];
    if (rotate && h <= w) break;
    for (const ls of layouts) for (let f = base; f >= minFont; f -= 0.5) {
      if (width(ls, f) + 2 * pad <= aw && ls.length * f * 1.2 + 2 * pad <= ah) return { lines: ls, font: f, rotate };
    }
  }
  return null;
}
