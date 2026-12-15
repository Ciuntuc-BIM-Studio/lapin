/**
 * Space layout cells (docs/plan-space-layout.md, stage 1, decisions 3581–3591): `# %% [layout] id="house"`, a layout's text
 * (axes, a 10 cm module, a programme, per storey a cut tree and blocks; the engine's `LayoutText`), commented like Markdown in
 * the `.py` so the file stays Python. Run reads it (`architecture.readLayout`) and draws it read-only: the cells coloured by
 * space, the boundaries by role, the silhouette; with Python started the kernel runs `lapin.layout.cell(id, text)`, which binds
 * the layout to the cell's id. The interactive editor is stage 2.
 */

import type { NotebookCell } from './notebook';

type XY = [number, number];

export interface LayoutDiagnostic { line: number; col: number; message: string }
export interface LayoutSpace {
  id: string; kind: 'room' | 'stair' | 'outdoor'; function: string; name: string; target?: number | null; area: number;
  rects: [number, number, number, number][]; outline: XY[][]; seed: XY; connected: boolean;
}
export interface LayoutSegment { a: XY; b: XY; low: string; high: string; role: string; override: boolean }
export interface LayoutStorey {
  name: string;
  bounds?: [number, number, number, number] | null;
  roomArea: number;
  outdoorArea: number;
  spaces: LayoutSpace[];
  segments: LayoutSegment[];
  runs: { a: XY; b: XY; role: string; key: string; length: number }[];
  silhouette: { loops: { points: XY[]; hole: boolean; area: number }[]; area: number; tees: XY[] };
  below?: { storey: string; terraces: { points: XY[]; area: number; outdoor: string[] }[]; cantilevers: { points: XY[]; area: number }[] };
}
/** What `architecture.readLayout` answers. */
export interface LayoutRead {
  ok: boolean;
  errors: LayoutDiagnostic[];
  warnings: LayoutDiagnostic[];
  axes: { x: { name: string; at: number }[]; y: { name: string; at: number }[] };
  storeys: LayoutStorey[];
}

/** The Python a Run all runs for a layout cell: the layout read, bound to the cell's id in the namespace. */
export function layoutPython(cell: Pick<NotebookCell, 'id' | 'source'>): string {
  return `lapin.layout.cell(${JSON.stringify(cell.id)}, ${JSON.stringify(cell.source)})`;
}

/** The Python name a layout cell binds: its id, or `layout_<id>` when the id is not a Python name (as lapinbim `_layout.py`). */
export function layoutName(id: string): string {
  return /^[A-Za-z_][A-Za-z0-9_]*$/.test(id) ? id : `layout_${id.replace(/\W/g, '_')}`;
}

/** What a prompt below a layout cell sees of it: its text, the name it binds, and each storey's spaces with their areas when read. */
export function layoutSummary(cell: Pick<NotebookCell, 'id' | 'source'> & { layout?: LayoutRead | null }): string {
  const head = `Space layout (Python name \`${layoutName(cell.id)}\`; build it with build(${layoutName(cell.id)}, rules)):`;
  const read = cell.layout;
  const areas = read?.ok
    ? read.storeys.map((s) => `${s.name}: ${s.spaces.map((x) => `${x.id} ${x.area.toFixed(1)} m²${x.kind === 'outdoor' ? ' (outdoor)' : ''}`).join(', ')}`).join('\n')
    : read && !read.ok ? read.errors.map((e) => `error line ${e.line}: ${e.message}`).join('\n') : '';
  return [head, cell.source.trim(), areas].filter(Boolean).join('\n');
}

/** The roles' strokes in the drawing (decision 3582's table): width in screen pixels, colour, dash. */
export const ROLE_STYLE: Record<string, { width: number; color: string; dash?: string; double?: boolean }> = {
  shell: { width: 3.5, color: 'var(--ink, #222)' },
  structural: { width: 2.5, color: '#8a8a8a' },
  partition: { width: 1.2, color: 'var(--ink, #222)' },
  open: { width: 1, color: '#888', dash: '2 3' },
  glazed: { width: 2, color: '#3b82f6', double: true },
  railing: { width: 1.2, color: 'var(--ink, #222)', dash: '6 2' },
};

/** A colour per space, the same at every drawing: outdoor spaces green, the stair grey, the rooms from a soft palette by their id. */
export function spaceColor(s: Pick<LayoutSpace, 'id' | 'kind'>): string {
  if (s.kind === 'outdoor') return '#cfe8c4';
  if (s.kind === 'stair') return '#d9d9d9';
  const palette = ['#f6d6a8', '#cfe0f5', '#f3c9c9', '#e3d5f2', '#d4ecea', '#f5ecb8', '#e8d3c0', '#d0d9f0'];
  let h = 0;
  for (const c of s.id) h = (h * 31 + c.charCodeAt(0)) >>> 0;
  return palette[h % palette.length];
}

/** What the cell's SVG draws for a storey, in drawing units (metres, y up turned down for the screen). */
export interface LayoutPicture {
  viewBox: string;
  scale: number;
  cells: { x: number; y: number; w: number; h: number; fill: string; id: string }[];
  silhouette: string[];
  terraces: string[];
  lines: { x1: number; y1: number; x2: number; y2: number; role: string }[];
  labels: { x: number; y: number; text: string; sub: string }[];
  axes: { name: string; x1: number; y1: number; x2: number; y2: number; at: 'x' | 'y' }[];
}

