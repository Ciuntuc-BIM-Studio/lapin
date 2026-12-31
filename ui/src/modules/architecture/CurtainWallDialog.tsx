/**
 * Curtain walls: the configurator. The project's curtain wall types on the
 * left; on the right the one being edited — how its grid divides it along
 * (U) and up (V), its mullions and transoms, its panels (glass or opaque),
 * their colours — with the elevation the engine lays out for a wall of the
 * length and height chosen. Saving is one engine command; every curtain wall
 * of the type is laid out again.
 */

import { ColourField } from '../../shell/ColourField';
import { useEffect, useMemo, useRef, useState } from 'react';
import { Plus, Trash2, X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { ofClass, relatedOf } from '../../engine/model';
import { LengthField } from '../../shell/cells';
import { PendingDialog } from '../core/PendingDialog';
import { MaterialPicker } from '../core/MaterialPicker';
import { deleteType } from '../core/deleteType';
import { SaveTypeToLibrary } from '../core/SaveTypeToLibrary';
import { ProfilePickerField } from '../core/profileLibraries/ProfilePickerField';
import { placeJson, type Place } from './memberPlace';
import { PlaceFields } from './PlaceFields';
import { TypeMarkField } from '../core/MarkField';
import { typeToEdit } from '../../shell/typeToEdit';
import { DivisionsTable, type Grid } from './CurtainDivisions';

/** A member's size; `profile`: the library profile whose real outline its body takes (decision 417), with that size. */
interface Section { width: number; depth: number; profile?: ({ name?: string; width: number; depth: number } & Record<string, unknown>) | null; place?: Place | null }
export interface CurtainSpec {
  u: Grid; v: Grid; mullion: Section; transom: Section; edge: boolean;
  panel: { thickness: number; kind: 'glass' | 'opaque' };
  frameColor: string; glassColor: string; opaqueColor: string;
  /** The materials by name (report #76); without one, the colour. */
  frameMaterial?: string | null; glassMaterial?: string | null; opaqueMaterial?: string | null;
  /** The edge members' own section (decision 979: a boundary frame), with its profile and place (forum topic 420, U1); none: the mullions' and transoms'. */
  boundary?: Section | null;
  /** The bottom and top members' own section (decision 1094), `outside` how far they stand out past the base and the top; none: the edge members' as before. */
  edgeRails?: (Section & { outside?: number }) | null;
}
interface Preview { problem: string | null; u?: number[]; v?: number[]; pieces?: { role: string; x0: number; x1: number; z0: number; z1: number }[]; waiting?: string[] }

/** A labelled length, more than nothing (the shared field: the project's unit, one commit on blur or Enter). */
function Mm({ label, value, onChange }: { label: string; value: number; onChange: (m: number) => void }) {
  return (
    <label className="field-line"><span className="eyebrow">{label}</span>
      <LengthField metres={value} min={0.001} onCommit={(m) => { if (m != null) onChange(m); }} />
    </label>
  );
}

export function CurtainWallDialog() {
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const info = useSession((s) => s.info);
  const error = useSession((s) => s.error);
  const model = useMemo(() => ({ nodes, relations }), [nodes, relations]);
  const types = ofClass(model, 'IfcCurtainWallType');
  const fallback = info?.catalogs['architecture.curtainWallDefault'] as unknown as CurtainSpec | undefined;
  const [editing, setEditing] = useState<string | null>(typeToEdit('curtainWalls') ?? useUi.getState().curtainTypeId ?? types[0]?.id ?? null);
  const [name, setName] = useState('');
  const [spec, setSpec] = useState<CurtainSpec | null>(null);
  const [size, setSize] = useState({ length: 6, height: 3 });
  const [preview, setPreview] = useState<Preview | null>(null);
  // Bumped by New curtain wall type, so the editor reloads the default even when no type was picked.
  const [freshTick, setFreshTick] = useState(0);

  // Loaded when the picked type changes, not on every diff (that would throw away what is being typed).
  const modelRef = useRef(model);
  modelRef.current = model;
  useEffect(() => {
    const t = editing ? modelRef.current.nodes.get(editing) : undefined;
    const s = (t?.props.spec as unknown as CurtainSpec | undefined) ?? fallback ?? null;
    setSpec(s ? structuredClone(s) : null);
    // A new type is named after the ones there are, so a second one is not a copy's name.
    setName(t?.name ?? `Curtain wall ${ofClass(modelRef.current, 'IfcCurtainWallType').length + 1}`);
  }, [editing, fallback, freshTick]);

  useEffect(() => {
    if (!spec) return;
    let live = true;
    void query<Preview>('architecture.curtainWallPreview', { spec, ...size }).then((p) => { if (live) setPreview(p); });
    return () => { live = false; };
  }, [spec, size]);

  if (!spec) return <PendingDialog title="Curtain walls" />;
  const set = (patch: Partial<CurtainSpec>) => setSpec({ ...spec, ...patch });
  // A library profile for a member (decision 417): copied into the project, its real outline the member's body, with its size.
  // The boundary and the bottom and top members take one too (forum topic 420, U1), keeping how far the latter stand out.
  const pickProfile = (key: 'mullion' | 'transom' | 'boundary' | 'edgeRails', profile: unknown, library: string | null) => {
    void (execute('profiles.use', { profile, library }) as Promise<{ section?: NonNullable<Section['profile']> } | null>).then((r) => {
      const was = spec[key];
      if (r?.section) set({ [key]: { ...(was ?? {}), width: r.section.width, depth: r.section.depth, profile: r.section, place: was?.place } });
    });
  };
  /** A member's section without its profile: a plain rectangle of the same size. */
  const plain = <S extends Section>(sec: S): S => { const { profile: _drop, ...rest } = sec; return rest as S; };
  const close = () => useUi.setState({ dialog: null });
  const fresh = () => { setEditing(null); setFreshTick((n) => n + 1); };
  const save = async () => {
    if (editing) await execute('architecture.updateCurtainWallType', { id: editing, name, spec });
    else {
      const r = await execute('architecture.createCurtainWallType', { name, spec }) as { id?: string } | null;
      if (r?.id) setEditing(r.id);
    }
  };

  // The elevation: along the wall to the right, up; scaled into the box.
  const W = 360, H = 260, pad = 12;
  const k = Math.min((W - 2 * pad) / size.length, (H - 2 * pad) / size.height);
  const ex = (x: number) => pad + x * k;
  const ez = (z: number) => H - pad - z * k;
  const infill = spec.panel.kind === 'glass' ? spec.glassColor : spec.opaqueColor;
  const pieces = [...(preview?.pieces ?? [])].sort((a, b) => (a.role === 'panel' ? 0 : 1) - (b.role === 'panel' ? 0 : 1));

  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Curtain walls">
      <div className="dialog wide">
        <header className="dialog-head">
          <span className="panel-title">Curtain walls</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body split">
          <ul className="type-list">
            {types.map((t) => (
              <li key={t.id}>
                <button type="button" className={`tree-item${editing === t.id ? ' on' : ''}`} onClick={() => setEditing(t.id)}>
                  {t.name}<span className="muted small"> · {relatedOf(model, t.id, 'IfcRelDefinesByType').length}</span>
                </button>
              </li>
            ))}
            <li><button type="button" className="tree-item" onClick={fresh}><Plus size={12} /> New curtain wall type</button></li>
          </ul>
          <div className="joinery-edit">
            {/* Named divisions (forum topic 401, decision 1253): each direction's rules, each over the stretch it begins and ends at; the
                whole width of the dialog, over the form and the preview. */}
            <div className="joinery-divisions" style={{ gridColumn: '1 / -1', display: 'flex', flexDirection: 'column', gap: 4 }}>
              <span className="eyebrow">Along (mullions)</span>
              <DivisionsTable dir="u" grid={spec.u} memberWidth={spec.mullion.width} onChange={(u) => set({ u })} />
              <span className="eyebrow">Up (transoms)</span>
              <DivisionsTable dir="v" grid={spec.v} memberWidth={spec.transom.width} onChange={(v) => set({ v })} />
            </div>
            <div className="joinery-form">
              <label className="field-line"><span className="eyebrow">Type name</span><input value={name} onChange={(e) => setName(e.target.value)} /></label>
              {/* The type's mark (forum topic 177), as a door's or window's type has it. */}
              <TypeMarkField typeId={editing} />
              <Mm label="Mullion width" value={spec.mullion.width} onChange={(v) => set({ mullion: { width: v, depth: spec.mullion.depth, place: spec.mullion.place } })} />
              <Mm label="Mullion depth" value={spec.mullion.depth} onChange={(v) => set({ mullion: { width: spec.mullion.width, depth: v, place: spec.mullion.place } })} />
              <Mm label="Transom width" value={spec.transom.width} onChange={(v) => set({ transom: { width: v, depth: spec.transom.depth, place: spec.transom.place } })} />
              <Mm label="Transom depth" value={spec.transom.depth} onChange={(v) => set({ transom: { width: spec.transom.width, depth: v, place: spec.transom.place } })} />
              <label className="field-line"><span className="eyebrow">Mullion from a library</span><ProfilePickerField use="mullion" testId="curtain-mullion-library" value={spec.mullion.profile?.name ?? null} onPick={(p, library) => pickProfile('mullion', p, library)} />
                {spec.mullion.profile && <button type="button" data-testid="curtain-mullion-plain" title="Keeps its size as a plain rectangle" onClick={() => set({ mullion: { width: spec.mullion.width, depth: spec.mullion.depth, place: spec.mullion.place } })}>Plain</button>}</label>
              <label className="field-line"><span className="eyebrow">Transom from a library</span><ProfilePickerField use="transom" testId="curtain-transom-library" value={spec.transom.profile?.name ?? null} onPick={(p, library) => pickProfile('transom', p, library)} />
                {spec.transom.profile && <button type="button" data-testid="curtain-transom-plain" title="Keeps its size as a plain rectangle" onClick={() => set({ transom: { width: spec.transom.width, depth: spec.transom.depth, place: spec.transom.place } })}>Plain</button>}</label>
              {/* A plain member is placed too (forum topic 408): turned, its fins stand at an angle to the wall, a louvred facade. */}
              {(['mullion', 'transom'] as const).map((key) => (
                <details key={key} className="place-details" data-testid={`curtain-${key}-place`} open={!!spec[key].place}>
                  <summary className="eyebrow">{key === 'mullion' ? 'Mullion profile: place' : 'Transom profile: place'}</summary>
                  <PlaceFields place={spec[key].place ?? {}} onChange={(p) => set({ [key]: { ...spec[key], place: placeJson(p) } })} />
                </details>
              ))}
              <label className="field-line"><span className="eyebrow">Edge members</span><input type="checkbox" checked={spec.edge} onChange={(e) => set({ edge: e.target.checked })} /></label>
              {/* A boundary frame of its own (decision 979): its size, a library profile and its place (forum topic 420, U1). */}
              {spec.edge && <label className="field-line"><span className="eyebrow">Boundary frame of its own</span>
                <input type="checkbox" data-testid="curtain-boundary" checked={!!spec.boundary}
                  onChange={(e) => set({ boundary: e.target.checked ? { width: spec.mullion.width, depth: spec.mullion.depth } : null })} /></label>}
              {spec.edge && spec.boundary && <>
                <Mm label="Boundary frame width" value={spec.boundary.width} onChange={(v) => set({ boundary: { ...spec.boundary!, width: v } })} />
                <Mm label="Boundary frame depth" value={spec.boundary.depth} onChange={(v) => set({ boundary: { ...spec.boundary!, depth: v } })} />
                <label className="field-line"><span className="eyebrow">Boundary frame from a library</span><ProfilePickerField use="frame" testId="curtain-boundary-library" value={spec.boundary.profile?.name ?? null} onPick={(p, library) => pickProfile('boundary', p, library)} />
                  {spec.boundary.profile && <button type="button" data-testid="curtain-boundary-plain" title="Keeps its size as a plain rectangle" onClick={() => set({ boundary: plain(spec.boundary!) })}>Plain</button>}</label>
                <details className="place-details" data-testid="curtain-boundary-place" open={!!spec.boundary.place}>
                  <summary className="eyebrow">Boundary frame profile: place</summary>
                  <PlaceFields place={spec.boundary.place ?? {}} onChange={(p) => set({ boundary: { ...spec.boundary!, place: placeJson(p) } })} />
                </details>
              </>}
              {/* The bottom and top members of a section of their own, which may stand out past the base and the top (decision 1094). */}
              {spec.edge && <label className="field-line"><span className="eyebrow">Bottom and top members of their own</span>
                <input type="checkbox" data-testid="curtain-edge-rails" checked={!!spec.edgeRails}
                  onChange={(e) => set({ edgeRails: e.target.checked ? { width: spec.transom.width, depth: spec.transom.depth, outside: 0 } : null })} /></label>}
              {spec.edge && spec.edgeRails && <>
                <Mm label="Bottom and top member width" value={spec.edgeRails.width} onChange={(v) => set({ edgeRails: { ...spec.edgeRails!, width: v } })} />
                <Mm label="Bottom and top member depth" value={spec.edgeRails.depth} onChange={(v) => set({ edgeRails: { ...spec.edgeRails!, depth: v } })} />
                <label className="field-line"><span className="eyebrow">Standing out past the base and the top</span>
                  <LengthField metres={spec.edgeRails.outside ?? 0} min={0} onCommit={(m) => { if (m != null) set({ edgeRails: { ...spec.edgeRails!, outside: m } }); }} /></label>
                <label className="field-line"><span className="eyebrow">Bottom and top members from a library</span><ProfilePickerField use="transom" testId="curtain-edge-rails-library" value={spec.edgeRails.profile?.name ?? null} onPick={(p, library) => pickProfile('edgeRails', p, library)} />
                  {spec.edgeRails.profile && <button type="button" data-testid="curtain-edge-rails-plain" title="Keeps its size as a plain rectangle" onClick={() => set({ edgeRails: plain(spec.edgeRails!) })}>Plain</button>}</label>
                <details className="place-details" data-testid="curtain-edge-rails-place" open={!!spec.edgeRails.place}>
                  <summary className="eyebrow">Bottom and top members profile: place</summary>
                  <PlaceFields place={spec.edgeRails.place ?? {}} onChange={(p) => set({ edgeRails: { ...spec.edgeRails!, place: placeJson(p) } })} />
                </details>
              </>}
              <label className="field-line"><span className="eyebrow">Panels</span>
                <select value={spec.panel.kind} onChange={(e) => set({ panel: { ...spec.panel, kind: e.target.value as 'glass' | 'opaque' } })}>
                  <option value="glass">glass</option><option value="opaque">opaque</option>
                </select>
              </label>
              <Mm label="Panel thickness" value={spec.panel.thickness} onChange={(v) => set({ panel: { ...spec.panel, thickness: v } })} />
              <label className="field-line"><span className="eyebrow">Frame material</span>
                <MaterialPicker value={spec.frameMaterial ?? ''} allowEmpty placeholder="its colour" onChange={(m) => set({ frameMaterial: m || null })} /></label>
              {!spec.frameMaterial && <label className="field-line"><span className="eyebrow">Frame</span><ColourField value={spec.frameColor} onChange={(v) => set({ frameColor: v })} /></label>}
              <label className="field-line"><span className="eyebrow">{spec.panel.kind === 'glass' ? 'Glass material' : 'Panel material'}</span>
                <MaterialPicker value={(spec.panel.kind === 'glass' ? spec.glassMaterial : spec.opaqueMaterial) ?? ''} allowEmpty placeholder="its colour"
                  onChange={(m) => set(spec.panel.kind === 'glass' ? { glassMaterial: m || null } : { opaqueMaterial: m || null })} /></label>
              {!(spec.panel.kind === 'glass' ? spec.glassMaterial : spec.opaqueMaterial) && <label className="field-line"><span className="eyebrow">{spec.panel.kind === 'glass' ? 'Glass' : 'Panel'}</span>
                <ColourField value={infill} onChange={(v) => set(spec.panel.kind === 'glass' ? { glassColor: v } : { opaqueColor: v })} />
              </label>}
            </div>
            <div className="joinery-preview">
              <svg viewBox={`0 0 ${W} ${H}`} width={W} height={H} aria-label="Elevation">
                {pieces.map((p, i) => (
                  <rect key={i} x={ex(p.x0)} y={ez(p.z1)} width={Math.max(0.5, (p.x1 - p.x0) * k)} height={Math.max(0.5, (p.z1 - p.z0) * k)}
                    fill={p.role === 'panel' ? infill : spec.frameColor} opacity={p.role === 'panel' && spec.panel.kind === 'glass' ? 0.6 : 1} stroke="#1e2a3a" strokeWidth={0.3} />
                ))}
              </svg>
              <div className="row">
                <Mm label="Preview length" value={size.length} onChange={(v) => setSize({ ...size, length: v })} />
                <Mm label="height" value={size.height} onChange={(v) => setSize({ ...size, height: v })} />
              </div>
              <p className="muted small">{(preview?.u?.length ?? 1) - 1} bays along × {(preview?.v?.length ?? 1) - 1} up · IFC: IfcCurtainWall over IfcMember and IfcPlate</p>
              {preview?.problem && <p className="error-text">{preview.problem}</p>}
              {(preview?.waiting ?? []).map((w, i) => <p key={i} className="warn small" data-no-i18n>{w}</p>)}
            </div>
            <div className="row joinery-actions">
              <span className="grow" />
              {editing && <SaveTypeToLibrary ids={[editing]} />}
              {editing && <button type="button" className="btn" title="Delete the type (refused while curtain walls use it)" onClick={() => void deleteType(editing).then((ok) => { if (ok) setEditing(null); })}><Trash2 size={14} />Delete type</button>}
              {editing && <button type="button" className="btn" onClick={() => useUi.setState({ curtainTypeId: editing })}>Draw with it</button>}
              <button type="button" className="btn primary" disabled={Boolean(preview?.problem)} onClick={() => void save()}>{editing ? 'Save type' : 'Create type'}</button>
            </div>
            {error && <p className="error-text" role="alert">{error}</p>}
          </div>
        </div>
      </div>
    </div>
  );
}
