/**
 * File → Export IFC, Fragments or BOS… (docs/fragments.md, Exchange; docs/bos.md): the model itself, IFC, That Open's Fragments or BIM Open Schema,
 * chosen as an import is (SurveyChoice: the project's elements by discipline and kind, its storeys), at the end of
 * a phase, everything or only what the 3D view shows. IFC in IFC4 or IFC4X3, its parts grouped under their element
 * or one body each, its bodies as faceted B-reps (exact) or face sets (a much smaller file), simplified on request
 * within a tolerance where a body is meshed (Simplifier in the engine); Fragments from the project base point, the
 * internal origin or the survey point. A type's properties may go on each occurrence too (issue #30). On the desktop, an IFC can take Bonsai's drawing styles beside it (a stylesheet and its hatch patterns, decision 495). SDNF 3.0 (docs/sdnf.md, decision 463) where the product has the steel module: the columns, beams
 * and steel members of the storeys and kinds chosen, their connections' plates, the grids, for steel detailing programs.
 * STEP (AP214, docs/plan-studio-freeform.md §9): the bodies as solids for CAD programs, on their exact surfaces where Lapin knows them
 * (Studio's); an IFC may write those exactly too (IfcAdvancedBrep, off by default). By property (decision 1573): only the boards whose
 * fields hold the conditions, one file per value of the fields chosen (a folder on the desktop, a zip in a browser), each board a part
 * of its own, laid flat on request (stepByProperty.ts).
 * With the section box on, only what is inside it (report #222, decision 1059): the elements any of whose body is in the box,
 * whole and as they are (their type, layers, axis, quantities and GlobalId kept); File → Export 3D cuts at the box instead.
 * An IFC may carry an IfcOwnerHistory (forum topic 387, issue 138, off by default): the project's setting, kept on it when the export runs.
 * The IFC options are one object and one set of fields shared with Export selected objects (IfcExportOptions.tsx, issue #197).
 * The storeys list every storey, an empty one unticked; a storey unticked is not in the IFC at all (issue #196, decision 1610).
 */

import { backdropClose } from '../../shell/Dialog';
import { useEffect, useMemo, useState } from 'react';
import { Plus, Trash2, X } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { engine, useSession } from '../../engine/session';
import { LONG_TIMEOUT_MS } from '../../engine/client';
import { exportFile, isDesktop, projectTitle, saveFile } from '../../engine/files';
import { hasModule } from '../../platform/brand';
import { choiceOf, type ExchangeFormat, type Survey } from '../../engine/ifcImport';
import { useLooks } from '../../platform/looks';
import { useSectionBox } from '../../viewport/sectionBox';
import { nothingChosen, SurveyChoice } from './SurveyChoice';
import { ORIGINS, usePhaseList } from './format';
import { IfcOptionFields, commitIfcOptions, ifcOptionArgs, ifcOptionsValid, startingIfcOptions } from './IfcExportOptions';
import { BOARD_FIELDS, GROUP_FIELDS, STEP_OPS, blankStepChoice, severalFiles, stepArgs, type StepChoice } from './stepByProperty';
import { OP_LABELS, type UOp } from '../../shell/conditionGroup';
import { pickFolder } from './cde/cde';
import { t as tr } from '../../i18n';


