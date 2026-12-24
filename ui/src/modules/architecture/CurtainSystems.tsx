/**
 * Curtain systems (forum topics 345 and 332, docs/plan-curtain-systems.md): the curtain wall's grid on a horizontal or sloped plane,
 * drawn as an outline in plan. The tool (its first edge the reference edge the plane rises from, the pitch and base height in its
 * bar), the inspector's section, and the types' configurator with its presets (glazed roof, glass canopy, pergolas, louvres,
 * slatted screen) and the engine's preview in plan.
 */

import { useEffect, useMemo, useRef, useState } from 'react';
import { Plus, Settings2, Trash2, X } from 'lucide-react';
import { create } from 'zustand';
import { CurtainWallIcon } from '../../icons';
import type { ToolDef } from '../../platform/module';
import type { NodeDto } from '../../engine/protocol';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { ofClass, relatedOf, typeOf } from '../../engine/model';
import { LengthField, NumberField } from '../../shell/cells';
import { sameKind } from '../../shell/params';
import { PendingDialog } from '../core/PendingDialog';
import { deleteType } from '../core/deleteType';
import { newElement, typedBy } from './NewElement';

export const CURTAIN_SYSTEM = 'LapinCurtainSystem';
export const CURTAIN_SYSTEM_TYPE = 'LapinCurtainSystemType';

/** The plane the next curtain system is drawn on: its pitch (degrees, 0 flat) and its base height over the storey at the first edge. */
export const useCurtainSystemDraw = create<{ pitch: number; baseHeight: number }>(() => ({ pitch: 0, baseHeight: 3 }));

/** The tool's bar: the pitch and the base height; the first edge drawn is the one the plane rises from. */
function CurtainSystemBar() {
  const { pitch, baseHeight } = useCurtainSystemDraw();
  return (
    <span className="row" style={{ gap: 6 }} data-testid="curtain-system-bar">
      <span className="muted small">Pitch</span>
      <NumberField value={pitch} suffix="°" min={0} max={80} testId="curtain-system-pitch" style={{ width: 64 }}
        title="0 for flat; the plane rises from the first edge you draw" onCommit={(n) => { if (n != null) useCurtainSystemDraw.setState({ pitch: n }); }} />
      <span className="muted small">Base height</span>
      <LengthField metres={baseHeight} testId="curtain-system-base" style={{ width: 80 }} title="Over the storey, at the first edge you draw"
        onCommit={(m) => { if (m != null) useCurtainSystemDraw.setState({ baseHeight: m }); }} />
    </span>
  );
}

/** A curtain system: its outline in plan, the first edge the reference edge it rises from; of the type picked, else the project's first. */
export const curtainSystem: ToolDef = {
  id: 'architecture.curtainSystem', label: 'Curtain system', icon: CurtainWallIcon, shortcut: 'CY',
  properties: newElement(CURTAIN_SYSTEM_TYPE, 'curtainSystemTypeId', 'curtainSystems'), typed: typedBy(CURTAIN_SYSTEM_TYPE, 'curtainSystemTypeId', 'curtainSystems'),
  gesture: { kind: 'polygon' },
  options: CurtainSystemBar,
  complete: async ({ points }, ctx) => {
    if (points.length < 3) return;
    const typeId = useUi.getState().curtainSystemTypeId;
    const { pitch, baseHeight } = useCurtainSystemDraw.getState();
    await ctx.execute('architecture.addCurtainSystem', { storeyId: ctx.storeyId, points: points.map((p) => [p.x, p.y]), refEdge: 0, pitch, baseHeight, ...(typeId ? { typeId } : {}) });
  },
};
/**
 * A curtain system on a face (S6): click a roof plane, a floor's top or a solid's flat face; the face's outline and holes, its pitch,
 * its level edge are copied, the members set on it. Copied once: it does not follow the face when that changes.
 */
export const curtainSystemOnFace: ToolDef = {
  id: 'architecture.curtainSystemOnFace', label: 'Curtain system on a face', icon: CurtainWallIcon,
  gesture: { kind: 'face', types: ['*'] },
  complete: async ({ entity, face, points }, ctx) => {
    if (!entity) return;
    const at = face?.point ?? (points[0] ? [points[0].x, points[0].y] : null);
    if (!at) return;
    const typeId = useUi.getState().curtainSystemTypeId;
    await ctx.execute('architecture.addCurtainSystemOnFace', { hostId: entity.id, x: at[0], y: at[1], ...(typeId ? { typeId } : {}) });
  },
};
export const curtainSystemTypes: ToolDef = { id: 'architecture.curtainSystemTypes', label: 'Curtain systems', icon: Settings2, run: () => useUi.setState({ dialog: 'curtainSystems' }) };

