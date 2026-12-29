/**
 * Wall types: the project's IfcWallTypes and their layer sets. Pick one to
 * edit its name and layers (material, its hatches at hand: decision 493, thickness, the core), or make a new
 * one. Layers are listed from the face right of the drawn direction to the
 * left one; the core carries the axis. A type may also be composed in its
 * height: zones from the bottom up (a first course, the masonry, a ring
 * beam) that divide the core; any other layer may change material up its
 * height (decision 264: tiles to 2.10 m, plaster over them). Under the layers, the type's sweeps and
 * reveals (decision 298: WallTypeSweeps). Saving is one engine command; every wall of the type follows.
 */

import { leanValues, NO_LEAN, TypeLeanFields, type LeanValues } from './WallLeanFields';
import { NO_TAPER, taperValues, TypeTaperFields, type TaperValues } from './WallTaperFields';
import { BOTTOM_TIP, END_TIP, EdgeShapeField, EndShapeField, TOP_TIP, bottomShapeOf, topShapeOf, typeEndOf, type EdgeShape, type EndShape } from './EndShapeField';
import { confirmAction } from '../../shell/prompts';
import { useEffect, useMemo, useRef, useState } from 'react';
import { ArrowDown, ArrowUp, ArrowUpDown, Columns3, Layers, List, PenLine, Plus, Trash2, X } from 'lucide-react';
import { useUi } from '../../app/store';
import { t } from '../../i18n';
import { execute, useSession } from '../../engine/session';
import { materialName, ofClass, relatedOf, typeLayers } from '../../engine/model';
import { formatLength, useStandards } from '../../engine/unitsStore';
import { Cell, LengthField, NumberField } from '../../shell/cells';
import { LayerThickness } from '../core/LayerThickness';
import { MaterialHatchButton } from '../core/MaterialHatchButton';
import { takeStash } from '../core/dialogReturn';
import { moveLayer, reverseLayers } from './reverseLayers';
import { layerRankHint } from './layerRank';
import { flagsJson, flagsOf, newWallFlags, type LayerFlags } from './layerFlags';
import { graphicsOf, hasOwnPens, layerGraphicsJson, type LayerGraphics } from './layerPens';
import { LAYER_PENS_TIP, LayerPens } from './LayerPensEditor';
import { CATEGORY_TIP, LayerCategory } from './LayerCategory';
import { LintelRuleEditor } from './LintelRule';
import { WallTypeTop } from './WallTop';
import { DEFAULT_RULE, type Rule } from './lintels';
import { MaterialPicker } from '../core/MaterialPicker';
import { TypeFiles } from './TypeFiles';
import { deleteType } from '../core/deleteType';
import { SaveTypeToLibrary } from '../core/SaveTypeToLibrary';
import { WallLayersLegend } from './WallLayersLegend';
import { FLOOR_TIP } from './WallLayers';
import { TypePreview } from '../core/TypePreview';
import { WallDataButton } from './JoineryData';
import { WallTypeSweeps, sweepJson, sweepRows, type TypeSweepRow } from './WallTypeSweeps';
import { TypeListActions, endsOf } from '../../shell/TypeListActions';
import { ParamsSection } from '../../shell/ParamsSection';
import { DraftParams } from '../../shell/DraftParams';
import { draftJson } from '../../shell/typeParamDraft';
import type { Param } from '../../shell/params';
import { TypeMarkField } from '../core/MarkField';
import { TypeStructuralField } from '../core/StructuralSection';
import { typeToEdit } from '../../shell/typeToEdit';
import { CLOSURE_TIP, ClosureField } from './Closures';
import { BRIDGE_TIP, LayerBridgeRow } from './LayerBridge';
import { bridgeJson, bridgeRow, frameStuds, newBridge, type BridgeRow } from './studBridge';
import { ActionBar, DialogFrame, FrameGroup, FrameRow, FrameTabs } from '../../shell/DialogFrame';
import { useDialogFrames, useFrameState, withTab } from '../../shell/dialogFrameState';
import { FrameLayerStack, type LayerToolColumn } from '../../shell/FrameLayerStack';
import { addLayer, removeLayer, setCore } from '../../shell/layerStackOps';
import { MaterialPick } from './MaterialPick';
import { DECLARED_R_TIP, LayerDeclaredR } from './LayerDeclaredR';
import { DECLARED_SD_TIP, LayerDeclaredSd } from './LayerDeclaredSd';
import { WALL_TABS, wallSummaries } from './typeFrameTabs';


/** A layer as the editor holds it: lengths in metres; from and to null for the whole height. */
/** `graphics`: the layer's own graphics in this type (decision 758: its pens by scale), null for its material's. */
interface Row extends LayerFlags { material: string; thickness: number; core: boolean; from: number | null; to: number | null; parts: Part[]; priority: number | null; note: string; graphics: LayerGraphics | null; bridge: BridgeRow | null; thermalResistance: number | null; declaredSd: number | null }

/** A piece of a layer in its height, from the layer's bottom up (decision 264); above the last, the layer's own material. */
interface Part { material: string; height: number }

/** A block's length, height and joint, in metres. */
type Block = { length: number; height: number; joint: number };

/** A zone as the editor holds it: lengths in metres. */
interface ZoneRow { key: string; name: string; role: string; height: number; rest: boolean; material: string; block: Block | null; rebar: number | null }

const ROLES = [['masonry', 'Masonry'], ['concrete', 'Concrete'], ['ringBeam', 'Ring beam']] as const;

type ZoneJson = { key?: string; name: string; role: string; height: number | 'rest'; material: string; color?: string; block?: Block; rebar?: number };

const toRow = (z: ZoneJson, materialOf: (id: string) => string): ZoneRow => ({
  key: z.key ?? '', name: z.name, role: z.role, rest: z.height === 'rest', height: z.height === 'rest' ? 0 : z.height,
  material: materialOf(z.material), block: z.block ?? null, rebar: z.rebar ?? null,
});

/** The block a first typed size starts from: the usual length, height and joint. */
const DEFAULT_BLOCK: Block = { length: 0.375, height: 0.238, joint: 0.01 };

const fromRow = (r: ZoneRow) => ({
  ...(r.key ? { key: r.key } : {}), name: r.name.trim(), role: r.role, material: r.material.trim(),
  height: r.rest ? 'rest' : r.height,
  ...(r.role === 'masonry' && r.block ? { block: r.block } : {}),
  ...(r.role !== 'masonry' && r.rebar ? { rebar: r.rebar } : {}),
});

