/**
 * The part's parameters (docs/plan-studio-parametric.md §3.2 and §3.3, docs/plan-parts-editor.md §4): the panel docked on the right
 * of the Parts editor, open from the start (name, value or formula, this object's own value, and a row menu holding the rarer
 * columns: type or instance, published, the measure it is a quantity as), the sizes (named sets of values to choose, add, rename,
 * delete), Flex (values changed for a preview drawn as a ghost in 3D, then Keep or Put back), and the published parameters in
 * Properties in model mode. The logic is in partParamModel.ts and partsEditorModel.ts.
 */

import { useEffect, useMemo, useRef, useState } from 'react';
import * as THREE from 'three';
import { ArrowDown, ArrowUp, ChevronDown, ChevronRight, MoreHorizontal, PencilRuler, Plus, Trash2 } from 'lucide-react';
import { create } from 'zustand';
import type { NodeDto } from '../../engine/protocol';
import type { Overlay3DProps } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { Cell } from '../../shell/cells';
import { formatLength, parseLength, unitLabel } from '../../engine/unitsStore';
import { loadAllLanguages } from '../../i18n';
import { useCameraWhile } from '../../viewport/camera';
import { runSteps } from '../../viewport/grips';
import { useScope } from '../../platform/scope';
import { setLooks } from '../../platform/looks';
import { t as tr } from '../../i18n';
import { className } from './families/familyModel';
import { classChoices, HOST_NOTE, hostNote, predefinedChoices, setClassArgs, type PartClassInfo } from './partClassModel';
import { CATEGORY_NAMES } from '../core/VisibilityDialog';
import { phrase } from '../../shell/prompts';
import { editedPartId } from './editMode';
import { PartSizes } from './PartSizes';
import { usePartTree } from './partTreeStore';
import { paramChanged } from './partTreeModel';
import {
  FLEX_OFF, MEASURE_LABELS, PARAM_KINDS, canMeasure, measureChanges, measureOptions, defaultChanges, flexChanged, flexKeepPlan, flexPreviewValues, flexSet, flexShown, groupParams, isDerived, moveTarget,
  newParam, parseCell, plainValue, previewVolume, publishedRows, unitOf, type CellInput, type FlexState, type ParamDto, type ParamKind, type PreviewDto, type PublishedRow, type ValueDto,
} from './partParamModel';

type GoodInput = Exclude<CellInput, 'bad'>;
interface ParamsUi { open: boolean; flex: FlexState; preview: PreviewDto | null; errors: Record<string, string>; menu: string | null }
export const useParamsUi = create<ParamsUi>(() => ({ open: false, flex: FLEX_OFF, preview: null, errors: {}, menu: null }));
const closeParams = () => useParamsUi.setState({ open: false, flex: FLEX_OFF, preview: null, errors: {}, menu: null });

/** The button in the tree's Parameters section that opens the table. */
export function ParamsButton() {
  const open = useParamsUi((s) => s.open);
  return (
    <button type="button" className={`btn small${open ? ' on' : ''}`} data-testid="part-params-open" title="The parameter table: values, formulas, type or instance, published, Flex"
      onClick={() => (open ? closeParams() : useParamsUi.setState({ open: true }))}><PencilRuler size={12} />Parameters…</button>
  );
}

/** A value of a kind as a cell shows it: a length in the project's unit, a bool as yes/no. */
const cellText = (v: number | string | undefined, kind: ParamKind): string => (kind === 'length' && typeof v === 'number' ? formatLength(v) : plainValue(v, kind));

/** Runs a command; the engine's refusal is put under the row it belongs to, and the result is null. */
async function run(row: string, command: string, args: Record<string, unknown>): Promise<Record<string, unknown> | null> {
  useParamsUi.setState((s) => ({ errors: { ...s.errors, [row]: '' } }));
  const r = (await execute(command, args)) as Record<string, unknown> | null;
  if (r === null) {
    const message = useSession.getState().error ?? tr('The engine refused it.');
    useParamsUi.setState((s) => ({ errors: { ...s.errors, [row]: message } }));
  }
  return r;
}