/** A curtain system in the inspector: its type (and the configurator), which edge it rises from, its use. */
export function CurtainSystemSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const model = { nodes, relations };
  const type = typeOf(model, node.id);
  const edges = Array.isArray(node.props.contour) ? node.props.contour.length : 0;
  const refEdge = typeof node.props.refEdge === 'number' ? node.props.refEdge : 0;
  const use = (type?.props.system as { use?: string } | undefined)?.use ?? 'glazing';
  return (
    <div className="layers">
      <label className="type-pick">
        <span className="eyebrow">Type</span>
        <span className="row">
          <select value={type?.id ?? ''} disabled={!node.editable} onChange={(e) => void execute('architecture.setCurtainSystemType', { ids: sameKind(node), typeId: e.target.value })}>
            {ofClass(model, CURTAIN_SYSTEM_TYPE).map((t) => <option key={t.id} value={t.id} data-no-i18n>{t.name}</option>)}
          </select>
          <button type="button" className="icon" title="Curtain systems…" aria-label="Curtain systems…" onClick={() => useUi.setState({ dialog: 'curtainSystems', curtainSystemTypeId: type?.id ?? null })}><Settings2 size={14} /></button>
        </span>
      </label>
      {node.editable && edges > 2 && (
        <span className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
          <button type="button" className="btn" data-action="curtain-system-edge" title="The plane rises from the next edge of the outline"
            onClick={() => void execute('architecture.updateCurtainSystem', { id: node.id, refEdge: (refEdge + 1) % edges })}>Next reference edge</button>
          {Array.isArray(node.props.gridOrigin)
            ? <button type="button" className="btn" data-action="curtain-system-origin" title="The grid laid over the outline's box again"
                onClick={() => void execute('architecture.updateCurtainSystem', { id: node.id, gridOrigin: null })}>Grid over the whole outline</button>
            : <button type="button" className="btn" data-action="curtain-system-origin" title="The grid's lines counted from the reference edge's start, both ways"
                onClick={() => { const c = node.props.contour as number[][]; void execute('architecture.updateCurtainSystem', { id: node.id, gridOrigin: c[refEdge] }); }}>Grid from the reference corner</button>}
        </span>
      )}
      <span className="row">
        <button type="button" className="btn" data-action="curtain-system-cells" title="Choose panels and members in plan: a panel's kind or type, a member's profile, or back to the type's"
          onClick={() => useUi.setState({ dialog: 'curtainSystemCells', selection: node.id })}>Panels and members…</button>
      </span>
      <dl className="fields">
        <dt>Use</dt><dd>{USE_LABELS[use] ?? use}</dd>
        <dt>Of its type</dt><dd className="num">{type ? relatedOf(model, type.id, 'IfcRelDefinesByType').length : 0}</dd>
      </dl>
    </div>
  );
}

const USE_LABELS: Record<string, string> = { glazing: 'Glazing (a roof in IFC)', shading: 'Shading (louvres)', pergola: 'Pergola', screen: 'Screen (a curtain wall in IFC)' };

interface Grid { mode: 'count' | 'spacing' | 'max' | 'offsets'; count?: number; spacing?: number; justify?: string; [k: string]: unknown }
interface Section { width: number; depth: number; [k: string]: unknown }
interface Spec { u: Grid; v: Grid; mullion: Section; transom: Section; edge: boolean; panel: { thickness: number; kind: string }; [k: string]: unknown }
interface System { use: string; join: string; grid: string; panel: string; louvre?: number; posts?: { size: number; every?: number } | null }
interface Preset { id: string; name: string; spec: Spec; system: System; pitch: number }
interface Preview { problem?: string | null; pieces?: { role: string; key: string; points: [number, number][] }[] }

/** A grid's rule and value in one line: the rule, and its count or spacing. */
function GridRule({ label, grid, onChange }: { label: string; grid: Grid; onChange: (g: Grid) => void }) {
  return (
    <label className="field-line"><span className="eyebrow">{label}</span>
      <span className="row" style={{ gap: 4 }}>
        <select value={grid.mode === 'offsets' ? 'max' : grid.mode} onChange={(e) => onChange({ ...grid, mode: e.target.value as Grid['mode'] })}>
          <option value="max">Widest spacing</option>
          <option value="spacing">Fixed spacing</option>
          <option value="count">Number of bays</option>
        </select>
        {grid.mode === 'count'
          ? <NumberField value={grid.count ?? 1} min={1} max={200} style={{ width: 60 }} onCommit={(n) => { if (n != null) onChange({ ...grid, count: Math.round(n) }); }} />
          : <LengthField metres={grid.spacing ?? 1.5} min={0.1} style={{ width: 80 }} onCommit={(m) => { if (m != null) onChange({ ...grid, spacing: m }); }} />}
      </span>
    </label>
  );
}