// A new type's core goes down onto the floor's structure (topic #30); a type saved before keeps what it says.
const layer = (material: string, thickness: number, core = false): Row => ({ material, thickness, core, from: null, to: null, parts: [], priority: null, note: '', graphics: null, bridge: null, thermalResistance: null, declaredSd: null, ...newWallFlags(core) });
/** What the Into floors column says (topic #30). */
/** The layers table's columns (forum topic 571; its number is drawn in the material's cell): material, hatch, thickness, core, from, up to, priority, category, into floors, note, R, and six tools each in its own. */
export const WALL_LAYER_COLUMNS = 18;

/** GitHub #333 (decision 4740): a layer marked turns the wall's free ends shaped Wrapped or Layers returned, from the face inwards. */
const WRAPS_TIP = 'Whether the layer turns the wall\'s free ends where their shape is Wrapped or Layers returned: when any layer is marked, those ends turn the marked layers of their face (or of both faces), from the face inwards to the first one not marked; none marked, the shape alone says which layers turn';
const EXTEND_TIP = 'Whether the layer goes on into the floors\' layers ranked under it, as where walls join: down from the wall\'s base to the first floor layer ranked as high or higher (the brick onto the concrete, through the finish and the screed), up to the underside of the first such layer of the floor over it';
const blank = (): Row[] => [layer('Render', 0.02), layer('Brick', 0.25, true), layer('Plaster', 0.015)];

/** The editor as it is, kept while Materials is open (forum #45) and taken back when the dialog opens again. */
/** A top or bottom shape to store: null for straight or none (GitHub #381). */
const shaped = (v: EdgeShape | null | undefined): EdgeShape | null => (v && v.shape !== 'straight' ? v : null);

interface Kept { editing: string | null; name: string; rows: Row[]; zones: ZoneRow[]; lintels: Rule; sweeps: TypeSweepRow[]; params?: Param[]; finishedFloor?: number | null; endShape?: EndShape | null; topShape?: EdgeShape | null; bottomShape?: EdgeShape | null; lean?: LeanValues; taper?: TaperValues }

