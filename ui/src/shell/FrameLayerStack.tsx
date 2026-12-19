/**
 * The layer-stack row editor of the dialog frame (T2 of docs/plan-ui-consolidation.md): wall, floor and other types are stacks of
 * layers, and each layer is one compact row with a chevron that opens the rest of its fields under it. The dialog keeps its own
 * row model and its own fields; this only lays them out, so the layers' logic is the dialog's, not a second copy.
 *
 * A table (forum topic 571, Leo9idas's proposal: "many items with the same fields: a table"): every control has its own column
 * (number, material, hatch, thickness, core, priority, each tool, move, remove, more), and a control that does not apply to a
 * layer (a piece up the core's height) leaves its cell empty, so the core's row lines up with the others.
 */

import { Fragment, useState, type ReactNode } from 'react';
import { ArrowDown, ArrowUp, ArrowUpDown, ChevronDown, ChevronRight, Plus, Trash2 } from 'lucide-react';
import { canShift, type StackLayer } from './layerStackOps';

/** A column of tools: one button per row, or none (null) where it does not apply, its cell then left empty. */
export interface LayerToolColumn<R> { id: string; /** The header's tip. */ title?: string; cell: (r: R, i: number, reveal: () => void) => ReactNode | null }

/** How many cells each row has: the table's columns for these options (the details row spans them all). */
export function stackColumnCount(o: { hatch?: boolean; priority?: boolean; tools?: boolean; toolColumns?: number; details?: boolean }): number {
  // Number, material, thickness, core, up, down, remove: always.
  return 7 + (o.hatch ? 1 : 0) + (o.priority ? 1 : 0) + (o.tools ? 1 : 0) + (o.toolColumns ?? 0) + (o.details ? 1 : 0);
}

