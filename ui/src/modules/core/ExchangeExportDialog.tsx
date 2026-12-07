/**
 * File → Export IFC, Fragments or BOS… (docs/fragments.md, Exchange; docs/bos.md): the model itself, IFC, That Open's Fragments or BIM Open Schema,
 * chosen as an import is (SurveyChoice: the project's elements by discipline and kind, its storeys), at the end of
 * a phase, everything or only what the 3D view shows. IFC in IFC4 or IFC4X3, its parts grouped under their element
 * or one body each, its bodies as faceted B-reps (exact) or face sets (a much smaller file), simplified on request
 * within a tolerance where a body is meshed (Simplifier in the engine); Fragments from the project base point, the
 * internal origin or the survey point. A type's properties may go on each occurrence too (issue #30). On the desktop, an IFC can take Bonsai's drawing styles beside it (a stylesheet and its hatch patterns, decision 495). SDNF 3.0 (docs/sdnf.md, decision 463) where the product has the steel module: the columns, beams
 * and steel members of the storeys and kinds chosen, their connections' plates, the grids, for steel detailing programs.
 * STEP (AP214, docs/plan-studio-freeform.md §9): the bodies as solids for CAD programs, on their exact surfaces where Lapin knows them
 * (Studio's); an IFC may write those exactly too (IfcAdvancedBrep, off by default). By property (decision 1570): only the boards whose
 * fields hold the conditions, one file per value of the fields chosen (a folder on the desktop, a zip in a browser), each board a part
 * of its own, laid flat on request (stepByProperty.ts).
 * With the section box on, only what is inside it (report #222, decision 1059): the elements any of whose body is in the box,
 * whole and as they are (their type, layers, axis, quantities and GlobalId kept); File → Export 3D cuts at the box instead.
 * An IFC may carry an IfcOwnerHistory (forum topic 387, issue 138, off by default): the project's setting, kept on it when the export runs.
 */

