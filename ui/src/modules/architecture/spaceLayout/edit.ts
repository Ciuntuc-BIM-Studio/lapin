/**
 * The space layout editor's gestures (docs/plan-space-layout.md §1.1, §1.2, §1.6; stage 2, decisions 3581–3582, 3586): pure
 * functions from a layout's text and what the engine read of it (`architecture.readLayout`) to the new text. The text stays the
 * source of truth: a gesture rewrites the storeys it touches as blocks (`P + kitchen: A..B, 1..2`, as the engine's
 * `LayoutText.WriteBlocks` does), on the axes' names where a side lies on one, else in metres on the module; every other line
 * (axes, programme, comments, other storeys, edges) is kept as written.
 *
 * - **Cut**: a line across a room, snapped to the nearest axis (structural) or the module, splits it; the smaller side is a new room.
 * - **Move a cut**: a shared line dragged; one side grows, the other shrinks, never past the side's own cells (who touches whom stays).
 * - **Drop**: a programme entry's block, sized to its target area, put on the free cells around a point.
 * - **Paint**: module squares brushed into a room (or out of every room): L and T shapes.
 * - **Swap**: two rooms of similar size exchange their cells.
 * - **Lock**: `locked` on a programme line (`stair = stair locked`, as Adjust reads it); locked spaces are left alone by every gesture.
 * - **Roles**: a piece of a boundary (or the whole boundary between two spaces) given a role: `P edge …: role`.
 * - **Floors**: the stair is one block through every floor: moved on one, moved on all.
 *
 * Coordinates are held in millimetres (whole numbers), as the engine holds them.
 */

import type { LayoutRead, LayoutSegment, LayoutStorey } from './read';

export type Dir = 'x' | 'y';
export interface P { x: number; y: number }
/** A gesture's answer: the new text, or why it did nothing. */
export type EditResult = { text: string; error?: undefined; note?: string } | { text?: undefined; error: string };

export const ROLES = ['shell', 'structural', 'partition', 'open', 'glazed', 'railing'] as const;
export type Role = typeof ROLES[number];

const mm = (m: number) => Math.round(m * 1000);

// ─── The grid of cells ───────────────────────────────────────────────────

/** A storey's cells: column i is xs[i]..xs[i+1], row j is ys[j]..ys[j+1]; `own[i][j]` the space's id, null empty. */
export interface Grid { xs: number[]; ys: number[]; own: (string | null)[][] }

/** The storey's cells as the engine read them (each space's rectangles), in mm. */
export function gridOf(s: LayoutStorey): Grid {
  const xs = new Set<number>(), ys = new Set<number>();
  for (const sp of s.spaces) for (const [a, b, c, d] of sp.rects) { xs.add(mm(a)); xs.add(mm(c)); ys.add(mm(b)); ys.add(mm(d)); }
  const g: Grid = { xs: [...xs].sort((a, b) => a - b), ys: [...ys].sort((a, b) => a - b), own: [] };
  g.own = Array.from({ length: Math.max(0, g.xs.length - 1) }, () => Array<string | null>(Math.max(0, g.ys.length - 1)).fill(null));
  for (const sp of s.spaces) for (const [a, b, c, d] of sp.rects) fill(g, { x1: mm(a), y1: mm(b), x2: mm(c), y2: mm(d) }, sp.id);
  return g;
}

export interface Rect { x1: number; y1: number; x2: number; y2: number }

/** A line across the grid at `at` (a new column or row boundary, the cells on both sides keeping their owner). */
export function split(g: Grid, dir: Dir, at: number): void {
  const list = dir === 'x' ? g.xs : g.ys;
  if (list.includes(at)) return;
  if (g.xs.length < 2 || g.ys.length < 2) {
    // No cells yet: the line kept, every cell empty.
    list.push(at);
    list.sort((a, b) => a - b);
    g.own = Array.from({ length: Math.max(0, g.xs.length - 1) }, () => Array<string | null>(Math.max(0, g.ys.length - 1)).fill(null));
    return;
  }
  const k = list.findIndex((v) => v > at);
  if (k <= 0) {
    // Beyond the grid: an empty column or row out to it.
    const before = k === 0;
    if (before) list.unshift(at); else list.push(at);
    if (dir === 'x') {
      const col = Array<string | null>(g.ys.length - 1).fill(null);
      if (before) g.own.unshift(col); else g.own.push(col);
    } else for (const col of g.own) if (before) col.unshift(null); else col.push(null);
    return;
  }
  list.splice(k, 0, at);
  if (dir === 'x') g.own.splice(k, 0, [...g.own[k - 1]]);
  else for (const col of g.own) col.splice(k, 0, col[k - 1]);
}

/** The column (or row) indices inside [a, b), after splitting there. */
function span(g: Grid, dir: Dir, a: number, b: number): number[] {
  split(g, dir, a); split(g, dir, b);
  const list = dir === 'x' ? g.xs : g.ys;
  const o: number[] = [];
  for (let i = 0; i < list.length - 1; i++) if (list[i] >= a && list[i + 1] <= b) o.push(i);
  return o;
}

