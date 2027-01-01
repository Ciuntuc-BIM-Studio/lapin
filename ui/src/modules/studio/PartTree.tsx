/**
 * The Parts editor's browser (docs/plan-parts-editor.md §4, docs/plan-studio-parametric.md §3.2): the tools, the origin's three planes
 * (shown in 3D on hover or click), the bodies in order with the sketch each is drawn from nested under it, the steps and the
 * elements, as the engine lists them (`studio.partTree`), asked again after each change of the model.
 */

import { useEffect, useState } from 'react';
import * as THREE from 'three';
import { AppWindow, ArrowDown, ArrowUp, Box, CircleCheckBig, Eye, EyeOff, Pencil, PenTool, PencilRuler, Spline, X } from 'lucide-react';
import { create } from 'zustand';
import type { Overlay3DProps } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { modelBounds } from '../../viewport/sectionBox';
import { useCameraWhile } from '../../viewport/camera';
import { useScope } from '../../platform/scope';
import type { NodeDto } from '../../engine/protocol';
import { editedPartId, editPart, finishPart } from './editMode';
import { editPartInWindow, isPartWindow, partTypeOf } from './parts/partWindow';
import { bodyId, bodyKeyOf, selectedBodyKey } from './bodyPick';
import { usePartTree } from './partTreeStore';
import { PartMembersSection } from './PartMembersSection';
import { PartPlanesSection } from './PartPlanesSection';
import { PartViewsSection } from './PartViewsSection';
import { editSketch } from './sketch';
import { ConstrainPartButton, LocalSketchActions, SketchOffset } from './PartSketchTree';
import { EditBodyForm } from './PartBodyForm';
import { EditPanelForm } from './PanelBodyForm';
import type { PanelInfo } from './panels';
import { FreeBodyForm } from './PartFreeForm';
import { EditRoundForm } from './PartRoundForm';
import { isRoundBody } from './roundBodyModel';
import { enterPartCage } from './subdStore';
import { PartSteps } from './PartSteps';
import { enterPartSketch } from './PartSketchEdit';
import { chipOf, type SketchStatus } from '../../viewport/cad/constraints';
import { statusOf } from './partSketchModel';
import { refreshSketch, useSketch } from '../../viewport/cad/sketchStore';
import { PLANE_LABELS, planeCorners, sketchRows, type PartPlane, type PartTree, type SketchRow } from './partTreeModel';
import { browserOf, isFreeBody, partOriginZ, sketchAfterConstrain, type BodyEntry } from './partsEditorModel';

/** The origin plane shown in 3D: the one the pointer is over, else the one clicked. */
export const usePartPlane = create<{ hover: PartPlane | null; pinned: PartPlane | null }>(() => ({ hover: null, pinned: null }));

export { usePartTree } from './partTreeStore';

/** A sketch's constraints and how free it is, beside it in the tree; read again as the model changes. */
function SketchState({ viewId }: { viewId: string }) {
  const version = useSession((s) => s.version);
  const sketch = useSketch((s) => s.views[viewId]);
  useEffect(() => { void refreshSketch(viewId); }, [viewId, version]);
  if (!sketch?.constraints.length) return null;
  const n = sketch.constraints.length, chip = chipOf(sketch.status);
  return <span className={`muted small sketch-state ${chip.tone}`} data-testid="part-sketch-state">{n === 1 ? '1 constraint' : `${n} constraints`} · {chip.text}</span>;
}

function openSketch(tree: PartTree, row: SketchRow): void {
  if (row.opens === 'sketch') void enterPartSketch(tree.id, row.id);
  else if (row.opens === 'view') {
    // The sketch lives on its view, where the part's own isolation would hold its shapes out of reach: the edit mode ends, as the sketch opens.
    void finishPart().then(() => editSketch(tree.id));
  } else if (row.opens === 'body') {
    // A body of formula corners: the part's own sketch is made of them first (Constrain part), then the one that was clicked is entered.
    void execute('studio.constrainPart', { id: tree.id }).then(async () => {
      const e = useSession.getState().error;
      if (e) { notify(e); return; }
      const fresh = await query<PartTree>('studio.partTree', { id: tree.id });
      const own = sketchAfterConstrain(tree.sketches, row.id, fresh?.sketches ?? []);
      if (own) await enterPartSketch(tree.id, own.id); else notify('That body has no sketch to open.');
    });
  } else notify('That sketch is not in the model any more: redraw it to rebuild the solid.');
}