/** A cell for a parameter's value: a check box for a bool, else a text cell that reads a formula or a value. */
function ValueCell({ p, value, readOnly, onInput, testId, title }: { p: ParamDto; value: number | string; readOnly?: boolean; onInput: (i: GoodInput) => void; testId: string; title?: string }) {
  if (p.kind === 'bool') {
    return <input type="checkbox" aria-label={p.label} disabled={readOnly} checked={Number(value) !== 0} data-field={testId} onChange={(e) => onInput({ value: e.target.checked ? 1 : 0 })} />;
  }
  const suffix = p.kind === 'length' ? unitLabel() : unitOf(p);
  return (
    <Cell value={cellText(value, p.kind)} suffix={suffix || undefined} readOnly={readOnly} title={title} testId={testId} style={{ width: 82 }}
      onCommit={(text) => {
        const i = parseCell(text, p.kind, (t) => parseLength(t));
        if (i === 'bad') return false;
        if ('clear' in i) return false;
        onInput(i);
      }} />
  );
}

function RowDetails({ id, p, params }: { id: string; p: ParamDto; params: ParamDto[] }) {
  const send = (changes: Record<string, unknown>) => run(p.key, 'studio.updatePartParam', { partId: id, key: p.key, changes });
  const text = (field: 'label' | 'description' | 'group') => (v: string) => { void send({ [field]: field === 'group' && !v.trim() ? null : v }); return true; };
  const limit = (field: 'min' | 'max') => (v: string) => {
    if (!v.trim()) { void send({ [field]: null }); return true; }
    const n = p.kind === 'length' ? parseLength(v) : Number(v.replace(',', '.'));
    if (n == null || !Number.isFinite(n)) return false;
    void send({ [field]: n });
    return true;
  };
  const limitText = (n: number | undefined) => (n == null ? '' : cellText(n, p.kind));
  const up = moveTarget(params, p.key, -1), down = moveTarget(params, p.key, 1);
  return (
    <tr className="part-param-menu" data-part-param-menu={p.key}>
      <td colSpan={4}>
        <div className="part-param-detail">
          <label className="row part-check"><input type="checkbox" aria-label="Instance: each object has its own value" disabled={isDerived(p)} checked={p.instance} data-field="param-instance" onChange={(e) => void send({ instance: e.target.checked })} /><span title="Instance: each object has its own value; off: the part's value for all (type)">Instance: each object has its own value</span></label>
          <label className="row part-check"><input type="checkbox" aria-label="Published: shown in the object's Properties" checked={p.published} data-field="param-published" onChange={(e) => void send({ published: e.target.checked })} /><span>Published: shown in the object's Properties</span></label>
          <label className="row part-check" title="Inserted into a carcass's assembly, the placed part takes this value from the carcass's parameter of the same key"><input type="checkbox" aria-label="Follows the assembly: the carcass's value of the same key" disabled={isDerived(p) || p.kind === 'text'} checked={!!p.follows} data-field="param-follows" onChange={(e) => void send({ follows: e.target.checked })} /><span>Follows the assembly: the carcass's value of the same key</span></label>
          <label>Measure as
            <select value={p.measure ?? 'none'} aria-label="Measure as" title="A placed part gives this parameter as a quantity of that kind, for cost articles, schedules and IFC"
              disabled={!canMeasure(p.kind)} data-field="param-measure" onChange={(e) => { const changes = measureChanges(p, e.target.value); if (changes) void send(changes); }}>
              {measureOptions(p.kind).map((m) => <option key={m} value={m}>{MEASURE_LABELS[m]}</option>)}
            </select>
          </label>
          <label>Name<Cell value={p.key} testId="param-key" onCommit={(v) => { if (!v.trim()) return false; void send({ newKey: v.trim(), ...(p.label === p.key ? { label: v.trim() } : {}) }); return true; }} /></label>
          <label>Label<Cell value={p.label} testId="param-label" onCommit={text('label')} /></label>
          <label>Description<Cell value={p.description ?? ''} testId="param-description" onCommit={text('description')} /></label>
          <label>Group<Cell value={p.group ?? ''} testId="param-group" onCommit={text('group')} /></label>
          <label>Minimum<Cell value={limitText(p.min)} testId="param-min" onCommit={limit('min')} /></label>
          <label>Maximum<Cell value={limitText(p.max)} testId="param-max" onCommit={limit('max')} /></label>
          <label>Kind<select value={p.kind} data-field="param-kind" onChange={(e) => void send({ kind: e.target.value })}>{PARAM_KINDS.map((k) => <option key={k} value={k}>{KIND_LABELS[k]}</option>)}</select></label>
          <label>Unit<Cell value={p.unit ?? ''} testId="param-unit" onCommit={(v) => { void send({ unit: v.trim() }); return true; }} /></label>
          <div className="part-param-actions">
            <button type="button" className="btn small" disabled={up == null} onClick={() => up != null && void run(p.key, 'studio.movePartParam', { partId: id, key: p.key, to: up })}><ArrowUp size={12} />Move up</button>
            <button type="button" className="btn small" disabled={down == null} onClick={() => down != null && void run(p.key, 'studio.movePartParam', { partId: id, key: p.key, to: down })}><ArrowDown size={12} />Move down</button>
            <button type="button" className="btn small" data-testid="param-delete" onClick={() => void run(p.key, 'studio.removePartParam', { partId: id, key: p.key })}><Trash2 size={12} />Delete</button>
          </div>
        </div>
      </td>
    </tr>
  );
}