/** Ensures the grid has at least one row and column (an empty storey), so a rectangle can be split into it. */
function seed(g: Grid, r: Rect): void {
  if (g.xs.length < 2 || g.ys.length < 2) { g.xs = [r.x1, r.x2]; g.ys = [r.y1, r.y2]; g.own = [[null]]; }
}

/** The rectangle's cells given to `id` (null: emptied); `keep(owner)` true leaves a cell as it is. Returns how many changed. */
export function fill(g: Grid, r: Rect, id: string | null, keep?: (owner: string | null) => boolean): number {
  if (r.x2 <= r.x1 || r.y2 <= r.y1) return 0;
  seed(g, r);
  let n = 0;
  for (const i of span(g, 'x', r.x1, r.x2))
    for (const j of span(g, 'y', r.y1, r.y2)) {
      const o = g.own[i][j];
      if (o === id || keep?.(o)) continue;
      g.own[i][j] = id; n++;
    }
  return n;
}

/** The owner of the cell holding a point, null outside every space. */
export function ownerAt(g: Grid, p: P): string | null {
  const i = g.xs.findIndex((v, k) => k < g.xs.length - 1 && p.x >= v && p.x < g.xs[k + 1]);
  const j = g.ys.findIndex((v, k) => k < g.ys.length - 1 && p.y >= v && p.y < g.ys[k + 1]);
  return i < 0 || j < 0 ? null : g.own[i][j];
}

/** A space's cells as few rectangles: rows of runs grown downward (south to north, west to east), each cell once. */
export function rectsOf(g: Grid, id: string): Rect[] {
  const nx = g.xs.length - 1, ny = g.ys.length - 1;
  const used = Array.from({ length: Math.max(0, nx) }, () => Array<boolean>(Math.max(0, ny)).fill(false));
  const o: Rect[] = [];
  for (let j = 0; j < ny; j++)
    for (let i = 0; i < nx; i++) {
      if (used[i][j] || g.own[i][j] !== id) continue;
      let i2 = i;
      while (i2 + 1 < nx && !used[i2 + 1][j] && g.own[i2 + 1][j] === id) i2++;
      let j2 = j;
      const rowFree = (jj: number) => { for (let k = i; k <= i2; k++) if (used[k][jj] || g.own[k][jj] !== id) return false; return true; };
      while (j2 + 1 < ny && rowFree(j2 + 1)) j2++;
      for (let a = i; a <= i2; a++) for (let b = j; b <= j2; b++) used[a][b] = true;
      o.push({ x1: g.xs[i], y1: g.ys[j], x2: g.xs[i2 + 1], y2: g.ys[j2 + 1] });
    }
  return o;
}

/** The ids with cells, in the order given first, then the others as found. */
function owners(g: Grid, order: string[]): string[] {
  const seen = new Set<string>();
  for (const col of g.own) for (const o of col) if (o) seen.add(o);
  return [...order.filter((x) => seen.has(x)), ...[...seen].filter((x) => !order.includes(x))];
}

/** A space's area on the grid (m²). */
export function areaOf(g: Grid, id: string): number {
  let a = 0;
  for (let i = 0; i < g.xs.length - 1; i++)
    for (let j = 0; j < g.ys.length - 1; j++) if (g.own[i][j] === id) a += (g.xs[i + 1] - g.xs[i]) * (g.ys[j + 1] - g.ys[j]);
  return a / 1e6;
}

/** Each space's cells (a copy), for comparing before and after. */
function cellsKey(g: Grid, id: string): string {
  return rectsOf(g, id).map((r) => `${r.x1},${r.y1},${r.x2},${r.y2}`).join(';');
}

// ─── Positions ───────────────────────────────────────────────────────────

export interface Axes { x: { name: string; at: number }[]; y: { name: string; at: number }[] }

/** A position as the text writes it: an axis's name where one lies there, else metres (a number that is an axis's name gets `.0`). */
export function posText(axes: Axes, dir: Dir, v: number): string {
  const list = axes[dir];
  const on = list.find((a) => mm(a.at) === v);
  if (on) return on.name;
  let t = String(Math.round(Math.abs(v)) / 1000);
  if (list.some((a) => a.name === t)) t += t.includes('.') ? '0' : '.0';
  // A leading "-" would measure from the part's end: a negative position is written as a difference.
  return v < 0 ? `0-${t}` : t;
}

/** A position snapped: to the nearest axis within `reach` (mm; a structural line), else to the module. */
export function snap(axes: Axes, dir: Dir, v: number, module: number, reach: number): { at: number; axis: string | null } {
  let best: { name: string; at: number } | null = null;
  for (const a of axes[dir]) if (Math.abs(mm(a.at) - v) <= reach && (!best || Math.abs(mm(a.at) - v) < Math.abs(mm(best.at) - v))) best = a;
  if (best) return { at: mm(best.at), axis: best.name };
  const m = Math.max(1, module);
  return { at: Math.round(v / m) * m, axis: null };
}

// ─── The text ────────────────────────────────────────────────────────────

