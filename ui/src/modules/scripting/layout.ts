/**
 * Space layout cells (docs/plan-space-layout.md, stage 1, decisions 3581–3591): `# %% [layout] id="house"`, a layout's text
 * (axes, a 10 cm module, a programme, per storey a cut tree and blocks; the engine's `LayoutText`), commented like Markdown in
 * the `.py` so the file stays Python. Run reads it (`architecture.readLayout`) and draws it read-only: the cells coloured by
 * space, the boundaries by role, the silhouette; with Python started the kernel runs `lapin.layout.cell(id, text)`, which binds
 * the layout to the cell's id. The interactive editor is stage 2.
 */

import type { NotebookCell } from './notebook';
import type { LayoutRead } from '../architecture/spaceLayout/read';

export * from '../architecture/spaceLayout/read';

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
