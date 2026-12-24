/**
 * Parts in use (docs/plan-user-extensibility.md §5.6, audit S6; a part was a family): the Part place tool (pick a part, click on
 * the plan, R turns it a quarter, M mirrors it, the values asked for in the bar), the Properties of an object of a part (its part,
 * Edit part, Parts…), and Make part from sketch… (closed outlines drafted on a view, by the ribbon or a right-click).
 */

import { backdropClose } from '../../../shell/Dialog';
import { useEffect, useState } from 'react';
import { Component, FlipHorizontal2, Pencil, PencilRuler, RotateCw, X } from 'lucide-react';
import type { NodeDto } from '../../../engine/protocol';
import type { ToolDef } from '../../../platform/module';
import { activate, useToolTick } from '../../../platform/modules';
import { notify, select, useUi } from '../../../app/store';
import { activeStorey, execute, useSession } from '../../../engine/session';
import { formatLength, parseLength } from '../../../engine/unitsStore';
import { t as tr } from '../../../i18n';
import { registerDraftMenu } from '../../../viewport/draftMenu';
import { registerConvertHandoff } from '../../core/convertHandoffs';
import { editPart } from '../editMode';
import { partsDialog, listFamilies, previewFamily, useFamilies, useFromSketch, usePlaceFamily, sizeValues, sizesOf } from './familyApi';
import { IFC_CLASSES, className, isInsert, parseValue, placedEdges, planEdges, sketchSources, valuesOf, type FamilyDto } from './familyModel';

/** An object of a family is a placed part (decision 517): a Studio solid of operation `part`, typed by its part (IfcRelDefinesByType). */
export const isPlacedPart = (n?: NodeDto | null): boolean => !!n && n.props.operation === 'part';

/** The part (type) a placed part is typed by. */
export const partOf = (id: string): string | undefined => {
  for (const r of useSession.getState().relations.values()) if (r.class === 'IfcRelDefinesByType' && r.related.includes(id)) return r.relating;
  return undefined;
};

// ------------------------------------------------------------ the place tool

/** Puts a part in hand: the Part tool set to it (no values, no turn), waiting for a click in a view. */
export function startPlacingPart(familyId: string, withParts?: string[]): void {
  usePlaceFamily.setState({ familyId, values: {}, rotation: 0, mirror: false, with: withParts?.length ? withParts : undefined });
  useUi.setState({ dialog: null });
  if (useUi.getState().tool !== placeFamilyTool.id) activate(placeFamilyTool);
}

const redraw = () => useToolTick.setState((s) => ({ n: s.n + 1 }));
const turn = () => { usePlaceFamily.setState((s) => ({ rotation: (s.rotation + 90) % 360 })); redraw(); };
const flip = () => { usePlaceFamily.setState((s) => ({ mirror: !s.mirror })); redraw(); };

/** The ghost: the part's outline seen from above in its own frame, asked of the engine when the family or its values change. */
let ghostEdges: [number, number, number, number][] = [];

export const placeFamilyTool: ToolDef = {
  id: 'studio.part', label: 'Part', icon: Component, gesture: {
    kind: 'point',
    ghost: (at) => { const s = usePlaceFamily.getState(); return placedEdges(ghostEdges, at, s.rotation, s.mirror); },
  }, options: FamilyPlaceOptions, space: turn,
  complete: async ({ points }, ctx) => {
    const at = points[0];
    if (!at) return;
    // The click is taken: said so when the engine is slow to place it (a busy engine held it for seconds, unsaid: the film
    // findings of 06.12.2026), so it is not clicked again.
    const slow = setTimeout(() => notify(tr('Placing the part…')), 600);
    try { await placeAt(at, ctx); } finally {
      clearTimeout(slow);
      if (useUi.getState().notice === tr('Placing the part…')) notify(null);
    }
  },
};