/** A sketch's row: its name opens it, how free it is, its plane and offset, its name and removal. */
function SketchItem({ tree, row, nested }: { tree: PartTree; row: SketchRow; nested?: boolean }) {
  const sketch = tree.sketches.find((x) => x.id === row.id)!;
  return (
    <li className={`${row.missing ? 'off ' : ''}${nested ? 'nested' : ''}`}>
      <button type="button" className="link" data-part-sketch={row.id} onClick={() => openSketch(tree, row)}><PenTool size={12} /><span data-no-i18n>{row.label}</span></button>
      <span className="muted small" data-no-i18n>{row.plane}</span>
      {row.viewId && !row.missing && <SketchState viewId={row.viewId} />}
      {row.local && <span className="muted small" data-testid="part-sketch-dof">{(sketch.stored?.shapes ?? sketch.shapes ?? []).length ? chipOf(statusOf(sketch) as SketchStatus).text : 'Empty'}</span>}
      {row.local && <><span className="grow" /><LocalSketchActions partId={tree.id} sketch={sketch} /><SketchOffset partId={tree.id} sketch={sketch} /></>}
    </li>
  );
}

/** A body's row: its operation, how it joins, the way up and down and out, the form to change it; its sketch nested under it. */
function BodyItem({ tree, entry, index, count, sketches }: { tree: PartTree; entry: BodyEntry; index: number; count: number; sketches: SketchRow[] }) {
  const [editing, setEditing] = useState(false);
  const name = entry.body?.name ?? entry.step.label;
  const sketch = entry.sketch ? sketches.find((r) => r.id === entry.sketch!.id) : undefined;
  const send = async (command: string, args: Record<string, unknown>) => { await execute(command, args); const e = useSession.getState().error; if (e) notify(e); };
  const mode = entry.body?.mode && entry.body.mode !== 'new' ? entry.body.mode : null;
  const free = isFreeBody(entry.body);
  // The body picked in 3D (a click on it, in-app idea #327) or by its row: lit in the view and marked here.
  const key = bodyKeyOf(entry.body?.mode, name);
  const picked = useUi((s) => selectedBodyKey(s.selected, tree.id) === key);
  const pick = () => useUi.setState({ selected: picked ? [tree.id] : [bodyId(tree.id, key)], selection: tree.id });
  return (
    <>
      <li className={`${entry.step.suppressed ? 'off' : ''}${picked ? ' on' : ''}`.trim()} data-part-step={entry.step.index} data-part-body={name}>
        {free ? <Spline size={12} /> : <Box size={12} />}
        <button type="button" className="link" data-part-body-pick={name} aria-pressed={picked} title="Select the body: it lights up in the 3D view, where a click on a body does the same" onClick={pick}><span data-no-i18n>{entry.step.label}</span></button>
        {free ? <span className="badge small">Free form</span> : entry.body?.op && entry.body.op !== 'extrude' && <span className="badge small">{OP_LABEL[entry.body.op]}</span>}
        {mode && <span className={`badge small${mode === 'cutter' ? ' cutter' : ''}`} data-part-body-mode={mode}>{mode === 'join' ? 'Join' : mode === 'cutter' ? 'Cutter' : mode === 'driving' ? 'Driving body' : 'Cut'}</span>}
        {entry.step.when != null && <span className="muted small">made when <span data-no-i18n>{entry.step.when}</span></span>}
        <span className="grow" />
        <button type="button" className={`icon mini${editing ? ' on' : ''}`} data-part-body-edit={name} title="Change the body: its operation, depth, material" aria-label="Change the body: its operation, depth, material" onClick={() => setEditing((e) => !e)}><Pencil size={11} /></button>
        <button type="button" className="icon mini" title="Earlier" aria-label="Earlier" disabled={index === 0} onClick={() => void send('studio.movePartBody', { partId: tree.id, name, to: index - 1 })}><ArrowUp size={11} /></button>
        <button type="button" className="icon mini" title="Later" aria-label="Later" disabled={index >= count - 1} onClick={() => void send('studio.movePartBody', { partId: tree.id, name, to: index + 1 })}><ArrowDown size={11} /></button>
        <button type="button" className="icon mini" data-part-body-remove={name} title="Remove the body" aria-label="Remove the body" onClick={() => void send('studio.removePartBody', { partId: tree.id, name })}><X size={11} /></button>
      </li>
      {editing && entry.body && <li className="form">{free
        ? <FreeBodyForm tree={tree} body={entry.body} name={name} onDone={() => setEditing(false)} />
        : isRoundBody(entry.body) ? <EditRoundForm tree={tree} body={entry.body} name={name} onDone={() => setEditing(false)} />
        : entry.body.op === 'panel' ? <EditPanelForm tree={tree} body={entry.body as PanelInfo} name={name} onDone={() => setEditing(false)} />
        : <EditBodyForm tree={tree} body={entry.body} sketch={entry.sketch} name={name} onDone={() => setEditing(false)} />}</li>}
      {free && <li className="nested"><button type="button" className="link" data-part-body-shape={name} title="Pull the points of the body's cage in 3D" onClick={() => void enterPartCage(tree.id, name)}><PenTool size={12} />Edit shape</button></li>}
      {sketch && <SketchItem tree={tree} row={sketch} nested />}
    </>
  );
}