function Size({ label, section, onChange }: { label: string; section: Section; onChange: (s: Section) => void }) {
  return (
    <label className="field-line"><span className="eyebrow">{label}</span>
      <span className="row" style={{ gap: 4 }}>
        <LengthField metres={section.width} min={0.005} style={{ width: 72 }} title="Width, in the plane" onCommit={(m) => { if (m != null) onChange({ ...section, width: m }); }} />
        ×
        <LengthField metres={section.depth} min={0.005} style={{ width: 72 }} title="Depth, across the plane" onCommit={(m) => { if (m != null) onChange({ ...section, depth: m }); }} />
      </span>
    </label>
  );
}

/** The curtain system types: the project's on the left, the one edited on the right with the engine's preview of a 4 × 3 m outline in plan. */
export function CurtainSystemDialog() {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const info = useSession((s) => s.info);
  const error = useSession((s) => s.error);
  const model = useMemo(() => ({ nodes, relations }), [nodes, relations]);
  const types = ofClass(model, CURTAIN_SYSTEM_TYPE);
  const presets = (info?.catalogs['architecture.curtainSystemPresets'] as unknown as Preset[] | undefined) ?? [];
  const [editing, setEditing] = useState<string | null>(useUi.getState().curtainSystemTypeId ?? types[0]?.id ?? null);
  const [name, setName] = useState('');
  const [spec, setSpec] = useState<Spec | null>(null);
  const [system, setSystem] = useState<System | null>(null);
  const [preview, setPreview] = useState<Preview | null>(null);
  const modelRef = useRef(model);
  modelRef.current = model;
  useEffect(() => {
    const t = editing ? modelRef.current.nodes.get(editing) : undefined;
    const p = presets[0];
    setSpec(structuredClone((t?.props.spec as unknown as Spec | undefined) ?? p?.spec ?? null));
    setSystem(structuredClone((t?.props.system as unknown as System | undefined) ?? p?.system ?? null));
    setName(t?.name ?? p?.name ?? 'Curtain system');
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [editing, presets.length]);
  useEffect(() => {
    if (!spec || !system) return;
    let live = true;
    void query<Preview>('architecture.curtainSystemPreview', { spec, system, length: 4, width: 3 }).then((p) => { if (live) setPreview(p); });
    return () => { live = false; };
  }, [spec, system]);
  const close = () => useUi.setState({ dialog: null });
  const save = async () => {
    if (!spec || !system) return;
    if (editing) await execute('architecture.updateCurtainSystemType', { id: editing, name, spec, system });
    else {
      const r = await execute('architecture.createCurtainSystemType', { name, spec, system }) as { id?: string } | undefined;
      if (r?.id) { setEditing(r.id); useUi.setState({ curtainSystemTypeId: r.id }); }
    }
  };
  const fromPreset = async (id: string) => {
    const r = await execute('architecture.createCurtainSystemType', { preset: id }) as { id?: string } | undefined;
    if (r?.id) { setEditing(r.id); useUi.setState({ curtainSystemTypeId: r.id }); }
  };
  const sys = (patch: Partial<System>) => setSystem((s) => (s ? { ...s, ...patch } : s));
  const sp = (patch: Partial<Spec>) => setSpec((s) => (s ? { ...s, ...patch } : s));
  const pieces = preview?.pieces ?? [];
  const colour: Record<string, string> = { panel: '#9cc3e6', mullion: '#3f3f46', transom: '#71717a', edge: '#27272a', post: '#a16207' };
  if (!spec || !system) return <PendingDialog title="Curtain systems" />;
  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Curtain systems" data-dialog="curtain-systems">
      <div className="dialog wide">
        <header className="dialog-head">
          <span className="panel-title">Curtain systems</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body split">
          <ul className="type-list">
            {types.map((t) => (
              <li key={t.id}>
                <button type="button" className={`tree-item${editing === t.id ? ' on' : ''}`} onClick={() => setEditing(t.id)}>
                  <span data-no-i18n>{t.name}</span><span className="muted small"> · {relatedOf(model, t.id, 'IfcRelDefinesByType').length}</span>
                </button>
              </li>
            ))}
            <li><button type="button" className="tree-item" data-action="curtain-system-new" onClick={() => setEditing(null)}><Plus size={12} /> New curtain system type</button></li>
            <li className="eyebrow" style={{ marginTop: 10 }}>From a preset (indicative sizes)</li>
            {presets.map((p) => (
              <li key={p.id}><button type="button" className="tree-item" data-preset={p.id} onClick={() => void fromPreset(p.id)}><Plus size={12} /> {p.name}</button></li>
            ))}
          </ul>
          <div className="joinery-edit">
            <div className="joinery-form" style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 8 }}>
              <label className="field-line"><span className="eyebrow">Type name</span><input value={name} onChange={(e) => setName(e.target.value)} data-no-i18n /></label>
              <label className="field-line"><span className="eyebrow">Use</span>
                <select value={system.use} data-testid="curtain-system-use" onChange={(e) => sys({ use: e.target.value })}>
                  {Object.entries(USE_LABELS).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
                </select>
              </label>
              <label className="field-line"><span className="eyebrow">Members meet</span>
                <select value={system.join} onChange={(e) => sys({ join: e.target.value })}>
                  <option value="butt">Butted, flush (a curtain wall's)</option>
                  <option value="stacked">Stacked (a pergola's)</option>
                </select>
              </label>
              <label className="field-line"><span className="eyebrow">Members</span>
                <select value={system.grid} onChange={(e) => sys({ grid: e.target.value })}>
                  <option value="both">Both directions</option>
                  <option value="u">Up the slope only</option>
                  <option value="v">Across the slope only</option>
                </select>
              </label>
              <GridRule label="Grid along the reference edge" grid={spec.u} onChange={(u) => sp({ u })} />
              <GridRule label="Grid up the slope" grid={spec.v} onChange={(v) => sp({ v })} />
              <Size label="Members up the slope" section={spec.mullion} onChange={(mullion) => sp({ mullion })} />
              <Size label="Members across the slope" section={spec.transom} onChange={(transom) => sp({ transom })} />
              <label className="field-line"><span className="eyebrow">Panels</span>
                <select value={system.panel} data-testid="curtain-system-panel" onChange={(e) => sys({ panel: e.target.value })}>
                  <option value="glass">Glass</option>
                  <option value="opaque">Opaque</option>
                  <option value="empty">Empty (open)</option>
                </select>
              </label>
              <label className="field-line"><span className="eyebrow">Louvre angle</span>
                <NumberField value={system.louvre ?? 0} suffix="°" min={-90} max={90} style={{ width: 64 }} title="The members across the slope turned about their axis" onCommit={(n) => sys({ louvre: n ?? 0 })} />
              </label>
              <label className="field-line"><span className="eyebrow">Boundary members</span>
                <input type="checkbox" checked={spec.edge} onChange={(e) => sp({ edge: e.target.checked })} />
              </label>
              <label className="field-line"><span className="eyebrow">Posts at the corners</span>
                <span className="row" style={{ gap: 4 }}>
                  <input type="checkbox" checked={!!system.posts} onChange={(e) => sys({ posts: e.target.checked ? { size: 0.12 } : null })} />
                  {system.posts && <LengthField metres={system.posts.size} min={0.02} style={{ width: 72 }} onCommit={(m) => { if (m != null) sys({ posts: { ...system.posts, size: m } }); }} />}
                  {system.posts && <NumberField value={system.posts.every ?? 0} min={0} max={100} style={{ width: 56 }} testId="curtain-system-post-every"
                    title="Also under the ends of the members on every n-th line up the slope (0: the corners only)" onCommit={(n) => { if (system.posts) sys({ posts: { ...system.posts, every: Math.max(0, Math.round(n ?? 0)) } }); }} />}
                </span>
              </label>
            </div>
            <div className="joinery-preview">
              <svg viewBox="-0.2 -3.2 4.4 3.4" style={{ width: '100%', maxHeight: 260 }} data-testid="curtain-system-preview">
                <g transform="scale(1,-1)">
                  {pieces.map((p) => <polygon key={p.key} points={p.points.map((q) => q.join(',')).join(' ')} fill={colour[p.role] ?? '#888'} fillOpacity={p.role === 'panel' ? 0.5 : 0.9} stroke="#18181b" strokeWidth={0.005} />)}
                </g>
              </svg>
              <p className="muted small">The engine's layout of a 4 × 3 m outline, in plan.</p>
              {preview?.problem && <p className="error-text">{preview.problem}</p>}
            </div>
            <div className="row joinery-actions">
              <span className="grow" />
              {editing && <button type="button" className="btn" title="Delete the type (refused while curtain systems use it)" onClick={() => void deleteType(editing).then((ok) => { if (ok) setEditing(null); })}><Trash2 size={14} />Delete type</button>}
              {editing && <button type="button" className="btn" onClick={() => useUi.setState({ curtainSystemTypeId: editing })}>Draw with it</button>}
              <button type="button" className="btn primary" data-action="curtain-system-save" disabled={Boolean(preview?.problem)} onClick={() => void save()}>{editing ? 'Save type' : 'Create type'}</button>
            </div>
            {error && <p className="error-text" role="alert">{error}</p>}
          </div>
        </div>
      </div>
    </div>
  );
}
