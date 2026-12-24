/**
 * Opening closures (forum topic 393, decisions 1220 and 1281, docs/plan-opening-wraps.md stage 1): how a wall's layers finish at
 * a door's or window's jambs and head. A closure gives each side (exterior, interior) rules for its layers counted from that face:
 * return (the layer turns into the reveal, its own thickness, lining what is inside it to the frame), overlap (the layer goes past
 * the opening's edge over the frame), cut (flush, any layer not named). The engine builds them (`OpeningClosures`, the reveal's
 * pieces of the door or window). Lapin's own closures are indicative; a project's are its own. A wall type gives its openings'
 * default, a door or window its own (Properties).
 */

import { useEffect, useMemo, useState } from 'react';
import { Copy, Layers3, Plus, Trash2, X } from 'lucide-react';
import { execute, query, useSession } from '../../engine/session';
import { LengthField } from '../../shell/cells';
import { useUi } from '../../app/store';
import type { ToolDef } from '../../platform/module';

export type ClosureRuleKind = 'cut' | 'return' | 'overlap' | 'under';
export interface ClosureRule { layer: number; rule: ClosureRuleKind; thickness?: number | string; distance?: number | string }
export interface ClosureJson { name: string; exterior: ClosureRule[]; interior: ClosureRule[]; gap?: { width: number; material?: string } | null; rebate?: { depth: number; width: number } | null }
export interface ClosureEntry { id: string; closure: ClosureJson; builtIn: boolean }

export const CLOSURE_TIP = 'How the wall\'s layers finish at its doors and windows: each layer\'s rule by its place from the face (return, overlap over the frame, or flush). Empty: the reveal as the door\'s or window\'s type says.';

/** Lapin's closures (indicative) and the project's. */
export function useClosures(): ClosureEntry[] {
  const nodes = useSession((s) => s.nodes);
  const info = useSession((s) => s.info);
  return useMemo(() => {
    const builtIn = ((info?.catalogs['architecture.closureCatalogue'] as unknown as { id: string; closure: ClosureJson }[] | undefined) ?? [])
      .map((b) => ({ id: b.id, closure: b.closure, builtIn: true }));
    const own = [...nodes.values()].filter((n) => n.type === 'LapinClosure').map((n) => ({ id: n.id, closure: { ...(n.props.closure as unknown as ClosureJson), name: n.name }, builtIn: false }));
    return [...builtIn, ...own];
  }, [nodes, info]);
}

/** The dropdown on a wall type or a door or window: its own closure, or none (`empty`: what none means there). */
export function ClosureField({ ids, value, empty, disabled, testId = 'closure' }: { ids: string[]; value: string | null; empty: string; disabled?: boolean; testId?: string }) {
  const closures = useClosures();
  return (
    <select data-testid={testId} title={CLOSURE_TIP} value={value ?? ''} disabled={disabled || ids.length === 0}
      onChange={(e) => void execute('architecture.setClosure', { ids, closureId: e.target.value || null })}>
      <option value="">{empty}</option>
      {closures.map((c) => <option key={c.id} value={c.id} data-no-i18n={!c.builtIn || undefined}>{c.closure.name}</option>)}
    </select>
  );
}

/** A door's or window's edges, each with a closure of its own (decision 1282): left and right as its type is drawn (they follow its hand). */
export const EDGES: { id: 'left' | 'right' | 'head' | 'sill'; label: string }[] = [
  { id: 'left', label: 'Left jamb' }, { id: 'right', label: 'Right jamb' }, { id: 'head', label: 'Head edge' }, { id: 'sill', label: 'Sill edge' },
];

/** One edge's dropdown on doors and windows: its own closure, or the whole element's (the sill: open, unless a closure is given). */
export function ClosureEdgeField({ ids, edge, value, disabled }: { ids: string[]; edge: string; value: string | null; disabled?: boolean }) {
  const closures = useClosures();
  return (
    <select data-testid={`fill-closure-${edge}`} value={value ?? ''} disabled={disabled || ids.length === 0}
      title={edge === 'sill' ? 'The sill edge: open (nothing lines the parapet) unless a closure is given; its Under the sill rules lay a layer under the sill' : 'This edge\'s own closure; empty: the door\'s or window\'s'}
      onChange={(e) => void execute('architecture.setClosure', { ids, edge, closureId: e.target.value || null })}>
      <option value="">{edge === 'sill' ? 'Left open' : 'As the whole'}</option>
      {closures.map((c) => <option key={c.id} value={c.id} data-no-i18n={!c.builtIn || undefined}>{c.closure.name}</option>)}
    </select>
  );
}