const OP_LABEL: Record<string, string> = { extrude: 'Extrude', revolve: 'Revolve', sweep: 'Sweep', loft: 'Loft', panel: 'Panel', sphere: 'Sphere', torus: 'Torus' };

/** The browser: the origin planes, the bodies in order with their sketch under each, the steps, the elements. */
export function PartTreePanel() {
  const scope = useScope((s) => s.scope);
  const id = editedPartId(scope);
  const tree = usePartTree(id);
  const { hover, pinned } = usePartPlane();
  useEffect(() => { if (!id) usePartPlane.setState({ hover: null, pinned: null }); }, [id]);
  if (!id) return null;
  const sketches = tree ? sketchRows(tree) : [];
  const { bodies, loose, steps } = tree ? browserOf(tree) : { bodies: [], loose: [], steps: [] };
  return (
    <nav className="panel part-tree" aria-label="Parts editor browser" data-testid="part-tree">
      <div className="panel-head"><span className="eyebrow">Parts editor</span><span className="panel-title" data-no-i18n>{tree?.name ?? ''}</span></div>
      <div className="part-tree-body">
      {!tree && <p className="muted small">Reading the part…</p>}
      {tree && (
        <>
          <PartViewsSection />
          <div className="part-section">
            <div className="part-title">Origin</div>
            <ul className="part-list">
              {tree.planes.map((p) => (
                <li key={p} className={pinned === p ? 'on' : ''}>
                  <button type="button" className="link" data-part-plane={p} onMouseEnter={() => usePartPlane.setState({ hover: p })} onMouseLeave={() => usePartPlane.setState({ hover: null })}
                    onClick={() => usePartPlane.setState((s) => ({ pinned: s.pinned === p ? null : p }))}>
                    {pinned === p || hover === p ? <Eye size={12} /> : <EyeOff size={12} />}{PLANE_LABELS[p]}
                  </button>
                </li>
              ))}
            </ul>
          </div>
          <PartPlanesSection tree={tree} />
          <div className="part-section">
            <div className="part-title">Bodies</div>
            {!bodies.length && !loose.length && <p className="muted small">None: draw a sketch, then Extrude, Revolve, Sweep or Loft.</p>}
            <ol className="part-list" data-testid="part-bodies">
              {bodies.map((b, i) => <BodyItem key={b.step.index} tree={tree} entry={b} index={i} count={bodies.length} sketches={sketches} />)}
            </ol>
            {loose.length > 0 && (
              <>
                <div className="part-title">Sketches without a body</div>
                <ul className="part-list">{loose.map((l) => { const row = sketches.find((r) => r.id === l.id); return row ? <SketchItem key={l.id} tree={tree} row={row} /> : null; })}</ul>
              </>
            )}
            <ConstrainPartButton tree={tree} />
          </div>
          <div className="part-section">
            <div className="part-title">Steps</div>
            {!steps.length && <p className="muted small">None: the 3D tools (Fillet, Chamfer, Push/pull…) make steps of the part while it is edited.</p>}
            <PartSteps tree={tree} steps={steps} />
          </div>
          <PartMembersSection partId={id} members={tree.members ?? []} />
        </>
      )}
      </div>
    </nav>
  );
}