const STOREY = String.raw`("[^"]+"|[\p{L}\p{N}_.]+)`;
const ID = String.raw`[\p{L}_][\p{L}\p{N}_-]*`;
const RE = {
  title: /^title\s*:/i,
  lock: /^lock\s*:\s*(.*)$/i,
  module: /^module\s*:/i,
  axis: /^(x|y)\s*:/i,
  edge: new RegExp(String.raw`^${STOREY}\s+edge\s+(.*?)\s*:\s*(\p{L}+)\s*$`, 'iu'),
  block: new RegExp(String.raw`^${STOREY}\s*\+\s*(${ID})\s*:`, 'u'),
  programme: new RegExp(String.raw`^(${ID})\s*=`, 'u'),
  tree: new RegExp(String.raw`^${STOREY}\s*(?:\([^)]*\))?\s*:`, 'u'),
  clear: new RegExp(String.raw`^${STOREY}\s*-`, 'u'),
};

export type StatementKind = 'title' | 'lock' | 'module' | 'axis' | 'edge' | 'block' | 'programme' | 'tree' | 'clear' | 'other';
/** A statement of the text: its first and last line (0-based, a tree may run over several), what it is, and its storey. */
export interface Statement { from: number; to: number; text: string; kind: StatementKind; storey?: string; target?: string; id?: string }

const unquote = (s: string) => (s.length >= 2 && s[0] === '"' && s[s.length - 1] === '"' ? s.slice(1, -1) : s);

function stripComment(line: string): string {
  let q = false;
  for (let i = 0; i < line.length; i++) {
    if (line[i] === '"') q = !q;
    else if (line[i] === '#' && !q) return line.slice(0, i);
  }
  return line;
}

/** The text's statements as the engine reads them (comments and blank lines left out, open brackets joined with the next lines). */
export function statements(text: string): Statement[] {
  const lines = text.replace(/\r\n/g, '\n').split('\n');
  const o: Statement[] = [];
  let buf = '', from = 0, depth = 0;
  for (let i = 0; i < lines.length; i++) {
    const l = stripComment(lines[i]).trim();
    if (!l && depth === 0) continue;
    if (!buf) from = i; else buf += ' ';
    buf += l;
    for (const c of l) depth += c === '[' ? 1 : c === ']' ? -1 : 0;
    if (depth <= 0) { o.push(classify(buf, from, i)); buf = ''; depth = 0; }
  }
  if (buf) o.push(classify(buf, from, lines.length - 1));
  return o;
}

function classify(text: string, from: number, to: number): Statement {
  let m: RegExpMatchArray | null;
  if (RE.title.test(text)) return { from, to, text, kind: 'title' };
  if (RE.lock.test(text)) return { from, to, text, kind: 'lock' };
  if (RE.module.test(text)) return { from, to, text, kind: 'module' };
  if (RE.axis.test(text)) return { from, to, text, kind: 'axis' };
  if ((m = text.match(RE.edge))) return { from, to, text, kind: 'edge', storey: unquote(m[1]), target: m[2].replace(/\s+/g, ' ').trim() };
  if ((m = text.match(RE.block))) return { from, to, text, kind: 'block', storey: unquote(m[1]), id: m[2] };
  if ((m = text.match(RE.programme))) return { from, to, text, kind: 'programme', id: m[1] };
  if ((m = text.match(RE.tree))) return { from, to, text, kind: 'tree', storey: unquote(m[1]) };
  if ((m = text.match(RE.clear))) return { from, to, text, kind: 'clear', storey: unquote(m[1]) };
  return { from, to, text, kind: 'other' };
}

/** A storey's name as the text writes it (quoted when it has other characters). */
export const storeyText = (name: string) => (/^[\p{L}\p{N}_.]+$/u.test(name) ? name : `"${name}"`);

/** The text with lines [from, to] replaced by `insert` (several lines). */
function splice(lines: string[], from: number, to: number, insert: string[]): string[] {
  return [...lines.slice(0, from), ...insert, ...lines.slice(to + 1)];
}

/**
 * The storeys' cells rewritten as blocks: their trees, blocks and clearings taken out and the blocks put where the first of
 * them was (a new storey at the end); their edges and everything else kept.
 */
export function writeStoreys(text: string, axes: Axes, grids: Map<string, Grid>, order: (storey: string) => string[]): string {
  let lines = text.replace(/\r\n/g, '\n').split('\n');
  for (const [storey, g] of grids) {
    const st = statements(lines.join('\n'));
    const mine = st.filter((s) => s.storey === storey && (s.kind === 'tree' || s.kind === 'block' || s.kind === 'clear'));
    const name = storeyText(storey);
    const blocks = owners(g, order(storey)).flatMap((id) => rectsOf(g, id).map((r) =>
      `${name} + ${id}: ${posText(axes, 'x', r.x1)}..${posText(axes, 'x', r.x2)}, ${posText(axes, 'y', r.y1)}..${posText(axes, 'y', r.y2)}`));
    if (mine.length) {
      // Bottom up, so the earlier lines' numbers stay right; the blocks go where the first statement was.
      for (const s of [...mine].reverse()) lines = splice(lines, s.from, s.to, s === mine[0] ? blocks : []);
    } else {
      const any = st.filter((s) => s.storey === storey);
      const at = any.length ? any[any.length - 1].to + 1 : lines.length;
      const pad = !any.length && lines.some((l) => l.trim()) && lines[lines.length - 1]?.trim() ? [''] : [];
      lines = splice(lines, at, at - 1, [...pad, ...blocks]);
    }
  }
  return lines.join('\n');
}

