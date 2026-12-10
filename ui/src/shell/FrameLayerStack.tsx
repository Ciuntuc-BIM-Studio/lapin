/**
 * The layer-stack row editor of the dialog frame (T2 of docs/plan-ui-consolidation.md): wall, floor and other types are stacks of
 * layers, and each layer is one compact row (number, material with its Pick and Edit, thickness, core, move, remove) with a
 * chevron that opens the rest of its fields under it. The dialog keeps its own row model and its own fields; this only lays
 * them out, so the layers' logic is the dialog's, not a second copy.
 */

import { Fragment, useState, type ReactNode } from 'react';
import { ArrowDown, ArrowUp, ArrowUpDown, ChevronDown, ChevronRight, Plus, Trash2 } from 'lucide-react';
import { canShift, type StackLayer } from './layerStackOps';

export function FrameLayerStack<R extends StackLayer>({ id, rows, hover, onHover, material, thickness, onCore, onMove, onRemove, onAdd, onReverse, details, tools, total, addLabel = 'Layer', faces, coreName }: {
  id: string; rows: readonly R[]; hover?: number | null; onHover?: (i: number | null) => void;
  /** The material's controls (select, Pick, Edit), the thickness's field. */
  material: (r: R, i: number) => ReactNode; thickness: (r: R, i: number) => ReactNode;
  onCore: (i: number) => void; onMove: (i: number, d: number) => void; onRemove: (i: number) => void; onAdd: () => void; onReverse?: () => void;
  /** The rest of a layer's fields, shown under it when its chevron is open (none: no chevron). */
  details?: (r: R, i: number) => ReactNode;
  /** More buttons at the end of a row (a piece of the layer's height, its pens…). */
  tools?: (r: R, i: number, reveal: () => void) => ReactNode;
  /** The total thickness, as the dialog writes lengths. */
  total: ReactNode; addLabel?: string;
  /** What the first and the last row are (the faces of a wall), written beside the list. */
  faces?: readonly [string, string]; coreName?: string;
}) {
  const [open, setOpen] = useState<ReadonlySet<number>>(new Set());
  const toggle = (i: number) => setOpen((s) => { const n = new Set(s); if (n.has(i)) n.delete(i); else n.add(i); return n; });
  return (
    <div className="dframe-stack" data-testid={`${id}-stack`}>
      {faces && <div className="dframe-stack-face muted small"><span>{faces[0]}</span></div>}
      <ol className="dframe-stack-list">
        {rows.map((r, i) => (
          <Fragment key={i}>
            <li className={`dframe-layer${hover === i ? ' lit' : ''}${r.core ? ' core' : ''}`} data-testid="frame-layer" onMouseEnter={() => onHover?.(i)} onMouseLeave={() => onHover?.(null)}>
              <span className="dframe-layer-no muted small">{i + 1}</span>
              {details
                ? <button type="button" className="icon mini" aria-expanded={open.has(i)} aria-label="More about the layer" title="More about the layer" data-action="layer-more" onClick={() => toggle(i)}>{open.has(i) ? <ChevronDown size={11} /> : <ChevronRight size={11} />}</button>
                : <span className="dframe-slot" />}
              <span className="dframe-layer-material">{material(r, i)}</span>
              <span className="dframe-layer-thickness">{thickness(r, i)}</span>
              <label className="dframe-layer-core" title={coreName ?? 'The core carries the axis'}><input type="radio" name={`${id}-core`} checked={r.core} onChange={() => onCore(i)} aria-label="Core" /><span className="small">Core</span></label>
              <span className="dframe-layer-tools">
                {tools?.(r, i, () => setOpen((s) => (s.has(i) ? s : new Set(s).add(i))))}
                <button type="button" className="icon mini" data-testid="layer-up" title="Move layer up" aria-label="Move layer up" disabled={!canShift(rows.length, i, -1)} onClick={() => onMove(i, -1)}><ArrowUp size={11} /></button>
                <button type="button" className="icon mini" data-testid="layer-down" title="Move layer down" aria-label="Move layer down" disabled={!canShift(rows.length, i, 1)} onClick={() => onMove(i, 1)}><ArrowDown size={11} /></button>
                <button type="button" className="icon mini" data-testid="layer-remove" title="Remove" aria-label="Remove" onClick={() => onRemove(i)}><Trash2 size={11} /></button>
              </span>
            </li>
            {details && open.has(i) && <li className="dframe-layer-details" data-testid="frame-layer-details">{details(r, i)}</li>}
          </Fragment>
        ))}
      </ol>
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
