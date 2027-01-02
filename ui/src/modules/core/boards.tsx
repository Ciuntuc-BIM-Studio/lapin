/**
 * The symbol's and the title block's boards on the shared sketch canvas (audit S11 stage 2, docs/plan-sketch-canvas.md §4): each a
 * paper view of its own at 1:1 in its millimetres (`drafting.editSymbol`, `drafting.editTitleBlock`), drawn on with every Draft
 * command, snap and grip; the fields the payload keeps beside the drawing (a symbol's name, scale, attributes and turned preview;
 * a title block's box, corner, frame and fields) in a panel beside it. Finish writes the symbol or the template in one undo step,
 * Cancel drops the board. The old editors stay for an edition without drafting or Studio's sketch bar.
 */

import { parseDecimal } from '../../shell/parseDecimal';
import { useEffect, useMemo, useState } from 'react';
import { Copy, FlipHorizontal2, FlipVertical2, Folder, FolderPlus, Image as ImageIcon, Plus, RotateCw, Trash2 } from 'lucide-react';
import { leaveView, notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { importLogo } from '../../engine/files';
import { hasModule } from '../../platform/brand';
import { ANNOTATE_TOOLS, MODIFY_TOOLS, registerBoard, rememberReturn, SKETCH_TOOLS, takeReturn, type Board } from '../../viewport/sketch/board';
import { pensToSvg } from './documents/docModel';
import { previewSymbol, symbolFields, type SymFields } from './symbols/symbols';
import { keepSymbol, previewImage, updateLibrarySymbol, type SymAttr, type SymControl, type SymControlAction, type SymDef, type SymLayer, type SymPreview } from './symbols/symbolModel';
import { holds, layerTree, newLayer } from './symbols/symbolLayers';
import { titleBlockFields, type TbFields } from './titleBlocks/titleBlocks';
import { ANCHORS, type TbTemplate } from './titleBlocks/titleBlockModel';

const BOARD_TOOLS = [...SKETCH_TOOLS, ...MODIFY_TOOLS, ...ANNOTATE_TOOLS];

/** Whether the boards can be used in this edition: drafting draws on them, Studio's bar finishes them. */
export const boardsAvailable = (): boolean => hasModule('drafting') && hasModule('studio');

/** Which library symbol a board is of (this computer's, kept by the interface). */
const libraryOf = new Map<string, string>();

function open(viewId: string, dialog: string) {
  const s = useUi.getState();
  rememberReturn(viewId, { view: s.view, planViewId: s.planViewId, drawingViewId: s.drawingViewId, dialog });
  useUi.setState({ dialog: null, view: 'drawing', drawingViewId: viewId, tool: null, selected: [], selection: null });
}

/** Back where the board was opened from, its dialog open again (a project reopened with the board open: the plan). */
function leave(viewId: string) {
  libraryOf.delete(viewId);
  const back = takeReturn(viewId) ?? { view: 'plan', drawingViewId: null };
  leaveView(viewId, back as Partial<ReturnType<typeof useUi.getState>>);
}

/** A command whose refusal the user reads; the board stays when it refuses. */
async function run<T>(command: string, args: Record<string, unknown>): Promise<T | null> {
  const r = await execute(command, args) as T | null;
  const err = useSession.getState().error;
  if (r == null && err) notify(err);
  return r;
}

// ------------------------------------------------------------ symbols

/**
 * Opens a symbol on its board: a project symbol by its id, a new one or one of this computer's library by its name and definition
 * (the library's written back by the interface at Finish). False when the board could not open (the old editor is used then).
 */
export async function editSymbolOnBoard(target: { symbolId: string } | { name: string; def: SymDef; libraryId?: string }): Promise<boolean> {
  if (!boardsAvailable()) return false;
  const args = 'symbolId' in target ? { symbolId: target.symbolId } : { name: target.name, def: target.def, target: target.libraryId ? 'library' : 'new' };
  const r = await run<{ viewId?: string }>('drafting.editSymbol', args);
  if (!r?.viewId) return false;
  if (!('symbolId' in target) && target.libraryId) libraryOf.set(r.viewId, target.libraryId);
  open(r.viewId, 'symbols');
  notify('Draw the symbol with the Draft tools round its insertion point (the red cross), then Finish sketch.');
  return true;
}

interface SymbolOf { symbolId?: string; target: 'project' | 'new' | 'library'; name: string; def: SymDef; layer?: string }

async function finishSymbol(viewId: string) {
  const r = await run<{ symbolId?: string; name: string; def: SymDef }>('drafting.finishSymbol', { viewId });
  if (!r) return;
  const lib = libraryOf.get(viewId);
  if (lib) { if (!updateLibrarySymbol(lib, r.name, r.def)) notify("This computer's library is full: the symbol was not kept there."); }
  else if (!r.symbolId && !keepSymbol(r.name, r.def)) notify("This computer's library is full: the symbol was not kept there.");
  notify('Symbol saved.');
  leave(viewId);
}

async function cancelSymbol(viewId: string) {
  await run('drafting.cancelSymbol', { viewId });
  leave(viewId);
}

function useBoardSymbol(viewId: string) {
  const version = useSession((s) => s.version);
  const [read, setRead] = useState<{ name: string; def: SymDef } | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  useEffect(() => {
    let live = true;
    void query<{ name: string; def: SymDef }>('drafting.symbolBoard', { viewId }).then((r) => {
      if (!live) return;
      if (r) { setRead(r); setProblem(null); } else setProblem(useSession.getState().error ?? null);
    });
    return () => { live = false; };
  }, [viewId, version]);
  return { read, problem };
}

function SymbolPanel({ board }: { board: Board }) {
  const viewId = board.viewId;
  const of = useSession((s) => s.nodes.get(viewId)?.props.symbolOf as SymbolOf | undefined);
  const { read, problem } = useBoardSymbol(viewId);
  const [fields, setFields] = useState<SymFields | null>(null);
  const [turn, setTurn] = useState({ flipX: false, flipY: false, angle: 0 });
  const [preview, setPreview] = useState<SymPreview | null>(null);
  const [name, setName] = useState(of?.name ?? '');
  useEffect(() => { setName(of?.name ?? ''); }, [of?.name]);
  const def = of?.def;
  useEffect(() => { if (def) void symbolFields({ def }).then(setFields); }, [def]);
  useEffect(() => {
    if (!read || read.def.items.length === 0) { setPreview(null); return; }
    void previewSymbol({ def: read.def }, turn).then((p) => setPreview(p ?? null));
  }, [read, turn]);
  const svg = useMemo(() => (preview ? pensToSvg(previewImage(preview, 2)) : ''), [preview]);
  if (!of || !def) return null;
  const set = (args: Record<string, unknown>) => void run('drafting.setSymbolBoard', { viewId, ...args });
  const attrs = read?.def.attributes ?? def.attributes;
  const setAttrs = (next: SymAttr[]) => set({ attributes: next });
  const copy = (token: string) => {
    void navigator.clipboard?.writeText(token).catch(() => undefined);
    notify('Field copied: paste it into a text.');
  };
  return (
    <aside className="board-panel panel" data-board-panel="symbol" aria-label="Symbol">
      <label className="field"><span>Name</span>
        <input value={name} data-field="sb-name" data-no-i18n onChange={(e) => setName(e.target.value)} onBlur={() => { if (name.trim() && name !== of.name) set({ name }); }} />
      </label>
      <label className="field"><span>Scale</span>
        <select value={def.scale} data-field="sb-scale" onChange={(e) => set({ scale: e.target.value })}>
          <option value="annotation">Paper size (the same at any scale)</option>
          <option value="model">Model size (real millimetres)</option>
        </select>
      </label>
      <label className="field"><span>Category</span>
        <input value={def.category} data-field="sb-category" data-no-i18n onChange={(e) => set({ category: e.target.value })} />
      </label>
      {/* The symbol's own layers (forum #120): what is drawn new goes on the active one; each layer's visibility and opacity
          take a number, true or false, an attribute or a formula, worked out for every placed copy. */}
      <div className="row between"><h4 className="eyebrow">Layers</h4>
        <span className="row">
          <button type="button" className="btn small" data-field="sb-layer-add" onClick={() => set({ layers: [...(def.layers ?? []), newLayer(def.layers ?? [], false)] })}><Plus size={12} />Add layer</button>
          {/* Folders of layers (GitHub #69, decision 1372): a hidden folder hides all it holds; its opacity multiplies theirs. */}
          <button type="button" className="btn small" data-field="sb-folder-add" onClick={() => set({ layers: [...(def.layers ?? []), newLayer(def.layers ?? [], true)] })}><FolderPlus size={12} />Add folder</button>
        </span>
      </div>
      <ul className="part-list" data-field="sb-layers">
        <li className={!of.layer ? 'on' : ''}><button type="button" className="link" onClick={() => set({ layer: '' })}>Default</button></li>
        {layerTree(def.layers ?? []).map(({ layer: l, depth }) => {
          const setLayer = (p: Partial<SymLayer>) => set({ layers: (def.layers ?? []).map((x) => (x.id === l.id ? { ...x, ...p } : x)) });
          // A folder taken out lets go of what it held (they keep their own settings, in the folder it was in).
          const removeLayer = () => set({ layers: (def.layers ?? []).filter((x) => x.id !== l.id).map((x) => (x.parent === l.id ? { ...x, parent: l.parent } : x)), ...(of.layer === l.id ? { layer: '' } : {}) });
          const folders = (def.layers ?? []).filter((x) => x.folder && x.id !== l.id && !holds(def.layers ?? [], l.id, x.id));
          return (
            <li key={l.id} className={of.layer === l.id ? 'on' : ''} style={{ paddingInlineStart: depth * 12 }} data-layer-folder={l.folder ? 'yes' : undefined}>
              <div className="row between">
                <button type="button" className="link" onClick={() => set({ layer: l.id })} data-no-i18n>{l.folder ? <Folder size={12} /> : null}{l.name}</button>
                <span className="row">
                  <select className="input small" value={l.parent ?? ''} title="The folder it sits in" data-field={`sb-parent-${l.id}`} onChange={(e) => setLayer({ parent: e.target.value || undefined })}>
                    <option value="">No folder</option>
                    {folders.map((x) => <option key={x.id} value={x.id} data-no-i18n>{x.name}</option>)}
                  </select>
                  <button type="button" className="icon mini" title={l.folder ? 'Remove folder' : 'Remove layer'} aria-label={l.folder ? 'Remove folder' : 'Remove layer'} onClick={removeLayer}><Trash2 size={12} /></button>
                </span>
              </div>
              <div className="row">
                <input className="input small" defaultValue={String(l.opacity ?? 100)} title="Opacity (0–100, {attr.key} or {= formula})" placeholder="100" onBlur={(e) => { if (e.target.value !== String(l.opacity ?? 100)) setLayer({ opacity: e.target.value }); }} />
                <input className="input small" defaultValue={l.visible === undefined ? 'true' : String(l.visible)} title="Visibility (true/false, 0–100, {attr.key} or {= formula})" placeholder="true" onBlur={(e) => { if (e.target.value !== String(l.visible ?? 'true')) setLayer({ visible: e.target.value }); }} />
              </div>
            </li>
          );
        })}
      </ul>
      {/* Clickable controls on each placed copy (GitHub #69, decision 1373): shown with its grips, never printed. */}
      <div className="row between"><h4 className="eyebrow">Controls</h4>
        <button type="button" className="btn small" data-field="sb-control-add" onClick={() => { let k = (def.controls?.length ?? 0) + 1; while (def.controls?.some((c) => c.id === `c${k}`)) k++; set({ controls: [...(def.controls ?? []), { id: `c${k}`, at: [0, 0], action: 'rotate', angle: 90 }] }); }}><Plus size={12} />Add control</button>
      </div>
      <p className="muted small">A placed copy shows each control as a blue dot with its grips: a click sets one of its attributes, turns or flips it.</p>
      <ul className="part-list" data-field="sb-controls">
        {(def.controls ?? []).map((c, i) => {
          const setControl = (p: Partial<SymControl>) => set({ controls: (def.controls ?? []).map((x, j) => (j === i ? { ...x, ...p } : x)) });
          const coord = (k: 0 | 1) => (e: React.FocusEvent<HTMLInputElement>) => { const v = parseDecimal(e.target.value); if (v != null && v !== c.at[k]) setControl({ at: k === 0 ? [v, c.at[1]] : [c.at[0], v] }); };
          return (
            <li key={c.id} data-control={c.id}>
              <div className="row between">
                <select className="input small" value={c.action} data-field={`sb-control-action-${i}`} onChange={(e) => setControl({ action: e.target.value as SymControlAction, ...(e.target.value === 'cycle' || e.target.value === 'toggle' ? { attr: c.attr ?? attrs[0]?.key } : {}), ...(e.target.value === 'cycle' && !c.values?.length ? { values: ['a', 'b'] } : {}) })}>
                  <option value="cycle">Next value of an attribute</option>
                  <option value="toggle">Attribute on or off</option>
                  <option value="rotate">Turn</option>
                  <option value="flipX">Flip left ↔ right</option>
                  <option value="flipY">Flip up ↔ down</option>
                </select>
                <button type="button" className="icon mini" title="Remove the control" aria-label="Remove the control" onClick={() => set({ controls: (def.controls ?? []).filter((_, j) => j !== i) })}><Trash2 size={12} /></button>
              </div>
              <div className="row">
                <input className="input small" defaultValue={String(c.at[0])} title="Where it is: x (mm from the insertion point)" data-field={`sb-control-x-${i}`} onBlur={coord(0)} />
                <input className="input small" defaultValue={String(c.at[1])} title="Where it is: y (mm from the insertion point)" data-field={`sb-control-y-${i}`} onBlur={coord(1)} />
                <input className="input small" defaultValue={c.label ?? ''} placeholder="Label" title="What it says beside it" data-no-i18n onBlur={(e) => { if (e.target.value !== (c.label ?? '')) setControl({ label: e.target.value || undefined }); }} />
              </div>
              {(c.action === 'cycle' || c.action === 'toggle') && (
                <div className="row">
                  <select className="input small" value={c.attr ?? ''} title="The attribute it sets" data-field={`sb-control-attr-${i}`} onChange={(e) => setControl({ attr: e.target.value })}>
                    {attrs.map((a) => <option key={a.key} value={a.key} data-no-i18n>{a.label || a.key}</option>)}
                  </select>
                  {c.action === 'cycle' && <input className="input small" defaultValue={(c.values ?? []).join(', ')} title="The values it goes through, in turn (separated by commas)" data-field={`sb-control-values-${i}`} data-no-i18n onBlur={(e) => { const v = e.target.value.split(',').map((x) => x.trim()).filter(Boolean); if (v.length >= 2 && v.join(',') !== (c.values ?? []).join(',')) setControl({ values: v }); }} />}
                </div>
              )}
              {c.action === 'rotate' && <input className="input small" defaultValue={String(c.angle ?? 90)} title="The turn, in degrees (anticlockwise)" data-field={`sb-control-angle-${i}`} onBlur={(e) => { const v = parseDecimal(e.target.value); if (v != null && v !== (c.angle ?? 90)) setControl({ angle: v }); }} />}
            </li>
          );
        })}
      </ul>
      <h4 className="eyebrow">Preview</h4>
      <div className="row">
        <button type="button" className={`icon${turn.flipX ? ' on' : ''}`} title="Flip left ↔ right" aria-label="Flip left ↔ right" onClick={() => setTurn({ ...turn, flipX: !turn.flipX })}><FlipHorizontal2 size={14} /></button>
        <button type="button" className={`icon${turn.flipY ? ' on' : ''}`} title="Flip up ↔ down" aria-label="Flip up ↔ down" onClick={() => setTurn({ ...turn, flipY: !turn.flipY })}><FlipVertical2 size={14} /></button>
        <button type="button" className="icon" title="Turn by 45°" aria-label="Turn by 45°" onClick={() => setTurn({ ...turn, angle: (turn.angle + 45) % 360 })}><RotateCw size={14} /></button>
      </div>
      {problem ? <p className="small warn" data-no-i18n>{problem}</p> : <div className="tb-preview sy-detail-preview" data-field="sb-preview" data-no-i18n dangerouslySetInnerHTML={{ __html: svg }} />}
      <h4 className="eyebrow">Attributes</h4>
      <table className="mini-table" data-field="sb-attributes">
        <tbody>
          {attrs.map((a, i) => (
            <tr key={`${a.key}-${i}`}>
              <td><input defaultValue={a.key} data-no-i18n onBlur={(e) => { if (e.target.value !== a.key) setAttrs(attrs.map((x, j) => (j === i ? { ...x, key: e.target.value } : x))); }} /></td>
              <td><input defaultValue={a.label} data-no-i18n onBlur={(e) => { if (e.target.value !== a.label) setAttrs(attrs.map((x, j) => (j === i ? { ...x, label: e.target.value } : x))); }} /></td>
              <td><input defaultValue={a.default} data-no-i18n onBlur={(e) => { if (e.target.value !== a.default) setAttrs(attrs.map((x, j) => (j === i ? { ...x, default: e.target.value } : x))); }} /></td>
              <td><button type="button" className="icon" title="Remove the attribute" aria-label="Remove the attribute" onClick={() => setAttrs(attrs.filter((_, j) => j !== i))}><Trash2 size={13} /></button></td>
            </tr>
          ))}
        </tbody>
      </table>
      <button type="button" className="btn small" data-field="sb-attr-add" onClick={() => { let k = attrs.length + 1; while (attrs.some((a) => a.key === `attr${k}`)) k++; setAttrs([...attrs, { key: `attr${k}`, label: `attr${k}`, default: '' }]); }}><Plus size={12} />Attribute</button>
      <h4 className="eyebrow">Fields</h4>
      <p className="muted small">Click a field to copy it, then paste it into a text (TEXT). It is filled where the symbol is placed.</p>
      <div className="board-fields" data-field="sb-fields">
        {[...attrs.map((a) => ({ key: `attr.${a.key}`, label: a.label })), ...(fields?.fields ?? []).filter((f) => !f.key.startsWith('attr.')).slice(0, 12)].map((f) => (
          <button key={f.key} type="button" className="chip" title={f.label} onClick={() => copy(`{${f.key}}`)}><Copy size={11} /><span data-no-i18n>{`{${f.key}}`}</span></button>
        ))}
      </div>
    </aside>
  );
}

function symbolBoard(viewId: string, nodes: ReadonlyMap<string, import('../../engine/protocol').NodeDto>): Board | null {
  const of = nodes.get(viewId)?.props.symbolOf as SymbolOf | undefined;
  if (!of || typeof of !== 'object') return null;
  return {
    // Sketch constraints and dimensions as Studio's sketches take them (GitHub #69, decision 1374), kept with the symbol.
    kind: 'symbol', viewId, title: of.name, hint: 'Draw round the red cross (the insertion point) with Draft; texts take fields such as {attr.no}', tools: BOARD_TOOLS, constraints: true,
    finish: () => finishSymbol(viewId), cancel: () => cancelSymbol(viewId), panel: SymbolPanel,
  };
}

// ------------------------------------------------------------ title blocks

/** Opens a project title block on its board; false when it could not (the old designer is used then). */
export async function editTitleBlockOnBoard(id: string): Promise<boolean> {
  if (!boardsAvailable()) return false;
  const r = await run<{ viewId?: string }>('drafting.editTitleBlock', { id });
  if (!r?.viewId) return false;
  open(r.viewId, 'titleBlocks');
  notify('Draw the title block in its box with the Draft tools (lengths in paper mm), then Finish sketch.');
  return true;
}

interface TitleBlockOf { id: string; name: string; template: TbTemplate }

function TitleBlockPanel({ board }: { board: Board }) {
  const viewId = board.viewId;
  const of = useSession((s) => s.nodes.get(viewId)?.props.titleBlockOf as TitleBlockOf | undefined);
  const [fields, setFields] = useState<TbFields | null>(null);
  const [name, setName] = useState(of?.name ?? '');
  useEffect(() => { setName(of?.name ?? ''); }, [of?.name]);
  useEffect(() => { void titleBlockFields().then(setFields); }, []);
  if (!of) return null;
  const t = of.template;
  const set = (args: Record<string, unknown>) => void run('drafting.setTitleBlockBoard', { viewId, ...args });
  const num = (v: string) => parseDecimal(v) ?? undefined;
  const copy = (token: string) => {
    void navigator.clipboard?.writeText(token).catch(() => undefined);
    notify('Field copied: paste it into a text.');
  };
  const frame = t.frame ?? { show: true, left: 10, top: 10, right: 10, bottom: 10 };
  return (
    <aside className="board-panel panel" data-board-panel="titleBlock" aria-label="Title block">
      <label className="field"><span>Name</span>
        <input value={name} data-field="tbb-name" data-no-i18n onChange={(e) => setName(e.target.value)} onBlur={() => { if (name.trim() && name !== of.name) set({ name }); }} />
      </label>
      <div className="row">
        <label className="field"><span>Width (mm)</span><input key={`w${t.w}`} defaultValue={t.w} data-field="tbb-w" onBlur={(e) => { const n = num(e.target.value); if (n !== undefined && n !== t.w) set({ w: n }); }} /></label>
        <label className="field"><span>Height (mm)</span><input key={`h${t.h}`} defaultValue={t.h} data-field="tbb-h" onBlur={(e) => { const n = num(e.target.value); if (n !== undefined && n !== t.h) set({ h: n }); }} /></label>
      </div>
      <label className="field"><span>Corner of the sheet</span>
        <select value={t.anchor} data-field="tbb-anchor" onChange={(e) => set({ anchor: e.target.value })}>
          {ANCHORS.map((a) => <option key={a} value={a}>{({ bottomRight: 'Bottom right', bottomLeft: 'Bottom left', topRight: 'Top right', topLeft: 'Top left' } as const)[a]}</option>)}
        </select>
      </label>
      <label className="small"><input type="checkbox" checked={frame.show} data-field="tbb-frame" onChange={(e) => set({ frame: { show: e.target.checked } })} /> Frame round the sheet</label>
      <label className="field"><span>Revision table</span>
        <select value={t.revisions} data-field="tbb-revisions" onChange={(e) => set({ revisions: e.target.value })}>
          <option value="above">Above the block (when no item draws it)</option>
          <option value="none">None</option>
        </select>
      </label>
      <button type="button" className="btn small" data-field="tbb-image" onClick={() => void importLogo(viewId, Math.min(0.03, t.w / 4000)).then((id) => { if (id) { useUi.setState({ selected: [id], selection: id }); notify('Logo placed: drag it into position, then Finish sketch.'); } }).catch((e) => notify(e instanceof Error ? e.message : String(e)))}><ImageIcon size={12} />Logo or image…</button>
      <h4 className="eyebrow">Fields</h4>
      <p className="muted small">Click a field to copy it, then paste it into a text (TEXT). Each sheet fills it with its own value.</p>
      <div className="board-fields" data-field="tbb-fields">
        {(fields?.fields ?? []).map((f) => (
          <button key={f.key} type="button" className="chip" title={f.value ? `${f.label}: ${f.value}` : f.label} onClick={() => copy(`{${f.key}}`)}><Copy size={11} /><span data-no-i18n>{`{${f.key}}`}</span></button>
        ))}
      </div>
    </aside>
  );
}

function titleBlockBoard(viewId: string, nodes: ReadonlyMap<string, import('../../engine/protocol').NodeDto>): Board | null {
  const of = nodes.get(viewId)?.props.titleBlockOf as TitleBlockOf | undefined;
  if (!of || typeof of !== 'object') return null;
  return {
    kind: 'titleBlock', viewId, title: of.name, hint: 'Draw in the dashed box with Draft (paper mm); texts take fields such as {sheet.number}', tools: BOARD_TOOLS, constraints: false,
    finish: async () => { if (await run('drafting.finishTitleBlock', { viewId })) { notify('Title block saved.'); leave(viewId); } },
    cancel: async () => { await run('drafting.cancelTitleBlock', { viewId }); leave(viewId); },
    panel: TitleBlockPanel,
  };
}

registerBoard(symbolBoard);
registerBoard(titleBlockBoard);