export function ExchangeExportDialog() {
  const path = useSession((s) => s.doc?.path ?? null);
  const view3dId = useUi((s) => s.view3dId);
  const [format, setFormat] = useState<ExchangeFormat | 'sdnf' | 'step'>('ifc');
  const [survey, setSurvey] = useState<Survey | null>(null);
  const [offKinds, setOffKinds] = useState<Set<string>>(new Set());
  const [offStoreys, setOffStoreys] = useState<Set<string>>(new Set());
  const phases = usePhaseList();
  const [phase, setPhase] = useState('');
  // What the 3D view does not draw (the storeys it does not show, what is hidden for now), by the looks.
  const [hidden] = useState(() => Object.entries(useLooks.getState().looks).filter(([, l]) => l.hidden).map(([id]) => id));
  const [onlyShown, setOnlyShown] = useState(false);
  // The section box as it is now: only the elements inside it, when ticked (off: the export is as it was).
  const [box] = useState(() => useSectionBox.getState().box);
  const [inBox, setInBox] = useState(false);
  const [origin, setOrigin] = useState('base');
  // The openings also as solid voids for clash tools (decision 289): off, the export is as it always was.
  const [voids, setVoids] = useState(false);
  // The IFC options (shared with Export selected objects, issue #197): the last used in this session, owner history the project's.
  const [ifc, setIfc] = useState(startingIfcOptions);
  // STEP by property (decision 1573): nothing chosen, the export as before.
  const [stepChoice, setStepChoice] = useState<StepChoice>(blankStepChoice);
  const setStep = (patch: Partial<StepChoice>) => setStepChoice((c) => ({ ...c, ...patch }));
  const [busy, setBusy] = useState(false);
  const close = () => useUi.setState({ dialog: null });
  useEffect(() => {
    let live = true;
    void engine.call<Survey>('project.exportSurvey', {}).then((s) => {
      if (!live) return;
      setSurvey(s);
      // What is left out unless chosen (entourage) starts unticked.
      setOffKinds(new Set(s.groups.flatMap((g) => g.kinds.filter((k) => k.off).map((k) => k.key))));
      // So do the storeys with no element (issue #196): unticked, they are not written.
      setOffStoreys(new Set(s.storeys.filter((st) => st.off).map((st) => st.id)));
    }).catch(() => { if (live) setSurvey(null); });
    return () => { live = false; };
  }, []);
  const choice = useMemo(() => (survey ? choiceOf(survey, offKinds, offStoreys) : { kinds: null, storeys: null }), [survey, offKinds, offStoreys]);
  const valid = format !== 'ifc' || ifcOptionsValid(ifc);
  const run = async () => {
    setBusy(true);
    const common = {
      ...(choice.kinds ? { kinds: choice.kinds } : {}), ...(choice.storeys ? { storeys: choice.storeys } : {}),
      ...(phase ? { phase } : {}), ...(onlyShown ? { hidden } : {}), ...(voids ? { voids: true } : {}),
      ...(inBox && box ? { sectionBox: box } : {}),
    };
    // The kinds ticked decide; all of them ticked takes the entourage too (the engine leaves it out when not told).
    if (format === 'sdnf') {
      // The steel module's query (docs/sdnf.md): an ASCII file, saved where the user says.
      try {
        const r = await engine.call<{ data: string }>('doc.query', { name: 'steel.sdnfExport', args: { ...(choice.kinds ? { kinds: choice.kinds } : {}), ...(choice.storeys ? { storeys: choice.storeys } : {}), ...(onlyShown ? { hidden } : {}) } }, { timeoutMs: LONG_TIMEOUT_MS });
        const saved = await saveFile(Uint8Array.from(atob(r.data), (c) => c.charCodeAt(0)), `${projectTitle(path)}.sdnf`, 'text/plain');
        if (saved) notify(`Exported ${saved}.`);
      } catch (e) {
        notify(e instanceof Error ? e.message : String(e));
      }
    } else if (format === 'ifc') {
      await commitIfcOptions(ifc);
      await exportFile('project.exportIfc', { ...common, ...ifcOptionArgs(ifc), entourage: true }, `${projectTitle(path)}.ifc`, 'ifc');
    } else if (format === 'step') {
      const { phase: _phase, voids: _voids, ...chosen } = common as Record<string, unknown>;
      const byProperty = stepArgs(stepChoice);
      if (!severalFiles(stepChoice)) await exportFile('project.exportStep', { ...chosen, ...byProperty, entourage: true }, `${projectTitle(path)}.step`, 'step');
      else if (isDesktop()) {
        // One file per group: into a folder chosen, each by its name (as Publish does).
        const folder = await pickFolder(null);
        if (folder) {
          try {
            const r = await engine.call<{ written: string[] }>('project.exportStep', { ...chosen, ...byProperty, entourage: true, folder }, { timeoutMs: LONG_TIMEOUT_MS });
            notify(`Exported ${r.written.length} files into ${folder.split(/[\\/]/).pop()}.`);
          } catch (e) { notify(e instanceof Error ? e.message : String(e)); }
        }
      } else await exportFile('project.exportStep', { ...chosen, ...byProperty, entourage: true, zip: true }, `${projectTitle(path)}.zip`, 'zip');
    }
    else await exportFile('project.exportMesh', { ...common, format, origin, ...(onlyShown ? { viewId: view3dId ?? '3d' } : {}) }, `${projectTitle(path)}.${format}`, format);
    setBusy(false);
    close();
  };
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog import-ifc" role="dialog" aria-label="Export IFC, Fragments or BOS" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head">
          <span className="panel-title">Export IFC, Fragments or BOS</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body exchange-options">
          <div className="row">
            <label className="check-line"><input type="radio" name="exchange-format" checked={format === 'ifc'} onChange={() => setFormat('ifc')} /> <strong>IFC</strong> <span className="muted small">the model for every BIM program</span></label>
            <label className="check-line"><input type="radio" name="exchange-format" checked={format === 'frag'} onChange={() => setFormat('frag')} /> <strong>Fragments</strong> <span className="muted small">That Open's format, for BIM web viewers</span></label>
            <label className="check-line"><input type="radio" name="exchange-format" checked={format === 'bos'} onChange={() => setFormat('bos')} /> <strong>BIM Open Schema</strong> <span className="muted small">Parquet tables, for data analysis and viewers</span></label>
            <label className="check-line"><input type="radio" name="exchange-format" data-testid="export-step" checked={format === 'step'} onChange={() => setFormat('step')} /> <strong>STEP</strong> <span className="muted small">solids for CAD programs, on their exact surfaces where known</span></label>
            {hasModule('steel') && <label className="check-line"><input type="radio" name="exchange-format" data-testid="export-sdnf" checked={format === 'sdnf'} onChange={() => setFormat('sdnf')} /> <strong>SDNF</strong> <span className="muted small">columns, beams, steel members and plates, for steel detailing programs</span></label>}
          </div>
        </div>
        <div className="dialog-body split">
          {survey ? <SurveyChoice survey={survey} whatLabel="What to export" offKinds={offKinds} setOffKinds={setOffKinds} offStoreys={offStoreys} setOffStoreys={setOffStoreys} />
            : <p className="muted">Reading the project…</p>}
        </div>
        <div className="dialog-body exchange-options">
          <dl className="fields">
            {phases.length > 0 && format !== 'sdnf' && format !== 'step' && (
              <>
                <dt title="The elements that stand at the end of this phase">Phase</dt>
                <dd><select value={phase} onChange={(e) => setPhase(e.target.value)}><option value="">every phase</option>{phases.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}</select></dd>
              </>
            )}
            {hidden.length > 0 && (
              <>
                <dt title="What the 3D view does not draw now (the storeys it does not show, what is hidden for now) left out">3D view</dt>
                <dd><label><input type="checkbox" style={{ width: 'auto', marginRight: 6 }} checked={onlyShown} onChange={(e) => setOnlyShown(e.target.checked)} /> only what it shows</label></dd>
              </>
            )}
            {box && format !== 'sdnf' && (
              <>
                <dt title="The elements any of whose body is inside the 3D view's section box, whole and as they are; the rest left out. File → Export 3D cuts the model at the box instead">Section box</dt>
                <dd><label><input type="checkbox" data-testid="export-in-box" style={{ width: 'auto', marginRight: 6 }} checked={inBox} onChange={(e) => setInBox(e.target.checked)} /> only what is inside the section box</label></dd>
              </>
            )}
            {format !== 'sdnf' && format !== 'step' && (
              <>
                <dt title="Each opening in a wall, floor or roof also as a solid of its own (IfcBuildingElementProxy PROVISIONFORVOID with Pset_ProvisionForVoid), for clash tools; the kinds and offset of Manage → Openings vs MEP">Opening voids</dt>
                <dd><label><input type="checkbox" data-testid="export-voids" style={{ width: 'auto', marginRight: 6 }} checked={voids} onChange={(e) => setVoids(e.target.checked)} /> as solids, for clash tools</label></dd>
              </>
            )}
            {format === 'step' && (
              <>
                <dt title={tr('Each board (a body of a placed part, the part list\'s rows) a part of its own in the file, instead of each element one part with all its bodies')}>Boards</dt>
                <dd><label><input type="checkbox" data-testid="step-boards" style={{ width: 'auto', marginRight: 6 }} checked={stepChoice.boards || stepChoice.flat} disabled={stepChoice.flat} onChange={(e) => setStep({ boards: e.target.checked })} /> each board a part of its own</label></dd>
                <dt title={tr('Where the boards stand in the file: as in the model (on their exact surfaces), or each laid flat with its grain along X and its thickness up, side by side, as a nesting program wants them')}>Placed</dt>
                <dd><select data-testid="step-layout" value={stepChoice.flat ? 'flat' : 'model'} onChange={(e) => setStep({ flat: e.target.value === 'flat' })}>
                  <option value="model">as in the model</option>
                  <option value="flat">laid flat, side by side</option>
                </select></dd>
                <dt title={tr('Only the boards whose fields hold every condition: a board\'s material, thickness, length and width (mm), part type, grain, part, board or assembly, or any field of its element (a parameter, Pset_….Name)')}>Only</dt>
                <dd data-testid="step-where">
                  {stepChoice.where.map((c, i) => {
                    const known = BOARD_FIELDS.some((f) => f.value === c.field);
                    const change = (patch: Partial<typeof c>) => setStep({ where: stepChoice.where.map((x, j) => (j === i ? { ...x, ...patch } : x)) });
                    return (
                      <div className="row" key={i} data-testid="step-condition" style={{ flexWrap: 'nowrap', gap: 4 }}>
                        <select aria-label={tr('Field')} style={{ width: 'auto' }} value={known ? c.field : ''} onChange={(e) => change({ field: e.target.value })}>
                          {BOARD_FIELDS.map((f) => <option key={f.value} value={f.value}>{f.label}</option>)}
                          <option value="">{tr('Another field…')}</option>
                        </select>
                        {!known && <input aria-label={tr('Field')} placeholder="Pset_….Name" style={{ width: 110 }} value={c.field} data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => change({ field: e.target.value })} />}
                        <select aria-label={tr('Operator')} style={{ width: 'auto' }} value={c.op} onChange={(e) => change({ op: e.target.value as UOp })}>
                          {STEP_OPS.map((o) => <option key={o} value={o}>{OP_LABELS[o]}</option>)}
                        </select>
                        {c.op !== 'exists' && c.op !== 'missing' && <input aria-label={tr('Value')} style={{ width: 90 }} value={c.value} data-no-i18n placeholder={c.op === 'between' ? '300, 900' : c.op === 'one of' ? 'Oak, MDF' : ''} onKeyDown={(e) => e.stopPropagation()} onChange={(e) => change({ value: e.target.value })} />}
                        <button type="button" className="icon mini" title={tr('Remove the rule')} aria-label={tr('Remove the rule')} onClick={() => setStep({ where: stepChoice.where.filter((_, j) => j !== i) })}><Trash2 size={12} /></button>
                      </div>
                    );
                  })}
                  <button type="button" className="btn small" data-testid="step-add-condition" onClick={() => setStep({ where: [...stepChoice.where, { field: 'Thickness', op: '=', value: '' }] })}><Plus size={12} /> Add a condition</button>
                </dd>
                <dt title={tr('A file for each value of these fields (Oak 18, MDF 8…), named after them: into a folder on the desktop, one zip in a browser')}>One file per</dt>
                <dd data-testid="step-group">
                  {GROUP_FIELDS.map((g) => (
                    <label key={g} style={{ marginRight: 10 }}><input type="checkbox" style={{ width: 'auto', marginRight: 4 }} checked={stepChoice.groupBy.includes(g)}
                      onChange={(e) => setStep({ groupBy: e.target.checked ? [...stepChoice.groupBy, g] : stepChoice.groupBy.filter((x) => x !== g) })} /> {g}</label>
                  ))}
                  <input aria-label={tr('Another field')} placeholder={tr('Another field')} style={{ width: 120 }} value={stepChoice.otherGroup} data-no-i18n onKeyDown={(e) => e.stopPropagation()} onChange={(e) => setStep({ otherGroup: e.target.value })} />
                </dd>
              </>
            )}
            {format === 'sdnf' || format === 'step' ? null : format === 'ifc' ? (
              <IfcOptionFields value={ifc} onChange={setIfc} />
            ) : (
              <>
                <dt>Origin</dt>
                <dd><select value={origin} onChange={(e) => setOrigin(e.target.value)}>{ORIGINS.map(([k, l]) => <option key={k} value={k}>{l}</option>)}</select></dd>
              </>
            )}
          </dl>
        </div>
        <footer className="dialog-foot">
          <span className="grow" />
          <button type="button" className="btn" onClick={close}>Cancel</button>
          <button type="button" className="btn primary" disabled={busy || !valid || !survey || nothingChosen(survey, offKinds, offStoreys)} onClick={() => void run()}>{busy ? 'Exporting…' : 'Export'}</button>
        </footer>
      </div>
    </div>
  );
}
