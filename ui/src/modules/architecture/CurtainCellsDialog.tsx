/**
 * A curtain wall's cells (a tester's request, #133): its elevation as the engine builds it, every cell clickable. The cells
 * chosen take a panel type (glass, solid, a framed infill, or open), saved once in the project and given to any wall's cells,
 * or a door: a type's door at its own size, aligned in the cell with glass and framing round it, or filling the cell; or a window
 * the same way (forum topic 380), at its own sill in the cell. The settings are kept by cell, so they stay where they are when the
 * grid changes; the doors are doors and the windows windows (tags, schedules, IFC).
 */

import { backdropClose } from '../../shell/Dialog';
import { useEffect, useMemo, useState } from 'react';
import { AppWindow, Blinds, DoorOpen, Layers, PanelTop, Plus, Save, Trash2, X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { ofClass } from '../../engine/model';
import { LengthField, NumberField } from '../../shell/cells';
import { PendingDialog } from '../core/PendingDialog';
import { MaterialPicker } from '../core/MaterialPicker';
import { ProfilePickerField } from '../core/profileLibraries/ProfilePickerField';
import { CELL_NEW, clearKeys, CURTAIN_WINDOW_OPS, fillArgs, lightArgs, LOUVRE_DEFAULT, panelJson, PANEL_KINDS, placeArgs, SASH_OPS, SILL_TIP, type LouvreSpec, type PanelSpec } from './curtainCells';

interface Rect { key: string; role: string; x0: number; x1: number; z0: number; z1: number; outline?: [number, number][] }
/** A louvre panel's read-out (forum topic 420, U2): its blades and free area as the engine lays them in the cell, or why it cannot stand. */
interface LouvreInfo { blades: number; bladeLength: number; freeArea: number; problem: string | null }
interface CellInfo extends Rect { panelType: string | null; own: boolean; door: string | null; louvre?: LouvreInfo | null }
interface DoorInfo { id: string; name: string; key: string; kind?: 'door' | 'window'; problem: string | null; fit: boolean; align: string; offset: number; sill?: number; type: string | null; x0?: number; x1?: number; z0?: number; z1?: number }
interface Cells { length: number; height: number; cells: CellInfo[]; pieces: Rect[]; doors: DoorInfo[] }
interface Section { name?: string; width: number; depth: number }

const NEW = CELL_NEW;

export function CurtainCellsDialog() {
  const id = useUi((s) => s.selection);
  const wall = useSession((s) => (id ? s.nodes.get(id) : undefined));
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  const version = useSession((s) => s.version);
  const close = () => useUi.setState({ dialog: null });
  const [data, setData] = useState<Cells | null>(null);
  const [selected, setSelected] = useState<Set<string>>(new Set());
  const [panelTypeId, setPanelTypeId] = useState('');
  const [draft, setDraft] = useState<(PanelSpec & { name: string; id?: string }) | null>(null);
  const [doorTypeId, setDoorTypeId] = useState(NEW);
  const [door, setDoor] = useState({ leaves: 1, operation: 'swing', width: 1.0, height: 2.2, glazed: true });
  const [frame, setFrame] = useState<Section | null>(null);
  const [fit, setFit] = useState(true);
  const [align, setAlign] = useState('center');
  const [offset, setOffset] = useState(0);
  // A door or a window for the chosen cells (forum topic 380): the same settings, a window's sill besides.
  // Besides (forum topic 420, U3): a sash or an operable louvre filling the cell, or a light taken from a window type of the project's.
  const [kind, setKind] = useState<'door' | 'window' | 'sash' | 'louvre' | 'light'>('door');
  const [sashOp, setSashOp] = useState('tilt-turn-left');
  const [lightTypeId, setLightTypeId] = useState('');
  const [light, setLight] = useState({ col: 1, row: 1 });
  const error = useSession((s) => s.error);
  const [windowTypeId, setWindowTypeId] = useState(NEW);
  const [win, setWin] = useState({ lights: 1, operation: 'tilt-turn-left', width: 1.0, height: 1.2 });
  const [sill, setSill] = useState(0.9);

  useEffect(() => {
    if (!id) return;
    let live = true;
    void query<Cells>('architecture.curtainCells', { id }).then((r) => { if (live && r) setData(r); });
    return () => { live = false; };
  }, [id, version]);

  const model = { nodes, relations };
  const panelTypes = ofClass(model, 'IfcPlateType').filter((t) => t.props.panel);
  const doorTypes = ofClass(model, 'IfcDoorType');
  const windowTypes = ofClass(model, 'IfcWindowType');
  const cells = data?.cells ?? [];
  const chosen = useMemo(() => cells.filter((c) => selected.has(c.key)), [cells, selected]);
  const doorsChosen = (data?.doors ?? []).filter((d) => selected.has(d.key));

  if (!wall || wall.type !== 'IfcCurtainWall' || !data) return <PendingDialog title="Curtain wall panels, doors and windows" />;

  const W = 560, H = 300, pad = 18;
  const k = Math.min((W - 2 * pad) / Math.max(data.length, 0.1), (H - 2 * pad) / Math.max(data.height, 0.1));
  const sx = (x: number) => pad + x * k, sy = (z: number) => H - pad - z * k;
  const click = (key: string, e: React.MouseEvent) => {
    const more = e.shiftKey || e.ctrlKey || e.metaKey;
    setSelected((cur) => {
      const next = new Set(more ? cur : []);
      if (cur.has(key) && more) next.delete(key); else next.add(key);
      return next;
    });
  };
  const keys = chosen.length === cells.length && cells.length > 1 ? ['panel'] : chosen.map((c) => c.key);
  const givePanel = () => { if (chosen.length && panelTypeId) void execute('architecture.setCurtainPanels', { id: wall.id, keys, typeId: panelTypeId }); };
  const clearPanel = () => { if (chosen.length) void execute('architecture.setCurtainPanels', { id: wall.id, keys: clearKeys(keys, chosen.map((c) => c.key)), clear: true }); };
  const saveDraft = async () => {
    if (!draft) return;
    const panel = panelJson(draft);
    if (draft.id) await execute('architecture.updateCurtainPanelType', { id: draft.id, name: draft.name, panel });
    else {
      const r = await execute('architecture.createCurtainPanelType', { name: draft.name, panel }) as { id?: string } | null;
      if (r?.id) setPanelTypeId(r.id);
    }
    setDraft(null);
  };
  const placeDoor = async () => {
    const free = chosen.filter((c) => !c.door).map((c) => c.key);
    if (!free.length) return;
    const terms = { ...(kind === 'door' ? door : win), ...(frame ? { frameSection: frame } : {}) };
    const { command, args } = placeArgs(kind === 'door' ? 'door' : 'window', wall.id, free, kind === 'door' ? doorTypeId : windowTypeId, terms, { fit, align, offset, sill });
    await execute(command, args);
  };
  const freeKeys = () => chosen.filter((c) => !c.door).map((c) => c.key);
  const fillWith = async (operation: string) => {
    const free = freeKeys();
    if (free.length) await execute('architecture.addCurtainWindow', fillArgs(wall.id, free, operation));
  };
  const fromLight = async () => {
    const free = freeKeys();
    if (free.length && lightTypeId) await execute('architecture.curtainWindowFromLight', lightArgs(lightTypeId, light.col, light.row, wall.id, free));
  };
  const louvre = (patch: Partial<LouvreSpec>) => { if (draft) setDraft({ ...draft, louvre: { ...LOUVRE_DEFAULT, ...(draft.louvre ?? {}), ...patch } }); };
  const louvred = chosen.filter((c) => c.louvre);
  const removeDoors = () => { if (doorsChosen.length) void execute('element.delete', { ids: doorsChosen.map((d) => d.id) }); };
  const pickFrame = async (profile: unknown, library: string | null) => {
    const used = await execute('profiles.use', { profile, library }) as { section?: Section } | null;
    if (used?.section) setFrame(used.section);
  };
  const fill = (p: Rect) => (p.role === 'panel' ? '#bcd7ee' : p.role === 'mullion' || p.role === 'transom' ? '#5b6b7c' : '#999');
  const typeName = (tid: string | null) => panelTypes.find((t) => t.id === tid)?.name;
  const first = chosen[0];
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog wide" role="dialog" aria-label="Curtain wall panels, doors and windows" data-testid="curtain-cells" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title"><span>Curtain wall panels, doors and windows</span> · <span data-no-i18n>{wall.name}</span></span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">Click a cell (Shift or Ctrl/⌘ adds more). The panel type, door or window below goes to the ones chosen; they keep it when the grid changes.</p>
          <svg viewBox={`0 0 ${W} ${H}`} width={W} height={H} className="wall-profile-svg" aria-label="Elevation">
            {data.pieces.map((p) => p.outline && p.outline.length >= 3
              ? <polygon key={p.key} points={p.outline.map(([u, z]) => `${sx(u)},${sy(z)}`).join(' ')} fill={fill(p)} stroke="#1e2a3a" strokeWidth={0.3} />
              : <rect key={p.key} x={sx(p.x0)} y={sy(p.z1)} width={Math.max(1, (p.x1 - p.x0) * k)} height={Math.max(1, (p.z1 - p.z0) * k)} fill={fill(p)} stroke="#1e2a3a" strokeWidth={0.3} />)}
            {data.doors.filter((d) => d.x0 != null).map((d) => (
              <g key={d.id} data-door={d.key} data-kind={d.kind ?? 'door'}>
                <rect x={sx(d.x0!)} y={sy(d.z1!)} width={(d.x1! - d.x0!) * k} height={(d.z1! - d.z0!) * k} fill={d.kind === 'window' ? '#e8f1f8' : '#c8a27a'} stroke="#1e2a3a" strokeWidth={0.6} />
                <text x={sx((d.x0! + d.x1!) / 2)} y={sy((d.z0! + d.z1!) / 2)} textAnchor="middle" fontSize={11} fill="#1e2a3a" data-no-i18n>{d.name}</text>
              </g>
            ))}
            {/* A louvre panel's blades as lines across its cell (U2), as many as the engine lays. */}
            {cells.filter((c) => c.louvre && c.louvre.blades > 0).map((c) => {
              const n = Math.min(c.louvre!.blades, 60);
              return (
                <g key={`louvre-${c.key}`} data-louvre={c.key} stroke="#1e2a3a" strokeWidth={0.6} pointerEvents="none">
                  {Array.from({ length: n }, (_, i) => { const z = c.z0 + ((i + 0.5) / n) * (c.z1 - c.z0); return <line key={i} x1={sx(c.x0)} x2={sx(c.x1)} y1={sy(z)} y2={sy(z)} />; })}
                </g>
              );
            })}
            {cells.map((c) => (
              <rect key={c.key} x={sx(c.x0)} y={sy(c.z1)} width={Math.max(2, (c.x1 - c.x0) * k)} height={Math.max(2, (c.z1 - c.z0) * k)}
                fill={selected.has(c.key) ? 'var(--accent)' : c.own ? '#2f7f7a' : 'transparent'} fillOpacity={selected.has(c.key) ? 0.45 : c.own ? 0.3 : 0}
                stroke={selected.has(c.key) ? 'var(--accent)' : 'none'} style={{ cursor: 'pointer' }} data-cell={c.key} onClick={(e) => click(c.key, e)}>
                <title>{c.key}{typeName(c.panelType) ? ` · ${typeName(c.panelType)}` : ''}</title>
              </rect>
            ))}
          </svg>
          <div className="row wrap" style={{ gap: 6, margin: '6px 0' }}>
            <button type="button" className="btn small" onClick={() => setSelected(new Set(cells.map((c) => c.key)))}>Every cell</button>
            <button type="button" className="btn small" onClick={() => setSelected(new Set())}>None</button>
            <span className="muted small"><span data-no-i18n>{chosen.length}</span> <span>chosen</span>{first && <> · <span data-no-i18n>{first.key}</span></>}</span>
            {data.doors.filter((d) => d.problem).map((d) => <span key={d.id} className="warn small"><span data-no-i18n>{d.name}</span>: {d.problem}</span>)}
          </div>
          <div className="row" style={{ alignItems: 'flex-start', gap: 16, opacity: chosen.length ? 1 : 0.6 }}>
            <fieldset className="grow">
              <legend>Panel</legend>
              <label className="field-line"><span className="eyebrow">Panel type</span>
                <select data-field="cell-panel-type" value={panelTypeId} onChange={(e) => setPanelTypeId(e.target.value)}>
                  <option value="">—</option>
                  {panelTypes.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
                </select>
              </label>
              <div className="row wrap" style={{ gap: 6 }}>
                <button type="button" className="btn small" data-action="cells-panel-new" onClick={() => setDraft({ name: '', kind: 'framed', thickness: 0.03, offset: 0, frameWidth: 0.05, frameDepth: 0.08, inset: 0.015, infill: 'solid' })}><Plus size={13} />New panel type…</button>
                {panelTypeId && <button type="button" className="btn small" onClick={() => { const t = panelTypes.find((x) => x.id === panelTypeId); if (t) setDraft({ ...(t.props.panel as unknown as PanelSpec), name: t.name, id: t.id }); }}>Edit</button>}
                <button type="button" className="btn small primary" data-action="cells-panel-apply" disabled={!chosen.length || !panelTypeId} onClick={givePanel}>Give to the chosen</button>
                <button type="button" className="btn small" data-action="cells-panel-reset" disabled={!chosen.some((c) => c.own)} onClick={clearPanel} title="The chosen cells go back to the curtain wall type's panel">The type&apos;s panel</button>
              </div>
              {louvred.slice(0, 4).map((c) => (
                <p key={c.key} className={`small ${c.louvre!.problem ? 'warn' : 'muted'}`} data-testid="cell-louvre-readout">
                  <span data-no-i18n>{c.key}</span>: {c.louvre!.problem
                    ? <span>{c.louvre!.problem}</span>
                    : <><span data-no-i18n>{c.louvre!.blades}</span> <span>blades</span> · <span>free area</span> <span data-no-i18n>{c.louvre!.freeArea.toFixed(2)} m²</span></>}
                </p>
              ))}
              {draft && (
                <div className="fields-grid" data-testid="panel-type-editor" style={{ marginTop: 6 }}>
                  <label className="field-line"><span className="eyebrow">Type name</span><input data-field="panel-name" value={draft.name} onChange={(e) => setDraft({ ...draft, name: e.target.value })} /></label>
                  <label className="field-line"><span className="eyebrow">Kind</span>
                    <select data-field="panel-kind" value={draft.kind} onChange={(e) => { const k = e.target.value as PanelSpec['kind']; setDraft({ ...draft, kind: k, ...(k === 'louvre' && !draft.louvre ? { louvre: { ...LOUVRE_DEFAULT } } : {}) }); }}>
                      {PANEL_KINDS.map((x) => <option key={x.id} value={x.id}>{x.label}</option>)}
                    </select>
                  </label>
                  {draft.kind !== 'empty' && <>
                    {draft.kind !== 'louvre' && <label className="field-line"><span className="eyebrow">Thickness</span><LengthField metres={draft.thickness} min={0.001} onCommit={(v) => { if (v != null) setDraft({ ...draft, thickness: v }); }} /></label>}
                    <label className="field-line" title="Its middle out of the curtain wall's axis, towards the outside"><span className="eyebrow">Offset out</span><LengthField metres={draft.offset} onCommit={(v) => { if (v != null) setDraft({ ...draft, offset: v }); }} /></label>
                    <label className="field-line"><span className="eyebrow">Material</span><MaterialPicker value={draft.material ?? ''} allowEmpty placeholder="the type's" onChange={(m) => setDraft({ ...draft, material: m || null })} /></label>
                  </>}
                  {draft.kind === 'framed' && <>
                    <label className="field-line"><span className="eyebrow">Infill</span>
                      <select value={draft.infill} onChange={(e) => setDraft({ ...draft, infill: e.target.value as PanelSpec['infill'] })}><option value="glass">Glass</option><option value="solid">Solid</option></select>
                    </label>
                    <label className="field-line"><span className="eyebrow">Frame width</span><LengthField metres={draft.frameWidth} min={0.001} onCommit={(v) => { if (v != null) setDraft({ ...draft, frameWidth: v }); }} /></label>
                    <label className="field-line"><span className="eyebrow">Frame depth</span><LengthField metres={draft.frameDepth} min={0.001} onCommit={(v) => { if (v != null) setDraft({ ...draft, frameDepth: v }); }} /></label>
                    <label className="field-line" title="How far the infill sits back from the frame's outer face"><span className="eyebrow">Inset</span><LengthField metres={draft.inset} min={0} onCommit={(v) => { if (v != null) setDraft({ ...draft, inset: v }); }} /></label>
                    <label className="field-line"><span className="eyebrow">Frame material</span><MaterialPicker value={draft.frameMaterial ?? ''} allowEmpty placeholder="the type's" onChange={(m) => setDraft({ ...draft, frameMaterial: m || null })} /></label>
                  </>}
                  {/* A fixed louvre bank (forum topic 420, U2): its blades between carriers in the cell; an operable one is a window (Louvre, operable). */}
                  {draft.kind === 'louvre' && (() => {
                    const l = { ...LOUVRE_DEFAULT, ...(draft.louvre ?? {}) };
                    return <>
                      <label className="field-line"><span className="eyebrow">Blade</span>
                        <select data-field="louvre-blade" value={l.blade} onChange={(e) => louvre({ blade: e.target.value as LouvreSpec['blade'] })}>
                          <option value="glass">Glass</option><option value="aluminium">Aluminium</option><option value="timber">Timber</option>
                        </select>
                      </label>
                      <label className="field-line"><span className="eyebrow">Blade width</span><LengthField testId="louvre-width" metres={l.width} min={0.02} onCommit={(v) => { if (v != null) louvre({ width: v }); }} /></label>
                      <label className="field-line" title="How far each blade laps over the next when closed"><span className="eyebrow">Overlap</span><LengthField testId="louvre-overlap" metres={l.overlap} min={0} onCommit={(v) => { if (v != null) louvre({ overlap: v }); }} /></label>
                      <label className="field-line" title="Empty: as many as the overlap gives"><span className="eyebrow">Blade count</span><NumberField testId="louvre-count" value={l.count ?? null} min={2} max={200} integer placeholder="from the overlap" onCommit={(n) => louvre({ count: n != null && n > 0 ? Math.round(n) : null })} /></label>
                      <label className="field-line" title="0: closed"><span className="eyebrow">Angle</span><NumberField testId="louvre-angle" value={l.angle} suffix="°" min={-90} max={90} onCommit={(n) => louvre({ angle: n ?? 0 })} /></label>
                    </>;
                  })()}
                  <div className="row" style={{ gap: 6 }}>
                    <button type="button" className="btn small primary" data-action="panel-type-save" onClick={() => void saveDraft()}><Save size={13} />Save the panel type</button>
                    <button type="button" className="btn small" onClick={() => setDraft(null)}>Cancel</button>
                  </div>
                </div>
              )}
            </fieldset>
            <fieldset className="grow">
              <legend>
                <span className="seg small" role="radiogroup" aria-label="Door or window">
                  <button type="button" role="radio" aria-checked={kind === 'door'} className={`seg-item${kind === 'door' ? ' on' : ''}`} data-action="cells-kind-door" onClick={() => setKind('door')}><DoorOpen size={13} />Door</button>
                  <button type="button" role="radio" aria-checked={kind === 'window'} className={`seg-item${kind === 'window' ? ' on' : ''}`} data-action="cells-kind-window" onClick={() => setKind('window')}><AppWindow size={13} />Window</button>
                  <button type="button" role="radio" aria-checked={kind === 'sash'} className={`seg-item${kind === 'sash' ? ' on' : ''}`} data-action="cells-kind-sash" onClick={() => setKind('sash')}><PanelTop size={13} />Sash</button>
                  <button type="button" role="radio" aria-checked={kind === 'louvre'} className={`seg-item${kind === 'louvre' ? ' on' : ''}`} data-action="cells-kind-louvre" onClick={() => setKind('louvre')}><Blinds size={13} />Louvre (operable)</button>
                  <button type="button" role="radio" aria-checked={kind === 'light'} className={`seg-item${kind === 'light' ? ' on' : ''}`} data-action="cells-kind-light" onClick={() => setKind('light')}><Layers size={13} />Light of a window type…</button>
                </span>
              </legend>
              {kind === 'sash' || kind === 'louvre' || kind === 'light' ? <>
                {kind === 'sash' && <label className="field-line"><span className="eyebrow">Opens</span>
                  <select data-field="sash-operation" value={sashOp} onChange={(e) => setSashOp(e.target.value)}>
                    {SASH_OPS.map((o) => <option key={o.id} value={o.id}>{o.label}</option>)}
                  </select>
                </label>}
                {kind === 'light' && <>
                  <label className="field-line"><span className="eyebrow">Window type</span>
                    <select data-field="light-window-type" value={lightTypeId} onChange={(e) => setLightTypeId(e.target.value)}>
                      <option value="">—</option>
                      {windowTypes.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
                    </select>
                  </label>
                  <label className="field-line" title="Counted from 1 at the left, seen from outside"><span className="eyebrow">Column of the light</span><NumberField testId="light-col" value={light.col} min={1} max={50} integer onCommit={(n) => setLight({ ...light, col: Math.max(1, Math.round(n ?? 1)) })} /></label>
                  <label className="field-line" title="Counted from 1 at the bottom"><span className="eyebrow">Row of the light</span><NumberField testId="light-row" value={light.row} min={1} max={50} integer onCommit={(n) => setLight({ ...light, row: Math.max(1, Math.round(n ?? 1)) })} /></label>
                </>}
                <div className="row wrap" style={{ gap: 6 }}>
                  {kind === 'sash' && <button type="button" className="btn small primary" data-action="cells-sash-place" disabled={!chosen.some((c) => !c.door)} onClick={() => void fillWith(sashOp)}><PanelTop size={13} />Sash in the chosen</button>}
                  {kind === 'louvre' && <button type="button" className="btn small primary" data-action="cells-louvre-place" disabled={!chosen.some((c) => !c.door)} onClick={() => void fillWith('louvre')}><Blinds size={13} />Operable louvre in the chosen</button>}
                  {kind === 'light' && <button type="button" className="btn small primary" data-action="cells-light-place" disabled={!chosen.some((c) => !c.door) || !lightTypeId} onClick={() => void fromLight()}><Layers size={13} />Light in the chosen</button>}
                  <button type="button" className="btn small" data-action="cells-fill-remove" disabled={!doorsChosen.length} onClick={removeDoors}><Trash2 size={13} />Take the window out</button>
                </div>
                {kind === 'light'
                  ? <p className="muted small">A one-light curtain window type is copied from that light (its opening, sash, glazing and louvres) and fills the chosen cells; the window type itself is left as it is.</p>
                  : <p className="muted small">A one-light curtain window fills each chosen cell and follows it when the grid changes; its type is made once and used again. A fixed louvre is a panel: a panel type of the kind Louvre (fixed blades).</p>}
              </> : kind === 'door' ? <>
                <label className="field-line"><span className="eyebrow">Door type</span>
                  <select data-field="cell-door-type" value={doorTypeId} onChange={(e) => setDoorTypeId(e.target.value)}>
                    <option value={NEW}>New curtain wall door</option>
                    {doorTypes.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
                  </select>
                </label>
                {doorTypeId === NEW && <>
                  <label className="field-line"><span className="eyebrow">Leaves</span>
                    <select data-field="door-leaves" value={door.leaves} onChange={(e) => setDoor({ ...door, leaves: Number(e.target.value), width: Number(e.target.value) === 2 ? Math.max(door.width, 1.6) : door.width })}><option value={1}>Single</option><option value={2}>Double</option></select>
                  </label>
                  <label className="field-line"><span className="eyebrow">Opening</span>
                    <select data-field="door-operation" value={door.operation} onChange={(e) => setDoor({ ...door, operation: e.target.value })}><option value="swing">Swinging</option><option value="sliding">Sliding</option></select>
                  </label>
                  <label className="field-line"><span className="eyebrow">Width</span><LengthField metres={door.width} min={0.4} onCommit={(v) => { if (v != null) setDoor({ ...door, width: v }); }} /></label>
                  <label className="field-line"><span className="eyebrow">Height</span><LengthField metres={door.height} min={1} onCommit={(v) => { if (v != null) setDoor({ ...door, height: v }); }} /></label>
                  <label className="check-line"><input type="checkbox" checked={door.glazed} onChange={(e) => setDoor({ ...door, glazed: e.target.checked })} /> Glazed leaves</label>
                </>}
              </> : <>
                <label className="field-line"><span className="eyebrow">Window type</span>
                  <select data-field="cell-window-type" value={windowTypeId} onChange={(e) => setWindowTypeId(e.target.value)}>
                    <option value={NEW}>New curtain wall window</option>
                    {windowTypes.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
                  </select>
                </label>
                {windowTypeId === NEW && <>
                  <label className="field-line"><span className="eyebrow">Panes</span>
                    <select data-field="window-lights" value={win.lights} onChange={(e) => setWin({ ...win, lights: Number(e.target.value), width: Number(e.target.value) === 2 ? Math.max(win.width, 1.6) : win.width })}><option value={1}>One light</option><option value={2}>Two lights</option></select>
                  </label>
                  <label className="field-line"><span className="eyebrow">Opens</span>
                    <select data-field="window-operation" value={win.operation} onChange={(e) => setWin({ ...win, operation: e.target.value })}>
                      {CURTAIN_WINDOW_OPS.map((o) => <option key={o.id} value={o.id}>{o.label}</option>)}
                    </select>
                  </label>
                  <label className="field-line"><span className="eyebrow">Width</span><LengthField metres={win.width} min={0.3} onCommit={(v) => { if (v != null) setWin({ ...win, width: v }); }} /></label>
                  <label className="field-line"><span className="eyebrow">Height</span><LengthField metres={win.height} min={0.3} onCommit={(v) => { if (v != null) setWin({ ...win, height: v }); }} /></label>
                </>}
              </>}
              {(kind === 'door' || kind === 'window') && <>
              {(kind === 'door' ? doorTypeId : windowTypeId) === NEW && (
                <label className="field-line"><span className="eyebrow">Frame profile</span>
                  <ProfilePickerField use="frame" testId="curtain-door-frame" value={frame?.name ?? null} onPick={(p, library) => void pickFrame(p, library)} />
                </label>
              )}
              <label className="check-line" title="Its width and height are the cell's, and follow it when the grid changes"><input type="checkbox" data-field="door-fit" checked={fit} onChange={(e) => setFit(e.target.checked)} /> Fill the cell</label>
              {!fit && <>
                <label className="field-line"><span className="eyebrow">In the cell</span>
                  <select data-field="door-align" value={align} onChange={(e) => setAlign(e.target.value)}><option value="left">Left</option><option value="center">Centre</option><option value="right">Right</option></select>
                </label>
                <label className="field-line" title="From where it is aligned, into the cell"><span className="eyebrow">Offset</span><LengthField metres={offset} onCommit={(v) => { if (v != null) setOffset(v); }} /></label>
                {kind === 'window' && <label className="field-line" title={SILL_TIP}><span className="eyebrow">Sill</span><LengthField testId="window-sill" metres={sill} min={0} onCommit={(v) => { if (v != null) setSill(v); }} /></label>}
              </>}
              <div className="row wrap" style={{ gap: 6 }}>
                {kind === 'door'
                  ? <button type="button" className="btn small primary" data-action="cells-door-place" disabled={!chosen.some((c) => !c.door)} onClick={() => void placeDoor()}><DoorOpen size={13} />Door in the chosen</button>
                  : <button type="button" className="btn small primary" data-action="cells-window-place" disabled={!chosen.some((c) => !c.door)} onClick={() => void placeDoor()}><AppWindow size={13} />Window in the chosen</button>}
                <button type="button" className="btn small" data-action="cells-door-remove" disabled={!doorsChosen.length} onClick={removeDoors}><Trash2 size={13} />{doorsChosen.some((d) => d.kind === 'window') && !doorsChosen.some((d) => d.kind !== 'window') ? 'Take the window out' : 'Take the door out'}</button>
              </div>
              {kind === 'door'
                ? <p className="muted small">Hand, side and type: select the door. A door smaller than its cell gets a transom over it and a mullion beside it, glazed with the cell&apos;s panel.</p>
                : <p className="muted small">Hand, side and type: select the window. A window smaller than its cell gets a transom over and under it and a mullion beside it, glazed with the cell&apos;s panel.</p>}
              </>}
            </fieldset>
          </div>
        </div>
        {error && <p className="error-text" role="alert" style={{ margin: '0 12px' }}>{error}</p>}
        <footer className="dialog-foot">
          <span className="grow" />
          <button type="button" className="btn" onClick={close}>Close</button>
        </footer>
      </div>
    </div>
  );
}
