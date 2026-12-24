/**
 * Copy and paste of elements, within a project and between projects (forum topic 435, docs/plan-copy-between-projects.md, S2).
 * Ctrl+C with a selection asks the engine for a clip (`clip.copy`: the elements, what they host, their types, materials and
 * styles) and puts it on the system clipboard as one JSON line starting with `{"format":"lapin-clip"`, so it crosses the
 * desktop app's windows and browser tabs; this window also keeps it, for a paste where the clipboard cannot be read. Ctrl+V
 * reads it back and starts the placing step (the clip's outline on the cursor from its base point; Enter puts it where it was);
 * Ctrl+Shift+V pastes it in place. The paste is the engine's `clip.paste`, one undo step. With nothing selected, Ctrl+C is the
 * browser's own text copy (keys.ts lets it through), and in a text field both keys are the field's.
 *
 * Copied in a plan, a section or an elevation, the clip also carries the model elements as that view draws them (forum topic 619,
 * the engine's ClipDrawings): pasted into a drafting view, they come in as that drawing (lines, arcs, hatches, one group), the
 * placing step showing its lines from its own base point.
 */

import { engine, execute, useSession } from '../engine/session';
import { t } from '../i18n';
import { viewIdOfTab } from '../shell/browserFind';
import { moved, registerCommand, shapesOf, startCommand, type Step } from '../viewport/cad/session';
import type { Shape } from '../viewport/cad/shapes';
import type { Vec2 } from '../platform/module';
import { notify, useUi, type UiState } from './store';
import type { NodeDto } from '../engine/protocol';
import { isDraftingView } from '../shell/browserSets';

/** The clip's header: what a text on the clipboard starts with when it is a Lapin clip. */
export const CLIP_HEADER = '{"format":"lapin-clip"';

/** Whether a clipboard text is a Lapin clip. */
export const isClipText = (text: string | null | undefined): text is string => !!text && text.trimStart().startsWith(CLIP_HEADER);

/** A clip as this window keeps it: its text, its base point, where it lies in plan and, when copied here, its elements' outlines. */
interface Held { text: string; base: Vec2; extent: [number, number, number, number] | null; ghost: Shape[] }

/** The drawing a clip carries of its model elements (forum topic 619): its base point and extent in its view's coordinates, its lines. */
export interface ClipDrawing { base: Vec2; extent: [number, number, number, number] | null; ghost: Shape[] }

/** The most shapes the placing step shows of a clip's drawing. */
const GHOST_MAX = 4000;

type Item = Record<string, unknown>;
const pt = (v: unknown): Vec2 | null => (Array.isArray(v) && typeof v[0] === 'number' && typeof v[1] === 'number' ? { x: v[0], y: v[1] } : null);

/** A drawing item's outline for the ghost: its line, polyline, circle, arc or ellipse (a hatch and a text show nothing). */
function itemShape(it: Item): Shape | null {
  switch (it.t) {
    case 'line': { const a = pt(it.a), b = pt(it.b); return a && b ? { type: 'line', a, b } : null; }
    case 'polyline': {
      const pts = Array.isArray(it.pts) ? it.pts.map(pt).filter((p): p is Vec2 => !!p) : [];
      const bulges = Array.isArray(it.bulges) ? (it.bulges as number[]) : undefined;
      return pts.length >= 2 ? { type: 'polyline', pts, closed: it.closed === true, ...(bulges ? { bulges } : {}) } : null;
    }
    case 'circle': { const c = pt(it.c); return c && typeof it.r === 'number' ? { type: 'circle', c, r: it.r } : null; }
    case 'arc': { const c = pt(it.c); return c && typeof it.r === 'number' ? { type: 'arc', c, r: it.r, start: Number(it.start) || 0, end: Number(it.end) || 0 } : null; }
    case 'ellipse': { const c = pt(it.c), m = pt(it.m); return c && m ? { type: 'ellipse', c, m, ratio: Number(it.ratio) || 1, start: Number(it.start) || 0, end: Number(it.end) || 0 } : null; }
    default: return null;
  }
}

/** The drawing a clip's text carries (null: none), its lines as the placing step's ghost. */
export function clipDrawing(text: string): ClipDrawing | null {
  try {
    const d = (JSON.parse(text) as { drawing?: { base?: number[]; extent?: number[]; items?: Item[] } }).drawing;
    if (!d || !Array.isArray(d.items)) return null;
    const b = d.base ?? [0, 0];
    const e = d.extent && d.extent.length >= 4 ? (d.extent.slice(0, 4) as [number, number, number, number]) : null;
    const ghost: Shape[] = [];
    for (const it of d.items) {
      if (ghost.length >= GHOST_MAX) break;
      const s = itemShape(it);
      if (s) ghost.push(s);
    }
    return { base: { x: b[0] ?? 0, y: b[1] ?? 0 }, extent: e, ghost };
  } catch { return null; }
}

