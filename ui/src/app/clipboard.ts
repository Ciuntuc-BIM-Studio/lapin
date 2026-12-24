/**
 * Copy and paste of elements, within a project and between projects (forum topic 435, docs/plan-copy-between-projects.md, S2).
 * Ctrl+C with a selection asks the engine for a clip (`clip.copy`: the elements, what they host, their types, materials and
 * styles) and puts it on the system clipboard as one JSON line starting with `{"format":"lapin-clip"`, so it crosses the
 * desktop app's windows and browser tabs; this window also keeps it, for a paste where the clipboard cannot be read. Ctrl+V
 * reads it back and starts the placing step (the clip's outline on the cursor from its base point; Enter puts it where it was);
 * Ctrl+Shift+V pastes it in place. The paste is the engine's `clip.paste`, one undo step. With nothing selected, Ctrl+C is the
 * browser's own text copy (keys.ts lets it through), and in a text field both keys are the field's.
 */

import { engine, execute, useSession } from '../engine/session';
import { t } from '../i18n';
import { viewIdOfTab } from '../shell/browserFind';
import { moved, registerCommand, shapesOf, startCommand, type Step } from '../viewport/cad/session';
import type { Shape } from '../viewport/cad/shapes';
import type { Vec2 } from '../platform/module';
import { notify, useUi, type UiState } from './store';
import type { NodeDto } from '../engine/protocol';

/** The clip's header: what a text on the clipboard starts with when it is a Lapin clip. */
export const CLIP_HEADER = '{"format":"lapin-clip"';

/** Whether a clipboard text is a Lapin clip. */
export const isClipText = (text: string | null | undefined): text is string => !!text && text.trimStart().startsWith(CLIP_HEADER);

/** A clip as this window keeps it: its text, its base point, where it lies in plan and, when copied here, its elements' outlines. */
interface Held { text: string; base: Vec2; extent: [number, number, number, number] | null; ghost: Shape[] }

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
  const ids = useUi.getState().selected;
  if (!ids.length) { notify(t('Select the elements to copy first.')); return false; }
  let r: { text: string; count: number; base?: number[]; extent?: number[] } | null;
  try { r = await engine.call('doc.query', { name: 'clip.copy', args: { ids } }); }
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
    { ids?: string[]; leftOut?: { name: string; class: string }[] } | null;
  if (!r) return;
  if (r.ids?.length) useUi.setState({ selected: r.ids, selection: r.ids[r.ids.length - 1] });
  if (r.leftOut?.length) notify(`${t('Left out: this edition of Lapin has no module for')} ${r.leftOut.map((x) => x.name || x.class).join(', ')}`);
}

/** The name of what a paste lands on, for the hint (audit P20, forum topic 619): the view in front when it has a node, else the active storey's plan. */
export function destinationName(viewId: string | null | undefined, storeyId: string | null | undefined, nodes: ReadonlyMap<string, { name: string }>): string | null {
  const n = (viewId && nodes.get(viewId)) || (storeyId && nodes.get(storeyId)) || null;
  return n?.name || null;
}

/** The placing step: the clip's outline on the cursor from its base point; a click puts it there, Enter where it was. */
async function placing(): Promise<Step | null> {
  // Set by Ctrl+V; typed PASTE / PASTECLIP in the command line reads the clipboard itself.
  const text = pending ?? await clipText();
  pending = null;
  if (!text) { notify(t('Nothing to paste: select elements and press Ctrl+C first.')); return null; }
  const own = held?.text === text ? held : null;
  const { base, extent } = own ?? clipFrame(text);
  const ghost = ghostOf({ extent, ghost: own?.ghost ?? [] });
  const ui = useUi.getState();
  const dest = destinationName(viewIdOfTab(ui, useSession.getState().nodes), ui.storeyId, useSession.getState().nodes);
  return {
    prompt: t('Insertion point (Enter: where it was)'), want: 'point', base,
    hint: `${t('Paste: click where the base point goes · Enter pastes it where it was · Esc cancels')}${dest ? ` · ${t('Destination')}: “${dest}”` : ''}`,
    preview: (c) => ghost.map((s) => moved(s, { x: c.x - base.x, y: c.y - base.y })),
    point: async (p) => { await paste(text, p); return null; },
    enter: async () => { await paste(text, null); return null; },
  };
}

registerCommand({ names: ['PASTECLIP', 'PASTE'], label: 'Paste', start: placing });