const KIND_LABELS: Record<ParamKind, string> = { length: 'Length', number: 'Number', angle: 'Angle', bool: 'Yes/no', text: 'Text', integer: 'Whole number' };

function ParamRowView({ id, p, params, flex, size }: { id: string; p: ParamDto; params: ParamDto[]; flex: boolean; /** The size chosen: an instance parameter's value is that size's. */ size?: string }) {
  const state = useParamsUi();
  const derived = isDerived(p);
  const ofSize = !!size && p.instance && !derived;
  const error = state.errors[p.key];
  const send = (changes: Record<string, unknown>) => run(p.key, 'studio.updatePartParam', { partId: id, key: p.key, changes });
  const flexed = p.key in state.flex.values;
  const setFlex = (v: number | string) => useParamsUi.setState((s) => ({ flex: flexSet(params, s.flex, p.key, v) }));
  const onDefault = async (i: GoodInput) => {
    if (flex) { if ('value' in i) setFlex(i.value); return; }
    if (ofSize && 'value' in i) { void run(p.key, 'studio.updatePartSize', { partId: id, name: size, values: { [p.key]: i.value } }); return; }
    const changes = defaultChanges(i, derived);
    if (!changes) return;
    const r = await send(changes);
    if (r && r.droppedValues) useParamsUi.setState((s) => ({ errors: { ...s.errors, [p.key]: tr('Some objects\' own values were dropped.') } }));
  };
  // The geometry shows this object's own value, not the part's, when it has one.
  const ownHere = !flex && !ofSize && !derived && p.instance && paramChanged(p.value, p.default);
  const menuOpen = state.menu === p.key;
  return (
    <>
      <tr data-part-param-row={p.key} className={`${flexed ? 'flexed' : ''}${derived ? ' derived' : ''}`}>
        <td title={p.description || p.key}><span data-no-i18n>{p.label}</span>{p.label !== p.key && <span className="muted small"> <span data-no-i18n>{p.key}</span></span>}</td>
        <td>
          {derived && !flex
            ? <span className="muted" title={`= ${p.formula ?? ''}`} data-testid="param-derived" data-no-i18n>{cellText(p.value, p.kind)}</span>
            : <ValueCell p={p} value={flex ? flexShown(p, state.flex) : ofSize ? p.value : p.default} readOnly={flex && derived} testId="param-default" onInput={(i) => void onDefault(i)} />}
          {ownHere && (
            <button type="button" className="link small part-param-here" data-field="param-own-drop"
              onClick={() => void run(p.key, 'studio.setPartValues', { ids: [id], values: { [p.key]: null } })}><span>This object</span> <span data-no-i18n>{p.kind === 'bool' ? tr(Number(p.value) ? 'yes' : 'no') : cellText(p.value, p.kind)} ×</span></button>
          )}
        </td>
        <td>
          {p.kind !== 'text' && (
            <Cell value={p.formula ?? ''} className="mono" testId="param-formula" readOnly={flex} style={{ width: '100%' }} title={tr('A formula of the other parameters; a value replaces it')}
              onCommit={(text) => { const f = text.trim().replace(/^=/, '').trim(); void send({ formula: f || null }); return true; }} />
          )}
        </td>
        <td><button type="button" className="icon mini" aria-label="Row menu" title="Rename, description, limits, group, order, delete" data-field="param-menu" onClick={() => useParamsUi.setState((s) => ({ menu: s.menu === p.key ? null : p.key }))}><MoreHorizontal size={12} /></button></td>
      </tr>
      {menuOpen && !flex && <RowDetails id={id} p={p} params={params} />}
      {error && <tr><td colSpan={4}><p className="part-param-error" role="alert" data-testid="param-error" data-no-i18n>{error}</p></td></tr>}
    </>
  );
}