/**
 * Where the placing step takes the clip from and what it shows: onto a drafting view, the drawing of its model elements when it
 * carries one (its base and lines); anywhere else, the clip's base and its elements' outlines (or its box).
 */
export function placingFrame(text: string, own: Held | null, toDrafting: boolean): { base: Vec2; ghost: Shape[]; asDrawing: boolean } {
  const drawing = toDrafting ? clipDrawing(text) : null;
  if (drawing) return { base: drawing.base, ghost: drawing.ghost.length ? drawing.ghost : ghostOf({ extent: drawing.extent, ghost: [] }), asDrawing: true };
  const { base, extent } = own ?? clipFrame(text);
  return { base, ghost: ghostOf({ extent, ghost: own?.ghost ?? [] }), asDrawing: false };
}

let held: Held | null = null;

/** The base point and extent a clip's text carries (read without the engine: the placing step's ghost). */
export function clipFrame(text: string): { base: Vec2; extent: [number, number, number, number] | null } {
  try {
    const o = JSON.parse(text) as { base?: number[]; extent?: number[] };
    const b = o.base ?? [0, 0];
    const e = o.extent && o.extent.length >= 4 ? (o.extent.slice(0, 4) as [number, number, number, number]) : null;
    return { base: { x: b[0] ?? 0, y: b[1] ?? 0 }, extent: e };
  } catch { return { base: { x: 0, y: 0 }, extent: null }; }
}

/** The outline shown on the cursor: the elements' own when they were copied in this window, else the clip's box. */
export function ghostOf(h: Pick<Held, 'extent' | 'ghost'>): Shape[] {
  if (h.ghost.length) return h.ghost;
  if (!h.extent) return [];
  const [x0, y0, x1, y1] = h.extent;
  return [{ type: 'polyline', pts: [{ x: x0, y: y0 }, { x: x1, y: y0 }, { x: x1, y: y1 }, { x: x0, y: y1 }], closed: true }];
}

/** Ctrl+C, Edit → Copy: the selection as a clip, on the system clipboard and kept here. False when nothing is selected. */
export async function copySelection(): Promise<boolean> {
  const ui = useUi.getState();
  const ids = ui.selected;
  if (!ids.length) { notify(t('Select the elements to copy first.')); return false; }
  // The view it is copied in: a plan's, a section's or an elevation's drawing of the elements goes with the clip, for a drafting view.
  const nodes = useSession.getState().nodes;
  const viewId = viewIdOfTab(ui, nodes);
  let r: { text: string; count: number; base?: number[]; extent?: number[] } | null;
  try { r = await engine.call('doc.query', { name: 'clip.copy', args: { ids, ...(viewId && (nodes.has(viewId) || viewId.startsWith('plan:')) ? { viewId } : {}) } }); }
  catch (e) { notify(e instanceof Error ? e.message : String(e)); return false; }
  if (!r?.text) return false;
  const { base, extent } = clipFrame(r.text);
  held = { text: r.text, base, extent, ghost: shapesOf(ids) };
  let system = true;
  try { await navigator.clipboard.writeText(r.text); } catch { system = false; }
  notify(t(system ? 'Copied: Ctrl+V pastes it here or in another project.' : 'Copied for this window: the system clipboard could not be written.'));
  return true;
}

/** The clip to paste: the system clipboard's when it holds one (copied in another window or tab), else this window's. */
async function clipText(): Promise<string | null> {
  try {
    const text = await navigator.clipboard.readText();
    if (isClipText(text)) return text;
  } catch { /* not allowed here: this window's own */ }
  return held?.text ?? null;
}

/** The text the placing step pastes, set just before PASTECLIP starts. */
let pending: string | null = null;

/** Ctrl+V, Edit → Paste (the placing step), Ctrl+Shift+V, Paste in place. */
export async function pasteClip(inPlace: boolean): Promise<void> {
  const text = await clipText();
  if (!text) { notify(t('Nothing to paste: select elements and press Ctrl+C first.')); return; }
  if (inPlace) { await paste(text, null); return; }
  pending = text;
  await startCommand('PASTECLIP');
  // A start refused while another command runs must not leave its text for a later PASTE.
  pending = null;
}

