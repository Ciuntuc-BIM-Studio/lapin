/**
 * File → Export 3D… (docs/plan-mesh-export.md): the model as a mesh for
 * rendering, visualisation and AR, not as a model (IFC is that). GLB (one
 * glTF file, the default), glTF, USDZ (OpenUSD packed, for Apple's AR Quick
 * Look and the USD tools), USDA (OpenUSD text) or DAE (COLLADA 1.4.1, which
 * SketchUp imports) or OBJ with its MTL in a zip (every renderer; report #76). Every
 * material goes out once, named as in the project, with its look. Everything, or the model as the 3D view in front shows
 * it (the default when the view leaves anything out): its hidden elements and
 * categories (the engine reads them off the view), and what only the
 * interface knows: the elements it does not draw (the storeys it does not
 * show, by storeys3d.ts, and what is hidden for now, all through the looks)
 * and the planes it cuts by (the cut above the storeys shown, a section, the
 * section box), cut in the export too and closed by caps in the materials.
 * Or only what is inside the section box (report #222): the model cut at the box's six faces and closed in its materials,
 * whatever else the view leaves out, for another program (a thermal bridge study) that needs only that piece.
 * Fragments (.frag) is not here: it exchanges the model, with IFC (File → Export IFC or Fragments…).
 * The layers the view shows (without finishes, the cores only) the engine reads
 * off the view too, so the export has the same layers as the screen.
 * At the end of a phase, with or without edges, from the project's base
 * point, its internal origin or the survey point's coordinates.
 * The formats are the engine's (`mesh.formats`, meshFormats.ts): Lapin's own as they were, then a format an extension adds
 * (FBX for D5 Render); an option the format does not carry is greyed.
 */

import { nodesOfType } from '../../shell/nodeIndex';
import { backdropClose } from '../../shell/Dialog';
import { useState } from 'react';
import { isCloudLink } from '../../viewport/pointClouds';
import { X } from 'lucide-react';
import { useUi } from '../../app/store';
import { engine, useSession } from '../../engine/session';
import { exportFile, projectTitle } from '../../engine/files';
import { useLooks } from '../../platform/looks';
import { useClip3d } from '../../viewport/section3d';
import { boxPlanes, useSectionBox } from '../../viewport/sectionBox';
import { view3dProps } from '../../viewport/storeys3d';
import { layers3dOf } from '../../viewport/layers3d';
import { ORIGINS, usePhaseList } from './format';
import { honours, useMeshFormats } from './meshFormats';

const callEngine = (method: string) => engine.call<unknown>(method);
/** The formats whose nodes can share one mesh (the engine's MeshInstancing). */
const INSTANCING = new Set(['glb', 'gltf', 'usda', 'usdz', 'dae']);