/** The part's parameters in the table beside the tree. */
export function PartParamsPanel() {
  // A bool typed as yes or no in any of the interface's languages (the others are fetched once, here).
  useEffect(() => { void loadAllLanguages(); }, []);
  const scope = useScope((s) => s.scope);
  const id = editedPartId(scope);
  const open = useParamsUi((s) => s.open);
  const tree = usePartTree(open ? id : null);
  const { flex, preview } = useParamsUi();
  const [kind, setKind] = useState<ParamKind>('length');
  const [collapsed, setCollapsed] = useState<Record<string, boolean>>({});
  // The panel is there from the start of the edit, and put away with it.
  useEffect(() => { if (id) useParamsUi.setState({ open: true }); else closeParams(); }, [id]);
  const params = useMemo(() => (tree?.params ?? []) as unknown as ParamDto[], [tree]);
  const groups = useMemo(() => groupParams(params), [params]);
  // The preview, asked a moment after the last change.
  const wanted = flexPreviewValues(params, flex);
  const wantedKey = JSON.stringify(wanted);
  useEffect(() => {
    if (!id || !flex.on) return;
    if (!wanted) { useParamsUi.setState({ preview: null }); return; }
    let live = true;
    const timer = setTimeout(() => {
      void query<PreviewDto>('studio.partPreview', { id, values: wanted }).then((r) => { if (live) useParamsUi.setState({ preview: r ?? { ok: false, reason: useSession.getState().error ?? tr('The engine could not preview it.') } }); });
    }, 250);
    return () => { live = false; clearTimeout(timer); };
  }, [id, flex.on, wantedKey]); // eslint-disable-line react-hooks/exhaustive-deps
  // While the ghost shows, the real part is drawn faded (as the scope fades the rest); restored on Keep, Put back or leaving.
  const ghostShown = !!id && flex.on && !!preview?.ok;
  useEffect(() => {
    if (!ghostShown || !id) return;
    setLooks('part-flex', { [id]: { opacity: 0.25 } });
    return () => setLooks('part-flex', {});
  }, [ghostShown, id]);
  if (!id || !open) return null;
  const changed = flexChanged(params, flex);
  const volume = previewVolume(preview);
  const keep = async () => {
    const plan = flexKeepPlan(params, flex);
    // What was tried is the part's from now on; an own value of this object in its way is let go.
    const own = Object.keys(plan.instance);
    const steps = [
      ...(own.length ? [{ command: 'studio.setPartValues', args: { ids: [id], values: Object.fromEntries(own.map((k) => [k, null])) } }] : []),
      ...own.map((key) => ({ command: 'studio.updatePartParam', args: { partId: id, key, changes: { default: plan.instance[key] } } })),
      ...plan.defaults.map((d) => ({ command: 'studio.updatePartParam', args: { partId: id, key: d.key, changes: { default: d.value } } })),
    ];
    const r = await runSteps(steps);
    if (r === null && steps.length) { useParamsUi.setState((s) => ({ errors: { ...s.errors, '': useSession.getState().error ?? tr('The engine refused it.') } })); return; }
    useParamsUi.setState({ flex: { on: true, values: {} }, preview: null });
  };
  return (
    <aside className="panel props part-params-panel" aria-label="Parameters" data-testid="part-params">
      <div className="panel-head part-params-head">
        <span className="panel-title">Parameters</span>
        <span className="row">
          <label className={`cad-toggle${flex.on ? ' on' : ''}`} title="Flex: change values to see the part change as a ghost, then keep them or put them back"><input type="checkbox" checked={flex.on} data-testid="part-flex"
            onChange={(e) => useParamsUi.setState({ flex: e.target.checked ? { on: true, values: {} } : FLEX_OFF, preview: null, menu: null })} /> Flex</label>
        </span>
      </div>
      {!tree && <p className="muted small">Reading the part…</p>}
      {tree && !flex.on && <PartCategory typeId={tree.partTypeId} />}
      {tree && !flex.on && <PartSizes tree={tree} />}
      {tree && (
        <table className="part-params wide">
          <thead><tr><th>Name</th><th>Value</th><th>Formula</th><th /></tr></thead>
          <tbody>
            {groups.map((g) => (
              <ParamGroupRows key={g.group} name={g.group} folded={!!collapsed[g.group]} onFold={() => setCollapsed((c) => ({ ...c, [g.group]: !c[g.group] }))}
                rows={g.rows.map((p) => <ParamRowView key={p.key} id={id} p={p} params={params} flex={flex.on} size={tree?.size ?? undefined} />)} />
            ))}
          </tbody>
        </table>
      )}
      {tree && !params.length && <p className="muted small">None.</p>}
      {tree && !flex.on && (
        <div className="row part-param-add">
          <select value={kind} aria-label="Kind" data-field="param-new-kind" onChange={(e) => setKind(e.target.value as ParamKind)}>{PARAM_KINDS.map((k) => <option key={k} value={k}>{KIND_LABELS[k]}</option>)}</select>
          <button type="button" className="btn small" data-testid="param-add" onClick={() => void run('', 'studio.addPartParam', { partId: id, param: newParam(params, kind) })}><Plus size={12} />Parameter</button>
        </div>
      )}
      {useParamsUi.getState().errors[''] && <p className="part-param-error" role="alert" data-no-i18n>{useParamsUi.getState().errors['']}</p>}
      {flex.on && (
        <div className="part-flex" data-testid="part-flex-bar">
          <span className="muted small">{changed.length ? tr('The ghost shows the part with the changed values.') : tr('Change a value to see the part flex.')}</span>
          {preview && !preview.ok && <p className="part-param-error" role="alert" data-testid="flex-reason" data-no-i18n>{preview.reason ?? tr('That does not give a part.')}</p>}
          {volume != null && <span className="small" data-testid="flex-volume">{tr('Volume')} <span data-no-i18n>{formatVolume(volume)}</span></span>}
          <span className="row">
            <button type="button" className="btn small primary" data-testid="flex-keep" disabled={!changed.length || (preview != null && !preview.ok)} onClick={() => void keep()}>Keep</button>
            <button type="button" className="btn small" data-testid="flex-put-back" disabled={!changed.length} onClick={() => useParamsUi.setState({ flex: { on: true, values: {} }, preview: null })}>Put back</button>
          </span>
        </div>
      )}
    </aside>
  );
}