export function WallTypesDialog() {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const error = useSession((s) => s.error);
  const model = useMemo(() => ({ nodes, relations }), [nodes, relations]);
  const types = ofClass(model, 'IfcWallType');
  const current = useUi((s) => s.wallTypeId);
  // The type walls are drawn with, when it is still there (a deleted one left the editor on nothing), else the first.
  // Back from Materials (its "Back to Wall types"): the type and the unsaved edits as they were left.
  const kept = useRef<Kept | null | undefined>(undefined);
  if (kept.current === undefined) kept.current = takeStash<Kept>('wallTypes');
  const k0 = kept.current;
  const [editing, setEditing] = useState<string | null>(k0 ? k0.editing : typeToEdit('wallTypes') ?? (current && nodes.has(current) ? current : null) ?? types[0]?.id ?? null);
  const [name, setName] = useState(k0?.name ?? '');
  const [rows, setRows] = useState<Row[]>(k0?.rows ?? blank());
  const [zones, setZones] = useState<ZoneRow[]>(k0?.zones ?? []);
  const [lintels, setLintels] = useState<Rule>(k0?.lintels ?? DEFAULT_RULE);
  const [sweeps, setSweeps] = useState<TypeSweepRow[]>(k0?.sweeps ?? []);
  // The finished floor over its walls' base (forum topic 192): null, the walls' own or none (0).
  const [finishedFloor, setFinishedFloor] = useState<number | null>(k0?.finishedFloor ?? null);
  // Which face's finish wraps its walls' free ends (report #192): null, none.
  const [endShape, setEndShape] = useState<EndShape | null>(k0?.endShape ?? null);
  const [topShape, setTopShape] = useState<EdgeShape | null>(k0?.topShape ?? null);
  const [bottomShape, setBottomShape] = useState<EdgeShape | null>(k0?.bottomShape ?? null);
  // The top and bottom as the type had them when opened: sent again only when changed, so an old wrap at the top stays the old one.
  const loadedEdges = useRef<{ top: string; bottom: string }>({ top: 'null', bottom: 'null' });
  // Its walls' lean (plan-wall-lean-taper, L1): degrees from vertical, the level that stays put, how their openings stand.
  const [lean, setLean] = useState<LeanValues>(k0?.lean ?? NO_LEAN);
  // Its walls' taper (plan-wall-lean-taper, L2): the thickness at the top, the face that stays plumb, the layer that tapers.
  const [taper, setTaper] = useState<TaperValues>(k0?.taper ?? NO_TAPER);
  // A new type's parameters (issue #32), sent with Create type; a saved type's are edited in its own Parameters section.
  const [draft, setDraft] = useState<Param[]>(k0?.params ?? []);
  // The layer whose row the mouse is over: lit in the preview's plan, section and 3D.
  const [hover, setHover] = useState<number | null>(null);
  // The layers whose own pens by scale are open under their row (decision 758).
  const [pensOpen, setPensOpen] = useState<Set<number>>(new Set());
  const restoredFor = useRef<string | null | undefined>(k0 ? k0.editing : undefined);
  const info = useSession((s) => s.info);
  // The new dialog frame (View → Interface…, off by default): the same editor in the frame's three zones.
  const frameOn = useDialogFrames((s) => s.newFrame);
  const [fs, updateFs] = useFrameState('wallTypes');
  // The total and the heights below are written in the project's units: shown again when they change.
  useStandards((s) => s.units);

  // The editor loads when the picked type changes, not on every diff (which
  // would throw away what is being typed): it reads the model through a ref.
  const modelRef = useRef(model);
  modelRef.current = model;
  // Load the picked type into the editor.
  useEffect(() => {
    if (restoredFor.current !== undefined && restoredFor.current === editing) return; // the edits kept, not the saved type
    restoredFor.current = undefined;
    const model = modelRef.current;
    const t = editing ? model.nodes.get(editing) : undefined;
    setDraft([]);
    setPensOpen(new Set());
    if (!t) { setName(''); setRows(blank()); setZones([]); setLintels(DEFAULT_RULE); setSweeps([]); setFinishedFloor(null); setEndShape(null); setTopShape(null); setBottomShape(null); setLean(NO_LEAN); setTaper(NO_TAPER); return; }
    setFinishedFloor(typeof t.props.finishedFloor === 'number' ? t.props.finishedFloor : null);
    setEndShape(typeEndOf(t.props));
    setTopShape(topShapeOf(t.props));
    setBottomShape(bottomShapeOf(t.props));
    loadedEdges.current = { top: JSON.stringify(shaped(topShapeOf(t.props))), bottom: JSON.stringify(shaped(bottomShapeOf(t.props))) };
    setLean(leanValues(t.props));
    setTaper(taperValues(t.props));
    setSweeps(sweepRows(t.props.sweeps, (id) => materialName(model, id)));
    setLintels((t.props.lintels as unknown as Rule | undefined) ?? DEFAULT_RULE);
    setName(t.name);
    setRows(typeLayers(model, t.id).map((l) => ({ material: materialName(model, l.material), thickness: l.thickness, core: l.core === true, from: l.from || null, to: l.to || null,
      parts: (l.parts ?? []).map((p) => ({ material: materialName(model, p.material), height: p.height })), priority: typeof l.priority === 'number' ? l.priority : null, note: l.note ?? '', graphics: graphicsOf(l.graphics), bridge: bridgeRow(l.bridge, (id) => materialName(model, id)),
      thermalResistance: typeof l.thermalResistance === 'number' ? l.thermalResistance : null,
      declaredSd: typeof l.declaredSd === 'number' ? l.declaredSd : null, ...flagsOf(l) })));
    const stored = Array.isArray(t.props.zones) ? (t.props.zones as unknown as ZoneJson[]) : [];
    setZones(stored.map((z) => toRow(z, (id) => materialName(model, id))));
  }, [editing]);

  // A refusal speaks of what was saved then (report #79: "Every layer needs a thickness." under layers that all had one): it goes once the type is edited or another picked.
  useEffect(() => { if (useSession.getState().error) useSession.setState({ error: null }); }, [editing, name, rows, zones, lintels, sweeps]);

  const close = () => useUi.setState({ dialog: null });
  const set = (i: number, patch: Partial<Row>) => setRows(rows.map((r, k) => (k === i ? { ...r, ...patch } : patch.core ? { ...r, core: false } : r)));
  const move = (i: number, d: number) => setRows(moveLayer(rows, i, d));
  const reverse = async () => {
    if (await confirmAction(t('Reverse the order of the layers? Once the type is saved, its walls swap faces: what is exterior becomes interior.'))) setRows(reverseLayers(rows));
  };
  // Opening a material in Manage → Materials keeps all of this for the way back.
  const hatchFrom = { kind: 'wallTypes', snapshot: (): Kept => ({ editing, name, rows, zones, lintels, sweeps, params: draft, finishedFloor, endShape, topShape, bottomShape, lean, taper }) };
  const total = rows.reduce((s, r) => s + r.thickness, 0);
  // A layer's own height (report #44): from and up to, over the wall's base; empty, the whole height.
  const height = (v: number | null) => (v != null && v > 0 ? v : null);
  const layers = rows.map((r) => ({
    material: r.material.trim(), thickness: r.thickness, core: r.core, from: height(r.from), to: height(r.to),
    ...(!r.core && r.parts.length > 0 ? { parts: r.parts.map((p) => ({ material: p.material.trim(), height: p.height })) } : {}),
    ...(r.priority != null ? { priority: r.priority } : {}),
    ...(r.note.trim() ? { note: r.note.trim() } : {}),
    ...(r.thermalResistance != null ? { thermalResistance: r.thermalResistance } : {}),
    ...(r.declaredSd != null ? { declaredSd: r.declaredSd } : {}),
    ...flagsJson(r, true),
    ...(layerGraphicsJson(r.graphics) ? { graphics: layerGraphicsJson(r.graphics) } : {}),
    // The studs through it (forum topic 412): width and spacing, or the fraction as the fallback.
    ...(r.bridge ? { bridge: bridgeJson(r.bridge) } : {}),
  }));
  // A timber-frame type's studs (the wood module): its core's width and spacing come from the frame.
  const framing = frameStuds(editing ? model.nodes.get(editing)?.props.wood : undefined);
  const setPart = (i: number, k: number, patch: Partial<Part>) => set(i, { parts: rows[i].parts.map((p, j) => (j === k ? { ...p, ...patch } : p)) });

  const zoneRow = (z: ZoneRow, i: number) => (
                    <tr key={i}>
                      <td><input value={z.name} onChange={(e) => setZone(i, { name: e.target.value })} /></td>
                      <td><select value={z.role} onChange={(e) => setZone(i, { role: e.target.value })}>{ROLES.map(([v, l]) => <option key={v} value={v}>{l}</option>)}</select></td>
                      <td className="num"><LengthField metres={z.rest ? null : z.height} readOnly={z.rest} min={0} onCommit={(m) => { if (m != null) setZone(i, { height: m }); }} /></td>
                      <td><input type="radio" name="rest" checked={z.rest} onChange={() => setZone(i, { rest: true })} /></td>
                      <td><MaterialPicker value={z.material} onChange={(material) => setZone(i, { material })} allowEmpty placeholder="the layer's" /></td>
                      <td>{z.role === 'masonry'
                        ? <span className="block-size">{(['length', 'height', 'joint'] as const).map((k) => (
                          <LengthField key={k} className="layer-height" metres={z.block?.[k]} placeholder={formatLength(DEFAULT_BLOCK[k])} noUnit={k !== 'joint'} min={0}
                            title={k === 'length' ? 'Block length' : k === 'height' ? 'Block height' : 'Joint'}
                            onCommit={(m) => { if (m != null) setZone(i, { block: { ...(z.block ?? DEFAULT_BLOCK), [k]: m } }); }} />))}</span>
                        : <NumberField value={z.rebar} placeholder="100" suffix="kg/m³" min={0} blank onCommit={(n) => setZone(i, { rebar: n })} />}</td>
                      <td className="row-tools">
                        <button type="button" className="icon mini" title="Remove" aria-label="Remove" onClick={() => setZones(zones.filter((_, k) => k !== i))}><Trash2 size={12} /></button>
                      </td>
                    </tr>
  );
  const zoneJson = zones.map(fromRow);
  const setZone = (i: number, patch: Partial<ZoneRow>) => setZones(zones.map((z, k) => (k === i ? { ...z, ...patch } : patch.rest ? { ...z, rest: false } : z)));
  const defaultZones = () => {
    const d = (info?.catalogs['architecture.defaultZones'] as unknown as ZoneJson[] | undefined) ?? [];
    const core = rows.find((r) => r.core)?.material ?? 'Brick';
    setZones(d.map((z) => toRow(z.key === 'masonry' ? { ...z, material: core } : z, (x) => x)));
  };

  const save = async () => {
    const sweepList = sweeps.map(sweepJson);
    if (editing) await execute('architecture.updateWallType', { id: editing, name, layers, zones: zoneJson, lintels, sweeps: sweepList, finishedFloor, endShape: endShape && endShape.shape !== 'straight' ? endShape : null, ...(JSON.stringify(shaped(topShape)) !== loadedEdges.current.top && { topShape: shaped(topShape) }), ...(JSON.stringify(shaped(bottomShape)) !== loadedEdges.current.bottom && { bottomShape: shaped(bottomShape) }), ...lean, ...taper });
    if (editing) loadedEdges.current = { top: JSON.stringify(shaped(topShape)), bottom: JSON.stringify(shaped(bottomShape)) };
    else {
      const r = await execute('architecture.createWallType', { name, layers, zones: zoneJson, lintels, sweeps: sweepList, ...(finishedFloor != null && { finishedFloor }), ...(endShape && endShape.shape !== 'straight' && { endShape }), ...(shaped(topShape) && { topShape }), ...(shaped(bottomShape) && { bottomShape }), ...(lean.lean != null && lean), ...(taper.thicknessTop != null && taper), ...(draft.length ? { params: draftJson(draft) } : {}) }) as { id?: string } | null;
      if (r?.id) { setDraft([]); setEditing(r.id); useUi.setState({ wallTypeId: r.id }); }
    }
    // The sweeps as saved, with the keys the engine gave the new ones: saved again, the walls keep the same sweeps.
    const saved = editing ? useSession.getState().nodes.get(editing) : undefined;
    if (saved) setSweeps(sweepRows(saved.props.sweeps, (id) => materialName({ nodes: useSession.getState().nodes, relations: useSession.getState().relations }, id)));
  };
  const use = (id: string) => { useUi.setState({ wallTypeId: id }); };

  const typeList = (
    <ul className="type-list">
      {types.map((t) => (
        <li key={t.id}>
          <button type="button" className={`tree-item${editing === t.id ? ' on' : ''}`} onClick={() => setEditing(t.id)}>
            {t.name}<span className="muted small"> · {relatedOf(model, t.id, 'IfcRelDefinesByType').length} walls{current === t.id ? ' · drawing' : ''}</span>
          </button>
        </li>
      ))}
      <li><button type="button" className={`tree-item${editing === null ? ' on' : ''}`} onClick={() => setEditing(null)}><Plus size={12} /> New type</button></li>
      <li><TypeFiles kind="wall" onImported={(names) => { const t = ofClass(useSession.getState(), 'IfcWallType').find((n) => n.name === names[0]); if (t) setEditing(t.id); }} /></li>
    </ul>
  );
  const previewOf = <TypePreview typeClass="IfcWallType" type={{ ...(editing ? { id: editing } : {}), name: name.trim() || 'Preview', layers, zones: zoneJson, lintels, sweeps: sweeps.map(sweepJson) }} highlight={hover} faces />;
  if (frameOn) {
    const summaries = wallSummaries({ rows, zones, sweeps, finishedFloor, endShape, topShape, bottomShape, lean, taper });
    // A layer's other fields, under its row when its chevron is open: the same fields as the old table's columns.
    const layerDetails = (r: Row, i: number) => (
      <>
        <label className="field-line"><span className="eyebrow" title="How high the layer goes over the wall's base; empty: the whole height">Layer from</span><LengthField className="layer-height" testId="layer-from" metres={r.from} placeholder="0" readOnly={r.core} noUnit blank min={0} onCommit={(m) => set(i, { from: m })} /></label>
        <label className="field-line"><span className="eyebrow" title="How high the layer goes over the wall's base; empty: the whole height">Layer up to</span><LengthField className="layer-height" testId="layer-to" metres={r.to} placeholder="wall top" readOnly={r.core} noUnit blank min={0} onCommit={(m) => set(i, { to: m })} /></label>
        <label className="field-line"><span className="eyebrow" title={CATEGORY_TIP}>Category</span><LayerCategory value={r.category} onChange={(category) => set(i, { category })} /></label>
        <div className="field-line"><span className="eyebrow" title={EXTEND_TIP}>Into floors</span><span className="layer-extend">
          <label title="Down: through the layers of the floor the wall stands on ranked under this one"><input type="checkbox" data-testid="layer-extend-down" checked={r.down} onChange={(e) => set(i, { down: e.target.checked })} />↓</label>
          <label title="Up: through the lower layers of the floor over the wall ranked under this one"><input type="checkbox" data-testid="layer-extend-up" checked={r.up} onChange={(e) => set(i, { up: e.target.checked })} />↑</label></span></div>
        <label className="field-line"><span className="eyebrow" title={WRAPS_TIP}>Wraps at ends</span><input type="checkbox" data-testid="layer-wraps" title={WRAPS_TIP} checked={r.wraps} disabled={r.core} onChange={(e) => set(i, { wraps: e.target.checked })} /></label>
        <label className="field-line"><span className="eyebrow">Note</span><Cell className="layer-note" testId="layer-note" value={r.note} placeholder="—" title="How the layer is laid in this build-up (a build-up tag writes it)" onCommit={(t) => set(i, { note: t })} /></label>
        <label className="field-line"><span className="eyebrow" title={DECLARED_R_TIP}>Declared R</span><LayerDeclaredR value={r.thermalResistance} onCommit={(n) => set(i, { thermalResistance: n })} /></label>
        <label className="field-line"><span className="eyebrow" title={DECLARED_SD_TIP}>Declared sd</span><LayerDeclaredSd value={r.declaredSd} onCommit={(n) => set(i, { declaredSd: n })} /></label>
        {pensOpen.has(i) && (
          <div className="layer-parts"><span className="eyebrow" title={LAYER_PENS_TIP}>{t('Pens by scale')} · {r.material || '—'}</span>
            <LayerPens id={`${editing ?? 'new'}:${i}`} graphics={r.graphics} onChange={(graphics) => set(i, { graphics })} /></div>
        )}
        {(r.bridge || (framing && r.core)) && <div className="layer-parts"><LayerBridgeRow value={r.bridge} framing={r.core ? framing : null} onChange={(bridge) => set(i, { bridge })} /></div>}
        {!r.core && r.parts.length > 0 && (
          <div className="layer-parts" data-i18n-ctx="finish">
            <span className="muted small">Up its height, from {r.from ? formatLength(r.from) : 'the bottom'}:</span>
            {r.parts.map((p, k) => (
              <span key={k} className="layer-part" data-testid="layer-part">
                <MaterialPicker value={p.material} onChange={(material) => setPart(i, k, { material })} />
                <MaterialHatchButton material={p.material} from={hatchFrom} />
                <LengthField className="layer-height" metres={p.height} min={0} title="How high this piece goes" onCommit={(m) => { if (m != null && m > 0) setPart(i, k, { height: m }); }} />
                <button type="button" className="icon mini" title="Remove the piece" aria-label="Remove the piece" onClick={() => set(i, { parts: r.parts.filter((_, j) => j !== k) })}><X size={11} /></button>
              </span>
            ))}
            <span className="muted small">then {r.material || 'the layer\'s material'} to {r.to ? formatLength(r.to) : 'the top'}</span>
          </div>
        )}
      </>
    );
    // Each tool in a column of its own (forum topic 571): a layer without one (the core has no pieces up its height) leaves its cell empty.
    const layerTools: LayerToolColumn<Row>[] = [
      { id: 'piece', title: "Another material up the layer's height (tiles to 2.10 m, the layer's own above)", cell: (r, i, reveal) => r.core ? null : <button type="button" className="icon mini" data-testid="layer-part-add" title="Another material up the layer's height (tiles to 2.10 m, the layer's own above)" aria-label="Another material up the layer's height (tiles to 2.10 m, the layer's own above)"
          onClick={() => { set(i, { parts: [...r.parts, { material: 'Ceramic tiles', height: r.parts.length === 0 ? 2.1 : 0.5 }] }); reveal(); }}><Layers size={11} /></button> },
      { id: 'pens', title: LAYER_PENS_TIP, cell: (r, i, reveal) => <button type="button" className={`icon mini${hasOwnPens(r.graphics) || pensOpen.has(i) ? ' on' : ''}`} data-testid="layer-pens-toggle" title={LAYER_PENS_TIP} aria-label="Pens by scale"
          onClick={() => { if (!pensOpen.has(i)) reveal(); setPensOpen((s) => { const n = new Set(s); if (n.has(i)) n.delete(i); else n.add(i); return n; }); }}><PenLine size={11} /></button> },
      { id: 'studs', title: BRIDGE_TIP, cell: (r, i, reveal) => framing && r.core ? null : <button type="button" className={`icon mini${r.bridge ? ' on' : ''}`} data-testid="layer-bridge-toggle" title={BRIDGE_TIP} aria-label="Studs through the layer"
          onClick={() => { if (!r.bridge) reveal(); set(i, { bridge: r.bridge ? null : newBridge() }); }}><Columns3 size={11} /></button> },
    ];
    const group = (tab: string, id: string, content: React.ReactNode, defaultOpen = false) => {
      const def = WALL_TABS.find((x) => x.id === tab)?.groups.find((g) => g.id === id);
      return <FrameGroup key={id} id={`wallTypes.${id}`} title={def?.title ?? id} summary={summaries[id]} defaultCollapsed={defaultOpen ? false : def?.collapsed}>{content}</FrameGroup>;
    };
    const frameTabs = [
      { id: 'layers', label: 'Layers', content: (<>
        {group('layers', 'layers', (<>
          <p className="muted small" data-testid="wall-face-note">Layers 1 to n from the R face (right of the drawn direction) to the L face. Wall drawn anticlockwise: R is the exterior, L the interior. The core carries the wall&apos;s axis.</p>
          <WallLayersLegend layers={rows} />
          <FrameLayerStack id="wall" rows={rows} hover={hover} onHover={setHover} faces={['R face', 'L face']}
            material={(r, i) => <><MaterialPicker value={r.material} onChange={(material) => set(i, { material })} /><MaterialPick value={r.material} onChange={(material) => set(i, { material })} /></>}
            hatch={(r) => <MaterialHatchButton material={r.material} from={hatchFrom} />}
            thickness={(r, i) => <LayerThickness model={model} material={r.material} metres={r.thickness} onCommit={(m) => set(i, { thickness: m })} />}
            priority={(r, i) => <NumberField className="layer-priority" testId="layer-priority" value={r.priority} placeholder={String(layerRankHint(model, r.material, r.core))} blank min={0} max={100} integer
              title="Where walls join, a layer goes on through the other wall's layers of a lower priority and stops at the first as high or higher; empty: its material's priority in the cut order, else 50 for the core and 0 for the rest" onCommit={(n) => set(i, { priority: n })} />}
            onCore={(i) => setRows(setCore(rows, i))} onMove={move} onRemove={(i) => setRows(removeLayer(rows, i))} onAdd={() => setRows(addLayer(rows, layer('Plaster', 0.015)))} onReverse={() => void reverse()}
            details={layerDetails} toolColumns={layerTools} total={formatLength(total)} />
        </>))}
        {group('layers', 'zones', (<>
          <div className="row"><span className="muted small">bottom to top · they divide the core</span><span className="grow" />
            {zones.length === 0
              ? <button type="button" className="btn small" onClick={defaultZones}>First course, masonry, ring beam</button>
              : <button type="button" className="btn small" onClick={() => setZones([])}>No zones</button>}</div>
          {zones.length > 0 && (
            <table className="layer-edit zones">
              <thead><tr><th>Zone</th><th>Role</th><th>Height</th><th>Rest</th><th>Material</th><th>Block L × H / joint · kg/m³</th><th /></tr></thead>
              <tbody>{zones.map((z, i) => zoneRow(z, i))}</tbody>
            </table>
          )}
          {zones.length > 0 && <button type="button" className="btn small" onClick={() => setZones([...zones, { key: '', name: 'Zone', role: 'masonry', height: 0.25, rest: false, material: 'Brick', block: null, rebar: null }])}><Plus size={12} />Zone</button>}
        </>))}
        {group('layers', 'sweeps', <WallTypeSweeps rows={sweeps} onChange={setSweeps} />)}
      </>) },
      { id: 'geometry', label: 'Geometry', content: (<>
        {group('geometry', 'floor', (<>
          <FrameRow label="Finished floor above base" title={FLOOR_TIP}><LengthField metres={finishedFloor} min={0} max={1} blank testId="type-finished-floor" title={FLOOR_TIP} onCommit={setFinishedFloor} /></FrameRow>
          <FrameRow label="Free ends" title={END_TIP}><EndShapeField testId="type-end-shape" value={endShape} onChange={setEndShape} /></FrameRow>
          <FrameRow label="Shape at top" title={TOP_TIP}><EdgeShapeField testId="type-wrap-top" value={topShape} onChange={setTopShape} /></FrameRow>
          <FrameRow label="Shape at bottom" title={BOTTOM_TIP}><EdgeShapeField bottom testId="type-wrap-bottom" value={bottomShape} onChange={setBottomShape} /></FrameRow>
        </>))}
        {group('geometry', 'lean', (<><TypeLeanFields value={lean} onChange={setLean} /><TypeTaperFields value={taper} onChange={setTaper} layers={rows.map((r) => r.material)} /></>))}
        {group('geometry', 'top', editing ? <WallTypeTop typeId={editing} /> : <p className="muted small">Save the type to set where its walls go up to.</p>)}
      </>) },
      { id: 'openings', label: 'Openings', content: (<>
        {group('openings', 'closure', editing
          ? <FrameRow label="Openings' closure" title={CLOSURE_TIP}><ClosureField ids={[editing]} testId="type-closure" empty="The reveal as each door or window type says" value={(() => { const v = types.find((t) => t.id === editing)?.props.closureId; return typeof v === 'string' ? v : null; })()} /></FrameRow>
          : <p className="muted small">Save the type to choose how its layers finish at doors and windows.</p>, true)}
        {group('openings', 'lintels', <LintelRuleEditor rule={lintels} onChange={(r) => setLintels(r ?? DEFAULT_RULE)} />)}
      </>) },
      { id: 'data', label: 'Data', content: (<>
        {group('data', 'identity', (<><TypeMarkField typeId={editing} /><TypeStructuralField typeId={editing} /></>))}
        {group('data', 'assembly', editing && nodes.get(editing) ? <FrameRow label="Assembly data"><WallDataButton type={nodes.get(editing)!} /></FrameRow> : <p className="muted small">Save the type to give it assembly data (U-value, Rw, fire rating, vapour control).</p>)}
        {group('data', 'params', (<>
          <p className="muted small">every wall of the type has them (IsExternal, FireRating); an instance default is each wall&apos;s own copy</p>
          {editing && nodes.get(editing) ? <ParamsSection node={nodes.get(editing)!} ids={() => [editing]} isType /> : <DraftParams typeClass="IfcWallType" params={draft} onChange={setDraft} />}
        </>))}
      </>) },
    ];
    return (
      <DialogFrame id="wallTypes" title="Wall types" onClose={close}
        rail={[{ id: 'types', label: 'Types', icon: <List size={15} /> }]} browser={() => typeList}
        centre={(<>
          <div className="dframe-head-fields">
            <label className="field-line"><span className="eyebrow">Type name</span><input value={name} placeholder="(from its core and thickness)" onChange={(e) => setName(e.target.value)} /></label>
            <TypeListActions id={editing} onDuplicated={setEditing} {...endsOf(types, editing)} />
          </div>
          <FrameTabs id="wallTypes" label="Settings" tabs={frameTabs} active={fs.tab} onSelect={(tab) => updateFs((x) => withTab(x, tab))} />
        </>)}
        preview={previewOf}
        footer={(
          <ActionBar status={error}>
            {editing && <SaveTypeToLibrary ids={[editing]} />}
            {editing && <button type="button" className="btn" title="Delete the type (refused while elements use it)" onClick={() => void deleteType(editing).then((ok) => { if (ok) setEditing(null); })}><Trash2 size={14} />Delete type</button>}
            {editing && <button type="button" className="btn" onClick={() => use(editing)}>Draw with it</button>}
            <button type="button" className="btn primary" onClick={() => void save()}>{editing ? 'Save type' : 'Create type'}</button>
          </ActionBar>
        )} />
    );
  }

  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Wall types">
      <div className="dialog wide">
        <header className="dialog-head">
          <span className="panel-title">Wall types</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body split">
          <ul className="type-list">
            {types.map((t) => (
              <li key={t.id}>
                <button type="button" className={`tree-item${editing === t.id ? ' on' : ''}`} onClick={() => setEditing(t.id)}>
                  {t.name}<span className="muted small"> · {relatedOf(model, t.id, 'IfcRelDefinesByType').length} walls{current === t.id ? ' · drawing' : ''}</span>
                </button>
              </li>
            ))}
            <li><button type="button" className={`tree-item${editing === null ? ' on' : ''}`} onClick={() => setEditing(null)}><Plus size={12} /> New type</button></li>
            {/* Imported (a tester's report: into an empty list "nothing happened"): the first type brought in opened in the editor. */}
            <li><TypeFiles kind="wall" onImported={(names) => { const t = ofClass(useSession.getState(), 'IfcWallType').find((n) => n.name === names[0]); if (t) setEditing(t.id); }} /></li>
          </ul>
          <div className="type-edit">
            <label className="field-line"><span className="eyebrow">Type name</span><input value={name} placeholder="(from its core and thickness)" onChange={(e) => setName(e.target.value)} /></label>
            {/* Forum topic 192: its walls' finished floor over their base, for the sills measured from it. */}
            <label className="field-line"><span className="eyebrow" title={FLOOR_TIP}>Finished floor above base</span><LengthField metres={finishedFloor} min={0} max={1} blank testId="type-finished-floor" title={FLOOR_TIP} onCommit={setFinishedFloor} /></label>
            {/* Forum topic 396 (decision 1280; in-app report #192's wrap): the shape of its walls' free ends. */}
            <div className="field-line"><span className="eyebrow" title={END_TIP}>Free ends</span><EndShapeField testId="type-end-shape" value={endShape} onChange={setEndShape} /></div>
            {/* Forum topic 426 (decision 1831), GitHub #381 (decision 4993): its walls' free tops and bottoms wrapped or returned. */}
            <div className="field-line"><span className="eyebrow" title={TOP_TIP}>Shape at top</span><EdgeShapeField testId="type-wrap-top" value={topShape} onChange={setTopShape} /></div>
            <div className="field-line"><span className="eyebrow" title={BOTTOM_TIP}>Shape at bottom</span><EdgeShapeField bottom testId="type-wrap-bottom" value={bottomShape} onChange={setBottomShape} /></div>
            {/* Forum topic 393 (decision 1281): how its walls' layers finish at their doors and windows (each may have its own). */}
            {editing && <div className="field-line"><span className="eyebrow" title={CLOSURE_TIP}>Openings&apos; closure</span>
              <ClosureField ids={[editing]} testId="type-closure" empty="The reveal as each door or window type says" value={(() => { const v = types.find((t) => t.id === editing)?.props.closureId; return typeof v === 'string' ? v : null; })()} /></div>}
            {/* In-app report #191: its walls' lean (each wall may have its own). */}
            <TypeLeanFields value={lean} onChange={setLean} />
            {/* Its walls' thickness at the top (L2), one face plumb. */}
            <TypeTaperFields value={taper} onChange={setTaper} layers={rows.map((r) => r.material)} />
            {/* The type's mark (forum topic 177), as a door's or window's type has it. */}
            <TypeMarkField typeId={editing} />
            {/* The Structural tick on the type (docs/plan-structural-usage.md): its elements that say nothing take it. */}
            <TypeStructuralField typeId={editing} />
            {/* Its assembly data (forum topics 411 and 412, decision 1670): U-value (empty: the layers' own, greyed), Rw, fire rating, vapour control. */}
            {editing && nodes.get(editing) ? <div className="field-line"><span className="eyebrow">Assembly data</span><WallDataButton type={nodes.get(editing)!} /></div> : null}
            {/* Duplicate, and the type's place in every list of wall types (forum #71). */}
            <TypeListActions id={editing} onDuplicated={setEditing} {...endsOf(types, editing)} />
            <p className="muted small" data-testid="wall-face-note">Layers 1 to n from the R face (right of the drawn direction) to the L face, as in the picture. Wall drawn anticlockwise: R is the exterior, L the interior. The core carries the wall's axis.</p>
            <WallLayersLegend layers={rows} />
            <TypePreview typeClass="IfcWallType" type={{ ...(editing ? { id: editing } : {}), name: name.trim() || 'Preview', layers, zones: zoneJson, lintels, sweeps: sweeps.map(sweepJson) }} highlight={hover} faces />
            <table className="layer-edit">
              <thead><tr><th>Material</th><th>Hatch</th><th>Thickness</th><th>Core</th><th title="How high the layer goes over the wall's base; empty: the whole height">Layer from</th><th title="How high the layer goes over the wall's base; empty: the whole height">Layer up to</th><th title="Where walls join, a layer goes on through the other wall's layers of a lower priority and stops at the first as high or higher; empty: its material's priority in the cut order, else 50 for the core and 0 for the rest">Priority</th><th title={CATEGORY_TIP}>Category</th><th title={EXTEND_TIP}>Into floors</th><th title={WRAPS_TIP}>Wraps</th><th title="How the layer is laid in this build-up (a build-up tag writes it)">Note</th><th title={DECLARED_R_TIP}>R</th><th title={DECLARED_SD_TIP}>sd</th><th colSpan={6} /></tr></thead>
              <tbody>
                {rows.map((r, i) => [
                  <tr key={i} onMouseEnter={() => setHover(i)} onMouseLeave={() => setHover(null)} className={hover === i ? 'lit' : undefined}>
                    <td><span className="layer-material"><MaterialPicker value={r.material} onChange={(material) => set(i, { material })} /></span></td>
                    <td className="layer-hatch"><MaterialHatchButton material={r.material} from={hatchFrom} /></td>
                    <td className="num"><LayerThickness model={model} material={r.material} metres={r.thickness} onCommit={(m) => set(i, { thickness: m })} /></td>
                    <td><input type="radio" name="core" checked={r.core} onChange={() => set(i, { core: true })} /></td>
                    <td><LengthField className="layer-height" testId="layer-from" metres={r.from} placeholder="0" readOnly={r.core} noUnit blank min={0} onCommit={(m) => set(i, { from: m })} /></td>
                    <td><LengthField className="layer-height" testId="layer-to" metres={r.to} placeholder="wall top" readOnly={r.core} noUnit blank min={0} onCommit={(m) => set(i, { to: m })} /></td>
                    <td><NumberField className="layer-priority" testId="layer-priority" value={r.priority} placeholder={String(layerRankHint(model, r.material, r.core))} blank min={0} max={100} integer
                      title="Where walls join, a layer goes on through the other wall's layers of a lower priority and stops at the first as high or higher; empty: its material's priority in the cut order, else 50 for the core and 0 for the rest" onCommit={(n) => set(i, { priority: n })} /></td>
                    <td><LayerCategory value={r.category} onChange={(category) => set(i, { category })} /></td>
                    <td className="layer-extend">
                      <label title="Down: through the layers of the floor the wall stands on ranked under this one, to the top of the first ranked as high or higher"><input type="checkbox" data-testid="layer-extend-down" checked={r.down} onChange={(e) => set(i, { down: e.target.checked })} />↓</label>
                      <label title="Up: through the lower layers of the floor over the wall ranked under this one, to the underside of the first ranked as high or higher"><input type="checkbox" data-testid="layer-extend-up" checked={r.up} onChange={(e) => set(i, { up: e.target.checked })} />↑</label>
                    </td>
                    <td><input type="checkbox" data-testid="layer-wraps" title={WRAPS_TIP} checked={r.wraps} disabled={r.core} onChange={(e) => set(i, { wraps: e.target.checked })} /></td>
                    <td><Cell className="layer-note" testId="layer-note" value={r.note} placeholder="—" title="How the layer is laid in this build-up (a build-up tag writes it)" onCommit={(t) => set(i, { note: t })} /></td>
                    <td><LayerDeclaredR value={r.thermalResistance} onCommit={(n) => set(i, { thermalResistance: n })} /></td>
                    <td><LayerDeclaredSd value={r.declaredSd} onCommit={(n) => set(i, { declaredSd: n })} /></td>
                    {/* Each tool in a column of its own (forum topic 571): one that does not apply to the layer leaves its cell empty, so the core's row lines up. */}
                    <td className="row-tool"><button type="button" className="icon mini" title="Up" aria-label="Up" disabled={i === 0} onClick={() => move(i, -1)}><ArrowUp size={12} /></button></td>
                    <td className="row-tool"><button type="button" className="icon mini" title="Down" aria-label="Down" disabled={i === rows.length - 1} onClick={() => move(i, 1)}><ArrowDown size={12} /></button></td>
                    <td className="row-tool">{!r.core && <button type="button" className="icon mini" data-testid="layer-part-add" title="Another material up the layer's height (tiles to 2.10 m, the layer's own above)" aria-label="Another material up the layer's height (tiles to 2.10 m, the layer's own above)"
                      onClick={() => set(i, { parts: [...r.parts, { material: 'Ceramic tiles', height: r.parts.length === 0 ? 2.1 : 0.5 }] })}><Layers size={12} /></button>}</td>
                    <td className="row-tool"><button type="button" className={`icon mini${hasOwnPens(r.graphics) || pensOpen.has(i) ? ' on' : ''}`} data-testid="layer-pens-toggle" title={LAYER_PENS_TIP} aria-label="Pens by scale"
                      onClick={() => setPensOpen((s) => { const n = new Set(s); if (n.has(i)) n.delete(i); else n.add(i); return n; })}><PenLine size={12} /></button></td>
                    {/* Forum topic 412: studs through the layer, for its U-value. */}
                    <td className="row-tool">{!(framing && r.core) && <button type="button" className={`icon mini${r.bridge ? ' on' : ''}`} data-testid="layer-bridge-toggle" title={BRIDGE_TIP} aria-label="Studs through the layer"
                      onClick={() => set(i, { bridge: r.bridge ? null : newBridge() })}><Columns3 size={12} /></button>}</td>
                    <td className="row-tool"><button type="button" className="icon mini" title="Remove" aria-label="Remove" onClick={() => setRows(rows.filter((_, k) => k !== i))}><Trash2 size={12} /></button></td>
                  </tr>,
                  pensOpen.has(i) && (
                    <tr key={`${i}-pens`} className="layer-parts">
                      <td colSpan={WALL_LAYER_COLUMNS}>
                        <span className="eyebrow" title={LAYER_PENS_TIP}>{t('Pens by scale')} · {r.material || '—'}</span>
                        <LayerPens id={`${editing ?? 'new'}:${i}`} graphics={r.graphics} onChange={(graphics) => set(i, { graphics })} />
                      </td>
                    </tr>
                  ),
                  (r.bridge || (framing && r.core)) && (
                    <tr key={`${i}-bridge`} className="layer-parts">
                      <td colSpan={WALL_LAYER_COLUMNS}><LayerBridgeRow value={r.bridge} framing={r.core ? framing : null} onChange={(bridge) => set(i, { bridge })} /></td>
                    </tr>
                  ),
                  !r.core && r.parts.length > 0 && (
                    <tr key={`${i}-parts`} className="layer-parts">
                      <td colSpan={WALL_LAYER_COLUMNS} data-i18n-ctx="finish">
                        <span className="muted small">Up its height, from {r.from ? formatLength(r.from) : 'the bottom'}:</span>
                        {r.parts.map((p, k) => (
                          <span key={k} className="layer-part" data-testid="layer-part">
                            <MaterialPicker value={p.material} onChange={(material) => setPart(i, k, { material })} />
                            <MaterialHatchButton material={p.material} from={hatchFrom} />
                            <LengthField className="layer-height" metres={p.height} min={0} title="How high this piece goes" onCommit={(m) => { if (m != null && m > 0) setPart(i, k, { height: m }); }} />
                            <button type="button" className="icon mini" title="Remove the piece" aria-label="Remove the piece" onClick={() => set(i, { parts: r.parts.filter((_, j) => j !== k) })}><X size={11} /></button>
                          </span>
                        ))}
                        <span className="muted small">then {r.material || 'the layer\'s material'} to {r.to ? formatLength(r.to) : 'the top'}</span>
                      </td>
                    </tr>
                  ),
                ])}
                <tr className="total"><td>Total</td><td /><td className="num">{formatLength(total)}</td><td colSpan={WALL_LAYER_COLUMNS - 3} /></tr>
              </tbody>
            </table>
            <WallTypeSweeps rows={sweeps} onChange={setSweeps} />
            <div className="row">
              <span className="eyebrow">Zones in height</span>
              <span className="muted small">bottom to top · they divide the core</span>
              <span className="grow" />
              {zones.length === 0
                ? <button type="button" className="btn" onClick={defaultZones}>First course, masonry, ring beam</button>
                : <button type="button" className="btn" onClick={() => setZones([])}>No zones</button>}
            </div>
            {zones.length > 0 && (
              <table className="layer-edit zones">
                <thead><tr><th>Zone</th><th>Role</th><th>Height</th><th>Rest</th><th>Material</th><th>Block L × H / joint · kg/m³</th><th /></tr></thead>
                <tbody>
                  {zones.map((z, i) => zoneRow(z, i))}
                </tbody>
              </table>
            )}
            <LintelRuleEditor rule={lintels} onChange={(r) => setLintels(r ?? DEFAULT_RULE)} />
            {editing && <WallTypeTop typeId={editing} />}
            <div className="row">
              <span className="eyebrow">Parameters</span>
              <span className="muted small">every wall of the type has them (IsExternal, FireRating); an instance default is each wall's own copy</span>
            </div>
            {editing && nodes.get(editing)
              ? <ParamsSection node={nodes.get(editing)!} ids={() => [editing]} isType />
              : <DraftParams typeClass="IfcWallType" params={draft} onChange={setDraft} />}
            {zones.length > 0 && <button type="button" className="btn" onClick={() => setZones([...zones, { key: '', name: 'Zone', role: 'masonry', height: 0.25, rest: false, material: 'Brick', block: null, rebar: null }])}><Plus size={14} />Zone</button>}
            <div className="row">
              <button type="button" className="btn" onClick={() => setRows([...rows, layer('Plaster', 0.015)])}><Plus size={14} />Layer</button>
              <button type="button" className="btn" data-testid="reverse-layers" title="Run the layers the other way: the R face's layer goes to the L face. Walls of the type swap faces once it is saved" disabled={rows.length < 2} onClick={reverse}><ArrowUpDown size={14} />Reverse layers</button>
              <span className="grow" />
              {editing && <SaveTypeToLibrary ids={[editing]} />}
              {editing && <button type="button" className="btn" title="Delete the type (refused while elements use it)" onClick={() => void deleteType(editing).then((ok) => { if (ok) setEditing(null); })}><Trash2 size={14} />Delete type</button>}
              {editing && <button type="button" className="btn" onClick={() => use(editing)}>Draw with it</button>}
              <button type="button" className="btn primary" onClick={() => void save()}>{editing ? 'Save type' : 'Create type'}</button>
            </div>
            {error && <p className="error-text" role="alert">{error}</p>}
          </div>
        </div>
      </div>
    </div>
  );
}
