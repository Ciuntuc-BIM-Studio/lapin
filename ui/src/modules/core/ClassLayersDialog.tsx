/**
 * Manage → Layers by IFC class (docs/plan-bimify.md stage 2, decision 1400; in-app idea #232): the project's mapping IFC class →
 * layer name (Lapin's own: Walls, Slabs, Doors…; or the office's), edited in a table, read from and written to a CSV file of
 * `IfcClass,Layer name` lines, and applied to the selection or every element: each goes to its class's layer, the layers missing
 * made; only the layer changes. Studio → BIM → Classify and convert does the same to what it classes when asked.
 */

import { useEffect, useState } from 'react';
import { FileDown, FileUp, Plus, RotateCcw, Trash2, X } from 'lucide-react';
import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { pickFile, saveFile } from '../../engine/files';
import { shownSelection } from '../../platform/groups';
import { cleanRows, duplicateClasses, rowsChanged, type ClassLayerMap, type ClassLayerRow } from './classLayersModel';

interface Applied { moved: number; byLayer: Record<string, number>; created: string[]; unmapped: number }

export function ClassLayersDialog() {
  const close = () => useUi.setState({ dialog: null });
  const [map, setMap] = useState<ClassLayerMap | null>(null);
  const [rows, setRows] = useState<ClassLayerRow[]>([]);
  const [applied, setApplied] = useState<Applied | null>(null);
  const [busy, setBusy] = useState(false);
  const nodes = useSession((s) => s.nodes);
  const error = useSession((s) => s.error);
  const [selection] = useState(() => [...shownSelection(useUi.getState().selected)]);

  const load = async () => {
    const m = await query<ClassLayerMap>('layers.classMap');
    if (m) { setMap(m); setRows(m.rows.map((r) => ({ ...r }))); }
  };
  useEffect(() => { void load(); }, [nodes]);

  const twice = duplicateClasses(rows);
  const changed = map ? rowsChanged(rows, map.rows) : false;
  const set = (i: number, patch: Partial<ClassLayerRow>) => setRows((rs) => rs.map((r, k) => (k === i ? { ...r, ...patch } : r)));

  const save = async (): Promise<boolean> => {
    const clean = cleanRows(rows);
    if (!clean.length) return false;
    return (await execute('layers.setClassMap', { rows: clean })) != null;
  };
  const importCsv = async () => {
    const f = await pickFile('Layer mapping (.csv)', ['csv', 'txt']);
    if (!f) return;
    const r = await execute('layers.setClassMap', { csv: new TextDecoder().decode(f.bytes) }) as { skipped?: number } | null;
    if (r) notify(r.skipped ? 'The mapping was read; some lines were not a class and a layer name.' : 'The mapping was read.');
  };
  const exportCsv = async () => {
    const m = await query<ClassLayerMap>('layers.classMap');
    if (m && await saveFile(new TextEncoder().encode(m.csv), 'ifc-class-layers.csv', 'text/csv')) notify('The mapping was saved as a CSV file.');
  };
  const apply = async (ids: string[] | null) => {
    setBusy(true);
    if (changed && !(await save())) { setBusy(false); return; }
    const r = await execute('layers.fromClasses', ids ? { ids } : {}) as Applied | null;
    setBusy(false);
    if (r) setApplied(r);
  };

  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide" role="dialog" aria-label="Layers by IFC class" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Layers by IFC class</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">Each element of an IFC class goes to the layer named here; the layers missing are made. Only the layer changes: the class and everything else stay. A class not listed keeps its layer.</p>
          {!map ? <p className="muted">Loading…</p> : (
            <>
              <p className="muted small">{map.custom ? 'The project\'s own mapping.' : 'Lapin\'s mapping.'}</p>
              <div className="row">
                <button type="button" className="btn" onClick={() => setRows((rs) => [...rs, { class: 'Ifc', layer: '' }])}><Plus size={14} />Add class</button>
                <button type="button" className="btn" data-testid="class-layers-import" onClick={() => void importCsv()}><FileUp size={14} />Import CSV…</button>
                <button type="button" className="btn" onClick={() => void exportCsv()}><FileDown size={14} />Export CSV…</button>
                <button type="button" className="btn" disabled={!map.custom} onClick={() => void execute('layers.setClassMap', { reset: true })}><RotateCcw size={14} />Lapin's mapping</button>
              </div>
              {applied && (
                <div data-testid="class-layers-result">
                  <p><span className="eyebrow">Moved to their layers</span> {applied.moved}</p>
                  {applied.created.length > 0 && <p><span className="eyebrow">Layers made</span> <span data-no-i18n>{applied.created.join(', ')}</span></p>}
                </div>
              )}
              <table className="cde-members" data-testid="class-layers">
                <thead><tr><th>IFC class</th><th>Layer</th><th>Elements</th><th /></tr></thead>
                <tbody>
                  {rows.map((r, i) => (
                    <tr key={i}>
                      <td><input className="cell" value={r.class} aria-label="IFC class" data-no-i18n onChange={(e) => set(i, { class: e.target.value })} aria-invalid={twice.has(r.class.trim().toLowerCase()) || undefined} /></td>
                      <td><input className="cell" value={r.layer} aria-label="Layer" data-no-i18n maxLength={64} onChange={(e) => set(i, { layer: e.target.value })} /></td>
                      <td className="muted">{map.used[r.layer.trim()] ?? 0}</td>
                      <td><button type="button" className="icon" title="Remove" aria-label="Remove" onClick={() => setRows((rs) => rs.filter((_, k) => k !== i))}><Trash2 size={14} /></button></td>
                    </tr>
                  ))}
                </tbody>
              </table>
              {twice.size > 0 && <p className="muted small">A class listed twice keeps its first row.</p>}
            </>
          )}
        </div>
        <DialogFooter>
          {error && <p className="error-text" role="alert">{error}</p>}
          <span className="grow" />
          <button type="button" className="btn" disabled={!changed || busy} onClick={() => void save()}>Save mapping</button>
          <button type="button" className="btn" disabled={!selection.length || busy} onClick={() => void apply(selection)}>Apply to the selection</button>
          <button type="button" className="btn primary" disabled={busy || !map} data-testid="class-layers-apply" onClick={() => void apply(null)}>Apply to every element</button>
        </DialogFooter>
      </div>
    </div>
  );
}