/**
 * What the part is in the project and in IFC (Revit's family category; stage P5, docs/plan-parts-editor-window.md §4.4): its IFC class and
 * predefined type, each one undo step (`studio.setPartClass`), and its category in drawings and Visibility / Graphics, which follows the
 * class. The editor is the same for every class; a class that stands in a host only says that hosted placing comes later (P5b).
 */
function PartCategory({ typeId }: { typeId?: string }) {
  const version = useSession((s) => s.version);
  const [info, setInfo] = useState<PartClassInfo | null>(null);
  useEffect(() => {
    if (!typeId) { setInfo(null); return; }
    let live = true;
    void query<PartClassInfo>('studio.partClass', { id: typeId }).then((r) => { if (live) setInfo(r ?? null); });
    return () => { live = false; };
  }, [typeId, version]);
  if (!typeId || !info) return null;
  const set = async (change: { ifcClass: string } | { predefinedType: string }) => {
    const r = await execute('studio.setPartClass', setClassArgs(typeId, change)) as { dropped?: string } | null;
    const e = useSession.getState().error;
    if (e) notify(e);
    else if (r?.dropped) notify(phrase('{type} is not a predefined type of this class: taken away.', { type: r.dropped }));
  };
  const note = hostNote(info.ifcClass);
  const predefined = predefinedChoices(info);
  return (
    <div className="part-category" data-testid="part-class">
      <label className="row"><span className="muted small">IFC class</span>
        <select value={info.ifcClass} data-field="part-editor-class" onChange={(e) => void set({ ifcClass: e.target.value })}>
          {classChoices(info.ifcClass).map((c) => <option key={c} value={c}>{className(c)}</option>)}
        </select></label>
      {predefined.length > 0 && (
        <label className="row"><span className="muted small">Predefined type</span>
          <select value={info.predefinedType ?? ''} data-field="part-editor-predefined" onChange={(e) => void set({ predefinedType: e.target.value })}>
            <option value="">None</option>
            {predefined.map((p) => <option key={p} value={p} data-no-i18n>{p}</option>)}
          </select></label>
      )}
      <p className="row small"><span className="muted">Category</span> <span data-field="part-editor-category">{tr(CATEGORY_NAMES[info.category] ?? info.category)}</span></p>
      {note && <p className="muted small" data-testid="part-host-note">{HOST_NOTE[note]}</p>}
    </div>
  );
}