/** The part in hand placed at a point: selected when placed, else why not said. */
async function placeAt(at: { x: number; y: number }, ctx: Parameters<NonNullable<ToolDef['complete']>>[1]): Promise<void> {
  const families = await listFamilies();
  const s = usePlaceFamily.getState();
  const family = families.find((f) => f.id === s.familyId) ?? families[0];
  if (!family) { notify('There is no part yet: make one in Studio → Parts…, or from a sketch.'); useUi.setState({ tool: null }); return; }
  if (family.id !== s.familyId) usePlaceFamily.setState({ familyId: family.id, values: {} });
  const values = valuesOf(family.def, s.values, (t) => parseLength(t));
  const r = await ctx.execute('studio.placePart', {
    typeId: family.id, storeyId: ctx.storeyId || activeStorey()?.id, at: [at.x, at.y], ...(s.rotation ? { rotation: s.rotation } : {}),
    ...(s.mirror ? { mirror: true } : {}), ...(Object.keys(values).length ? { values } : {}), ...(sizesOf(family).some((z) => z.name === s.size) ? { size: s.size } : {}),
    // An insert (pin holes, a shelf: decision 1233) goes into the carcass the click falls in; parts kept in hand with it go into it.
    ...(isInsert(family.def) ? { into: 'auto' } : {}), ...(s.with?.length && family.id === s.familyId ? { with: s.with.map((typeId) => ({ typeId })) } : {}),
  }) as { id?: string; hostId?: string } | null;
  if (r?.id) select(r.id);
  else {
    // Refused: the engine's reason; a call that said why itself (still running) keeps its word; else said all the same.
    const why = useSession.getState().error;
    const notice = useUi.getState().notice;
    if (why) notify(why); else if (!notice || notice === tr('Placing the part…')) notify(tr('The part could not be placed there.'));
    return;
  }
  if (r?.hostId) notify(tr('Inserted into the assembly: it takes the carcass\'s sizes and cuts it.'));
  else if (r?.id && isInsert(family.def)) notify(tr('Placed on its own: click inside a carcass to insert it there.'));
}