export function ExportMeshDialog() {
  const path = useSession((s) => s.doc?.path ?? null);
  const view3dId = useUi((s) => s.view3dId);
  // What the 3D view leaves out: what it does not draw (by the looks: the storeys not shown, what is hidden for now),
  // what its own settings hide, and the planes it cuts by.
  const [hidden] = useState(() => Object.entries(useLooks.getState().looks).filter(([, l]) => l.hidden).map(([id]) => id));
  const [planes] = useState(() => useClip3d.getState().planes);
  const [hidesAny] = useState(() => {
    const own = view3dProps(useSession.getState().nodes, view3dId)?.hiddenElements;
    const nodes = useSession.getState().nodes;
    return hidden.length > 0 || planes.length > 0 || (Array.isArray(own) && own.length > 0) || layers3dOf(nodes, view3dId).mode !== 'all';
  });
  const formats = useMeshFormats(callEngine);
  const [format, setFormat] = useState('glb');
  /** The file the format goes out as: OBJ zipped with its MTL and images, a registered one by its first extension. */
  const ext = formats.find((f) => f.id === format)?.ext ?? format;
  const hasEdges = honours(formats, format, 'edges');
  const takesClouds = honours(formats, format, 'pointClouds');
  const builtIn = formats.find((f) => f.id === format)?.builtIn ?? true;
  // The section box as it is now: "inside the section box" cuts at its faces alone (none: not offered).
  const [box] = useState(() => useSectionBox.getState().box);
  const [what, setWhat] = useState<'model' | 'view' | 'box'>(hidesAny ? 'view' : 'model');
  const [cuts, setCuts] = useState(true);
  const [phase, setPhase] = useState('');
  const phases = usePhaseList();
  const [edges, setEdges] = useState(false);
  const [origin, setOrigin] = useState('base');
  const [voids, setVoids] = useState(false);
  // Elements of the same shape as one mesh, a node each (docs/plan-instancing.md): only where the format has nodes that share a mesh.
  const sharesShapes = INSTANCING.has(format);
  const [instances, setInstances] = useState(false);
  // The point clouds linked go out only when ticked, and only in GLB and glTF (decision 396).
  const hasClouds = useSession((s) => nodesOfType(s.nodes, 'LapinLink').some(isCloudLink));
  const [clouds, setClouds] = useState(false);
  const [busy, setBusy] = useState(false);
  const close = () => useUi.setState({ dialog: null });
  const run = async () => {
    setBusy(true);
    const view = what === 'view' ? { viewId: view3dId ?? '3d', hidden, ...(cuts && planes.length ? { planes } : {}) }
      : what === 'box' && box ? { planes: boxPlanes(box) } : {};
    // Stays open (options kept) when the save was cancelled or the export failed; the notice says which.
    const ok = await exportFile('project.exportMesh', { format, edges: edges && hasEdges, origin, ...view, ...(phase ? { phase } : {}), ...(voids ? { voids: true } : {}), ...(instances && sharesShapes ? { instances: true } : {}), ...(clouds && hasClouds && takesClouds ? { pointClouds: true } : {}) }, `${projectTitle(path)}.${ext}`, ext);
    setBusy(false);
    if (ok) close();
  };
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog" role="dialog" aria-label="Export 3D" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Export 3D</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <dl className="fields">
            <dt>Format</dt>
            <dd><select value={format} onChange={(e) => setFormat(e.target.value)}>{formats.map((f) => <option key={f.id} value={f.id}>{f.label}</option>)}</select></dd>
            <dt>What</dt>
            <dd><select className="export-what" value={what} onChange={(e) => setWhat(e.target.value as 'model' | 'view' | 'box')}
              title="As the view shows it: its storeys shown, its hidden elements and categories left out, the layers it shows, cut as it is cut">
              <option value="model">everything</option>
              <option value="view">as the view shows it</option>
              {box && <option value="box">only what is inside the section box</option>}
            </select></dd>
            {what === 'view' && planes.length > 0 && (
              <>
                <dt title="The cut above the storeys shown, a section shown in 3D, the section box: the model cut there and closed in its materials, as on the screen">Cut</dt>
                <dd><label><input type="checkbox" className="export-cuts" style={{ width: 'auto', marginRight: 6 }} checked={cuts} onChange={(e) => setCuts(e.target.checked)} /> cut as the view is cut, closed in the materials</label></dd>
              </>
            )}
            {phases.length > 0 && (
              <>
                <dt title="The elements that stand at the end of this phase">Phase</dt>
                <dd><select value={phase} onChange={(e) => setPhase(e.target.value)}><option value="">every phase</option>{phases.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}</select></dd>
              </>
            )}
            <dt>Origin</dt>
            <dd><select value={origin} onChange={(e) => setOrigin(e.target.value)}>{ORIGINS.map(([k, l]) => <option key={k} value={k}>{l}</option>)}</select></dd>
            <dt title="The elements' edges as lines, besides their faces; most programs do not use them">Edges</dt>
            <dd><input type="checkbox" data-testid="export-mesh-edges" checked={edges && hasEdges} disabled={!hasEdges} title={hasEdges ? undefined : 'This format does not carry edges'} onChange={(e) => setEdges(e.target.checked)} /></dd>
            <dt title="Each opening in a wall, floor or roof also as a solid of its own, in a group named Opening voids, for clash tools; the kinds and offset of Manage → Openings vs MEP">Opening voids</dt>
            <dd><input type="checkbox" data-testid="export-mesh-voids" checked={voids} onChange={(e) => setVoids(e.target.checked)} /></dd>
            <dt title="Elements of the same shape as one mesh, each a node moved to its place: a smaller file, the same model">Repeated shapes</dt>
            <dd><input type="checkbox" data-testid="export-mesh-instances" checked={instances && sharesShapes} disabled={!sharesShapes} title={sharesShapes ? undefined : 'GLB, glTF, USD and COLLADA only'} onChange={(e) => setInstances(e.target.checked)} /></dd>
            {hasClouds && <>
              <dt title="A sample of each point cloud shown (at most 5 million points in all), as points with their colours; GLB and glTF only">Point clouds</dt>
              <dd><label><input type="checkbox" data-testid="export-mesh-clouds" style={{ width: 'auto', marginRight: 6 }} checked={clouds} disabled={!takesClouds} onChange={(e) => setClouds(e.target.checked)} />{takesClouds ? 'a sample, as points' : builtIn ? 'GLB and glTF only' : 'not in this format'}</label></dd>
            </>}
          </dl>
          <p className="muted small">Surfaces for rendering, visualisation and AR: each element a node with its GlobalId, IFC class and type, a mesh per material. To exchange the model itself, use Export IFC.</p>
          <p className="muted small">Each material goes out once under its name, with its colour, texture, roughness, metalness and glass, so a renderer such as Twinmotion can swap it by name (Manage → Materials).</p>
        </div>
        <footer className="dialog-foot">
          <span className="grow" />
          <button type="button" onClick={close}>Cancel</button>
          <button type="button" className="btn primary" disabled={busy} onClick={() => void run()}>{busy ? 'Exporting…' : 'Export'}</button>
        </footer>
      </div>
    </div>
  );
}
