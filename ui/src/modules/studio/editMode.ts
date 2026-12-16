/**
 * Part edit mode (docs/plan-studio-parametric.md §3.2, Blender's Tab): one Studio solid or placed part is isolated in an edit
 * scope (platform/scope.ts): the rest of the model is drawn faded, cannot be picked, and stays to snap to. Entered by Tab,
 * a double click in 3D or a button; left by Tab, Esc (the scope bar) or Finish part. Leaving is not an undo step.
 */

import type { NodeDto } from '../../engine/protocol';
import { notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { runSteps } from '../../viewport/grips';
import { memberIdsOf } from './partMembersModel';
import { activePartSketch, sketchHooks, usePartSketch } from './partSketchStore';
import { editingCage, enterPartCage } from './subdStore';
import { allFree, freeBodies } from './partsEditorModel';
import type { PartTree } from './partTreeModel';
import { doubleClickHandlers, enterScope, exitScope, pickHandlers, tabHandlers, useScope, type Scope } from '../../platform/scope';
import { pickBodySelection } from './bodyPick';
import { doubleClickEditsOn } from '../../viewport/doubleClickEdit';
import { editOutline, isOutlineElement } from './outlineSketch';

/** The scope's kind: what the bar says it is editing. */
export const PART_KIND = 'Part';
const PREFIX = 'part:';

/** Whether a node is a Studio solid or a placed part: what the edit mode can open. */
export const isEditable = (node: NodeDto | null | undefined): boolean => !!node && typeof node.props.operation === 'string' && node.props.operation !== '';

/** The editor's own panels and bar, given by the module (index.tsx) so this file knows none of them. */
export const partPanels: { browser?: Scope['browser']; properties?: Scope['properties']; head?: Scope['head'] } = {};

/**
 * The scope of a part: that element, and the native elements it holds (walls, furniture…; read live from the placed part's
 * `memberIds`, so they can be picked and edited inside the edit mode).
 */
export function partScope(node: NodeDto): Scope {
  const held = (): Set<string> => new Set(memberIdsOf(useSession.getState().nodes.get(node.id)?.props));
  // The drafts of its sketch's board too (audit S11): the sketch is drawn and picked there while it is open.
  const onBoard = (n: NodeDto) => { const v = usePartSketch.getState().viewId; return !!v && n.props.viewId === v; };
  return { id: PREFIX + node.id, kind: PART_KIND, label: node.name, includes: (n) => n.id === node.id || held().has(n.id) || onBoard(n), holdsEsc: () => !!activePartSketch() || !!editingCage(),
    browser: partPanels.browser, head: partPanels.head,
    // The parameters stand where the properties do; a plain solid has none, and an element the part holds keeps its own properties.
    ...(node.props.operation === 'part' ? { properties: partPanels.properties, keeps: (id: string) => id !== node.id } : {}) };
}

/** The part being edited (its element's id), or null. */
export function editedPartId(scope: Scope | null = useScope.getState().scope): string | null {
  return scope && scope.kind === PART_KIND && scope.id.startsWith(PREFIX) ? scope.id.slice(PREFIX.length) : null;
}

/** The ids that can be selected in the edit mode: the part and its members. All of them with no edit mode on. */
export const selectableIds = (ids: readonly string[], partId: string | null, members: readonly string[] = []): string[] => (partId ? ids.filter((i) => i === partId || members.includes(i)) : [...ids]);

/** What the interface was doing when Tab was pressed. */
export interface TabState {
  /** The part being edited, or null. */
  editing: string | null;
  /** Another edit scope (an MEP system…) is on. */
  otherScope: boolean;
  selected: readonly string[];
  /** The selected element, when there is one. */
  selectedNode: NodeDto | null | undefined;
  tool: string | null;
  view: string;
  dialog: string | null;
  /** A text field has the focus. */
  inField: boolean;
}

/**
 * What Tab does: leaves the edit mode when it is on; with one Studio solid selected in 3D and no tool, no dialog and no
 * field in the way, enters it; otherwise nothing (Tab then folds the panels as it always did).
 */
export function tabIntent(s: TabState): 'enter' | 'leave' | null {
  if (s.inField || s.dialog) return null;
  if (s.editing) return s.tool ? null : 'leave';
  if (s.otherScope || s.tool || s.view !== '3d') return null;
  return s.selected.length === 1 && isEditable(s.selectedNode) ? 'enter' : null;
}

/** Enters the edit mode on a part. Returns whether it is on. */
export function editPart(id?: string | null): boolean {
  const target = id ?? useUi.getState().selection;
  const node = target ? useSession.getState().nodes.get(target) : undefined;
  if (!isEditable(node)) { notify('Select one Studio solid or part first.'); return false; }
  const scope = useScope.getState().scope;
  if (scope && editedPartId(scope) === node!.id) return true;
  if (scope) { notify('Finish the edit mode that is on first.'); return false; }
  before = { id: node!.id, size: node!.props.size as string | undefined, values: node!.props.values };
  enterScope(partScope(node!));
  useUi.setState({ selection: node!.id, selected: [node!.id] });
  return true;
}

/**
 * The placed part `studio.openPartEditor` gave the editor, to hand back (`studio.closePartEditor`: a temporary one is removed, any other
 * left) on whichever way the edit mode is left: Finish, Esc, Tab, Done on the scope bar, another scope taking over.
 */
let opened: string | null = null;
export const markEditorOpened = (id: string): void => { opened = id; };
export const editorOpenedFor = (): string | null => opened;

/** Hands the part back to the engine when the edit mode it was opened for is over. */
export function releaseEditor(scope: Scope | null): void {
  if (!opened || editedPartId(scope) === opened) return;
  const id = opened;
  opened = null;
  void execute('studio.closePartEditor', { id });
}

/** Leaves the part edit mode (not an undo step). */
export async function finishPart(): Promise<void> {
  if (!editedPartId()) return;
  useUi.setState({ tool: null });
  await exitScope(false);
}

const inField = (): boolean => !!(document.activeElement as HTMLElement | null)?.closest?.('input, select, textarea, [contenteditable="true"], [role="dialog"]');

/** Tab and the double click, taken before the shell's. Registered once, when Studio loads. */
/** The object edited on, as it was: a size chosen in the editor to see the part is not the object's when the editor closes. */
let before: { id: string; size?: string; values?: unknown } | null = null;

/** The object's own size and values put back, when the editor changed them and the part still has that size. */
export function objectBack(was: { id: string; size?: string; values?: unknown }, now: NodeDto | undefined, sizes: readonly string[]): { command: string; args: Record<string, unknown> }[] {
  if (!now || now.props.partEditor || (now.props.size ?? undefined) === was.size || (was.size && !sizes.includes(was.size))) return [];
  const values = was.values as Record<string, unknown> | undefined;
  return [{ command: 'studio.setPartSize', args: { ids: [was.id], size: was.size ?? null } }, ...(values && Object.keys(values).length ? [{ command: 'studio.setPartValues', args: { ids: [was.id], values } }] : [])];
}

async function putBack(scope: Scope | null): Promise<void> {
  if (!before || editedPartId(scope) === before.id) return;
  const was = before;
  before = null;
  const st = useSession.getState();
  const type = [...st.relations.values()].find((r) => r.class === 'IfcRelDefinesByType' && r.related.includes(was.id))?.relating;
  const sizes = ((type && (st.nodes.get(type)?.props.def as { sizes?: { name: string }[] } | undefined)?.sizes) || []).map((z) => z.name);
  await runSteps(objectBack(was, st.nodes.get(was.id), sizes));
}

let watching = false;
export function registerEditMode(): void {
  if (!watching) { watching = true; useScope.subscribe((st) => { void putBack(st.scope); releaseEditor(st.scope); }); }
  tabHandlers.add(() => {
    // Tab leaves a part's sketch for the part's edit mode (the sketch's own Esc does the same).
    if (activePartSketch() && !inField()) { sketchHooks.leave(); return true; }
    // The cage's own Tab (subdStore) leaves the cage for the Parts editor; this one must not leave the editor with it.
    if (editingCage()) return false;
    const ui = useUi.getState();
    const scope = useScope.getState().scope;
    const intent = tabIntent({
      editing: editedPartId(scope), otherScope: !!scope && !editedPartId(scope), selected: ui.selected,
      selectedNode: ui.selection ? useSession.getState().nodes.get(ui.selection) : undefined,
      tool: ui.tool, view: ui.view, dialog: ui.dialog, inField: inField(),
    });
    if (intent === 'enter') return editPart(ui.selection);
    if (intent === 'leave') { void finishPart(); return true; }
    return false;
  });
  // A click in 3D on one of the edited part's bodies selects that body alone (in-app idea #327); the part stays the primary selection.
  pickHandlers.add((nodeId, part) => {
    if (useUi.getState().tool || editingCage() || activePartSketch()) return false;
    const partId = editedPartId();
    const next = pickBodySelection(partId, nodeId, part, useUi.getState().selected);
    if (!next || !partId) return false;
    useUi.setState({ selected: next, selection: partId });
    return true;
  });
  doubleClickHandlers.add((id, view) => {
    // A floor's, a ceiling's, an opening's, a drawn room's, a platform's or a hardscape's outline opens as a sketch (forum topic 383).
    const node = id ? useSession.getState().nodes.get(id) : undefined;
    if (node && !useUi.getState().tool && node.editable && isOutlineElement(node) && doubleClickEditsOn()) { void editOutline(node.id); return true; }
    // In a plan or a drawing, a solid's or part's edit mode is new (forum topic 383): Preferences → Mouse may leave it to 3D.
    if (view !== '3d' && !doubleClickEditsOn()) return false;
    // A double click on the part in its edit mode opens its own sketch, when it has one (decision 520).
    if (id && !useUi.getState().tool && editedPartId() === id && !activePartSketch() && !editingCage() && useSession.getState().nodes.get(id)?.props.operation === 'part') {
      // A part made only of free-form bodies has no sketch to open: its cage is shaped instead.
      void query<PartTree>('studio.partTree', { id }).then((tree) => {
        if (tree && allFree(tree)) void enterPartCage(id, freeBodies(tree)[0]!); else void sketchHooks.openFor(id);
      });
      return true;
    }
    if (useScope.getState().scope || useUi.getState().tool || !id) return false;
    return isEditable(useSession.getState().nodes.get(id)) && editPart(id);
  });
}