/** The bar while placing: the part, its quarter turn and mirror (R, M), the values (empty: the default). */
function FamilyPlaceOptions() {
  const s = usePlaceFamily();
  const { families } = useFamilies();
  const family = families.find((f) => f.id === s.familyId);
  useEffect(() => { if (families.length && !family) usePlaceFamily.setState({ familyId: families[0].id, values: {} }); }, [families, family]);
  // The ghost's edges: asked again when the family, its values or the model change (typed values wait a moment), never on a mouse move.
  const version = useSession((x) => x.version);
  const typedKey = JSON.stringify([s.values, s.size]);
  useEffect(() => {
    if (!family) { ghostEdges = []; redraw(); return; }
    let live = true;
    const timer = setTimeout(() => {
      const values = valuesOf(family.def, s.values, (t) => parseLength(t));
      void previewFamily({ id: family.id }, { ...sizeValues(family, s.size), ...values }).then((r) => { if (live) { ghostEdges = 'bodies' in r ? planEdges(r.bodies) : []; redraw(); } });
    }, 250);
    return () => { live = false; clearTimeout(timer); };
  }, [family?.id, typedKey, version]); // eslint-disable-line react-hooks/exhaustive-deps
  useEffect(() => () => { ghostEdges = []; }, []);
  // R and M while placing, unless a field has the key (taken before the command keys do).
  useEffect(() => {
    const on = (e: KeyboardEvent) => {
      if (e.ctrlKey || e.metaKey || e.altKey || (e.target as HTMLElement | null)?.closest?.('input, select, textarea, [role="dialog"]')) return;
      const k = e.key.toLowerCase();
      if (k !== 'r' && k !== 'm') return;
      e.preventDefault(); e.stopPropagation();
      if (k === 'r') turn(); else flip();
    };
    window.addEventListener('keydown', on, true);
    return () => window.removeEventListener('keydown', on, true);
  }, []);
  if (!families.length) return <span className="muted small">No part yet: Studio → Parts…</span>;
  return (
    <>
      <select className="cad-toggle" value={s.familyId ?? ''} data-family-pick title="The part to place" onChange={(e) => usePlaceFamily.setState({ familyId: e.target.value, values: {} })}>
        {families.map((f) => <option key={f.id} value={f.id} data-no-i18n>{f.name}</option>)}
      </select>
      {sizesOf(family).length > 0 && (
        <select className="cad-toggle" value={sizesOf(family).some((z) => z.name === s.size) ? s.size : ''} data-family-size title="Size" onChange={(e) => usePlaceFamily.setState({ size: e.target.value || undefined, values: {} })}>
          <option value="">Defaults</option>
          {sizesOf(family).map((z) => <option key={z.name} value={z.name} data-no-i18n>{z.name}</option>)}
        </select>
      )}
      <button type="button" className="cad-toggle" title="Turn a quarter (R or Space)" data-family-rotate onClick={turn}><RotateCw size={12} /> {s.rotation}°</button>
      <button type="button" className={`cad-toggle${s.mirror ? ' on' : ''}`} title="Mirror it (M)" aria-label="Mirror it (M)" data-family-mirror onClick={flip}><FlipHorizontal2 size={12} /></button>
      {family?.def.params.filter((p) => !p.formula && p.instance !== false && p.published !== false).map((p) => (
        <label key={p.key} className="cad-toggle" title={p.label}>
          <span data-no-i18n>{p.label}</span>{' '}
          <input value={s.values[p.key] ?? ''} size={6} data-no-i18n data-family-value={p.key} aria-invalid={parseValue(s.values[p.key] ?? '', p.kind, (t) => parseLength(t)) === 'bad'}
            placeholder={p.kind === 'bool' ? (p.default ? 'yes' : 'no') : p.kind === 'length' ? formatLength(Number(sizeValues(family, s.size)[p.key] ?? p.default)) : String(sizeValues(family, s.size)[p.key] ?? p.default)}
            onKeyDown={(e) => e.stopPropagation()} onChange={(e) => { const v = e.target.value; usePlaceFamily.setState((x) => ({ values: { ...x.values, [p.key]: v } })); }} />
        </label>
      ))}
      <button type="button" className="cad-toggle" data-family-edit title="The part in the Parts dialog" onClick={() => openParts(s.familyId)}><Pencil size={12} /> Edit…</button>
    </>
  );
}

/** The Parts dialog, open on the part. */
export function openParts(id: string | null | undefined): void {
  partsDialog.open = id ?? null;
  useUi.setState({ dialog: 'parts' });
}

// ------------------------------------------------------------ the object's Properties

export function PartSection({ node }: { node: NodeDto }) {
  const { families } = useFamilies();
  const relations = useSession((x) => x.relations);
  const familyId = relations && partOf(node.id);
  const family: FamilyDto | undefined = families.find((f) => f.id === familyId);
  if (!family) return <p className="muted small">Its part is not in the project.</p>;
  return (
    <dl className="fields" data-section="part">
      <dt>Part</dt>
      <dd className="row"><strong data-no-i18n>{family.name}</strong><span className="grow" />
        <button type="button" className="btn small" data-field="part-manager" onClick={() => openParts(family.id)}>Parts…</button></dd>
      {/* The way into the Parts editor, at the head of the part's Properties: never inside Parameters, which may be folded away. */}
      <dt />
      <dd><button type="button" className="btn small" data-field="edit-part-link" title="Tab, or a double click on it in 3D" onClick={() => editPart(node.id)}><PencilRuler size={12} />Parts editor (Tab)</button></dd>
      <dt>IFC class</dt><dd className="muted" data-no-i18n>{className(family.def.ifcClass)}</dd>
    </dl>
  );
}

// ------------------------------------------------------------ Make part from sketch…

/** Make part from sketch…: the closed outlines selected on a drafting view (else it says what to select), then the dialog. */
export function startPartFromSketch(): void {
  const src = sketchSources(useUi.getState().selected, useSession.getState().nodes);
  if (!src) { notify('Select closed drafting first: closed polylines, rectangles or circles drawn on a plan, a section or an elevation.'); return; }
  useFromSketch.setState({ request: src });
  useUi.setState({ dialog: 'partFromSketch' });
}

