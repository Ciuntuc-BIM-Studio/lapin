/**
 * False ceilings (report #44, decision 192): the tools (a ceiling over an outline or over the room
 * clicked, a light panel or an air diffuser in the cell clicked), the ceiling types' dialog (the
 * system, the tile, the grid, the hangers, the colours, where a new ceiling is hung: under the slab with a
 * plenum, or at a height over the finished floor, issue #145) and the ceiling in the inspector (its type, its
 * height and what it is measured from, its grid's origin and turn, fixtures laid out every so many cells).
 */

import { EllipseShapeBar, toggleOutlineArcs } from '../../viewport/outlineShape';
import { ColourField } from '../../shell/ColourField';
import { useEffect, useMemo, useRef, useState } from 'react';
import { ArrowDown, ArrowUp, Fan, Grid3x3, LayoutGrid, Lightbulb, Plus, Settings2, Trash2, X } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import type { ToolDef } from '../../platform/module';
import { useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { materialName, ofClass, relatedOf, typeLayers, typeOf } from '../../engine/model';
import { CATEGORY_TIP, LayerCategory } from './LayerCategory';
import { flagsJson, flagsOf } from './layerFlags';
import { moveLayer } from './reverseLayers';
import { totalThickness } from '../../shell/layerStackOps';
import { formatLength } from '../../engine/unitsStore';
import { LengthField, NumberField } from '../../shell/cells';
import { gridFrame, gridSpecOf, normTurn } from './ceilingGrid';
import { MaterialPicker } from '../core/MaterialPicker';
import { PendingDialog } from '../core/PendingDialog';
import { newElement, typedBy } from './NewElement';
import { SlabThumb } from './Thumbs';
import { TypeMarkField } from '../core/MarkField';
import { TypeParamsBlock, useNewTypeDraft } from '../../shell/TypeParamsBlock';
import { openTypeDialog, typeToEdit } from '../../shell/typeToEdit';

export interface CeilingSpec {
  name: string; system: 'grid' | 'plain'; tileWidth: number; tileLength: number; thickness: number;
  gridWidth: number; gridDepth: number; rotation: number; hangers: boolean; hangerSpacing: number;
  tileMaterial: string; gridMaterial: string; tileColor: string; gridColor: string; lightColor: string; diffuserColor: string;
  /** Where a new ceiling is hung when no height is given (issue #145): null/"slab" under the slab above, "floor" over the finished floor. */
  placement?: 'slab' | 'floor' | null; height?: number | null; plenum?: number | null;
}

/** A ceiling: click its corners, then the first one again (or Enter). */
export const ceiling: ToolDef = {
  id: 'architecture.ceiling', label: 'Ceiling', icon: Grid3x3, shortcut: 'CG', properties: newElement('LapinCeilingType', 'ceilingTypeId', 'ceilingTypes'), typed: typedBy('LapinCeilingType', 'ceilingTypeId', 'ceilingTypes', SlabThumb),
  gesture: { kind: 'polygon', shapes: true },
  options: EllipseShapeBar,
  space: toggleOutlineArcs,
  complete: async ({ points, arcs, ellipses }, ctx) => {
    if (points.length < 3) return;
    await ctx.execute('architecture.addCeiling', { storeyId: ctx.storeyId, points: points.map((p) => [p.x, p.y]), ...(arcs ? { arcs } : {}), ...(ellipses ? { ellipses } : {}), ...(useUi.getState().ceilingTypeId ? { typeId: useUi.getState().ceilingTypeId } : {}) });
  },
};

/** A ceiling over the room clicked, following its outline. */
export const ceilingInRoom: ToolDef = {
  id: 'architecture.ceilingInRoom', label: 'Ceiling in a room', icon: LayoutGrid, properties: newElement('LapinCeilingType', 'ceilingTypeId', 'ceilingTypes'), typed: typedBy('LapinCeilingType', 'ceilingTypeId', 'ceilingTypes', SlabThumb),
  gesture: { kind: 'point' },
  complete: async ({ points: [p] }, ctx) => {
    await ctx.execute('architecture.addCeiling', { storeyId: ctx.storeyId, x: p.x, y: p.y, ...(useUi.getState().ceilingTypeId ? { typeId: useUi.getState().ceilingTypeId } : {}) });
  },
};

/** A light panel or an air diffuser in the ceiling's cell under the click (a click on one takes it away when the same kind). */
const fixture = (kind: 'light' | 'diffuser'): ToolDef => ({
  id: kind === 'light' ? 'architecture.ceilingLight' : 'architecture.ceilingDiffuser', label: kind === 'light' ? 'Light panel' : 'Air diffuser', icon: kind === 'light' ? Lightbulb : Fan,
  gesture: { kind: 'point' },
  complete: async ({ points: [p] }, ctx) => { await ctx.execute('architecture.ceilingFixture', { storeyId: ctx.storeyId, kind, x: p.x, y: p.y }); },
});
export const ceilingLight = fixture('light');
export const ceilingDiffuser = fixture('diffuser');
export const ceilingTypes: ToolDef = { id: 'architecture.ceilingTypes', label: 'Ceiling types', icon: Settings2, run: () => useUi.setState({ dialog: 'ceilingTypes' }) };

/** A labelled length, more than nothing (the shared field: the project's unit, one commit on blur or Enter). */
function Mm({ label, value, onChange }: { label: string; value: number; onChange: (m: number) => void }) {
  return (
    <label className="field-line"><span className="eyebrow">{label}</span>
      <LengthField metres={value} min={0.001} onCommit={(m) => { if (m != null) onChange(m); }} />
    </label>
  );
}

/**
 * A plain ceiling's layer as the dialog holds it (in-app report #328): its material, thickness and category; what the
 * engine keeps besides (a note, a priority, its own graphics) passed back as it came.
 */
interface CeilingLayerRow { material: string; thickness: number; core: boolean; category: string | null; rest?: Record<string, unknown> }

/** The ceiling's layers from the top down, as `createCeilingType` and `updateCeilingType` take them. */
function ceilingLayersJson(rows: readonly CeilingLayerRow[]): Record<string, unknown>[] {
  return rows.map((r) => ({ ...(r.rest ?? {}), material: r.material.trim(), thickness: r.thickness, core: r.core, ...flagsJson({ category: r.category, down: false, up: false, wraps: false }, false) }));
}

/** The project's ceiling types, one being edited. */
export function CeilingTypesDialog() {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const info = useSession((s) => s.info);
  const error = useSession((s) => s.error);
  const model = useMemo(() => ({ nodes, relations }), [nodes, relations]);
  const types = ofClass(model, 'LapinCeilingType');
  const catalog = info?.catalogs['architecture.ceilings'] as unknown as { spec: CeilingSpec; plain: CeilingSpec } | undefined;
  const [editing, setEditing] = useState<string | null>(typeToEdit('ceilingTypes') ?? types[0]?.id ?? null);
  const [spec, setSpec] = useState<CeilingSpec | null>(null);
  // Its layers (report #328): none, a single board of the type's thickness; else its build-up from the top down.
  const [layers, setLayers] = useState<CeilingLayerRow[] | null>(null);
  // What a new type starts from (a new object on each New…, so the editor reloads).
  const [fresh, setFresh] = useState<{ system: 'grid' | 'plain' }>({ system: 'grid' });
  // A new type's mark and parameters (issues #146, #147), sent with it by Create type.
  const draft = useNewTypeDraft();
  const modelRef = useRef(model);
  modelRef.current = model;
  useEffect(() => {
    const t = editing ? modelRef.current.nodes.get(editing) : undefined;
    const s = (t?.props.spec as unknown as CeilingSpec | undefined) ?? (fresh.system === 'plain' ? catalog?.plain : catalog?.spec) ?? null;
    setSpec(s ? structuredClone(s) : null);
    const own = editing ? typeLayers(modelRef.current, editing) : [];
    setLayers(own.length ? own.map((l) => ({ material: materialName(modelRef.current, l.material), thickness: l.thickness, core: l.core === true, category: flagsOf(l).category,
      rest: { ...(l.note ? { note: l.note } : {}), ...(typeof l.priority === 'number' ? { priority: l.priority } : {}), ...(l.graphics ? { graphics: l.graphics } : {}) } })) : null);
  }, [editing, catalog, fresh]);
  if (!spec || !catalog) return <PendingDialog title="Ceiling types" />;
  const set = (patch: Partial<CeilingSpec>) => setSpec({ ...spec, ...patch });
  const close = () => useUi.setState({ dialog: null });
  const layered = spec.system === 'plain' && layers != null;
  const layerArgs = { layers: layered ? ceilingLayersJson(layers) : [] };
  const save = async () => {
    if (editing) await execute('architecture.updateCeilingType', { id: editing, spec, ...layerArgs });
    else { const r = await execute('architecture.createCeilingType', { spec, ...layerArgs, ...draft.args() }) as { id?: string } | null; if (r?.id) { draft.reset(); setEditing(r.id); } }
  };
  const setRow = (i: number, patch: Partial<CeilingLayerRow>) => setLayers((layers ?? []).map((r, k) => (k === i ? { ...r, ...patch } : r)));
  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Ceiling types">
      <div className="dialog">
        <header className="dialog-head">
          <span className="panel-title">Ceiling types</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body split">
          <ul className="type-list">
            {types.map((t) => (
              <li key={t.id}><button type="button" className={`tree-item${editing === t.id ? ' on' : ''}`} onClick={() => setEditing(t.id)}>{t.name}<span className="muted small"> · {relatedOf(model, t.id, 'IfcRelDefinesByType').length}</span></button></li>
            ))}
            <li><button type="button" className="tree-item" onClick={() => { setEditing(null); setFresh({ system: 'grid' }); }}><Plus size={12} /> New grid ceiling</button></li>
            <li><button type="button" className="tree-item" onClick={() => { setEditing(null); setFresh({ system: 'plain' }); }}><Plus size={12} /> New plasterboard ceiling</button></li>
          </ul>
          <div className="type-edit">
            <label className="field-line"><span className="eyebrow">Name</span><input value={spec.name} onChange={(e) => set({ name: e.target.value })} /></label>
            {/* The type's mark (forum topic 177), as a door's or window's type has it. */}
            <TypeMarkField typeId={editing} draft={draft} />
            <label className="field-line"><span className="eyebrow">System</span>
              <select data-field="ceiling-system" value={spec.system} onChange={(e) => set({ system: e.target.value as CeilingSpec['system'] })}>
                <option value="grid">Tiles on an exposed grid</option><option value="plain">Plasterboard, continuous</option>
              </select></label>
            <Mm label={spec.system === 'grid' ? 'Tile width' : 'Module width'} value={spec.tileWidth} onChange={(v) => set({ tileWidth: v })} />
            <Mm label={spec.system === 'grid' ? 'Tile length' : 'Module length'} value={spec.tileLength} onChange={(v) => set({ tileLength: v })} />
            {spec.system === 'plain' && (
              <label className="field-line check" title="A build-up of layers (a board under insulation, say) instead of a single board; each layer drawn, hatched and measured on its own"><input type="checkbox" data-field="ceiling-layered" checked={layers != null}
                onChange={(e) => setLayers(e.target.checked ? [{ material: 'Insulation', thickness: 0.1, core: false, category: 'Insulation' }, { material: spec.tileMaterial, thickness: spec.thickness, core: true, category: null }] : null)} /><span>Layers</span></label>
            )}
            {layered ? (<>
              <p className="muted small">Layers from the top down: the last one is the ceiling's underside.</p>
              <table className="layer-edit" data-testid="ceiling-layers">
                <thead><tr><th>Material</th><th>Thickness</th><th title="The layer that carries the ceiling (the board)">Core</th><th title={CATEGORY_TIP}>Category</th><th /></tr></thead>
                <tbody>
                  {layers.map((r, i) => (
                    <tr key={i}>
                      <td><MaterialPicker value={r.material} onChange={(material) => setRow(i, { material })} /></td>
                      <td className="num"><LengthField metres={r.thickness} min={0} onCommit={(m) => { if (m != null) setRow(i, { thickness: m }); }} /></td>
                      <td><input type="radio" name="ceiling-core" checked={r.core} onChange={() => setLayers(layers.map((x, k) => ({ ...x, core: k === i })))} /></td>
                      <td><LayerCategory value={r.category} onChange={(category) => setRow(i, { category })} /></td>
                      <td className="row-tools">
                        <button type="button" className="icon mini" title="Move layer up" aria-label="Move layer up" disabled={i === 0} onClick={() => setLayers(moveLayer(layers, i, -1))}><ArrowUp size={12} /></button>
                        <button type="button" className="icon mini" title="Move layer down" aria-label="Move layer down" disabled={i === layers.length - 1} onClick={() => setLayers(moveLayer(layers, i, 1))}><ArrowDown size={12} /></button>
                        <button type="button" className="icon mini" title="Remove" aria-label="Remove" disabled={layers.length < 2} onClick={() => setLayers(layers.filter((_, k) => k !== i))}><Trash2 size={12} /></button></td>
                    </tr>
                  ))}
                </tbody>
              </table>
              <div className="row">
                <button type="button" className="btn" onClick={() => setLayers([{ material: 'Insulation', thickness: 0.05, core: false, category: 'Insulation' }, ...layers])}><Plus size={14} />Layer</button>
                <span className="grow" /><span className="muted small">Total {formatLength(totalThickness(layers))}</span>
              </div>
            </>) : <Mm label="Thickness" value={spec.thickness} onChange={(v) => set({ thickness: v })} />}
            {!layered && <>
              <label className="field-line"><span className="eyebrow">Material</span><MaterialPicker value={spec.tileMaterial} onChange={(tileMaterial) => set({ tileMaterial })} /></label>
              <label className="field-line"><span className="eyebrow">Colour</span><ColourField value={spec.tileColor} onChange={(v) => set({ tileColor: v })} /></label>
            </>}
            {spec.system === 'grid' && <>
              <p className="eyebrow">Grid</p>
              <Mm label="Face width" value={spec.gridWidth} onChange={(v) => set({ gridWidth: v })} />
              <Mm label="Depth" value={spec.gridDepth} onChange={(v) => set({ gridDepth: v })} />
              <label className="field-line"><span className="eyebrow">Rotation (°)</span><NumberField value={spec.rotation} onCommit={(n) => { if (n != null) set({ rotation: n }); }} /></label>
              <label className="field-line"><span className="eyebrow">Grid material</span><MaterialPicker value={spec.gridMaterial} onChange={(gridMaterial) => set({ gridMaterial })} /></label>
              <label className="field-line"><span className="eyebrow">Grid colour</span><ColourField value={spec.gridColor} onChange={(v) => set({ gridColor: v })} /></label>
              <label className="field-line check"><input type="checkbox" checked={spec.hangers} onChange={(e) => set({ hangers: e.target.checked })} /><span>Hangers up to the structure</span></label>
              {spec.hangers && <Mm label="Hanger spacing" value={spec.hangerSpacing} onChange={(v) => set({ hangerSpacing: v })} />}
            </>}
            <p className="eyebrow">Placed</p>
            <label className="field-line"><span className="eyebrow">Height</span>
              <select data-field="ceiling-placement" value={spec.placement ?? 'slab'} title="Where a new ceiling of this type is hung when you place it (its own height can be changed after)"
                onChange={(e) => set({ placement: e.target.value === 'floor' ? 'floor' : null })}>
                <option value="slab">Under the slab above</option><option value="floor">Over the finished floor</option>
              </select></label>
            {(spec.placement ?? 'slab') === 'slab' && (
              <label className="field-line"><span className="eyebrow">Plenum depth</span>
                <LengthField testId="ceiling-plenum" metres={spec.plenum ?? 0} min={0} title="The space between the slab's underside and the ceiling's top" onCommit={(m) => set({ plenum: m && m > 0 ? m : null })} /></label>
            )}
            <label className="field-line"><span className="eyebrow">{(spec.placement ?? 'slab') === 'floor' ? 'Height over the finished floor' : 'Height with no slab above'}</span>
              <LengthField testId="ceiling-type-height" metres={spec.height ?? 2.7} min={1.5} onCommit={(m) => { if (m != null && m >= 1.5) set({ height: m }); }} /></label>
            <p className="eyebrow">In the cells</p>
            <label className="field-line"><span className="eyebrow">Light panels</span><ColourField value={spec.lightColor} onChange={(v) => set({ lightColor: v })} /></label>
            <label className="field-line"><span className="eyebrow">Air diffusers</span><ColourField value={spec.diffuserColor} onChange={(v) => set({ diffuserColor: v })} /></label>
            <TypeParamsBlock typeClass="LapinCeilingType" typeId={editing} draft={draft} />
            <div className="row joinery-actions">
              <span className="grow" />
              {editing && <button type="button" className="btn" onClick={() => useUi.setState({ ceilingTypeId: editing })}>Place with it</button>}
              <button type="button" className="btn primary" onClick={() => void save()}>{editing ? 'Save type' : 'Create type'}</button>
            </div>
            {error && <p className="error-text" role="alert">{error}</p>}
          </div>
        </div>
      </div>
    </div>
  );
}

