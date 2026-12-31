/**
 * The Quad (in-app idea #296): a panel at the cursor for the selection, in four quadrants: its properties (type, name, level and
 * a few key fields, editable), the commands that edit it, the commands used lately, and what can be done with the selection
 * itself. Opened with a command (`app.quad`) or, when the preference is on, by the right click on a selection; the current
 * context menu stays the default and is what a right click opens while the preference is off.
 *
 * Modules extend it with `registerQuadProvider`: a provider answers for the selected element with the commands it adds and the
 * fields it wants shown first.
 */

import { create } from 'zustand';
import { useUi } from '../app/store';
import { useSession } from '../engine/session';
import { fieldShown, type FieldDescriptor, type NodeDto } from '../engine/protocol';
import { startCommand } from '../viewport/cad/session';
import { deleteElements } from '../engine/dependents';
import { select } from '../app/store';
import { usePrefs } from '../app/prefs';
import { closeContextMenu, openContextMenu, type MenuItem } from './ContextMenu';
import './selectionMenu'; // registers the selection's providers
import { selectionCommandList } from './selectionCommands';
import { CLASS_LABELS } from './quadSets';

/** One command the Quad offers: `id` is stable (the recent list keeps it), `label` is translated by the panel. */
export interface QuadCommand { id: string; label: string; run: () => void; /** The keys that do the same (shown at the end). */ shortcut?: string; disabled?: boolean; /** An entry that opens more entries (a context menu's submenu). */ submenu?: MenuItem[] }

/**
 * What the Quad is open on when it is not an element (decision 4180): a view placed on a sheet, which is a part of the sheet and not
 * an element of its own. The sheet (its node) is then the selection.
 */
export interface QuadPlace { kind: 'viewport'; sheetId: string; viewportId: string; viewId: string; pinned: boolean; scale: number; content: boolean }

export interface QuadContext { node: NodeDto; selected: NodeDto[]; nodes: ReadonlyMap<string, NodeDto>; place?: QuadPlace | null }

/** What a module adds for a selected element: commands beside the built-in edits, and the field keys it wants first. */
export interface QuadContribution { edit?: QuadCommand[]; fields?: string[] }
export type QuadProvider = (ctx: QuadContext) => QuadContribution | null | undefined;

const providers: QuadProvider[] = [];

/** A module's contribution to the Quad; the returned function takes it away again. */
export function registerQuadProvider(p: QuadProvider): () => void {
  providers.push(p);
  return () => { const i = providers.indexOf(p); if (i >= 0) providers.splice(i, 1); };
}

/** The most fields the properties quadrant shows besides the name. */
export const QUAD_FIELDS = 4;
const EDITABLE: ReadonlySet<FieldDescriptor['kind']> = new Set(['length', 'number', 'angle', 'bool', 'choice', 'text', 'color']);

/** The class as people read it: "IfcWall" → "Wall", "LapinCeiling" → "Ceiling", "IfcBuildingElementProxy" → "Building element proxy". */
export function classLabel(type: string, info?: { type: string; label: string }[] | null): string {
  const given = CLASS_LABELS[type] ?? info?.find((c) => c.type === type)?.label;
  if (given) return given;
  const bare = type.replace(/^(Ifc|Lapin)/, '');
  const words = bare.replace(/([a-z0-9])([A-Z])/g, '$1 $2').toLowerCase();
  return words.charAt(0).toUpperCase() + words.slice(1);
}

/** The few fields the Quad edits: the providers' preferred keys first, then the class's own order; read-only, hidden and table fields left out. */
export function quadFields(fields: readonly FieldDescriptor[], node: Pick<NodeDto, 'props'>, preferred: readonly string[] = [], max = QUAD_FIELDS): FieldDescriptor[] {
  const ok = fields.filter((f) => EDITABLE.has(f.kind) && !f.readOnly && fieldShown(f, node.props));
  const first = preferred.map((k) => ok.find((f) => f.key === k)).filter((f): f is FieldDescriptor => !!f);
  return [...new Set([...first, ...ok])].slice(0, max);
}

/** The storey (level) an element stands on, by name; '' when it has none. */
export function levelName(node: Pick<NodeDto, 'storeyId' | 'type'>, nodes: ReadonlyMap<string, NodeDto>): string {
  return node.storeyId ? nodes.get(node.storeyId)?.name ?? '' : '';
}

const MODIFY: { id: string; label: string; command: string }[] = [
  { id: 'quad.move', label: 'Move', command: 'MOVE' },
  { id: 'quad.copy', label: 'Copy', command: 'COPY' },
  { id: 'quad.rotate', label: 'Rotate', command: 'ROTATE' },
  { id: 'quad.mirror', label: 'Mirror', command: 'MIRROR' },
  { id: 'quad.scale', label: 'Scale', command: 'SCALE' },
];

/** Whether the Quad edits the selection with the CAD modify commands: not a view on a sheet, nor the sheet itself (those have their own). */
export const takesModify = (ctx: Pick<QuadContext, 'node' | 'place'>): boolean => !ctx.place && ctx.node.type !== 'LapinSheet';

