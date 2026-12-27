/**
 * A plan's view range (as in Revit): the cut plane, Top, Bottom and View
 * Depth, each on the plan's level, the level above or below, unlimited, or
 * any storey of the project (forum topic 640), with an offset. What lies above the cut draws dashed; below Bottom, down to
 * the depth, faint ("beyond"). The range's problems are shown as it is set.
 */

import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { useEffect, useState } from 'react';
import { X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { frontView } from '../../viewport/frontView';
import { LengthField } from '../../shell/cells';
import { PendingDialog } from './PendingDialog';
import { formatLevel, useStandards } from '../../engine/unitsStore';

interface Edge { level: string; offset: number }
interface RangeDto { cutHeight: number; range: { top: Edge; bottom: Edge; depth: Edge }; custom: boolean; problems: string[]; resolved: { cut: number; top: number | null; bottom: number | null; depth: number | null } }

export const RANGE_LEVELS: [string, string][] = [['self', 'this level'], ['above', 'the level above'], ['below', 'the level below'], ['unlimited', 'unlimited']];
export const RANGE_PROBLEMS: Record<string, string> = {
  topBelowCut: 'Top is below the cut plane.',
  bottomAboveCut: 'Bottom is above the cut plane.',
  depthAboveBottom: 'View depth is above Bottom.',
  topStoreyMissing: 'The storey chosen for Top was deleted: the level above is used instead.',
  bottomStoreyMissing: 'The storey chosen for Bottom was deleted: this level is used instead.',
  depthStoreyMissing: 'The storey chosen for View depth was deleted: this level is used instead.',
};
/** An edge set on a storey of its own keeps it as storey:<id> (forum topic 640). */
export const STOREY_LEVEL = 'storey:';
const fmt = (v: number | null) => (v == null ? 'unlimited' : formatLevel(v));

/**
 * A range edge's level choices: the relative ones (the defaults), then every storey of the project under Storeys, highest first as
 * the browser lists them (forum topic 640), and a deleted storey the edge still names. A plan's View range and a plan region's rows.
 */
export function RangeLevelOptions({ level, nodes }: { level: string; nodes: ReadonlyMap<string, NodeDto> }) {
  const storeys = [...nodes.values()].filter((n) => n.type === 'IfcBuildingStorey')
    .sort((a, b) => Number(b.props.elevation ?? 0) - Number(a.props.elevation ?? 0));
  const gone = level.startsWith(STOREY_LEVEL) && !nodes.has(level.slice(STOREY_LEVEL.length));
  return (
    <>
      {RANGE_LEVELS.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
      <optgroup label="Storeys">
        {storeys.map((n) => <option key={n.id} value={STOREY_LEVEL + n.id}>{n.name} ({formatLevel(Number(n.props.elevation ?? 0))})</option>)}
        {gone && <option value={level}>a deleted storey</option>}
      </optgroup>
    </>
  );
}

export function ViewRangeDialog() {
  useStandards((s) => s.units);
  const nodes = useSession((s) => s.nodes);
  const error = useSession((s) => s.error);
  const [id, setId] = useState<string | null>(null);
  const [r, setR] = useState<RangeDto | null>(null);
  const close = () => useUi.setState({ dialog: null });
  useEffect(() => {
    void (async () => {
      if (useUi.getState().view !== 'plan') { useUi.setState({ notice: 'The view range is a plan\'s: open a plan.' }); close(); return; }
      setId(await frontView());
    })();
  }, []);
  useEffect(() => {
    if (!id) return;
    let live = true;
    void query<RangeDto>('view.range', { id }).then((x) => { if (live) setR(x); });
    return () => { live = false; };
  }, [id, nodes]);
  if (!id || !r) return <PendingDialog title="View range" />;
  const levelOptions = (edge: 'top' | 'bottom' | 'depth') => <RangeLevelOptions level={r.range[edge].level} nodes={nodes} />;
  const set = (edge: 'top' | 'bottom' | 'depth', patch: Partial<Edge>) => void execute('view.setRange', { id, [edge]: { ...r.range[edge], ...patch } });
  const row = (edge: 'top' | 'bottom' | 'depth', label: string, at: number | null) => (
    <tr key={edge}>
      <td>{label}</td>
      <td><select data-testid={`view-range-${edge}-level`} value={r.range[edge].level} onChange={(e) => set(edge, { level: e.target.value })}>{levelOptions(edge)}</select></td>
      <td><LengthField metres={r.range[edge].offset} readOnly={r.range[edge].level === 'unlimited'} onCommit={(m) => { if (m != null) set(edge, { offset: m }); }} /></td>
      <td className="muted small">{fmt(at)}</td>
    </tr>
  );
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog" role="dialog" aria-label="View range" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">View range · {nodes.get(id)?.name ?? 'Plan'}</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <table className="layer-table">
            <thead><tr><th /><th>Level</th><th>Offset</th><th>At</th></tr></thead>
            <tbody>
              {row('top', 'Top', r.resolved.top)}
              <tr>
                <td>Cut plane</td><td>this level</td>
                <td><LengthField metres={r.cutHeight} onCommit={(m) => { if (m != null) void execute('view.setRange', { id, cutHeight: m }); }} /></td>
                <td className="muted small">{fmt(r.resolved.cut)}</td>
              </tr>
              {row('bottom', 'Bottom', r.resolved.bottom)}
              {row('depth', 'View depth', r.resolved.depth)}
            </tbody>
          </table>
          {r.problems.length > 0 && <ul className="error-text">{r.problems.map((p) => <li key={p}>{RANGE_PROBLEMS[p] ?? p}</li>)}</ul>}
          {error && <p className="error-text" role="alert">{error}</p>}
          <label className="field-line"><span className="eyebrow">Seen from</span>
            <select value={nodes.get(id)?.props.look === 'up' ? 'up' : 'down'} onChange={(e) => void execute('view.setRange', { id, look: e.target.value })}>
              <option value="down">above (plan)</option><option value="up">below (ceiling plan)</option>
            </select>
          </label>
          {nodes.get(id)?.props.look === 'up'
            ? <p className="muted small">Seen from below: the cut, and above it up to Top drawn as seen (soffits, beams, formwork), lying the way the plan does.</p>
            : <p className="muted small">Above the cut, up to Top: dashed (overhead). From the cut down to Bottom: drawn. Below Bottom, down to the depth: faint (beyond).</p>}
        </div>
        <DialogFooter mode="live" onClose={close} extra={<>{r.custom && <button type="button" className="btn" onClick={() => void execute('view.setRange', { id, reset: true })}>Back to the default</button>}</>} />
      </div>
    </div>
  );
}
