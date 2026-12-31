/**
 * Furniture types (docs/plan-furniture.md, Tipurile): the project's types by kind, a new one of a kind or a copy, and the
 * type edited — its name, size, its kind's parameters and its materials by role — beside the engine's preview of it (the
 * plan symbol and the front), so what is changed is seen before it is placed. Every piece of a type follows it.
 */

import { useEffect, useMemo, useState } from 'react';
import { BookmarkPlus, ChevronDown, ChevronRight, Copy, FileUp, Library, List, Plus, Trash2, X } from 'lucide-react';
import { ActionBar, DialogFrame, FrameGroup, FrameRow, FrameTabs } from '../../shell/DialogFrame';
import { useDialogFrames, useFrameState, withTab } from '../../shell/dialogFrameState';
import { furnitureSummaries, furnitureTabs } from './furnitureFrameTabs';
import { t, useLang } from '../../i18n';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { relatedOf } from '../../engine/model';
import { deleteType } from '../core/deleteType';
import { SaveTypeToLibrary } from '../core/SaveTypeToLibrary';
import { LengthField } from '../../shell/cells';
import { KitchenUnitsEditor } from './KitchenUnitsEditor';
import { CaseworkEditor } from './CaseworkEditor';
import { ModelEditor, useModelsCatalog } from './ModelEditor';
import { SymbolPicker, useSymbolList } from '../core/symbols/SlotPicker';
import { byGroup } from './models';
import { ParamField } from './ParamField';
import { saveTypeToLibrary } from './library';
import { loadFolded, saveFolded, toggleGroup } from './typeGroupFolds';
import { cutListRows, type CaseworkCatalog } from './casework';
import {
  CHOICE_LABELS, PLAN_LEVELS, ROLE_FALLBACK, ROLE_LABELS, SIDES, TYPE_CLASS, appliesTo, chooseType, kindOf, planBox, planPaths, sizeIndex, sizeLabel, sizeOf, slotOf, slotPatch, specOf, useTypesDialog,
  type FurnitureKind, type FurnitureSpec, type KitchenLayout, type PreviewDto,
} from './furniture';

export function useKinds(): FurnitureKind[] {
  return ((useSession((s) => s.info?.catalogs['furniture.kinds']) ?? []) as unknown as FurnitureKind[]);
}