/** A ceiling in the inspector: its type, its height, its fixtures laid out every so many cells. */
export function CeilingSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const model = useMemo(() => ({ nodes, relations }), [nodes, relations]);
  const types = ofClass(model, 'LapinCeilingType');
  const type = typeOf({ nodes, relations }, node.id);
  const [every, setEvery] = useState(3);
  const height = typeof node.props.height === 'number' ? node.props.height : 2.7;
  const fixtures = (node.props.fixtures as { kind: string }[] | undefined) ?? [];
  const set = (args: Record<string, unknown>) => void execute('architecture.updateCeiling', { id: node.id, ...args });
  const grid = gridFrame(node, gridSpecOf(type));
  return (
    <div className="layers">
      <label className="type-pick">
        <span className="eyebrow">Ceiling type</span>
        <select value={type?.id ?? ''} disabled={!node.editable} onChange={(e) => set({ typeId: e.target.value })}>
          {types.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
        </select>
        <button type="button" className="link small" onClick={() => openTypeDialog('ceilingTypes', type?.id)}>Ceiling types…</button>
      </label>
      <dl className="fields">
        <dt>Height</dt>
        <dd><LengthField testId="ceiling-height" metres={height} min={0.01} readOnly={!node.editable} onCommit={(m) => { if (m != null) set({ height: m }); }} /></dd>
        {typeof node.props.roomId === 'string' && (
          <>
            <dt title="What the height is measured from: the storey's level, or the finished floor of the room it was placed in (as a room finish's wall height is)">Measured from</dt>
            <dd><select data-field="ceiling-height-from" value={node.props.heightFrom === 'floor' ? 'floor' : ''} disabled={!node.editable} onChange={(e) => set({ heightFrom: e.target.value || null })}>
              <option value="">the storey's level</option><option value="floor">the room's finished floor</option>
            </select></dd>
          </>
        )}
        {/* The grid moved or turned, the outline staying (report 184, decision 1271); the grips in plan do the same. */}
        <dt title="Where the grid starts: a corner of its cells. Drag the grid's grip in a plan, or type it here; the outline stays">Grid origin X</dt>
        <dd><LengthField testId="ceiling-grid-x" metres={grid.origin.x} readOnly={!node.editable} onCommit={(m) => { if (m != null) set({ origin: [m, grid.origin.y] }); }} /></dd>
        <dt title="Where the grid starts: a corner of its cells. Drag the grid's grip in a plan, or type it here; the outline stays">Grid origin Y</dt>
        <dd><LengthField testId="ceiling-grid-y" metres={grid.origin.y} readOnly={!node.editable} onCommit={(m) => { if (m != null) set({ origin: [grid.origin.x, m] }); }} /></dd>
        <dt title="The grid's own turn about its origin, on top of the type's rotation">Grid turn</dt>
        <dd><NumberField testId="ceiling-grid-turn" value={grid.turn} suffix="°" readOnly={!node.editable} onCommit={(n) => { if (n != null) set({ gridRotation: normTurn(n), ...(grid.own ? {} : { origin: [grid.origin.x, grid.origin.y] }) }); }} /></dd>
        <dt>Light panels</dt><dd><span className="num">{fixtures.filter((f) => f.kind === 'light').length}</span></dd>
        <dt>Air diffusers</dt><dd><span className="num">{fixtures.filter((f) => f.kind === 'diffuser').length}</span></dd>
      </dl>
      {(grid.own || grid.turn !== 0) && (
        <div className="row" style={{ flexWrap: 'wrap' }}>
          {grid.own && <button type="button" className="btn" data-action="ceiling-grid-centre" disabled={!node.editable} title="The grid's origin back to the default: the cut tiles at the edges even" onClick={() => set({ origin: null })}>Centre the grid</button>}
          {grid.turn !== 0 && <button type="button" className="btn" data-action="ceiling-grid-unturn" disabled={!node.editable} title="The grid laid as its type turns it" onClick={() => set({ gridRotation: null })}>Grid as the type turns it</button>}
        </div>
      )}
      <p className="eyebrow">Lay out</p>
      <div className="row small">
        <span>Every</span>
        <NumberField value={every} integer min={1} max={20} style={{ width: 48 }} onCommit={(n) => { if (n != null) setEvery(n); }} />
        <span>cells</span>
      </div>
      <div className="row" style={{ flexWrap: 'wrap' }}>
        <button type="button" className="btn" data-action="ceiling-lights" onClick={() => void execute('architecture.ceilingLayout', { id: node.id, kind: 'light', every })}><Lightbulb size={14} />Light panels</button>
        <button type="button" className="btn" onClick={() => void execute('architecture.ceilingLayout', { id: node.id, kind: 'diffuser', every, offset: 0 })}><Fan size={14} />Air diffusers</button>
        <button type="button" className="btn" onClick={() => void execute('architecture.ceilingLayout', { id: node.id, kind: 'none' })}>Clear</button>
      </div>
      <p className="muted small">Light panel and Air diffuser (Architecture → Ceiling) put one in the cell you click.</p>
    </div>
  );
}