/** A rule's value as typed: a length in mm, or a formula (= …, in metres). */
function shown(v: number | string | undefined): string {
  if (v == null) return '';
  return typeof v === 'number' ? String(Math.round(v * 1e6) / 1e3) : v;
}
function typed(t: string): number | string | undefined {
  const s = t.trim();
  if (!s) return undefined;
  if (s.startsWith('=')) return s;
  const n = Number(s.replace(',', '.'));
  return Number.isFinite(n) ? n / 1000 : s;
}

function SideTable({ title, rows, onChange, readOnly, side }: { title: string; rows: ClosureRule[]; onChange: (r: ClosureRule[]) => void; readOnly: boolean; side: string }) {
  const set = (i: number, patch: Partial<ClosureRule>) => onChange(rows.map((r, j) => (j === i ? { ...r, ...patch } : r)));
  return (
    <fieldset className="field-group" data-testid={`closure-${side}`}>
      <legend className="eyebrow">{title}</legend>
      <table className="compact">
        <thead><tr><th title="Its place from the face: 1 is the outermost layer with a thickness">Layer</th><th>Rule</th><th title="A length in mm, or a formula (= min(0.025, layer.thickness), in metres; layer.thickness, wall.thickness, frame.depth, frame.offset)">Thickness or distance</th><th /></tr></thead>
        <tbody>
          {rows.map((r, i) => (
            <tr key={i}>
              <td><input type="number" min={1} max={20} step={1} style={{ width: 48 }} value={r.layer} disabled={readOnly} data-testid={`closure-${side}-layer`}
                onChange={(e) => set(i, { layer: Math.max(1, Math.round(Number(e.target.value) || 1)) })} /></td>
              <td>
                <select value={r.rule} disabled={readOnly} data-testid={`closure-${side}-rule`} onChange={(e) => set(i, { rule: e.target.value as ClosureRuleKind })}>
                  <option value="return" title="The layer turns into the reveal and lines what is inside it, to the frame">Return</option>
                  <option value="overlap" title="The layer goes past the opening's edge, over the frame">Overlap over the frame</option>
                  <option value="cut" title="Flush at the opening">Flush</option>
                  <option value="under" title="On a sill edge: the layer laid under the exterior sill or the window board, this thick">Under the sill</option>
                </select>
              </td>
              <td>{r.rule !== 'cut' && (
                <input style={{ width: 200 }} placeholder="mm, or = formula" disabled={readOnly} data-testid={`closure-${side}-value`}
                  defaultValue={shown(r.rule === 'overlap' ? r.distance : r.thickness)} key={`${i}:${r.rule}:${shown(r.rule === 'overlap' ? r.distance : r.thickness)}`}
                  onBlur={(e) => set(i, r.rule === 'overlap' ? { distance: typed(e.target.value), thickness: undefined } : { thickness: typed(e.target.value), distance: undefined })} />
              )}</td>
              <td>{!readOnly && <button type="button" className="icon" title="Remove the rule" aria-label="Remove the rule" onClick={() => onChange(rows.filter((_, j) => j !== i))}><Trash2 size={13} /></button>}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {!readOnly && <button type="button" className="btn small" data-testid={`closure-${side}-add`} onClick={() => onChange([...rows, { layer: (rows.at(-1)?.layer ?? 0) + 1, rule: 'return', thickness: 0.01 }])}><Plus size={12} />Add a rule</button>}
    </fieldset>
  );
}

interface CutItem { element: 'wall' | 'fill'; name: string; key?: string | null; color: string; material?: string | null; loops: [number, number][][] }
interface PreviewData { problem?: string; plan?: CutItem[]; section?: CutItem[]; width?: number; sill?: number; head?: number; thickness?: number; problems?: string[] }

/** One crop of a section: the cut faces in their materials' colours, x to the right, y up (flip: the plan's Y down). */
function Crop({ items, box, flipY, label, testId }: { items: CutItem[]; box: [number, number, number, number]; flipY?: boolean; label: string; testId: string }) {
  const nodes = useSession((s) => s.nodes);
  const [x0, x1, y0, y1] = box;
  const w = 180, h = Math.round((w * (y1 - y0)) / (x1 - x0));
  const px = (x: number) => ((x - x0) / (x1 - x0)) * w;
  const py = (y: number) => (flipY ? ((y - y0) / (y1 - y0)) * h : h - ((y - y0) / (y1 - y0)) * h);
  return (
    <figure className="closure-preview" style={{ margin: 0 }}>
      <svg width={w} height={h} viewBox={`0 0 ${w} ${h}`} data-testid={testId} style={{ background: 'var(--paper, #fff)', border: '1px solid var(--line, #ccc)' }}>
        {items.map((it, i) => {
          const node = it.material ? nodes.get(it.material) : undefined;
          const fill = typeof node?.props.color === 'string' ? node.props.color : it.color;
          const d = it.loops.map((l) => `M${l.map(([x, y]) => `${px(x).toFixed(1)},${py(y).toFixed(1)}`).join('L')}Z`).join('');
          return <path key={i} d={d} fill={fill} fillRule="evenodd" stroke="#2b2b2b" strokeWidth={it.element === 'fill' && it.key?.startsWith('reveal') ? 1.1 : 0.6}><title>{it.name}</title></path>;
        })}
      </svg>
      <figcaption className="muted small">{label}</figcaption>
    </figure>
  );
}

/** The engine's preview of a draft (decision 1283): a window built with it in a piece of wall, its jamb in plan, its head and sill in section. */
export function ClosurePreview({ draft }: { draft: ClosureJson }) {
  const model = useSession((s) => s.nodes);
  const wallTypes = useMemo(() => [...model.values()].filter((n) => n.type === 'IfcWallType'), [model]);
  const [wallTypeId, setWallTypeId] = useState<string>('');
  const [from, setFrom] = useState<'core' | 'exterior' | 'centre'>('core');
  const [sills, setSills] = useState(true);
  const [data, setData] = useState<PreviewData | null>(null);
  useEffect(() => {
    let live = true;
    const t = setTimeout(() => { void query<PreviewData>('architecture.closurePreview', { closure: draft, wallTypeId: wallTypeId || null, from, sills }).then((p) => { if (live) setData(p); }).catch(() => undefined); }, 250);
    return () => { live = false; clearTimeout(t); };
  }, [draft, wallTypeId, from, sills]);
  const w = data?.width ?? 1.2, t = data?.thickness ?? 0.4, sill = data?.sill ?? 0.9, head = data?.head ?? 2.4;
  return (
    <fieldset className="field-group" data-testid="closure-preview">
      <legend className="eyebrow">Preview</legend>
      <span className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
        <select value={wallTypeId} title="The wall type the preview builds it in" onChange={(e) => setWallTypeId(e.target.value)}>
          <option value="">The project's first wall type</option>
          {wallTypes.map((n) => <option key={n.id} value={n.id} data-no-i18n>{n.name}</option>)}
        </select>
        <select value={from} title="Where the preview's frame sits" onChange={(e) => setFrom(e.target.value as 'core' | 'exterior' | 'centre')}>
          <option value="core">Frame from the core</option><option value="exterior">Frame from the exterior finish</option><option value="centre">Frame in the wall's centre</option>
        </select>
        <label className="check"><input type="checkbox" checked={sills} onChange={(e) => setSills(e.target.checked)} /><span>With sills</span></label>
      </span>
      {data?.problem ? <p className="muted small">{data.problem}</p> : data && (
        <span className="row" style={{ gap: 8, alignItems: 'flex-start', flexWrap: 'wrap' }}>
          <Crop items={data.plan ?? []} box={[-w / 2 - 0.3, -w / 2 + 0.2, -t / 2 - 0.08, t / 2 + 0.08]} label="Left jamb, in plan (outside down)" testId="closure-preview-plan" />
          <Crop items={data.section ?? []} box={[-t / 2 - 0.12, t / 2 + 0.08, head - 0.22, head + 0.25]} label="Head, in section (outside left)" testId="closure-preview-head" />
          <Crop items={data.section ?? []} box={[-t / 2 - 0.12, t / 2 + 0.08, sill - 0.25, sill + 0.22]} label="Sill, in section (outside left)" testId="closure-preview-sill" />
        </span>
      )}
      {(data?.problems?.length ?? 0) > 0 && <ul className="muted small" data-no-i18n>{data!.problems!.map((p) => <li key={p}>{p}</li>)}</ul>}
    </fieldset>
  );
}

/** Architecture → Building element types → Opening closures…: the list, a closure's two sides, save, save as, delete. */
export function ClosuresDialog() {
  const closures = useClosures();
  const close = () => useUi.setState({ dialog: null });
  const [editing, setEditing] = useState<string | null>(closures[0]?.id ?? null);
  const current = closures.find((c) => c.id === editing) ?? null;
  const [draft, setDraft] = useState<ClosureJson>(() => current?.closure ?? { name: '', exterior: [], interior: [] });
  const pick = (c: ClosureEntry | null) => { setEditing(c?.id ?? null); setDraft(c ? structuredClone(c.closure) : { name: '', exterior: [{ layer: 1, rule: 'return', thickness: 0.01 }], interior: [{ layer: 1, rule: 'return', thickness: 0.015 }] }); };
  const readOnly = current?.builtIn ?? false;
  const save = async (asNew: boolean) => {
    const name = asNew && current ? `${draft.name} (copy)` : draft.name;
    const r = await execute('architecture.saveClosure', { ...(asNew || !current ? {} : { id: current.id }), name, exterior: draft.exterior, interior: draft.interior, ...(draft.gap ? { gap: draft.gap } : {}), ...(draft.rebate ? { rebate: draft.rebate } : {}) }) as { id?: string } | null;
    if (r?.id) { setEditing(r.id); setDraft({ ...draft, name }); }
  };
  return (
    <div className="dialog-backdrop" role="dialog" aria-label="Opening closures">
      <div className="dialog wide">
        <header className="dialog-head">
          <span className="panel-title">Opening closures</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body split">
          <ul className="type-list">
            {closures.map((c) => (
              <li key={c.id}>
                <button type="button" className={`tree-item${editing === c.id ? ' on' : ''}`} onClick={() => pick(c)}>
                  <span data-no-i18n={!c.builtIn || undefined}>{c.closure.name}</span>{c.builtIn && <> <span className="muted small">Lapin&apos;s, indicative</span></>}
                </button>
              </li>
            ))}
            <li><button type="button" className={`tree-item${editing === null ? ' on' : ''}`} data-testid="closure-new" onClick={() => pick(null)}><Plus size={12} /> New closure</button></li>
          </ul>
          <div className="type-edit">
            <p className="muted small">Each side&apos;s layers are counted from its face: 1 is the outermost with a thickness. A return turns the layer into the reveal and lines what is inside it, to the frame; an overlap takes it past the opening&apos;s edge, over the frame; a layer not named stays flush. Assign a closure on a wall type (its doors and windows) or on a door or window (Properties).</p>
            <label className="field-line"><span className="eyebrow">Name</span><input value={draft.name} disabled={readOnly} data-testid="closure-name" onChange={(e) => setDraft({ ...draft, name: e.target.value })} /></label>
            <SideTable title="Exterior" side="exterior" rows={draft.exterior} readOnly={readOnly} onChange={(exterior) => setDraft({ ...draft, exterior })} />
            <SideTable title="Interior" side="interior" rows={draft.interior} readOnly={readOnly} onChange={(interior) => setDraft({ ...draft, interior })} />
            {/* Decision 1284: the installation joint round the frame and the masonry rebate on the exterior. */}
            <fieldset className="field-group" data-testid="closure-joint">
              <legend className="eyebrow">Installation joint and rebate</legend>
              <span className="row" style={{ gap: 6, flexWrap: 'wrap', alignItems: 'center' }}>
                <span title="The hole grows by it round the frame (the jambs, the head and a window's sill), the frame keeping its size; measured as a length">Installation joint</span>
                <LengthField metres={draft.gap?.width ?? null} min={0} max={0.1} blank placeholder="none" testId="closure-gap" readOnly={readOnly}
                  onCommit={(m) => setDraft({ ...draft, gap: m ? { width: m, material: draft.gap?.material } : null })} />
                <input style={{ width: 120 }} placeholder="PU foam" title="The joint's material, by name" value={draft.gap?.material ?? ''} disabled={readOnly || !draft.gap}
                  onChange={(e) => draft.gap && setDraft({ ...draft, gap: { ...draft.gap, material: e.target.value || undefined } })} />
                <span title="On the exterior: the core in front of the frame stands this wide into the opening, this deep from its face (put the frame From the core, set back by the depth)">Rebate</span>
                <LengthField metres={draft.rebate?.depth ?? null} min={0} max={0.5} blank placeholder="depth" testId="closure-rebate-depth" readOnly={readOnly}
                  onCommit={(m) => setDraft({ ...draft, rebate: m ? { depth: m, width: draft.rebate?.width ?? 0.03 } : null })} />
                <LengthField metres={draft.rebate?.width ?? null} min={0} max={0.3} blank placeholder="width" testId="closure-rebate-width" readOnly={readOnly || !draft.rebate}
                  onCommit={(m) => draft.rebate && setDraft({ ...draft, rebate: m ? { ...draft.rebate, width: m } : null })} />
              </span>
            </fieldset>
            <ClosurePreview draft={draft} />
            <span className="row" style={{ gap: 6 }}>
              {!readOnly && <button type="button" className="btn primary" data-testid="closure-save" disabled={!draft.name.trim()} onClick={() => void save(false)}>Save</button>}
              {current && <button type="button" className="btn" data-testid="closure-save-as" onClick={() => void save(true)}><Copy size={13} />Save as new</button>}
              {current && !current.builtIn && <button type="button" className="btn" data-testid="closure-delete" onClick={() => void execute('architecture.deleteClosure', { id: current.id }).then(() => pick(null))}><Trash2 size={13} />Delete</button>}
            </span>
          </div>
        </div>
      </div>
    </div>
  );
}

export const closuresTool: ToolDef = { id: 'architecture.closures', label: 'Opening closures', icon: Layers3, run: () => useUi.setState({ dialog: 'closures' }) };