/** A casework type's boards as the cut list groups them (decision 475): the boards, then the fronts. */
function CutList({ p }: { p: PreviewDto }) {
  const rows = cutListRows(p.boards ?? []);
  return (
    <details className="casework-cutlist" data-testid="casework-cutlist">
      <summary className="small"><span>Cut list</span> <span data-no-i18n>· {rows.reduce((a, r) => a + r.count, 0)} ×</span></summary>
      <table className="small">
        <thead><tr><th>Part</th><th>Carcass</th><th>L × W × T (mm)</th><th>Count</th></tr></thead>
        <tbody>
          {rows.map((r, i) => (
            <tr key={i} className={r.front ? 'front' : undefined}>
              <td>{r.part}</td><td data-no-i18n>{r.carcass || ''}</td><td data-no-i18n>{r.size}</td><td data-no-i18n>{r.count}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </details>
  );
}

/** The sides a type's elevation symbols are set for (decision 1022). */
const SIDE_LABELS: Record<string, string> = { front: 'Front elevation', side: 'Side elevation', back: 'Back elevation' };

/** The engine's picture of a spec: the plan symbol above, the front below (its elevation symbol when it has one). */
export function FurniturePreview({ kind, spec, length }: { kind: string; spec: FurnitureSpec; length?: number }) {
  const nodes = useSession((s) => s.nodes);
  const [p, setP] = useState<PreviewDto | null>(null);
  const key = JSON.stringify(spec);
  useEffect(() => {
    let live = true;
    void query<PreviewDto>('furniture.preview', { kind, spec, length }).then((r) => { if (live) setP(r); });
    return () => { live = false; };
  }, [kind, key, length, nodes]);
  if (!p) return <div className="furniture-preview muted small">…</div>;
  const [bx, by, bw, bh] = planBox(p);
  // A model's front is its triangles (decision 477): x, z of each.
  // Its front elevation symbol (decision 1022), when it has one, is what elevations draw: shown in place of the body.
  const sym = p.frontSymbol?.length ? p.frontSymbol : null;
  const tris = sym ? [] : p.elevation ?? [];
  const fronts = sym ? [] : p.front;
  const sx = sym?.flatMap((s) => s.points.filter((_, i) => i % 2 === 0)) ?? [], sz = sym?.flatMap((s) => s.points.filter((_, i) => i % 2 === 1)) ?? [];
  const ex = [...tris.flatMap((t) => [t.points[0], t.points[2], t.points[4]]), ...sx], ez = [...tris.flatMap((t) => [t.points[1], t.points[3], t.points[5]]), ...sz];
  const fx0 = Math.min(...fronts.map((f) => f.x0), ...ex, -0.1) - 0.08, fx1 = Math.max(...fronts.map((f) => f.x1), ...ex, 0.1) + 0.08;
  const fz1 = Math.max(...fronts.map((f) => f.z1), ...ez, 0.1) + 0.08;
  const stroke = Math.max(bw, bh) / 260;
  return (
    <div className="furniture-preview" data-testid="furniture-preview">
      <svg viewBox={`${bx} ${by} ${bw} ${bh}`} className="furniture-plan" role="img" aria-label="Plan">
        {planPaths(p).map((x, i) => (
          <path key={i} d={x.d} fill="none" stroke="currentColor" strokeWidth={stroke} strokeDasharray={x.kind === 'dashed' || x.kind === 'overhead' ? `${stroke * 6} ${stroke * 4}` : undefined} />
        ))}
      </svg>
      <svg viewBox={`${fx0} ${-fz1} ${fx1 - fx0} ${fz1 + 0.04}`} className="furniture-front" role="img" aria-label="Front">
        {fronts.map((f, i) => (
          <rect key={i} x={f.x0} y={-f.z1} width={f.x1 - f.x0} height={f.z1 - f.z0} fill={f.color} stroke="rgba(0,0,0,.35)" strokeWidth={(fx1 - fx0) / 500} />
        ))}
        {tris.map((t, i) => (
          <polygon key={`e${i}`} points={`${t.points[0]},${-t.points[1]} ${t.points[2]},${-t.points[3]} ${t.points[4]},${-t.points[5]}`} fill={t.color} stroke={t.color} strokeWidth={(fx1 - fx0) / 900} strokeLinejoin="round" />
        ))}
        {sym?.map((s, i) => {
          const pts = s.points.reduce<string[]>((a, v, k) => (k % 2 === 0 ? [...a, `${v},${-s.points[k + 1]}`] : a), []).join(' ');
          return s.closed ? <polygon key={`s${i}`} points={pts} fill="none" stroke="currentColor" strokeWidth={(fx1 - fx0) / 400} data-testid="furniture-front-symbol" />
            : <polyline key={`s${i}`} points={pts} fill="none" stroke="currentColor" strokeWidth={(fx1 - fx0) / 400} data-testid="furniture-front-symbol" />;
        })}
        <line x1={fx0} x2={fx1} y1={0} y2={0} stroke="currentColor" strokeWidth={(fx1 - fx0) / 300} />
      </svg>
      <p className="muted small" data-no-i18n>{Math.round(p.width * 1000)} × {Math.round(p.depth * 1000)} × {Math.round(p.height * 1000)} mm</p>
      {(p.warnings ?? []).map((w, i) => <p key={i} className="error-text small">{w}</p>)}
      {!!p.boards?.length && <CutList p={p} />}
    </div>
  );
}

/** The roles a type's materials are asked for: a model's own (decision 477), else its kind's. */
function rolesOf(spec: FurnitureSpec, roles: string[], models?: { id: string; roles: string[] }[]): string[] {
  if (spec.kind !== 'model') return roles;
  return models?.find((m) => m.id === spec.model)?.roles ?? Object.keys(spec.materials ?? {});
}

export function FurnitureTypesDialog() {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const error = useSession((s) => s.error);
  const kinds = useKinds();
  useLang((s) => s.lang);
  const model = { nodes, relations };
  const selected = useTypesDialog((s) => s.typeId);
  const [folded, setFolded] = useState<Set<string>>(loadFolded);
  const [newKind, setNewKind] = useState('sofa');
  const [newLayout, setNewLayout] = useState('one-wall');
  const [newPreset, setNewPreset] = useState('sideboard');
  const [newModel, setNewModel] = useState('loungeSofa');
  const modelsCat = useModelsCatalog();
  const symbols = useSymbolList();
  const casework = useSession((s) => s.info?.catalogs['furniture.casework']) as unknown as CaseworkCatalog | undefined;
  const layouts = ((useSession((s) => s.info?.catalogs['furniture.kitchenLayouts']) ?? []) as unknown as KitchenLayout[]);
  const types = useMemo(() => [...nodes.values()].filter((n) => n.type === TYPE_CLASS), [nodes]);
  const type = types.find((t) => t.id === selected) ?? types[0];
  const spec = specOf(type);
  const kind = kinds.find((k) => k.key === spec.kind);
  const materials = useMemo(() => [...nodes.values()].filter((n) => n.type === 'IfcMaterial').map((n) => n.name).sort(), [nodes]);
  const select = (id: string) => useTypesDialog.setState({ typeId: id });
  const update = (patch: Record<string, unknown>, name?: string) => type && void execute('furniture.updateType', { id: type.id, ...(name ? { name } : {}), spec: patch });

  const create = async () => {
    const r = (await execute('furniture.createType', { kind: newKind, ...(newKind === 'kitchen' ? { layout: newLayout } : {}), ...(newKind === 'casework' ? { preset: newPreset } : {}), ...(newKind === 'model' ? { spec: { model: newModel } } : {}) })) as { id?: string } | null;
    if (r?.id) { select(r.id); chooseType(newKind, r.id); }
  };
  const duplicate = async () => {
    if (!type) return;
    const r = (await execute('furniture.duplicateType', { id: type.id })) as { id?: string } | null;
    if (r?.id) select(r.id);
  };
  const groups = [...new Set(kinds.map((k) => k.group))];
  const frameOn = useDialogFrames((s) => s.newFrame);
  const [fs, updateFs] = useFrameState('furnitureTypes');

  const newControls = (
    <div className="row furniture-new" style={{ gap: 6 }}>
      <select value={newKind} data-field="furniture-new-kind" onChange={(e) => setNewKind(e.target.value)}>
        {groups.map((g) => <optgroup key={g} label={g}>{kinds.filter((k) => k.group === g).map((k) => <option key={k.key} value={k.key}>{k.label}</option>)}</optgroup>)}
      </select>
      {newKind === 'kitchen' && (
        <select value={newLayout} data-field="furniture-new-layout" title="The kitchen’s layout" onChange={(e) => setNewLayout(e.target.value)}>
          {layouts.map((l) => <option key={l.key} value={l.key}>{CHOICE_LABELS[l.key] ?? l.label}</option>)}
        </select>
      )}
      {newKind === 'casework' && (
        <select value={newPreset} data-field="furniture-new-preset" title="What the casework starts as" onChange={(e) => setNewPreset(e.target.value)}>
          {(casework?.presets ?? []).map((p) => <option key={p.key} value={p.key}>{p.label}</option>)}
        </select>
      )}
      {newKind === 'model' && (
        <select value={newModel} data-field="furniture-new-model" title="The model it starts from" onChange={(e) => setNewModel(e.target.value)}>
          {byGroup(modelsCat?.models ?? []).map(([g, ms]) => <optgroup key={g} label={g}>{ms.map((m) => <option key={m.id} value={m.id}>{m.name}</option>)}</optgroup>)}
        </select>
      )}
      <button type="button" className="btn small" data-action="furniture-new-type" onClick={() => void create()}><Plus size={13} /> New type</button>
      <button type="button" className="btn small" data-action="furniture-import-model" title="A GLB of your own, with its licence: its materials given roles, its stretch zones set" onClick={() => useUi.setState({ dialog: 'furnitureModels' })}><FileUp size={13} /> Import model (GLB)…</button>
      <button type="button" className="btn small" data-action="furniture-my-library" title="Your own furniture types, for every project" onClick={() => useUi.setState({ dialog: 'furnitureLibrary' })}><Library size={13} /> My furniture…</button>
    </div>
  );
  const typeList = (empty: boolean) => (<>
    {groups.map((g) => {
      const of = types.filter((t) => kinds.find((k) => k.key === kindOf(t))?.group === g).sort((a, b) => a.name.localeCompare(b.name));
      if (!of.length) return null;
      return (
        <div key={g} data-furniture-group={g}>
          <button type="button" className="eyebrow type-group-fold" aria-expanded={!folded.has(g)} title={folded.has(g) ? 'Expand' : 'Collapse'}
            onClick={() => setFolded((f) => { const n = toggleGroup(f, g); saveFolded(n); return n; })}>
            {folded.has(g) ? <ChevronRight size={11} /> : <ChevronDown size={11} />}{g}<span className="count"> {of.length}</span>
          </button>
          {!folded.has(g) && <ul className="type-list">
            {of.map((t) => (
              <li key={t.id} className={`tree-item${t.id === type?.id ? ' on' : ''}`} data-furniture-type={t.name} onClick={() => select(t.id)}>
                <span data-no-i18n>{t.name}</span>
                <span className="muted small" data-no-i18n> · {relatedOf(model, t.id, 'IfcRelDefinesByType').length}</span>
                <button type="button" className="icon mini" title="Delete the type (refused while pieces use it)" aria-label="Delete the type (refused while pieces use it)" onClick={(e) => { e.stopPropagation(); void deleteType(t.id); }}><Trash2 size={11} /></button>
              </li>
            ))}
          </ul>}
        </div>
      );
    })}
    {empty && !types.length && <p className="muted small">No furniture types yet: make one, or place a piece and its kind's first type is made.</p>}
  </>);

  // One list of fields serves both arrangements: the old one writes them as a definition list, the frame puts each in its group.
  type Row = { key: string; group: 'size' | 'params' | 'plan' | 'views' | 'materials'; label: string; title?: string; wrap?: Record<string, string>; node: React.ReactNode };
  const rows: Row[] = [];
  if (type && kind) {
    const symCategory = kind.group === 'Sanitary' ? 'sanitary' : 'furniture';
    rows.push({ key: 'name', group: 'size', label: 'Type name', node: <input key={type.id + type.name} data-field="furniture-type-name" defaultValue={type.name} onBlur={(e) => { const n = e.target.value.trim(); if (n && n !== type.name) update({}, n); }} /> });
    if (kind.sizes?.length) {
      // The common sizes (forum topic #245): indicative, a manufacturer's own are in its catalogue.
      rows.push({ key: 'common', group: 'size', label: 'Common size', title: "Indicative sizes: a manufacturer's own are in its catalogue", node: (
        <select data-field="furniture-common-size" value={String(sizeIndex(kind.sizes, spec))} title="Indicative sizes: a manufacturer's own are in its catalogue"
          onChange={(e) => { const z = kind.sizes?.[Number(e.target.value)]; if (z) update(z.spec); }}>
          <option value="-1">Its own</option>
          {kind.sizes.map((z, i) => <option key={i} value={i} data-no-i18n>{sizeLabel(z, t)}</option>)}
        </select>) });
    }
    if (spec.kind !== 'kitchen' && spec.kind !== 'model') rows.push({ key: 'width', group: 'size', label: 'Width', node: <LengthField testId="furniture-width" metres={Number(spec.width ?? kind.width)} min={0.1} max={12} onCommit={(v) => { if (v != null) update({ width: v }); }} /> });
    if (spec.kind !== 'model') {
      rows.push({ key: 'depth', group: 'size', label: 'Depth', node: <LengthField testId="furniture-depth" metres={Number(spec.depth ?? kind.depth)} min={0.1} max={12} onCommit={(v) => { if (v != null) update({ depth: v }); }} /> });
      rows.push({ key: 'height', group: 'size', label: spec.kind === 'kitchen' ? 'Worktop height' : 'Height', node: <LengthField testId="furniture-height" metres={Number(spec.height ?? kind.height)} min={0.1} max={12} onCommit={(v) => { if (v != null) update({ height: v }); }} /> });
    }
    if (spec.kind !== 'casework' && spec.kind !== 'model') {
      for (const p of kind.params.filter((q) => appliesTo(q, spec, kind.defaults))) {
        // A layout starts the kitchen from its sizes (a galley's aisle, an L's leg…); each stays editable.
        rows.push({ key: `param-${p.key}`, group: 'params', label: p.label, wrap: { 'data-param': p.key }, node: <ParamField p={p} value={spec[p.key] ?? kind.defaults[p.key]} onCommit={(v) => update(p.key === 'layout' ? (layouts.find((l) => l.key === v)?.preset ?? { layout: v }) : { [p.key]: v })} /> });
      }
    }
    rows.push({ key: 'planSymbol', group: 'plan', label: 'Plan symbol', title: 'The symbol a plan draws this piece with (Manage → Symbols…); none: its body seen from above', node: (
      <SymbolPicker field="furniture-plan-symbol" value={typeof spec.planSymbol === 'string' && spec.planSymbol ? spec.planSymbol : null} list={symbols} category={symCategory}
        noneLabel="Drawn from above" onChange={(id) => update({ planSymbol: id ?? '' })} />) });
    rows.push({ key: 'planMask', group: 'plan', label: 'Mask in plan', title: "Plans whose view style masks under furniture cut the floor hatches away inside this type's outline; off: they show through it", node: (
      <input type="checkbox" data-field="furniture-plan-mask" checked={spec.planMask !== false} onChange={(e) => update({ planMask: e.target.checked })} />) });
    rows.push({ key: 'planFill', group: 'plan', label: 'Plan fill', title: "A colour drawn inside the piece's outline in plan, under its lines, where its mask is on; none: the paper shows", node: (<>
      <input type="checkbox" data-field="furniture-plan-fill-on" title="Fill the outline" checked={typeof spec.planFill === 'string'} disabled={spec.planMask === false}
        onChange={(e) => update({ planFill: e.target.checked ? '#e8e4dc' : 'none' })} />
      {typeof spec.planFill === 'string' && <input type="color" data-field="furniture-plan-fill" value={spec.planFill} disabled={spec.planMask === false}
        onChange={(e) => update({ planFill: e.target.value })} />}
    </>) });
    // Its symbols by view (decision 1022): a plan symbol per level of development and its sides in elevations and sections.
    for (const lod of PLAN_LEVELS) {
      rows.push({ key: `lod-${lod}`, group: 'views', label: `Plan at LOD ${lod}`, title: "The symbol a plan at this level of development draws the piece with; none: the coarser level's, else the Plan symbol, else its body seen from above", node: (
        <SymbolPicker field={`furniture-plan-symbol-${lod}`} value={slotOf(spec, 'planSymbols', lod)} list={symbols} category={symCategory}
          noneLabel="From the coarser level" onChange={(id) => update(slotPatch('planSymbols', lod, id))} />) });
    }
    for (const side of SIDES) {
      rows.push({ key: `side-${side}`, group: 'views', label: SIDE_LABELS[side], title: 'The symbol elevations and sections draw this side with, in place of its body; none: its body projected', node: (
        <SymbolPicker field={`furniture-elevation-symbol-${side}`} value={slotOf(spec, 'elevationSymbols', side)} list={symbols} category={symCategory}
          noneLabel="Projected from the body" onChange={(id) => update(slotPatch('elevationSymbols', side, id))} />) });
    }
    for (const role of rolesOf(spec, kind.roles, modelsCat?.models)) {
      rows.push({ key: `role-${role}`, group: 'materials', label: ROLE_LABELS[role] ?? role, wrap: {}, node: (
        <input list="furniture-materials" data-role={role} key={`${type.id}${role}${spec.materials?.[role] ?? ''}`} defaultValue={spec.materials?.[role] ?? ''}
          placeholder={ROLE_FALLBACK[role] ? spec.materials?.[ROLE_FALLBACK[role]] : undefined}
          onBlur={(e) => { const v = e.target.value.trim(); if (v && v !== spec.materials?.[role]) update({ materials: { [role]: v } }); }} />) });
    }
  }
  const partsEditor = type && kind ? (<>
    {spec.kind === 'kitchen' && <KitchenUnitsEditor spec={spec} update={update} />}
    {spec.kind === 'casework' && <CaseworkEditor spec={spec} kind={kind} update={update} />}
    {spec.kind === 'model' && <ModelEditor spec={spec} update={update} />}
  </>) : null;
  const hasParts = spec.kind === 'kitchen' || spec.kind === 'casework' || spec.kind === 'model';
  const note = type ? <p className="muted small">{sizeOf(type, kinds)} · Every piece of this type follows a change. A material named here that the project has not is made.</p> : null;
  const actions = type && kind ? (<>
    <button type="button" className="btn small" data-action="furniture-save-library" onClick={() => saveTypeToLibrary(type.id)} title="Keep this type in your own library, to use it in other projects"><BookmarkPlus size={13} /> Save to my library…</button>
    <SaveTypeToLibrary ids={[type.id]} />
    <button type="button" className="btn small" onClick={() => void duplicate()} title="A copy of this type, to change"><Copy size={13} /> Duplicate</button>
  </>) : null;

  if (frameOn) {
    const sum = furnitureSummaries({
      name: type?.name ?? '', width: spec.kind === 'kitchen' || spec.kind === 'model' ? null : Number(spec.width ?? kind?.width), depth: Number(spec.depth ?? kind?.depth), height: Number(spec.height ?? kind?.height),
      paramCount: rows.filter((r) => r.group === 'params').length, planSymbol: typeof spec.planSymbol === 'string' && spec.planSymbol ? spec.planSymbol : null, mask: spec.planMask !== false, fill: typeof spec.planFill === 'string',
      viewSymbols: rows.filter((r) => r.group === 'views').filter((r) => r.key.startsWith('lod-') ? !!slotOf(spec, 'planSymbols', r.key.slice(4)) : !!slotOf(spec, 'elevationSymbols', r.key.slice(5))).length,
      materials: Object.values(spec.materials ?? {}).map(String),
    });
    const tabs = furnitureTabs(hasParts).map((tab) => ({ id: tab.id, label: tab.label, content: (<>
      {tab.groups.map((g) => {
        const mine = rows.filter((r) => r.group === g.id);
        if (g.id === 'parts') return <FrameGroup key={g.id} id={`furnitureTypes.${g.id}`} title={g.title} summary={sum[g.id]} defaultCollapsed={g.collapsed}>{partsEditor}</FrameGroup>;
        if (!mine.length) return null;
        return (
          <FrameGroup key={g.id} id={`furnitureTypes.${g.id}`} title={g.title} summary={sum[g.id]} defaultCollapsed={g.collapsed}>
            {mine.map((r) => <div key={r.key} style={{ display: 'contents' }} {...r.wrap}><FrameRow label={r.label} title={r.title}>{r.node}</FrameRow></div>)}
          </FrameGroup>
        );
      })}
    </>) }));
    return (
      <DialogFrame id="furnitureTypes" dataDialog="furniture-types" title="Furniture types" onClose={() => useUi.setState({ dialog: null })}
        rail={[{ id: 'types', label: 'Types', icon: <List size={15} /> }]} browser={() => <div data-i18n-ctx="furniture">{newControls}{typeList(false)}</div>}
        centre={type && kind ? (
          <div data-i18n-ctx="furniture" data-testid="furniture-type-edit">
            <div className="dframe-head-fields"><p className="eyebrow">{kind.label}</p></div>
            <FrameTabs id="furnitureTypes" label="Settings" tabs={tabs} active={fs.tab} onSelect={(tab) => updateFs((x) => withTab(x, tab))} />
            <datalist id="furniture-materials">{materials.map((m) => <option key={m} value={m} />)}</datalist>
            {note}
          </div>
        ) : <p className="muted small dframe-empty">No furniture types yet: make one, or place a piece and its kind's first type is made.</p>}
        preview={type && kind ? <FurniturePreview kind={kind.key} spec={spec} /> : undefined}
        footer={<ActionBar status={error}>{actions}</ActionBar>} />
    );
  }

  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Furniture types">
      <div className="dialog wide" data-dialog="furniture-types" data-i18n-ctx="furniture">
        <header className="dialog-head">
          <span className="panel-title">Furniture types</span>
          <button type="button" className="icon" onClick={() => useUi.setState({ dialog: null })} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body split">
          <div>
            {newControls}
            {typeList(true)}
          </div>
          {type && kind ? (
            <div className="type-edit furniture-edit" data-testid="furniture-type-edit">
              <div className="row furniture-edit-head" style={{ gap: 6, alignItems: 'center' }}>
                <span className="eyebrow">{kind.label}</span>
                <span className="grow" />
                {actions}
              </div>
              <div className="furniture-edit-grid">
                <div>
                <dl className="fields">
                  {rows.map((r, i) => (
                    <div key={r.key} className="fields-row" style={{ display: 'contents' }} {...r.wrap}>
                      {(r.group === 'views' && rows[i - 1]?.group !== 'views') ? <><dt className="section-dt">Symbols by view</dt><dd /></> : null}
                      {r.group === 'materials' && rows[i - 1]?.group !== 'materials' ? <><dt className="section-dt">Materials</dt><dd /></> : null}
                      <dt title={r.title}>{r.label}</dt>
                      <dd>{r.node}</dd>
                    </div>
                  ))}
                </dl>
                {partsEditor}
                </div>
                <FurniturePreview kind={kind.key} spec={spec} />
              </div>
              <datalist id="furniture-materials">{materials.map((m) => <option key={m} value={m} />)}</datalist>
              {note}
              {error && <p className="error-text" role="alert">{error}</p>}
            </div>
          ) : <div className="type-edit" />}
        </div>
      </div>
    </div>
  );
}

/** Opens the types dialog on a type. */
export function editType(type: NodeDto | string | undefined) {
  const id = typeof type === 'string' ? type : type?.id;
  if (id) useTypesDialog.setState({ typeId: id });
  useUi.setState({ dialog: 'furnitureTypes' });
}