import { backdropClose } from '../../shell/Dialog';
import { parseDecimal } from '../../shell/parseDecimal';
import { useEffect, useMemo, useState } from 'react';
import { Plus, Trash2, X } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { engine, execute, useSession } from '../../engine/session';
import { LONG_TIMEOUT_MS } from '../../engine/client';
import { exportFile, isDesktop, projectTitle, saveFile } from '../../engine/files';
import { hasModule } from '../../platform/brand';
import { choiceOf, type ExchangeFormat, type Survey } from '../../engine/ifcImport';
import { useLooks } from '../../platform/looks';
import { useSectionBox } from '../../viewport/sectionBox';
import { nothingChosen, SurveyChoice } from './SurveyChoice';
import { ORIGINS, usePhaseList } from './format';
import { ownerHistoryOf, ownerHistoryRequest } from './ifcOwnerHistory';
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
  const [schema, setSchema] = useState('IFC4');
  const [detail, setDetail] = useState('group');
  const [geometry, setGeometry] = useState('brep');
  const [simplify, setSimplify] = useState(false);
  const [tolerance, setTolerance] = useState('2');
  const [origin, setOrigin] = useState('base');
  // The openings also as solid voids for clash tools (decision 289): off, the export is as it always was.
  const [voids, setVoids] = useState(false);
  // Bonsai's drawing styles beside the IFC (docs/spec-ifc.md, decision 495): a stylesheet and its hatches, on the desktop.
  const [bonsai, setBonsai] = useState(false);
  // The analytical model and the loads as an IFC Structural Analysis View (docs/plan-fem.md §8.7).
  const [structural, setStructural] = useState(false);
  // A type's properties also on each of its elements (issue #30), for programs that read only the element: off, the export is as it was.
  const [typeProps, setTypeProps] = useState(false);
  const [spaceBrep, setSpaceBrep] = useState(false);
  const [roofSlopes, setRoofSlopes] = useState(false);
  const [floorBody, setFloorBody] = useState(false);
  // Issue #188: the plain body out to the outer faces of the floor's edge beams.
  const [floorEdgeBeams, setFloorEdgeBeams] = useState(false);
  // Pset_…Common.LoadBearing also where only the rule says it (docs/plan-structural-usage.md): off, written where the Structural tick or a Pset value says it.
  const [derivedLoadBearing, setDerivedLoadBearing] = useState(false);
  // Studio solids known exactly as IfcAdvancedBrep (docs/plan-studio-freeform.md §9): off, every body is written as its facets, as before.
  const [advancedBrep, setAdvancedBrep] = useState(false);
  // A mirrored door or window an occurrence of its own type, its hand in its OperationType (issue #141): off, a "(mirrored)" type of its own, as before.
  const [mirroredSameType, setMirroredSameType] = useState(false);
  // Lintels IfcBeam LINTEL of their own with a type and their quantities in either detail (issue #150): off, as before.
  const [lintelBeams, setLintelBeams] = useState(false);
  // An IfcOwnerHistory every rooted entity refers to (forum topic 387, issue 138): the project's setting, kept on it when the export runs.
  const [savedOwnerHistory] = useState(() => ownerHistoryOf(useSession.getState().nodes));
  const [ownerHistory, setOwnerHistory] = useState(savedOwnerHistory);
  // STEP by property (decision 1570): nothing chosen, the export as before.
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
    }).catch(() => { if (live) setSurvey(null); });
    return () => { live = false; };
  }, []);
  const choice = useMemo(() => (survey ? choiceOf(survey, offKinds, offStoreys) : { kinds: null, storeys: null }), [survey, offKinds, offStoreys]);
  const mm = parseDecimal(tolerance, { min: 0, max: 100 }) ?? NaN;
  const valid = format !== 'ifc' || !simplify || (Number.isFinite(mm) && mm > 0);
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
      const owner = ownerHistoryRequest(ownerHistory, savedOwnerHistory);
      if (owner.save) await execute('project.setIfcOwnerHistory', { on: ownerHistory });
      await exportFile('project.exportIfc', { ...common, ...owner.args, entourage: true, schema, detail, geometry, ...(simplify ? { tolerance: mm / 1000 } : {}), ...(bonsai && isDesktop() ? { bonsaiStyles: true } : {}), ...(structural ? { structural: true } : {}), ...(typeProps ? { typePropertiesOnOccurrences: true } : {}), ...(spaceBrep ? { spaceBrep: true } : {}), ...(roofSlopes ? { roofSlopes: true } : {}), ...(floorBody && detail === 'group' ? { floorBody: true, ...(floorEdgeBeams ? { floorBodyEdgeBeams: true } : {}) } : {}), ...(mirroredSameType ? { mirroredSameType: true } : {}), ...(lintelBeams ? { lintelBeams: true } : {}), ...(derivedLoadBearing ? { derivedLoadBearing: true } : {}), ...(advancedBrep ? { advancedBrep: true } : {}) }, `${projectTitle(path)}.ifc`, 'ifc');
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
          <button type="button" className="icon" onClick={close} title="Close"><X size={15} /></button>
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
                        <button type="button" className="icon mini" title={tr('Remove the rule')} onClick={() => setStep({ where: stepChoice.where.filter((_, j) => j !== i) })}><Trash2 size={12} /></button>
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
              <>
                <dt>Schema</dt>
                <dd><select value={schema} onChange={(e) => setSchema(e.target.value)}>
                  <option value="IFC4">IFC4: read everywhere</option>
                  <option value="IFC4X3">IFC4X3: terrain and infrastructure as IFC 4.3 names them</option>
                </select></dd>
                <dt title="A layered wall's layers, a window's frame and glass: parts under their element, or one body each">Parts</dt>
                <dd><select value={detail} onChange={(e) => setDetail(e.target.value)}><option value="group">grouped under their element</option><option value="simple">one body each</option></select></dd>
                <dt>Geometry</dt>
                <dd><select className="export-geometry" value={geometry} onChange={(e) => setGeometry(e.target.value)}>
                  <option value="brep">faceted B-rep: exact, a face entity per face</option>
                  <option value="faceset">face sets: the same faces, a much smaller file</option>
                </select></dd>
                {isDesktop() && (
                  <>
                    <dt title="Bonsai (BlenderBIM) draws its drawings with a CSS stylesheet: the project's materials (cut hatches, fills), pens and text written beside the IFC as name.css and name-patterns.svg, and named in the file so Bonsai's new drawings take them">Bonsai drawing styles</dt>
                    <dd><label><input type="checkbox" data-testid="export-bonsai" style={{ width: 'auto', marginRight: 6 }} checked={bonsai} onChange={(e) => setBonsai(e.target.checked)} /> a stylesheet and its hatches beside the file</label></dd>
                  </>
                )}
                <dt title="A type's property sets (Pset_WallCommon.IsExternal on the wall type) also written on each element of the type, for programs that read only the element; an element's own value wins">Type properties</dt>
                <dd><label><input type="checkbox" data-testid="export-type-properties" style={{ width: 'auto', marginRight: 6 }} checked={typeProps} onChange={(e) => setTypeProps(e.target.checked)} /> Also write type properties on each occurrence</label></dd>
                <dt title="A door or window flipped on one axis written as an occurrence of its own type, its hand said by its own OperationType and panels; unticked, it is of the type's mirror image, a type of its own named '… (mirrored)'">Mirrored doors and windows</dt>
                <dd><label><input type="checkbox" data-testid="export-mirrored-same-type" style={{ width: 'auto', marginRight: 6 }} checked={mirroredSameType} onChange={(e) => setMirroredSameType(e.target.checked)} /> Mirrored doors keep the same type (the hand only in OperationType)</label></dd>
                <dt title="Each lintel an IfcBeam LINTEL of its own under its wall, also with one body each, with its Qto_BeamBaseQuantities, and typed: by its beam type, else by a generic IfcBeamType LINTEL by its name and material">Lintels</dt>
                <dd><label><input type="checkbox" data-testid="export-lintel-beams" style={{ width: 'auto', marginRight: 6 }} checked={lintelBeams} onChange={(e) => setLintelBeams(e.target.checked)} /> Lintels as their own beams</label></dd>
                <dt title="LoadBearing in each element's Pset_…Common also where nothing says it, from the rule: a wall unless it is a partition, floors, roofs, columns, beams and footings; the elements whose Structural tick or LoadBearing property says it are written so either way">Load-bearing</dt>
                <dd><label><input type="checkbox" data-testid="export-derived-load-bearing" style={{ width: 'auto', marginRight: 6 }} checked={derivedLoadBearing} onChange={(e) => setDerivedLoadBearing(e.target.checked)} /> Write derived LoadBearing</label></dd>
                <dt title="The analytical model (bearing walls, floors, columns and beams as structural members) with the load cases, the loads and the combinations, as an IFC Structural Analysis View">Structural analysis</dt>
                <dd><label><input type="checkbox" data-testid="export-structural" style={{ width: 'auto', marginRight: 6 }} checked={structural} onChange={(e) => setStructural(e.target.checked)} /> Structural analysis view (analytical model and loads)</label></dd>
                <dt title="Export IfcSpace geometry as faceted B-rep (or face set) instead of SweptSolid extrusions, for IFC readers such as CYPECAD MEP that fail on extruded space profiles">Spaces</dt>
                <dd><label><input type="checkbox" data-testid="export-space-brep" style={{ width: 'auto', marginRight: 6 }} checked={spaceBrep} onChange={(e) => setSpaceBrep(e.target.checked)} /> export as faceted B-rep (instead of SweptSolid)</label></dd>
                <dt title="A sloped roof's covering (its deck, its layers) written as one IfcSlab ROOF per slope under the IfcRoof, for IFC readers such as CYPECAD MEP that fit one plane to each slab; timber, gutters and downpipes as before">Roofs</dt>
                <dd><label><input type="checkbox" data-testid="export-roof-slopes" style={{ width: 'auto', marginRight: 6 }} checked={roofSlopes} onChange={(e) => setRoofSlopes(e.target.checked)} /> one slab per slope</label></dd>
                {detail === 'group' && (
                  <>
                    <dt title="A floor made of parts (beam and block, timber, CLT) also gets a plain body of its own, its outline extruded by its depth, beside its parts, for IFC readers such as CYPECAD MEP that skip a floor with no body of its own">Floors of parts</dt>
                    <dd><label><input type="checkbox" data-testid="export-floor-body" style={{ width: 'auto', marginRight: 6 }} checked={floorBody} onChange={(e) => setFloorBody(e.target.checked)} /> also a plain body: the outline extruded by the floor's depth</label></dd>
                    {floorBody && (
                      <>
                        <dt title="The plain body reaches the outer faces of the beams along the floor's edges (edge beams round a beam-and-block floor), for IFC readers such as CYPECAD MEP that take the floor by its plain body only. The body then overlaps those beams in the file; the floor's parts, the beams and all quantities stay as they are">Edge beams</dt>
                        <dd><label><input type="checkbox" data-testid="export-floor-edge-beams" style={{ width: 'auto', marginRight: 6 }} checked={floorEdgeBeams} onChange={(e) => setFloorEdgeBeams(e.target.checked)} /> the plain body covers the floor's edge beams (it overlaps them)</label></dd>
                      </>
                    )}
                  </>
                )}
                <dt title="One IfcOwnerHistory that every object, type, relationship and property set refers to: the owning user from the project information (author, designer), the application Lapin and its version, the export's time. IFC4 leaves it optional; some programs (CYPECAD MEP) stop on a file without it. Kept with the project">Owner history</dt>
                <dd><label><input type="checkbox" data-testid="export-owner-history" style={{ width: 'auto', marginRight: 6 }} checked={ownerHistory} onChange={(e) => setOwnerHistory(e.target.checked)} /> write IfcOwnerHistory (Lapin and its version)</label></dd>
                <dt title="Studio solids Lapin knows exactly (primitives, extrusions of lines and arcs, revolutions, smooth lofts, closed SubDs) written as IfcAdvancedBrep on planes, cylinders, cones, spheres, tori and B-spline surfaces instead of facets; the rest as before">Exact surfaces</dt>
                <dd><label><input type="checkbox" data-testid="export-advanced-brep" style={{ width: 'auto', marginRight: 6 }} checked={advancedBrep} onChange={(e) => setAdvancedBrep(e.target.checked)} /> Studio solids as advanced B-rep on their exact surfaces</label></dd>
                <dt>Simplify</dt>
                <dd><label><input type="checkbox" className="export-simplify" style={{ width: 'auto', marginRight: 6 }} checked={simplify} onChange={(e) => setSimplify(e.target.checked)} /> fewer triangles where a body is meshed, never further from it than the tolerance</label></dd>
                {simplify && (
                  <>
                    <dt>Tolerance (mm)</dt>
                    <dd><input className="export-tolerance" inputMode="decimal" value={tolerance} onChange={(e) => setTolerance(e.target.value)} /></dd>
                  </>
                )}
              </>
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