const formatVolume = (m3: number): string => `${Math.round(m3 * 1e4) / 1e4} m³`;

function ParamGroupRows({ name, folded, onFold, rows }: { name: string; folded: boolean; onFold: () => void; rows: React.ReactNode[] }) {
  return (
    <>
      {name !== '' && <tr className="part-param-group"><td colSpan={4}><button type="button" className="link" onClick={onFold}>{folded ? <ChevronRight size={12} /> : <ChevronDown size={12} />}<span data-no-i18n>{name}</span></button></td></tr>}
      {!folded && rows}
    </>
  );
}

/** The flexed part as a ghost in 3D: the preview's edges, in the model's coordinates, drawn dashed over the part. */
export function PartFlex3D({ camera, canvas }: Overlay3DProps) {
  const preview = useParamsUi((s) => s.preview);
  const flexOn = useParamsUi((s) => s.flex.on && s.open);
  // Drawn again as the camera moves only while it shows something (forum topic 391, decision 4250: idle, each overlay was drawn
  // again on every moving frame, garbage the collector paused panning for).
  useCameraWhile(flexOn && !!preview?.ok);
  const cam = camera.current, r = canvas.current?.getBoundingClientRect();
  if (!flexOn || !preview?.ok || !preview.bodies || !cam || !r) return null;
  cam.updateMatrixWorld();
  const project = (x: number, y: number, z: number): [number, number] | null => {
    const v = new THREE.Vector3(x, y, z).project(cam);
    return v.z > 1 || v.z < -1 ? null : [((v.x + 1) / 2) * r.width, ((1 - v.y) / 2) * r.height];
  };
  const lines: string[] = [];
  for (const b of preview.bodies) for (const e of b.edges) {
    if (e.length < 6) continue;
    const a = project(e[0]!, e[1]!, e[2]!), c = project(e[3]!, e[4]!, e[5]!);
    if (a && c) lines.push(`M${a[0].toFixed(1)} ${a[1].toFixed(1)}L${c[0].toFixed(1)} ${c[1].toFixed(1)}`);
  }
  return (
    <svg className="grip-overlay" data-sketch3d="part-flex" style={{ pointerEvents: 'none' }}>
      <path d={lines.join('')} className="part-flex-ghost" />
    </svg>
  );
}