/** A programme entry added after the last one (or after the axes and module, else at the top). */
export function addProgramme(text: string, entry: string): string {
  const lines = text.replace(/\r\n/g, '\n').split('\n');
  const st = statements(text);
  const prog = st.filter((s) => s.kind === 'programme');
  if (prog.length) return splice(lines, prog[prog.length - 1].to + 1, prog[prog.length - 1].to, [entry]).join('\n');
  const head = st.filter((s) => s.kind === 'axis' || s.kind === 'module' || s.kind === 'title' || s.kind === 'lock');
  if (head.length) return splice(lines, head[head.length - 1].to + 1, head[head.length - 1].to, ['', entry]).join('\n');
  return [entry, ...lines].join('\n');
}

/** The words of a programme line outside its quoted name and its comment. */
function bareWords(line: string): string[] {
  return stripComment(line).replace(/"[^"]*"/g, ' ').split(/\s+/).filter(Boolean);
}

/** The ids locked by the text: `locked` on their programme line (`stair = stair locked`; decision 3588's flag). */
export function lockedOf(text: string): string[] {
  const o: string[] = [];
  for (const s of statements(text)) if (s.kind === 'programme' && s.id && bareWords(s.text.slice(s.text.indexOf('=') + 1)).some((w) => w.toLowerCase() === 'locked')) o.push(s.id);
  return o;
}

/**
 * A space locked or unlocked: `locked` added to or taken off its programme line (kept as written otherwise, a comment after it
 * kept); a space with no programme line gets one (`hall = room locked`, its kind given).
 */
