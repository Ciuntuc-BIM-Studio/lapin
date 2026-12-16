/**
 * Space layout cells (docs/plan-space-layout.md, stage 1, decisions 3581–3591): `# %% [layout] id="house"`, a layout's text
 * (axes, a 10 cm module, a programme, per storey a cut tree and blocks; the engine's `LayoutText`), commented like Markdown in
 * the `.py` so the file stays Python. Run reads it (`architecture.readLayout`) and draws it read-only: the cells coloured by
 * space, the boundaries by role, the silhouette; with Python started the kernel runs `lapin.layout.cell(id, text)`, which binds
 * the layout to the cell's id. The interactive editor is stage 2.
 */

import type { NotebookCell } from './notebook';
import { checksSummary, type AdjustChecks, type AdjustUnmet } from '../architecture/spaceLayout/checks';
import type { LayoutDiagnostic, LayoutRead, XY } from '../architecture/spaceLayout/read';

export * from '../architecture/spaceLayout/read';

/** The Python a Run all runs for a layout cell: the layout read, bound to the cell's id in the namespace. */
export function layoutPython(cell: Pick<NotebookCell, 'id' | 'source'>): string {
  return `lapin.layout.cell(${JSON.stringify(cell.id)}, ${JSON.stringify(cell.source)})`;
}

/** The Python name a layout cell binds: its id, or `layout_<id>` when the id is not a Python name (as lapinbim `_layout.py`). */
export function layoutName(id: string): string {
  return /^[A-Za-z_][A-Za-z0-9_]*$/.test(id) ? id : `layout_${id.replace(/\W/g, '_')}`;
}

/** What a prompt below a layout cell sees of it: its text, the name it binds, each storey's spaces with their areas and its failing checks when read. */
export function layoutSummary(cell: Pick<NotebookCell, 'id' | 'source'> & { layout?: LayoutRead | null }): string {
  const head = `Space layout (Python name \`${layoutName(cell.id)}\`; build it with build(${layoutName(cell.id)}, rules)):`;
  const read = cell.layout;
  const areas = read?.ok
    ? read.storeys.map((s) => `${s.name}: ${s.spaces.map((x) => `${x.id} ${x.area.toFixed(1)} m²${x.kind === 'outdoor' ? ' (outdoor)' : ''}`).join(', ')}`).join('\n')
    : read && !read.ok ? read.errors.map((e) => `error line ${e.line}: ${e.message}`).join('\n') : '';
  // Its checks (stage 4): the count and every failing one with why, so a prompt can fix them.
  return [head, cell.source.trim(), areas, checksSummary(read)].filter(Boolean).join('\n');
}

// ------------------------------------------------------------ Adjust (stage 3, decision 3588)

/** A space in Adjust's report: its net areas before and after, against its target. */
export interface AdjustSpace {
  storey: string; id: string; name: string; kind: string; function: string; target?: number | null; before: number; after: number;
  width: { before: number; after: number; min: number }; ratio: { before: number; after: number; max: number }; locked: boolean;
}
/** What `architecture.adjustLayout` answers: the proposed text (not applied), each space's report, what was not met, the lines moved, the checks before and after. */
export interface LayoutAdjust {
  ok: boolean;
  errors: LayoutDiagnostic[];
  text: string | null;
  spaces: AdjustSpace[];
  /** What it could not meet, with why; a requirement's (`need`) said as needing a different cut (`cut`), another role (`role`) or held by the rest (`need`). */
  unmet: AdjustUnmet[];
  moved: { storey: string; dir: 'x' | 'y'; from: number; to: number }[];
  score: { before: number; after: number };
  sameTopology: boolean;
  /** The layout's checks before and after the proposal: fixed, still failing, broken (absent from an older engine). */
  checks?: AdjustChecks;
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