const path = (pts: XY[]): string => pts.map(([x, y], i) => `${i ? 'L' : 'M'}${x} ${-y}`).join(' ') + ' Z';

/** The picture of one storey: its cells, the silhouette (and what it leaves uncovered below), boundaries by role, names and areas, the axes. */
export function layoutPicture(read: LayoutRead, storey: number): LayoutPicture | null {
  const s = read.storeys[storey];
  if (!s) return null;
  const xs = [...s.spaces.flatMap((x) => x.rects.flatMap((r) => [r[0], r[2]])), ...read.axes.x.map((a) => a.at)];
  const ys = [...s.spaces.flatMap((x) => x.rects.flatMap((r) => [r[1], r[3]])), ...read.axes.y.map((a) => a.at)];
  if (!xs.length || !ys.length) return null;
  const [x0, x1, y0, y1] = [Math.min(...xs), Math.max(...xs), Math.min(...ys), Math.max(...ys)];
  const pad = Math.max(x1 - x0, y1 - y0) * 0.08 + 0.5;
  const cells = s.spaces.flatMap((sp) => sp.rects.map(([a, b, c, d]) => ({ x: a, y: -d, w: c - a, h: d - b, fill: spaceColor(sp), id: sp.id })));
  return {
    viewBox: `${x0 - pad} ${-y1 - pad} ${x1 - x0 + 2 * pad} ${y1 - y0 + 2 * pad}`,
    scale: Math.max(x1 - x0, y1 - y0) + 2 * pad,
    cells,
    silhouette: s.silhouette.loops.map((l) => path(l.points)),
    terraces: (s.below?.terraces ?? []).map((t) => path(t.points)),
    lines: s.segments.filter((g) => g.role !== 'none' && g.role !== 'shell').map((g) => ({ x1: g.a[0], y1: -g.a[1], x2: g.b[0], y2: -g.b[1], role: g.role })),
    labels: s.spaces.map((sp) => ({
      x: sp.seed[0], y: -sp.seed[1], text: sp.name,
      sub: `${sp.area.toFixed(1)} m²${sp.target ? ` / ${sp.target}` : ''}`,
    })),
    axes: [
      ...read.axes.x.map((a) => ({ name: a.name, x1: a.at, y1: -y0 + pad * 0.6, x2: a.at, y2: -y1 - pad * 0.6, at: 'x' as const })),
      ...read.axes.y.map((a) => ({ name: a.name, x1: x0 - pad * 0.6, y1: -a.at, x2: x1 + pad * 0.6, y2: -a.at, at: 'y' as const })),
    ],
  };
}

// ------------------------------------------------------------ Adjust (stage 3, decision 3588)

/** A space in Adjust's report: its net areas before and after, against its target. */
export interface AdjustSpace {
  storey: string; id: string; name: string; kind: string; function: string; target?: number | null; before: number; after: number;
  width: { before: number; after: number; min: number }; ratio: { before: number; after: number; max: number }; locked: boolean;
}
/** What `architecture.adjustLayout` answers: the proposed text (not applied), each space's report, what was not met, the lines moved. */
export interface LayoutAdjust {
  ok: boolean;
  errors: LayoutDiagnostic[];
  text: string | null;
  spaces: AdjustSpace[];
  unmet: { storey?: string | null; space?: string | null; kind: string; message: string }[];
  moved: { storey: string; dir: 'x' | 'y'; from: number; to: number }[];
  score: { before: number; after: number };
  sameTopology: boolean;
  ms: number;
}

/** A line of the proposal drawn over the drawing: where it goes, its role, and whether it moved (not where a line of the drawing is). */
export interface GhostLine { x1: number; y1: number; x2: number; y2: number; role: string; moved: boolean }

const key = (a: XY, b: XY, role: string): string => `${a[0]},${a[1]}|${b[0]},${b[1]}|${role}`;

/**
 * The proposal's lines on a storey (by its name), in the drawing's units (y turned down, as `layoutPicture`): every boundary
 * with a role, the shell included, each marked moved when the drawing has no line of that role there.
 */
export function ghostLines(read: LayoutRead, proposal: LayoutRead, storey: number): GhostLine[] {
  const s = read.storeys[storey];
  const p = s && proposal.storeys.find((x) => x.name === s.name);
  if (!s || !p) return [];
  const here = new Set(s.segments.filter((g) => g.role !== 'none').map((g) => key(g.a, g.b, g.role)));
  return p.segments.filter((g) => g.role !== 'none').map((g) => ({
    x1: g.a[0], y1: -g.a[1], x2: g.b[0], y2: -g.b[1], role: g.role, moved: !here.has(key(g.a, g.b, g.role)),
  }));
}

/** The report's rows for a storey: the spaces with a target or that changed, with their change rounded as shown. */
export function adjustRows(adjust: LayoutAdjust, storey: string): { id: string; name: string; target: number | null; before: number; after: number; locked: boolean }[] {
  return adjust.spaces
    .filter((s) => s.storey === storey && (s.target != null || Math.abs(s.after - s.before) >= 0.005))
    .map((s) => ({ id: s.id, name: s.name, target: s.target ?? null, before: s.before, after: s.after, locked: s.locked }));
}