/**
 * The `clip.paste` arguments for what the window shows. A drafting view, section or elevation has no storey: only its view id goes
 * (the storey of the plan before it would point the engine to the wrong place, forum topic 619); and only ids that still exist.
 */
export function pasteArgs(ui: Pick<UiState, 'storeyId' | 'view' | 'planViewId' | 'drawingViewId' | 'view3dId' | 'sheetId' | 'scheduleId'>, nodes: ReadonlyMap<string, NodeDto>, text: string, at: Vec2 | null): Record<string, unknown> {
  const exists = (id: string | null | undefined): id is string => !!id && (nodes.has(id) || id === '3d' || id.startsWith('plan:'));
  const storeyId = ui.storeyId && nodes.has(ui.storeyId) ? ui.storeyId : null;
  const viewId = viewIdOfTab({ ...ui, storeyId }, nodes);
  const hasStorey = ui.view === 'plan' || ui.view === '3d';
  return {
    text,
    ...(hasStorey && storeyId ? { storeyId } : {}),
    ...(exists(viewId) ? { viewId } : {}),
    ...(at ? { at: [at.x, at.y] } : {}),
  };
}

/** The clip pasted onto the active storey and view, its base at `at` (null: where it was); the copies selected. */
async function paste(text: string, at: Vec2 | null): Promise<void> {
  const ui = useUi.getState();
  const r = await execute('clip.paste', pasteArgs(ui, useSession.getState().nodes, text, at)) as
    { ids?: string[]; leftOut?: { name: string; class: string }[]; drawn?: number; undrawn?: { name: string; class: string }[] } | null;
  if (!r) return;
  if (r.ids?.length) useUi.setState({ selected: r.ids, selection: r.ids[r.ids.length - 1] });
  if (r.leftOut?.length) notify(`${t('Left out: this edition of Lapin has no module for')} ${r.leftOut.map((x) => x.name || x.class).join(', ')}`);
  if (r.undrawn?.length) notify(`${t('Not pasted, copied where no drawing is made (copy them in a plan, a section or an elevation):')} ${r.undrawn.map((x) => x.name || x.class).join(', ')}`);
  else if (r.drawn) notify(t('Pasted as drawing: the model elements are lines and hatches now, in one group.'));
}

/** The name of what a paste lands on, for the hint (audit P20, forum topic 619): the view in front when it has a node, else the active storey's plan. */
export function destinationName(viewId: string | null | undefined, storeyId: string | null | undefined, nodes: ReadonlyMap<string, { name: string }>): string | null {
  const n = (viewId && nodes.get(viewId)) || (storeyId && nodes.get(storeyId)) || null;
  return n?.name || null;
}

/** The placing step's hint: what the keys do, where it goes, and, onto a drafting view, that the model elements come in as drawing. */
export function pasteHint(dest: string | null, asDrawing: boolean): string {
  return `${t('Paste: click where the base point goes · Enter pastes it where it was · Esc cancels')}${dest ? ` · ${t('Destination')}: “${dest}”` : ''}${asDrawing ? ` · ${t('model elements come in as drawing')}` : ''}`;
}

/** The placing step: the clip's outline on the cursor from its base point; a click puts it there, Enter where it was. */
async function placing(): Promise<Step | null> {
  // Set by Ctrl+V; typed PASTE / PASTECLIP in the command line reads the clipboard itself.
  const text = pending ?? await clipText();
  pending = null;
  if (!text) { notify(t('Nothing to paste: select elements and press Ctrl+C first.')); return null; }
  const own = held?.text === text ? held : null;
  const ui = useUi.getState();
  const nodes = useSession.getState().nodes;
  const viewId = viewIdOfTab(ui, nodes);
  const { base, ghost, asDrawing } = placingFrame(text, own, ui.view === 'drawing' && isDraftingView(viewId ? nodes.get(viewId) : null));
  const dest = destinationName(viewId, ui.storeyId, nodes);
  return {
    prompt: t('Insertion point (Enter: where it was)'), want: 'point', base,
    hint: pasteHint(dest, asDrawing),
    preview: (c) => ghost.map((s) => moved(s, { x: c.x - base.x, y: c.y - base.y })),
    point: async (p) => { await paste(text, p); return null; },
    enter: async () => { await paste(text, null); return null; },
  };
}

registerCommand({ names: ['PASTECLIP', 'PASTE'], label: 'Paste', start: placing });