registerDraftMenu((ids, nodes) => (sketchSources(ids, nodes) ? [{ label: 'Make part from sketch…', onSelect: startPartFromSketch }] : []));
// In Convert to… too (its handoff id stays) (audit S12).
registerConvertHandoff({ id: 'family', label: 'Part…', description: 'The closed outlines chosen made a part of your own, its body drawn from them: its name, depth and class are asked next.', run: startPartFromSketch });

export function PartFromSketchDialog() {
  const request = useFromSketch((s) => s.request);
  const { families } = useFamilies();
  const [name, setName] = useState('');
  const [depth, setDepth] = useState(formatLength(0.5));
  const [cls, setCls] = useState('IfcBuildingElementProxy');
  const [parameterize, setParameterize] = useState(true);
  const [busy, setBusy] = useState(false);
  const close = () => { useFromSketch.setState({ request: null }); useUi.setState({ dialog: null }); };
  useEffect(() => { if (!name && families) setName(freeName2(families.map((f) => f.name))); }, [families]); // eslint-disable-line react-hooks/exhaustive-deps
  if (!request) return null;
  const d = parseLength(depth);
  const go = async () => {
    if (busy || d == null || d <= 0) return;
    setBusy(true);
    const r = await execute('studio.partFromSketch', { viewId: request.viewId, ids: request.ids, name: name.trim() || tr('Part'), depth: d, parameterize, ifcClass: cls, constrain: true }) as { id?: string } | null;
    setBusy(false);
    if (!r?.id) { notify(useSession.getState().error ?? 'The part could not be made.'); return; }
    notify('Part made: its parameters are W, H and D. The Parts editor opens its sketches.');
    close();
    openParts(r.id);
  };
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div data-enter="own" className="dialog tpl-save" role="dialog" aria-label="Make part from sketch" data-dialog="part-from-sketch" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Make part from sketch</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <label className="doc-info-row"><span className="muted small">Name</span>
            <input autoFocus value={name} onChange={(e) => setName(e.target.value)} data-field="fs-name" data-no-i18n onKeyDown={(e) => { if (e.key === 'Enter') void go(); }} /></label>
          <label className="doc-info-row"><span className="muted small">Depth</span>
            <input value={depth} onChange={(e) => setDepth(e.target.value)} data-field="fs-depth" data-no-i18n aria-invalid={d == null || d <= 0} onKeyDown={(e) => { if (e.key === 'Enter') void go(); }} /></label>
          <label className="doc-info-row"><span className="muted small">IFC class</span>
            <select value={cls} onChange={(e) => setCls(e.target.value)} data-field="fs-class">{IFC_CLASSES.map((c) => <option key={c} value={c} data-no-i18n>{className(c)} ({c})</option>)}</select></label>
          <label className="row"><input type="checkbox" checked={parameterize} onChange={(e) => setParameterize(e.target.checked)} data-field="fs-parameterize" />Width, height and depth as parameters (W, H, D)</label>
          <p className="muted small">{`${request.ids.length} ${tr(request.ids.length === 1 ? 'outline' : 'outlines')}`}</p>
          <p className="muted small">A plan's outlines lie flat, a section's or an elevation's stand. The drafting stays.</p>
        </div>
        <footer className="dialog-foot">
          <span className="grow" />
          <button type="button" className="btn" onClick={close}>Cancel</button>
          <button type="button" className="btn primary" disabled={busy || d == null || d <= 0} onClick={() => void go()} data-field="fs-go">Make part</button>
        </footer>
      </div>
    </div>
  );
}

export const freeName2 = (taken: string[]): string => {
  const base = tr('Part');
  if (!taken.includes(base)) return base;
  for (let i = 2; ; i++) if (!taken.includes(`${base} ${i}`)) return `${base} ${i}`;
};