/** The commands that edit the selection, whatever it is (the CAD modify commands and Delete), then the modules' own for it. */
export function builtInEdits(ctx: QuadContext): QuadCommand[] {
  const editable = ctx.selected.length > 0 && ctx.selected.every((n) => n.editable);
  const out: QuadCommand[] = [];
  if (takesModify(ctx)) {
    out.push(...MODIFY.map((m) => ({ id: m.id, label: m.label, disabled: !editable, run: () => void startCommand(m.command) })));
    out.push({ id: 'quad.delete', label: 'Delete', disabled: !editable, run: () => {
      const ids = ctx.selected.filter((n) => n.type !== 'LapinView').map((n) => n.id);
      if (ids.length) { void deleteElements(ids); select(null); }
    } });
  }
  for (const p of providers) {
    let c: QuadContribution | null | undefined;
    try { c = p(ctx); } catch { c = null; }
    if (c?.edit) out.push(...c.edit);
  }
  return out;
}

/** The field keys the providers want shown first. */
export function preferredFields(ctx: QuadContext): string[] {
  const keys: string[] = [];
  for (const p of providers) {
    try { keys.push(...(p(ctx)?.fields ?? [])); } catch { /* a provider that fails adds nothing */ }
  }
  return keys;
}

/** The context menu's entries as Quad commands: those with a label, no heading; a submenu is kept to open on its own. */
export function fromMenuItems(items: readonly MenuItem[]): QuadCommand[] {
  return items.filter((i) => !i.heading).map((i) => ({
    id: `menu.${i.label}`, label: i.label, shortcut: i.shortcut, disabled: i.disabled,
    run: () => i.onSelect(), ...(i.submenu ? { submenu: i.submenu } : {}),
  }));
}

/** The selection's own commands: what it is made of and what to do with the selection as a whole (group, select similar, hide, isolate). */
export function selectionCommands(): QuadCommand[] {
  return fromMenuItems(selectionCommandList(['group', 'similar', 'temporary']).map((c) => c.item));
}

// ─── Recent ─────────────────────────────────────────────────────────────────

const RECENT_KEY = 'lapin.quad.recent';
export const MAX_RECENT = 6;

export function readRecent(): string[] {
  try {
    const raw = localStorage.getItem(RECENT_KEY);
    const parsed = raw ? JSON.parse(raw) : [];
    return Array.isArray(parsed) ? parsed.filter((x): x is string => typeof x === 'string').slice(0, MAX_RECENT) : [];
  } catch { return []; }
}

/** The recent list after `id` was used: newest first, once each, at most `MAX_RECENT`. */
export function withRecent(list: readonly string[], id: string): string[] {
  return [id, ...list.filter((x) => x !== id)].slice(0, MAX_RECENT);
}

export function noteRecent(id: string): void {
  try { localStorage.setItem(RECENT_KEY, JSON.stringify(withRecent(readRecent(), id))); } catch { /* session only */ }
}

/** The recent commands that exist now, in order: the ids kept, the commands `from` found for them. */
export function recentCommands(ids: readonly string[], from: readonly QuadCommand[]): QuadCommand[] {
  return ids.map((id) => from.find((c) => c.id === id)).filter((c): c is QuadCommand => !!c);
}

// ─── Opening ────────────────────────────────────────────────────────────────

interface QuadState { at: { x: number; y: number } | null; /** The context menu's entries the click would have opened. */ items: MenuItem[]; place: QuadPlace | null }
export const useQuad = create<QuadState>(() => ({ at: null, items: [], place: null }));

export const closeQuad = (): void => useQuad.setState({ at: null, items: [], place: null });

// The active pane's place (a sheet's active view), for the Quad's command: the sheet view sets it while it is the active pane.
let placeOf: (() => QuadPlace | null) | null = null;
/** The active sheet tells what its Quad is open on when its key opens it; null when the pane goes. */
export function setQuadPlace(fn: (() => QuadPlace | null) | null): void { placeOf = fn; }

/** Whether a right click on the selection opens the Quad: the preference is on and something is selected. */
export function quadWanted(): boolean {
  return usePrefs.getState().quadOnRightClick && useUi.getState().selected.length > 0;
}

/** Open the Quad for the selection at a point of the window (client px); false when nothing is selected. */
export function openQuad(x: number, y: number, items: MenuItem[] = [], place: QuadPlace | null = placeOf?.() ?? null): boolean {
  if (!useUi.getState().selected.length) return false;
  closeContextMenu();
  useQuad.setState({ at: { x, y }, items, place });
  return true;
}

/** The right click's menu: the Quad when the user chose it and there is a selection, else the context menu as it always was. */
export function openContextOrQuad(x: number, y: number, items: MenuItem[], place: QuadPlace | null = null): void {
  if (quadWanted() && openQuad(x, y, items, place)) return;
  openContextMenu(x, y, items);
}

let pointer = { x: 200, y: 200 };
if (typeof window !== 'undefined') window.addEventListener('pointermove', (e) => { pointer = { x: e.clientX, y: e.clientY }; }, { passive: true });

/** The Quad's command (Shift+F12): at the pointer, with the selection's own commands; or Esc-like closing when it is open. */
export function toggleQuad(): boolean {
  if (useQuad.getState().at) { closeQuad(); return true; }
  return openQuad(pointer.x, pointer.y, []);
}

/** The selected nodes, in the order selected. */
export function selectedNodes(): NodeDto[] {
  const nodes = useSession.getState().nodes;
  return useUi.getState().selected.map((id) => nodes.get(id)).filter((n): n is NodeDto => !!n);
}
