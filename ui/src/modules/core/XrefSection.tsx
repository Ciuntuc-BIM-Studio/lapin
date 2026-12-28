/**
 * A linked DXF selected in a plan (in-app report #274): its properties, the same settings as Manage → Links, each change one undo
 * step (`drafting.updateXref`, `link.update`). Where it lands (by its origin or by the map, its unit, origin x and y, turn and
 * factor) and its level; shown, grey or hidden, printed, in 3D; its layers; its file read again or chosen again; imported now or
 * unlinked. Move (MV), Rotate (RO), Copy (CO) and Delete act on it as on any object (DxfXrefs.Driver); its file is never written.
 */

import { FileInput, FolderOpen, Link2, RefreshCw, Unlink } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { engine, execute, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { LengthField, NumberField } from '../../shell/cells';
import { confirmAction } from '../../shell/prompts';
import { refreshXrefs } from '../../viewport/xrefs';
import { askXrefGeo, chooseXrefFile, XrefPanel } from './LinksDialog';
import { linkMode, linkPatch, MODE_LABEL, GROUP_MODES } from './groupRows';

const UNITS = [{ value: 'auto', label: 'as the file says' }, { value: 'mm', label: 'millimetres' }, { value: 'cm', label: 'centimetres' }, { value: 'm', label: 'metres' }, { value: 'in', label: 'inches' }, { value: 'ft', label: 'feet' }];

interface XrefOptions { units?: string; at?: number[]; rotation?: number; scale?: number; map?: boolean }

export function XrefSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const o = (node.props.options ?? {}) as XrefOptions;
  const at = Array.isArray(o.at) ? o.at : [0, 0];
  const storeys = [...nodes.values()].filter((n) => n.type === 'IfcBuildingStorey').sort((a, b) => Number(a.props.elevation ?? 0) - Number(b.props.elevation ?? 0));
  const update = (args: Record<string, unknown>) => void execute('drafting.updateXref', { id: node.id, ...args });
  const ro = !node.editable;
  // By the map: the drawing's coordinate system confirmed first (decision 4912), as a new link's.
  const placedBy = async (map: boolean) => {
    const geo = map && !o.map ? await askXrefGeo(node.id) : {};
    if (geo) update({ ...geo, map });
  };
  const storeyId = typeof node.props.storeyId === 'string' ? node.props.storeyId : null;
  const path = typeof node.props.path === 'string' ? node.props.path : null;
  return (
    <>
      <dl className="fields" data-testid="xref-section">
        <dt>File</dt><dd className="ro" title={path ?? 'linked from the browser: its bytes were read once'}><span data-no-i18n>{String(node.props.file ?? '')}</span></dd>
        <dt>Level</dt>
        <dd>
          <select data-field="xref-level" value={storeyId ?? ''} disabled={ro} onChange={(e) => update({ storeyId: e.target.value })}>
            {storeys.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
          </select>
        </dd>
        <dt>Placed</dt>
        <dd>
          <select data-field="xref-place" value={o.map ? 'map' : 'origin'} disabled={ro} onChange={(e) => void placedBy(e.target.value === 'map')}>
            <option value="origin">by its origin</option>
            <option value="map">by the map&apos;s coordinates</option>
          </select>
        </dd>
        <dt>Units</dt>
        <dd>
          <select data-field="xref-units" value={o.units ?? 'auto'} disabled={ro} onChange={(e) => update({ units: e.target.value })}>
            {UNITS.map((u) => <option key={u.value} value={u.value}>{u.label}</option>)}
          </select>
        </dd>
        {!o.map && <>
          <dt>Position X</dt><dd><LengthField testId="xref-x" metres={at[0] ?? 0} readOnly={ro} onCommit={(m) => { if (m != null) update({ at: [m, at[1] ?? 0] }); }} /></dd>
          <dt>Position Y</dt><dd><LengthField testId="xref-y" metres={at[1] ?? 0} readOnly={ro} onCommit={(m) => { if (m != null) update({ at: [at[0] ?? 0, m] }); }} /></dd>
          <dt>Rotation</dt><dd><NumberField testId="xref-rotation" value={o.rotation ?? 0} suffix="°" readOnly={ro} onCommit={(n) => { if (n != null) update({ rotation: n }); }} /></dd>
          <dt>Scale factor</dt><dd><NumberField testId="xref-scale" value={o.scale ?? 1} min={1e-6} readOnly={ro} onCommit={(n) => { if (n != null && n > 0) update({ scale: n }); }} /></dd>
        </>}
        <dt>Display</dt>
        <dd>
          <select data-field="xref-display" value={linkMode(node)} disabled={ro} title="As in Manage → Links and the Group Manager: Grey is its halftone" onChange={(e) => void execute('link.update', { id: node.id, ...linkPatch(e.target.value as 'visible' | 'grey' | 'hidden') })}>
            {GROUP_MODES.map((m) => <option key={m} value={m}>{MODE_LABEL[m]}</option>)}
          </select>
        </dd>
        <dt>In 3D</dt><dd><input type="checkbox" data-field="xref-3d" checked={node.props.in3d === true} disabled={ro} onChange={(e) => void execute('link.update', { id: node.id, in3d: e.target.checked })} /></dd>
      </dl>
      <XrefPanel link={node} />
      <p className="muted small pad">Move, Rotate, Copy and Delete act on it as on any object; the file itself is never changed.</p>
      <div className="pad row-wrap">
        <button type="button" className="btn" data-action="xref-reload" title="Read the file again" onClick={() => void engine.call('project.reloadLink', { id: node.id }).then(async () => { if (storeyId) await refreshXrefs(storeyId); notify(`${node.name} read again.`); }).catch((e) => notify(e instanceof Error ? e.message : String(e)))}><RefreshCw size={14} />Reload</button>
        <button type="button" className="btn" title="Choose its file again" disabled={ro} onClick={() => void chooseXrefFile(node).catch((e) => notify(e instanceof Error ? e.message : String(e)))}><FolderOpen size={14} />Choose file…</button>
        <button type="button" className="btn" title="Import it now: its drawing becomes the project's drafting, the link goes" disabled={ro}
          onClick={async () => { if (await confirmAction('Import {name} now? Its drawing becomes the project\'s own drafting (with many objects every edit gets slower); the link goes. Undo brings the link back.', { name: node.name })) void execute('drafting.importXref', { id: node.id }); }}><FileInput size={14} />Import it now</button>
        <button type="button" className="btn" data-action="xref-unlink" title="Unlink: the link goes; the file stays as it is" disabled={ro}
          onClick={async () => { if (await confirmAction('Unlink {name}? Everything it brought in goes (undo brings it back).', { name: node.name })) { void execute('link.unlink', { id: node.id }); useUi.setState({ selected: [], selection: null }); } }}><Unlink size={14} />Unlink</button>
        <button type="button" className="btn" onClick={() => useUi.setState({ dialog: 'links' })}><Link2 size={14} />Links…</button>
      </div>
    </>
  );
}