// ---------------------------------------------------------------- Properties, model mode

/** The part of a placed part's Properties: its published parameters (instance ones editable per object); the way into the edit mode is in the Part section above. */
export function PublishedParamsSection({ node }: { node: NodeDto }) {
  const tree = usePartTree(node.id);
  const version = useSession((s) => s.version);
  const [values, setValues] = useState<ValueDto[]>([]);
  const [error, setError] = useState('');
  // A reply that comes after another part was selected (or the section went) is not this part's.
  const current = useRef(node.id);
  current.current = node.id;
  useEffect(() => () => { current.current = ''; }, []);
  useEffect(() => {
    let live = true;
    void query<{ values: ValueDto[] }>('studio.partValues', { id: node.id }).then((r) => { if (live) setValues(r?.values ?? []); });
    return () => { live = false; };
  }, [node.id, version]);
  const rows = publishedRows((tree?.params ?? []) as unknown as ParamDto[], values);
  // The objects of the part selected with this one are changed together.
  const ids = (): string[] => {
    const sel = useUi.getState().selected, nodes = useSession.getState().nodes;
    return sel.includes(node.id) ? sel.filter((i) => nodes.get(i)?.props.operation === 'part') : [node.id];
  };
  const set = async (key: string, value: number | string | null) => {
    setError('');
    // Shown at once (a checkbox would spring back until the engine answers), put right by the refetch if refused.
    if (value != null) setValues((vs) => (vs.some((v) => v.key === key) ? vs.map((v) => (v.key === key ? { ...v, value } : v)) : [...vs, { key, value } as ValueDto]));
    const asked = node.id;
    const r = await execute('studio.setPartValues', { ids: ids(), values: { [key]: value } });
    if (current.current !== asked) return;
    if (r === null) {
      setError(useSession.getState().error ?? '');
      void query<{ values: ValueDto[] }>('studio.partValues', { id: node.id }).then((q) => { if (current.current === asked) setValues(q?.values ?? []); });
    }
  };
  return (
    <dl className="fields" data-section="part-params">
      {tree && !rows.length && <dd className="muted small">The part publishes no parameters.</dd>}
      {(tree?.sizes?.length ?? 0) > 0 && (
        <>
          <dt>Size</dt>
          <dd><select value={tree!.size ?? ''} data-field="published-size" aria-label={tr('Size')} onChange={(e) => void execute('studio.setPartSize', { ids: ids(), size: e.target.value || null })}>
            <option value="">Defaults</option>
            {tree!.sizes!.map((z) => <option key={z.name} value={z.name} data-no-i18n>{z.name}</option>)}
          </select></dd>
        </>
      )}
      {rows.map((r) => <PublishedRowView key={r.key} row={r} onSet={set} />)}
      {error && <dd><p className="part-param-error" role="alert" data-no-i18n>{error}</p></dd>}
    </dl>
  );
}

function PublishedRowView({ row, onSet }: { row: PublishedRow; onSet: (key: string, v: number | string | null) => Promise<void> }) {
  const p = { key: row.key, label: row.label, kind: row.kind, unit: row.unit || undefined } as ParamDto;
  const title = row.mode === 'derived' ? `= ${row.formula ?? ''}${row.problem ? ` (${row.problem})` : ''}` : row.description || undefined;
  return (
    <>
      <dt title={row.description || undefined} data-no-i18n>{row.label}</dt>
      <dd className="row" data-published-param={row.key}>
        {row.mode === 'own'
          ? <ValueCell p={p} value={row.value} testId={`published-${row.key}`} title={title}
              onInput={(i) => { if ('value' in i) void onSet(row.key, i.value); }} />
          : <span className="muted" title={title} data-no-i18n>{cellText(row.value, row.kind)}{row.unit && row.kind !== 'length' ? ` ${row.unit}` : ''}</span>}
        {row.mode === 'type' && <span className="badge small" title="The part's value, the same for every object">type</span>}
        {row.mode === 'derived' && <span className="badge small" title={title}>formula</span>}
      </dd>
    </>
  );
}