/** The origin plane in 3D: a translucent square through the part's origin, as large as the part, projected by the view's camera. */
export function PartPlane3D({ camera, canvas }: Overlay3DProps) {
  const scope = useScope((s) => s.scope);
  const { hover, pinned } = usePartPlane();
  const id = editedPartId(scope);
  const node = useSession((s) => (id ? s.nodes.get(id) : undefined));
  const plane = hover ?? pinned;
  // Drawn again as the camera moves only while it shows something (forum topic 391, decision 4250: idle, each overlay was drawn
  // again on every moving frame, garbage the collector paused panning for).
  useCameraWhile(!!id && !!node && !!plane);
  const cam = camera.current, r = canvas.current?.getBoundingClientRect();
  if (!id || !node || !plane || !cam || !r) return null;
  const st = useSession.getState();
  const item = st.render.get(id);
  const box = item ? modelBounds([item], 0, 0, st.meshes) : null;
  const at = Array.isArray(node.props.at) ? (node.props.at as number[]) : null;
  const centre = box ? [(box.min[0] + box.max[0]) / 2, (box.min[1] + box.max[1]) / 2, (box.min[2] + box.max[2]) / 2] : [0, 0, 0];
  const elevation = Number(node.storeyId ? st.nodes.get(node.storeyId)?.props.elevation ?? 0 : 0) || 0;
  const origin = at ? [at[0] ?? 0, at[1] ?? 0, partOriginZ(at, node.props.z, elevation, box?.min[2] ?? null)] : centre;
  const half = box ? Math.max(box.max[0] - box.min[0], box.max[1] - box.min[1], box.max[2] - box.min[2]) / 2 + 0.2 : 1;
  const turn = ((Number(node.props.rotation ?? 0) || 0) * Math.PI) / 180;
  const c = Math.cos(turn), s = Math.sin(turn);
  cam.updateMatrixWorld();
  const points = planeCorners(plane, half).map(([x, y, z]) => {
    const v = new THREE.Vector3(origin[0]! + x * c - y * s, origin[1]! + x * s + y * c, origin[2]! + z).project(cam);
    return v.z > 1 || v.z < -1 ? null : `${((v.x + 1) / 2) * r.width},${((1 - v.y) / 2) * r.height}`;
  });
  if (points.some((p) => !p)) return null;
  return (
    <svg className="grip-overlay face-sketch" data-sketch3d="part-plane" style={{ pointerEvents: 'none' }}>
      <polygon points={points.join(' ')} className="part-plane" />
    </svg>
  );
}

/**
 * Properties of a Studio solid: the ways into the Parts editor. A placed part: Edit part (the Parts editor window, decision 5298)
 * and Edit in place (today's mode in the project's view: Tab, or a double click in 3D, decision 5303). A plain solid: Edit in place.
 */
export function EditPartSection({ node }: { node: NodeDto }) {
  const editing = editedPartId(useScope((s) => s.scope)) === node.id;
  const tree = usePartTree(node.props.operation === 'part' ? node.id : null);
  return (
    <dl className="fields" data-section="edit-part">
      <dt />
      <dd>
        <ConstrainPartButton tree={tree} className="btn small constrain-part" />
        {editing
          ? <button type="button" data-field="finish-part" onClick={() => void finishPart()}><CircleCheckBig size={13} /> Finish part</button>
          : <>
            {node.props.operation === 'part' && !isPartWindow() && partTypeOf(node.id) && <button type="button" data-field="edit-part-window" title="Open the part in the Parts editor window: edited apart from the project, then loaded into it"
              onClick={() => { const type = partTypeOf(node.id); if (type) void editPartInWindow(type, node.id); }}><AppWindow size={13} /> Edit part</button>}
            <button type="button" data-field="edit-part" title="Edit it here, in the project's view (Tab, or a double click on it in 3D)" onClick={() => editPart(node.id)}><PencilRuler size={13} /> Edit in place</button>
          </>}
      </dd>
    </dl>
  );
}