export function FrameLayerStack<R extends StackLayer>({ id, rows, hover, onHover, material, hatch, thickness, priority, onCore, onMove, onRemove, onAdd, onReverse, details, tools, toolColumns, total, addLabel = 'Layer', faces, coreName }: {
  id: string; rows: readonly R[]; hover?: number | null; onHover?: (i: number | null) => void;
  /** The material's controls (select, Pick, Edit), the thickness's field. */
  material: (r: R, i: number) => ReactNode; thickness: (r: R, i: number) => ReactNode;
  /** The material's hatch, in a column of its own (none: no column). */
  hatch?: (r: R, i: number) => ReactNode;
  /** The layer's priority where walls join, in a column of its own (none: no column). */
  priority?: (r: R, i: number) => ReactNode;
  onCore: (i: number) => void; onMove: (i: number, d: number) => void; onRemove: (i: number) => void; onAdd: () => void; onReverse?: () => void;
  /** The rest of a layer's fields, shown under it when its chevron is open (none: no chevron). */
  details?: (r: R, i: number) => ReactNode;
  /** More buttons at the end of a row, in one cell (kept for callers that have not split them into columns). */
  tools?: (r: R, i: number, reveal: () => void) => ReactNode;
  /** Tool buttons, each in a column of its own: a row without one leaves that cell empty. */
  toolColumns?: readonly LayerToolColumn<R>[];
  /** The total thickness, as the dialog writes lengths. */
  total: ReactNode; addLabel?: string;
  /** What the first and the last row are (the faces of a wall), written beside the list. */
  faces?: readonly [string, string]; coreName?: string;
}) {
  const [open, setOpen] = useState<ReadonlySet<number>>(new Set());
  const toggle = (i: number) => setOpen((s) => { const n = new Set(s); if (n.has(i)) n.delete(i); else n.add(i); return n; });
  const cols = toolColumns ?? [];
  const span = stackColumnCount({ hatch: !!hatch, priority: !!priority, tools: !!tools, toolColumns: cols.length, details: !!details });
  const coreTip = coreName ?? 'The core carries the axis';
  return (
    <div className="dframe-stack" data-testid={`${id}-stack`}>
      {faces && <div className="dframe-stack-face muted small"><span>{faces[0]}</span></div>}
      <table className="dframe-stack-table">
        <thead>
          <tr className="dframe-stack-head muted small">
            <th className="dframe-layer-no" scope="col">#</th>
            <th scope="col">Material</th>
            {hatch && <th scope="col">Hatch</th>}
            <th scope="col">Thickness</th>
            <th scope="col" title={coreTip}>Core</th>
            {priority && <th scope="col" title="Where walls join, a layer goes on through the other wall's layers of a lower priority and stops at the first as high or higher; empty: its material's priority in the cut order, else 50 for the core and 0 for the rest">Priority</th>}
            {tools && <th scope="col" />}
            {cols.map((c) => <th key={c.id} scope="col" title={c.title} />)}
            <th scope="col" /><th scope="col" /><th scope="col" />
            {details && <th scope="col" />}
          </tr>
        </thead>
        <tbody>
          {rows.map((r, i) => {
            const reveal = () => setOpen((s) => (s.has(i) ? s : new Set(s).add(i)));
            return (
              <Fragment key={i}>
                <tr className={`dframe-layer${hover === i ? ' lit' : ''}${r.core ? ' core' : ''}`} data-testid="frame-layer" onMouseEnter={() => onHover?.(i)} onMouseLeave={() => onHover?.(null)}>
                  <td className="dframe-layer-no muted small">{i + 1}</td>
                  <td className="dframe-layer-material">{material(r, i)}</td>
                  {hatch && <td className="dframe-layer-hatch">{hatch(r, i)}</td>}
                  <td className="dframe-layer-thickness">{thickness(r, i)}</td>
                  <td className="dframe-layer-core" title={coreTip}><input type="radio" name={`${id}-core`} checked={r.core} onChange={() => onCore(i)} aria-label="Core" /></td>
                  {priority && <td className="dframe-layer-priority">{priority(r, i)}</td>}
                  {tools && <td className="dframe-layer-tools">{tools(r, i, reveal)}</td>}
                  {cols.map((c) => <td key={c.id} className="dframe-layer-tool" data-column={c.id}>{c.cell(r, i, reveal)}</td>)}
                  <td className="dframe-layer-tool"><button type="button" className="icon mini" data-testid="layer-up" title="Move layer up" aria-label="Move layer up" disabled={!canShift(rows.length, i, -1)} onClick={() => onMove(i, -1)}><ArrowUp size={11} /></button></td>
                  <td className="dframe-layer-tool"><button type="button" className="icon mini" data-testid="layer-down" title="Move layer down" aria-label="Move layer down" disabled={!canShift(rows.length, i, 1)} onClick={() => onMove(i, 1)}><ArrowDown size={11} /></button></td>
                  <td className="dframe-layer-tool"><button type="button" className="icon mini" data-testid="layer-remove" title="Remove" aria-label="Remove" onClick={() => onRemove(i)}><Trash2 size={11} /></button></td>
                  {details && <td className="dframe-layer-tool"><button type="button" className="icon mini" aria-expanded={open.has(i)} aria-label="More about the layer" title="More about the layer" data-action="layer-more" onClick={() => toggle(i)}>{open.has(i) ? <ChevronDown size={11} /> : <ChevronRight size={11} />}</button></td>}
                </tr>
                {details && open.has(i) && <tr className="dframe-layer-details-row"><td colSpan={span}><div className="dframe-layer-details" data-testid="frame-layer-details">{details(r, i)}</div></td></tr>}
              </Fragment>
            );
          })}
        </tbody>
      </table>
      {faces && <div className="dframe-stack-face muted small"><span>{faces[1]}</span></div>}
      <div className="dframe-stack-foot">
        <span className="dframe-stack-total" data-testid="frame-stack-total"><span className="muted small">Total</span> <b>{total}</b></span>
        <span className="grow" />
        <button type="button" className="btn small" data-action="layer-add" onClick={onAdd}><Plus size={12} />{addLabel}</button>
        {onReverse && <button type="button" className="btn small" data-testid="reverse-layers" disabled={rows.length < 2} onClick={onReverse} title="Run the layers the other way"><ArrowUpDown size={12} />Reverse layers</button>}
      </div>
    </div>
  );
}