export function setLock(text: string, id: string, on: boolean, kind = 'room'): string {
  const lines = text.replace(/\r\n/g, '\n').split('\n');
  const entry = statements(text).find((s) => s.kind === 'programme' && s.id === id);
  if (!entry) return on ? addProgramme(text, `${id} = ${kind} locked`) : text;
  const line = lines[entry.from];
  const code = stripComment(line);
  const comment = line.slice(code.length);
  const isLocked = bareWords(code.slice(code.indexOf('=') + 1)).some((w) => w.toLowerCase() === 'locked');
  if (isLocked === on) return text;
  let next: string;
  if (on) next = `${code.trimEnd()} locked${comment ? ` ${comment.trimStart()}` : ''}`;
  else {
    // The word taken away outside the quoted name.
    const parts = code.split(/("[^"]*")/);
    next = parts.map((p, i) => (i % 2 ? p : p.replace(/\s+locked\b/gi, '').replace(/\blocked\s*/gi, ''))).join('').trimEnd() + (comment ? ` ${comment.trimStart()}` : '');
  }
  lines[entry.from] = next;
  return lines.join('\n');
}

/** An edge statement set: one with the same target replaced (or taken away when `role` is null), else added after the storey's last line. */
export function setEdgeLine(text: string, storey: string, target: string, role: string | null): string {
  let lines = text.replace(/\r\n/g, '\n').split('\n');
  const st = statements(text);
  const norm = target.replace(/\s+/g, ' ').trim();
  const same = st.filter((s) => s.kind === 'edge' && s.storey === storey && s.target === norm);
  const line = role ? [`${storeyText(storey)} edge ${norm}: ${role}`] : [];
  if (same.length) {
    for (const s of [...same].reverse()) lines = splice(lines, s.from, s.to, s === same[0] ? line : []);
    return lines.join('\n');
  }
  if (!role) return text;
  const mine = st.filter((s) => s.storey === storey);
  const at = mine.length ? mine[mine.length - 1].to + 1 : lines.length;
  return splice(lines, at, at - 1, line).join('\n');
}

// ─── Gestures ────────────────────────────────────────────────────────────

/** What every gesture is given: the text, what the engine read of it, and the storey worked on (its index in the read). */
export interface Doc { text: string; read: LayoutRead }
export interface Opts {
  /** How near an axis a line snaps to it (mm). */
  reach?: number;
}

const LOCKED = 'That space is locked: unlock it in the programme first.';
const moduleOf = (read: LayoutRead) => mm(read.module ?? 0.1);
const lockedIn = (d: Doc) => new Set(d.read.locked ?? d.read.programme?.filter((p) => p.locked).map((p) => p.id) ?? lockedOf(d.text));
const kindOf = (d: Doc, id: string) => d.read.programme?.find((p) => p.id === id)?.kind
  ?? d.read.storeys.flatMap((s) => s.spaces).find((s) => s.id === id)?.kind ?? 'room';
const orderOf = (d: Doc) => (storey: string) => d.read.storeys.find((s) => s.name === storey)?.spaces.map((s) => s.id) ?? [];

/** Every id the layout knows (programme and storeys). */
function knownIds(d: Doc): Set<string> {
  const o = new Set<string>();
  for (const p of d.read.programme ?? []) o.add(p.id);
  for (const s of d.read.storeys) for (const sp of s.spaces) o.add(sp.id);
  for (const s of statements(d.text)) if (s.id) o.add(s.id);
  return o;
}

/** A new room's id: `room1`, `room2`… the first free one. */
export function freeId(d: Doc, base = 'room'): string {
  const known = knownIds(d);
  for (let i = 1; ; i++) if (!known.has(`${base}${i}`)) return `${base}${i}`;
}

/**
 * The storey's grid changed (and, when the stair's cells changed, every other storey with that stair given the same cells: the
 * stair is one block through the floors), written back.
 */
function commit(d: Doc, si: number, g: Grid, extra?: (text: string) => string): EditResult {
  const s = d.read.storeys[si];
  const grids = new Map<string, Grid>([[s.name, g]]);
  const before = gridOf(s);
  for (const sp of s.spaces.filter((x) => x.kind === 'stair')) {
    if (cellsKey(before, sp.id) === cellsKey(g, sp.id)) continue;
    const cells = rectsOf(g, sp.id);
    d.read.storeys.forEach((other, k) => {
      if (k === si || !other.spaces.some((x) => x.id === sp.id)) return;
      const og = gridOf(other);
      for (let i = 0; i < og.own.length; i++) for (let j = 0; j < og.own[i].length; j++) if (og.own[i][j] === sp.id) og.own[i][j] = null;
      for (const r of cells) fill(og, r, sp.id);
      grids.set(other.name, og);
    });
  }
  let text = writeStoreys(d.text, d.read.axes, grids, orderOf(d));
  if (extra) text = extra(text);
  return { text };
}

/** Which storey (by index) a gesture works on, or why not. */
function storeyOf(d: Doc, si: number): LayoutStorey | string {
  if (!d.read.ok) return 'The layout has errors: fix its text first.';
  return d.read.storeys[si] ?? 'There is no such storey.';
}

/**
 * Cut: a line drawn across a room (from `a` to `b`, model metres) splits it, on the nearest axis or the module. The line's
 * direction is its longer side; the room is the one under its middle; the cells cut are the room's runs along the line that
 * the drawing crosses. The smaller side becomes a new room (`newId`, else `room1`, `room2`…), added to the programme.
 */
export function cut(d: Doc, si: number, a: P, b: P, opts: Opts & { newId?: string } = {}): EditResult {
  const s = storeyOf(d, si);
  if (typeof s === 'string') return { error: s };
  const g = gridOf(s);
  const A = { x: mm(a.x), y: mm(a.y) }, B = { x: mm(b.x), y: mm(b.y) };
  const dir: Dir = Math.abs(B.x - A.x) >= Math.abs(B.y - A.y) ? 'y' : 'x';   // a horizontal stroke is a line of constant y
  const along: Dir = dir === 'y' ? 'x' : 'y';
  const mid = { x: (A.x + B.x) / 2, y: (A.y + B.y) / 2 };
  const id = ownerAt(g, mid);
  if (!id) return { error: 'Draw the cut across a room.' };
  if (lockedIn(d).has(id)) return { error: LOCKED };
  const { at } = snap(d.read.axes, dir, dir === 'y' ? mid.y : mid.x, moduleOf(d.read), opts.reach ?? 300);
  split(g, dir, at);
  const lo = Math.min(A[along], B[along]), hi = Math.max(A[along], B[along]);
  const alongList = along === 'x' ? g.xs : g.ys, crossList = dir === 'y' ? g.ys : g.xs;
  const k = crossList.indexOf(at);
  const own = (i: number, j: number) => (along === 'x' ? g.own[i]?.[j] : g.own[j]?.[i]) ?? null;
  const set = (i: number, j: number, v: string) => { if (along === 'x') g.own[i][j] = v; else g.own[j][i] = v; };
  // The columns (along the line) where the room lies on both sides of it, in runs; the runs the stroke crosses are cut.
  const cols: number[] = [];
  for (let i = 0; i < alongList.length - 1; i++) if (own(i, k - 1) === id && own(i, k) === id) cols.push(i);
  const runs: number[][] = [];
  for (const i of cols) { const last = runs[runs.length - 1]; if (last && last[last.length - 1] === i - 1) last.push(i); else runs.push([i]); }
  const hit = runs.filter((r) => alongList[r[0]] < hi && alongList[r[r.length - 1] + 1] > lo);
  if (!hit.length) return { error: 'The cut must cross the room, not run along its side.' };
  const chosen = hit.flat();
  const side = (up: boolean) => {
    const o: [number, number][] = [];
    for (const i of chosen) for (let j = up ? k : k - 1; j >= 0 && j < crossList.length - 1 && own(i, j) === id; j += up ? 1 : -1) o.push([i, j]);
    return o;
  };
  const areaOfCells = (cells: [number, number][]) => cells.reduce((s2, [i, j]) => s2 + (alongList[i + 1] - alongList[i]) * (crossList[j + 1] - crossList[j]), 0);
  const up = side(true), down = side(false);
  const fresh = opts.newId ?? freeId(d);
  for (const [i, j] of areaOfCells(up) <= areaOfCells(down) ? up : down) set(i, j, fresh);
  const declared = knownIds(d).has(fresh);
  return commit(d, si, g, declared ? undefined : (t) => addProgramme(t, `${fresh} = room`));
}

/** The boundary piece nearest a point (within `reach`, model metres), with its index. */
export function segmentAt(s: LayoutStorey, p: P, reach: number): { index: number; seg: LayoutSegment } | null {
  let best: { index: number; seg: LayoutSegment; d: number } | null = null;
  s.segments.forEach((seg, index) => {
    const [ax, ay] = seg.a, [bx, by] = seg.b;
    const vx = bx - ax, vy = by - ay, l2 = vx * vx + vy * vy || 1;
    const t = Math.max(0, Math.min(1, ((p.x - ax) * vx + (p.y - ay) * vy) / l2));
    const dd = Math.hypot(p.x - (ax + t * vx), p.y - (ay + t * vy));
    if (dd <= reach && (!best || dd < best.d)) best = { index, seg, d: dd };
  });
  return best ? { index: (best as { index: number }).index, seg: (best as { seg: LayoutSegment }).seg } : null;
}

/** The line a piece lies on and the stretch of it between the same two spaces (contiguous with the piece), in mm. */
export function runOf(s: LayoutStorey, seg: LayoutSegment): { dir: Dir; at: number; from: number; to: number; low: string; high: string } {
  const dir: Dir = seg.a[0] === seg.b[0] ? 'x' : 'y';   // a vertical piece lies on a line of constant x
  const c = dir === 'x' ? 0 : 1, o = 1 - c;
  const at = mm(seg.a[c]);
  let from = mm(Math.min(seg.a[o], seg.b[o])), to = mm(Math.max(seg.a[o], seg.b[o]));
  const same = s.segments.filter((g) => g.low === seg.low && g.high === seg.high && mm(g.a[c]) === at && mm(g.b[c]) === at)
    .map((g) => [mm(Math.min(g.a[o], g.b[o])), mm(Math.max(g.a[o], g.b[o]))] as const);
  for (let grown = true; grown;) {
    grown = false;
    for (const [f, t] of same) {
      if (t === from && f < from) { from = f; grown = true; }
      if (f === to && t > to) { to = t; grown = true; }
    }
  }
  return { dir, at, from, to, low: seg.low, high: seg.high };
}

const OUT = 'outside';

/**
 * Move a cut: the stretch of boundary between two spaces through `seg` moved to `to` (metres across it, snapped): the side it moves
 * into gives its cells to the other, never past them (a third space or the far side stops it), so who touches whom stays. Either
 * side may be the outside (an outline line moved: the room grows into empty cells or leaves them empty). Edge lines on the old
 * line move with it.
 */
export function moveCut(d: Doc, si: number, seg: LayoutSegment, to: number, opts: Opts = {}): EditResult {
  const s = storeyOf(d, si);
  if (typeof s === 'string') return { error: s };
  const run = runOf(s, seg);
  const locked = lockedIn(d);
  for (const id of [run.low, run.high]) if (locked.has(id)) return { error: LOCKED };
  const module = moduleOf(d.read);
  const target = snap(d.read.axes, run.dir, mm(to), module, opts.reach ?? 300).at;
  if (target === run.at) return { error: 'The line is where it was.' };
  const g = gridOf(s);
  split(g, run.dir, run.at); split(g, run.dir, target);
  const growing = target > run.at ? run.low : run.high;   // moved toward the high side, the low side grows
  const giving = target > run.at ? run.high : run.low;
  const lo = Math.min(run.at, target), hi = Math.max(run.at, target);
  const cross = run.dir === 'x' ? g.xs : g.ys;
  const alongIdx = span(g, run.dir === 'x' ? 'y' : 'x', run.from, run.to);
  const owner = (c: number, a: number) => (run.dir === 'x' ? g.own[c]?.[a] : g.own[a]?.[c]) ?? null;
  const set = (c: number, a: number, v: string | null) => { if (run.dir === 'x') g.own[c][a] = v; else g.own[a][c] = v; };
  // The strip between the old and the new line, stepped away from the old line: it stops where any cell is not the giving side's.
  const steps: number[] = [];
  for (let c = 0; c < cross.length - 1; c++) if (cross[c] >= lo && cross[c + 1] <= hi) steps.push(c);
  if (target < run.at) steps.reverse();
  const giver = giving === OUT ? null : giving;
  let reached = run.at;
  for (const c of steps) {
    if (!alongIdx.every((a) => owner(c, a) === giver)) break;
    for (const a of alongIdx) set(c, a, growing === OUT ? null : growing);
    reached = target > run.at ? cross[c + 1] : cross[c];
  }
  if (reached === run.at) return { error: 'The line cannot move there: another space is in the way.' };
  if (giver && areaOf(g, giver) <= 0) return { error: 'The room on the other side would be gone: move the line less far.' };
  // Moving through the whole of the giving side would take it away: the last step is undone then (handled above), and an edge
  // line written on the old line is moved to the new one.
  const oldText = posText(d.read.axes, run.dir, run.at), newText = posText(d.read.axes, run.dir, reached);
  const note = reached !== target ? 'Stopped where another space begins.' : undefined;
  const r = commit(d, si, g, (t) => moveEdgeLines(t, s.name, run.dir, oldText, newText));
  return r.error ? r : { text: r.text!, note };
}

/** `P edge x=OLD …` lines rewritten on the new position. */
function moveEdgeLines(text: string, storey: string, dir: Dir, from: string, to: string): string {
  const lines = text.split('\n');
  for (const s of statements(text)) {
    if (s.kind !== 'edge' || s.storey !== storey || s.from !== s.to) continue;
    const m = s.target?.match(/^(x|y)\s*=\s*(.+?)\s+(\S+\s*\.\.\s*\S+)$/i);
    if (!m || m[1].toLowerCase() !== dir || m[2].trim() !== from) continue;
    lines[s.from] = lines[s.from].replace(new RegExp(String.raw`(edge\s+${dir}\s*=\s*)${from.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}(\s)`, 'i'), `$1${to}$2`);
  }
  return lines.join('\n');
}

/** A block's size for a target area: about square, on the module. */
export function blockSize(area: number, module: number): { w: number; h: number } {
  const m = Math.max(1, module);
  const w = Math.max(m, Math.round(Math.sqrt(area * 1e6) / m) * m);
  const h = Math.max(m, Math.round((area * 1e6) / w / m) * m);
  return { w, h };
}

/** Where a block of a programme entry would go when dropped at `at` (mm), on the module: its rectangle. */
export function dropRect(d: Doc, id: string, at: P): Rect {
  const module = moduleOf(d.read);
  const target = d.read.programme?.find((p) => p.id === id)?.target ?? (kindOf(d, id) === 'stair' ? 7.5 : 12);
  const { w, h } = blockSize(target, module);
  const x1 = Math.round((mm(at.x) - w / 2) / module) * module, y1 = Math.round((mm(at.y) - h / 2) / module) * module;
  return { x1, y1, x2: x1 + w, y2: y1 + h };
}

/**
 * A dropped block's sides on the lines close by (mm): each side moved onto the nearest axis or line of the storey's grid (a room's
 * side, the outline) within `reach`, so a block put against the house lines up with it instead of leaving a sliver or standing
 * out by a module (docs/plan-space-layout.md, stage 6). A side is never moved past the opposite one.
 */
export function snapRect(r: Rect, g: Grid, axes: Axes, reach: number): Rect {
  const near = (v: number, lines: number[]) => {
    let best = v, gap = reach + 1;
    for (const l of lines) if (Math.abs(l - v) < gap) { best = l; gap = Math.abs(l - v); }
    return best;
  };
  const xs = [...g.xs, ...axes.x.map((a) => mm(a.at))], ys = [...g.ys, ...axes.y.map((a) => mm(a.at))];
  const o = { x1: near(r.x1, xs), y1: near(r.y1, ys), x2: near(r.x2, xs), y2: near(r.y2, ys) };
  return o.x2 > o.x1 && o.y2 > o.y1 ? o : r;
}

/**
 * Drop a block: a programme entry put at `at` (model metres), sized to its target area (12 m² without one), its sides snapped to
 * the axes and lines close by (`snapRect`), on the free cells of that rectangle only. A space already on the storey is moved
 * there (its old cells emptied).
 */
export function drop(d: Doc, si: number, id: string, at: P, opts: { reach?: number } = {}): EditResult {
  const s = storeyOf(d, si);
  if (typeof s === 'string') return { error: s };
  if (lockedIn(d).has(id)) return { error: LOCKED };
  const g = gridOf(s);
  for (const col of g.own) for (let j = 0; j < col.length; j++) if (col[j] === id) col[j] = null;
  const n = fill(g, snapRect(dropRect(d, id, at), g, d.read.axes, opts.reach ?? 300), id, (o) => o !== null);
  if (!n) return { error: 'No free cells there: drop the block on an empty part of the plan.' };
  return commit(d, si, g, knownIds(d).has(id) ? undefined : (t) => addProgramme(t, `${id} = room`));
}

/** The module square under a point (mm), `size` metres wide, on the module. */
export function brushSquare(p: P, size: number, module: number): Rect {
  const s = Math.max(module, Math.round(mm(size) / module) * module);
  const x1 = Math.floor(mm(p.x) / s) * s, y1 = Math.floor(mm(p.y) / s) * s;
  return { x1, y1, x2: x1 + s, y2: y1 + s };
}

/** Paint: the squares brushed given to `id` (null: emptied), leaving locked spaces' cells alone. */
export function paint(d: Doc, si: number, id: string | null, squares: Rect[]): EditResult {
  const s = storeyOf(d, si);
  if (typeof s === 'string') return { error: s };
  const locked = lockedIn(d);
  if (id && locked.has(id)) return { error: LOCKED };
  const g = gridOf(s);
  let n = 0;
  for (const r of squares) n += fill(g, r, id, (o) => o !== null && locked.has(o));
  if (!n) return { error: 'Nothing changed.' };
  return commit(d, si, g, id && !knownIds(d).has(id) ? (t) => addProgramme(t, `${id} = room`) : undefined);
}

/** Swap: two spaces of similar size (within twice the other's area) exchange their cells. */
export function swap(d: Doc, si: number, a: string, b: string): EditResult {
  const s = storeyOf(d, si);
  if (typeof s === 'string') return { error: s };
  if (a === b) return { error: 'Drag the room onto another one.' };
  const locked = lockedIn(d);
  for (const id of [a, b]) if (locked.has(id)) return { error: LOCKED };
  const g = gridOf(s);
  const [aa, ab] = [areaOf(g, a), areaOf(g, b)];
  if (!aa || !ab) return { error: 'Both rooms must be on this storey.' };
  if (Math.max(aa, ab) > 2 * Math.min(aa, ab)) return { error: 'The rooms are too different in size to swap: move their lines instead.' };
  for (const col of g.own) for (let j = 0; j < col.length; j++) col[j] = col[j] === a ? b : col[j] === b ? a : col[j];
  return commit(d, si, g);
}

/** Lock or unlock a space. */
export function lock(d: Doc, id: string, on: boolean): EditResult {
  return { text: setLock(d.text, id, on, kindOf(d, id)) };
}

/**
 * The segment brush: a piece of boundary given a role (`P edge x=B 1..2: glazed`), or with `whole` every piece between its two
 * spaces (`P edge kitchen|living: open`); `role` null takes the piece's edge line away (back to the role from code).
 */
export function setRole(d: Doc, si: number, seg: LayoutSegment, role: Role | null, whole = false): EditResult {
  const s = storeyOf(d, si);
  if (typeof s === 'string') return { error: s };
  let target: string;
  if (whole) {
    if (seg.low === OUT && seg.high === OUT) return { error: 'That line has no space on either side.' };
    target = `${seg.low}|${seg.high}`;
  } else {
    const dir: Dir = seg.a[0] === seg.b[0] ? 'x' : 'y';
    const c = dir === 'x' ? 0 : 1, o = 1 - c;
    const along: Dir = dir === 'x' ? 'y' : 'x';
    const [f, t] = [Math.min(seg.a[o], seg.b[o]), Math.max(seg.a[o], seg.b[o])].map(mm);
    target = `${dir}=${posText(d.read.axes, dir, mm(seg.a[c]))} ${posText(d.read.axes, along, f)}..${posText(d.read.axes, along, t)}`;
  }
  if (role && !whole && seg.role === role) return { error: 'The line has that role already.' };
  const text = setEdgeLine(d.text, s.name, target, role);
  return text === d.text ? { error: 'Nothing changed.' } : { text };
}

/**
 * A new storey on top (decision 3586): the stair where it is on the top storey, the rest of that storey's rooms one new room to
 * cut from (outdoor spaces left out); named `E`, `E2`… unless given.
 */
export function addStorey(d: Doc, name?: string): EditResult {
  if (!d.read.ok) return { error: 'The layout has errors: fix its text first.' };
  const taken = new Set(d.read.storeys.map((s) => s.name));
  let n = name?.trim() || 'E';
  for (let i = 2; taken.has(n); i++) n = `E${i}`;
  const top = d.read.storeys[d.read.storeys.length - 1];
  const g: Grid = top ? gridOf(top) : { xs: [], ys: [], own: [] };
  const room = freeId(d);
  const kinds = new Map(top?.spaces.map((s) => [s.id, s.kind]) ?? []);
  for (const col of g.own) for (let j = 0; j < col.length; j++) {
    const k = col[j] ? kinds.get(col[j]!) : undefined;
    col[j] = !col[j] || k === 'outdoor' ? null : k === 'stair' ? col[j] : room;
  }
  if (!top) {
    const ax = d.read.axes;
    const xs = ax.x.map((a) => mm(a.at)), ys = ax.y.map((a) => mm(a.at));
    if (xs.length < 2 || ys.length < 2) return { error: 'Give the layout two axes each way first.' };
    fill(g, { x1: Math.min(...xs), x2: Math.max(...xs), y1: Math.min(...ys), y2: Math.max(...ys) }, room);
  }
  const text = writeStoreys(d.text, d.read.axes, new Map([[n, g]]), (st) => (st === n ? top?.spaces.map((s) => s.id) ?? [] : []));
  return { text: addProgramme(text, `${room} = room`) };
}

/** A starting layout for the plan tool: three bays by two, a programme for a small house, its ground floor as one room to cut. */
export const STARTER = `x: A=0, B=+4.20, C=+3.60, D=+4.20
y: 1=0, 2=+4.20, 3=+4.80

living  = room Living 28 "Living room"
kitchen = room Kitchen 12
hall    = room Circulation 8 "Hall"
stair   = stair 6 "Stair"
wc      = room WC 3
bed1    = room Bedroom 14
bed2    = room Bedroom 12
bath    = room Bath 6
terrace = outdoor terrace 12

P: living
`;
