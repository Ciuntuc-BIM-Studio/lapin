/**
 * Classify and convert (docs/plan-bimify.md, decision 1193; in-app idea #232): the solids selected (Studio solids, meshes and
 * other programs' bodies; a group or a component selected one unit, classed as one element, decision 1203) read by their shape, each with the class it suggests and how sure
 * it is. The user confirms or changes each class and ticks which become native; Classify gives every ticked one its class (what
 * the IFC export writes) and makes native walls, slabs, columns and beams of those whose shape the native element reproduces
 * within the fidelity gate (1 mm, 0.5 %). The rest stay solids, classed, each saying why. One undo step.
 */

import { useEffect, useState } from 'react';
import { X } from 'lucide-react';
import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { formatLength } from '../../engine/unitsStore';
import { shownSelection } from '../../platform/groups';
import { bimifyRequest, canBeNative, classOptions, initialChoices, shapeLabel, shortClass, type ClassifyItem, type Choice, type ClassifySurvey } from './bimifyModel';

interface Offered { class: string; label: string }
interface Result { classified: number; converted: string[]; kept: { id: string; name: string; why: string }[]; layers?: { moved: number; created: string[] } }

export function BimifyDialog() {
  const close = () => useUi.setState({ dialog: null });
  const [ids] = useState(() => [...shownSelection(useUi.getState().selected)]);
  const [survey, setSurvey] = useState<ClassifySurvey | null>(null);
  const [classes, setClasses] = useState<Offered[]>([]);
  const [choices, setChoices] = useState<Record<string, Choice>>({});
  const [result, setResult] = useState<Result | null>(null);
  const [busy, setBusy] = useState(false);
  // Each classed element moved to its IFC class's layer (decision 1400): off by default, the user's layers may be by storey or trade.
  const [layers, setLayers] = useState(false);
  const error = useSession((s) => s.error);

  useEffect(() => {
    if (!ids.length) return;
    void query<ClassifySurvey>('studio.classify', { ids }).then((s) => { if (s) { setSurvey(s); setChoices(initialChoices(s)); } });
    void query<Offered[]>('studio.classes').then((c) => c && setClasses(c));
  }, [ids]);

  const set = (id: string, patch: Partial<Choice>) => setChoices((c) => ({ ...c, [id]: { ...c[id], ...patch } }));
  const request = survey ? bimifyRequest(survey, choices) : null;
  const apply = async () => {
    if (!request) return;
    setBusy(true);
    const r = await execute('studio.bimify', layers ? { ...request, layers: true } : request) as Result | null;
    setBusy(false);
    if (r) setResult(r);
  };
  const options = (item: ClassifyItem, current: string) => {
    const own = classOptions(item, classes);
    return own.some((c) => c.class === current) ? own : [...own, { class: current, label: shortClass(current) }];
  };

  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide" role="dialog" aria-label="Classify and convert" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Classify and convert</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          {!ids.length ? <p className="muted">Select the solids or imported elements to classify.</p>
            : result ? (
              <>
                <p><span className="eyebrow">Classified</span> {result.classified}</p>
                <p><span className="eyebrow">Made native</span> {result.converted.length}</p>
                {result.layers && <p><span className="eyebrow">Moved to their layers</span> {result.layers.moved}</p>}
                {result.kept.length > 0 && <>
                  <p className="eyebrow">Kept as classified solids</p>
                  <ul className="small">{result.kept.map((k) => <li key={k.id}><b>{k.name}</b>: {k.why}</li>)}</ul>
                </>}
              </>
            ) : !survey ? <p className="muted">Reading their shapes…</p>
            : survey.items.length === 0 ? <p className="muted">Nothing to classify: select Studio solids or imported elements.</p>
            : (
              <>
                <p className="muted small">Each solid is read by its shape. Check the classes, then Classify. Walls, slabs, roofs, columns and beams are made native, and doors and windows become real ones in the wall they stand in; the other classes are given to the solids.</p>
                {survey.items.some((i) => i.kind === 'group' || i.kind === 'component') && <p className="muted small">A group or a component is classed as one element: its members are its body.</p>}
                {Object.keys(survey.skipped).length > 0 && <p className="muted small">Native elements and voids are left out.</p>}
                <table className="cde-members">
                  <thead><tr><th /><th>Element</th><th>Shape</th><th>Class</th><th>Confidence</th><th>Native</th></tr></thead>
                  <tbody>
                    {survey.items.map((item) => {
                      const c = choices[item.id];
                      if (!c) return null;
                      const nativeOk = canBeNative(item, c.cls, survey.native);
                      return (
                        <tr key={item.id}>
                          <td><input type="checkbox" checked={c.on} onChange={(e) => set(item.id, { on: e.target.checked })} aria-label="Include" /></td>
                          <td>{item.name}</td>
                          <td>
                            {item.classed ? 'Classed already' : shapeLabel(item)}
                            {item.members != null && <span className="muted"> · {item.members}</span>}
                            {item.thickness != null && !item.classed && <span className="muted"> · {formatLength(item.thickness)}</span>}
                          </td>
                          <td>
                            <select className="cell" value={c.cls} onChange={(e) => set(item.id, { cls: e.target.value, on: true, native: canBeNative(item, e.target.value, survey.native) })}>
                              {options(item, c.cls).map((o) => <option key={o.class} value={o.class}>{o.label}</option>)}
                            </select>
                          </td>
                          <td>{Math.round(item.confidence * 100)} %</td>
                          <td title={item.why ?? undefined}>
                            <input type="checkbox" disabled={!nativeOk || !c.on} checked={nativeOk && c.native && c.on} onChange={(e) => set(item.id, { native: e.target.checked })} aria-label="Make native" />
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
                <label className="row small" data-testid="bimify-layers">
                  <input type="checkbox" checked={layers} onChange={(e) => setLayers(e.target.checked)} />
                  <span>Put them on layers named by their IFC class</span>
                  <button type="button" className="link" onClick={() => useUi.setState({ dialog: 'classLayers' })}>Layers by IFC class…</button>
                </label>
              </>
            )}
        </div>
        <DialogFooter>
          {error && !result && <p className="error-text" role="alert">{error}</p>}
          <span className="grow" />
          {result
            ? <button type="button" className="btn primary" onClick={close}>Done</button>
            : <>
              <button type="button" className="btn" onClick={close}>Cancel</button>
              <button type="button" className="btn primary" disabled={!request || busy} onClick={() => void apply()}>Classify</button>
            </>}
        </DialogFooter>
      </div>
    </div>
  );
}
