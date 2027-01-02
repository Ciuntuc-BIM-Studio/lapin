/**
 * Architecture → Room → Shell (Anvelopă, docs/plan-shell-volume.md §2.6a, decision 3676; stage 2): the shell's edit mode, as
 * Blender's. In model mode the plan shows the built walls, floors and rooms, and the shell only as a thin outline with its name.
 * The tool (or Tab on an element the shell built) enters edit mode: an edit scope (the model faded, nothing else picked) with a
 * contextual ribbon tab, *Shell*, the abstract model drawn over the plan (the storey's footprint, its sides, the storey below as a
 * ghost, the axes, terraces and cantilevers) and the transformation stack in place of Properties. Edits change a draft
 * (`architecture.shellOp`, a query), and a moment after each one the draft is built into the model behind the schema (the live
 * preview, docs/plan-shell-simple.md §2.4, decision 3843: preview.ts), inside one step held open on the engine. Done (Esc, Tab)
 * keeps it as one undo step; Cancel takes it back, the model and its GlobalIds as before edit mode. Ctrl+Z steps back the draft.
 * Rooms first (docs/plan-shell-simple.md §2.8, decision 3847): in Rooms a line drawn splits, a click names, a drag joins (rooms.ts).
 */

import { Fragment, useEffect, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { ArrowUpFromLine, Box, Check, Eye, EyeOff, Link2, Palette, PencilRuler, Plus, RotateCcw, Trash2, WandSparkles, LayoutGrid, X } from 'lucide-react';
import { create } from 'zustand';
import { engine, execute, query, useSession } from '../../../engine/session';
import type { PlanOverlayProps, RibbonTabDef, ToolDef } from '../../../platform/module';
import { enterScope, exitScope, tabHandlers, useScope } from '../../../platform/scope';
import { refreshScopeHidden } from '../../../platform/scopeHidden';
import { builtIds, useBuiltModel } from './builtModel';
import { addGroupKind } from '../../../platform/groups';
import { useUi } from '../../../app/store';
import { confirmAction } from '../../../shell/prompts';
import type { NodeDto } from '../../../engine/protocol';
import { t } from '../../../i18n';
import { createPreview, type Preview, type PreviewStatus } from './preview';
import { followAction, readShow, showAction, storeyIndex, type ShowRequest } from './show';
import { notify } from '../../../app/store';
import { refreshRibbon } from '../../../platform/ribbonTick';
import { hasPartEditor, openPartEditor } from '../../../platform/partEditorBridge';
import { ROLE_STYLE } from '../spaceLayout/read';
import { ROLE_LABELS } from '../spaceLayout/LayoutPanel';
import { remapIds, removableTop, type AddedStorey, diagonalDrop, diagonalGrip, partAt, partEnds, pushOp, recordDraft, redoDraft, ROLE_MENU, roleMenuCurrent, roleMenuOp, sideParts, splitAt, undoDraft, WALL_KINDS, type DiagonalGrip, type DraftHistory, type RoleMenuItem, type WallKind } from './edit';
import { bandsLine, changed, FUNCTIONS, inheritance, knifeAt, roomColour, knifeDrop, knifeFromStroke, pushTo, SHELL_CLASS, shellGroupShell, shellOf, STACK, stepOf, type ShellKnife, type ShellRead, type ShellSegment, type ShellSpec, type StackStep } from './read';
import { areaOf, areaOfCells, fitLabel, giveOps, joinOps, labelLines, layoutLabel, nameOps, OUTDOOR_USE, roomLabels, roomsGesture, roomsOnStorey, spanAt, STAIR_USE, targetMet, unnamedAreas, usageOfRoom } from './rooms';
import { ShellDims } from './ShellDims';
import { StyleCards } from './StyleCards';
import { checksCount, COMPASS, NEED_RELATIONS, needLine, needRows, needSentence, otherChecks, shownCheck, type NeedRelation } from './checks';

const SCOPE = 'Shell';
export const SHELL_TAB_ID = 'shell-edit';

interface ShellState {
  shellId: string | null;
  /** The draft edit mode works on, and the spec as it was when edit mode opened (JSON), to know whether to apply. */
  spec: ShellSpec | null;
  kept: string;
  read: ShellRead | null;
  storey: number;
  selected: string | null;
  message: string | null;
  /** Whether Shift holds a push for every storey above too (the panel's switch; Shift while dragging does the same). */
  above: boolean;
  /** The step being edited: Shape, Rooms or Look (decision 3845). */
  step: StackStep;
  /** Rooms → Advanced: *Show cells and lines* (the cells' ids on the plan, the knives' list with their references, decision 3847). */
  cells: boolean;
  /** The name box open (decision 3847): the area's cells, where on screen. */
  picker: { cells: string[]; x: number; y: number } | null;
  /** The boundary menu open (decision 3846): the piece (its index on the storey), Shift held (the whole boundary), where on screen. */
  roleMenu: { index: number; whole: boolean; x: number; y: number } | null;
  /** The line (knife) selected in Rooms: its dimension shown, dragged it moves. */
  knife: string | null;
  /** Whether a new knife cuts every storey (else the one edited, the default). */
  every: boolean;
  /** Adjust's proposal over the draft, shown as a ghost until accepted. */
  proposal: { spec: ShellSpec; read: ShellRead; knives: { id: string; from: number; to: number }[]; message?: string | null } | null;
  /** Where the sides are split (Alt-click, decision 3751), by `storeyId:segmentId`: positions along each side. */
  splits: Record<string, number[]>;
  /** The part of the selected side picked (from, to along it), or null for the whole side. */
  part: [number, number] | null;
  /**
   * Shown by a script (`Shell.show()`, decision 3776): edit mode follows the shell's stored spec, read again as the project
   * changes, while the draft has no edits of the user's own; left without applying when it has none.
   */
  follow: boolean;
  /** The drafts before this one and those undone (Ctrl+Z / Ctrl+Y in edit mode, decision 3844). */
  history: DraftHistory<ShellSpec>;
  /** The live preview's state: building, waiting for a script's step to end, or a build refused. */
  building: PreviewStatus;
  /** The storeys *Add storey above* made in this session (decision 3885), lowest first: Cancel takes them away, the top one may go. */
  added: AddedStorey[];
}

export const useShell = create<ShellState>(() => ({
  shellId: null, spec: null, kept: '', read: null, storey: 0, selected: null, message: null, above: false,
  step: 'shape', cells: false, picker: null, roleMenu: null, knife: null, every: false, proposal: null, splits: {}, part: null, follow: false,
  history: { back: [], forward: [] }, building: 'idle', added: [],
}));

// The ribbon's greyed tools (Reset to below) follow the draft, not only the selection (decision 3751).
useShell.subscribe((s, was) => { if (s.read !== was.read || s.storey !== was.storey || s.step !== was.step) refreshRibbon(); });

/** The built model hidden or faded while editing (kept for the session). */
export function setBuiltModel(mode: 'hidden' | 'faded'): void {
  useBuiltModel.setState({ mode });
  refreshScopeHidden();
  refreshRibbon();
}

/** A step opened (its own gestures on the plan, its part of the panel); `cells`: Rooms with *Show cells and lines* on. */
export function setStep(step: StackStep, cells?: boolean) {
  useShell.setState({ step, selected: null, knife: null, message: null, part: null, roleMenu: null, picker: null, ...(cells ? { cells: true } : {}) });
}

/**
 * A step opened by name, new or old (`Shell.show("knives")`, decisions 3845, 3847): `knives` opens Rooms with its cells and lines
 * shown, `rooms` and `roles` Rooms, `style` and `roof` Look, `adjust` runs Improve. Nothing happens for a name it does not know.
 */
export function openStep(name: string): void {
  const s = stepOf(name);
  if (!s) return;
  if (s.step) setStep(s.step, s.cells);
  if (s.improve) void adjustShell();
}

/** Adjust on the draft (a query): free knives and knives at an offset moved toward the rooms' targets, shown before it is kept. */
export async function adjustShell(): Promise<void> {
  const { shellId, spec } = useShell.getState();
  if (!shellId || !spec) return;
  try {
    const r = await engine.call<{ ok: boolean; spec?: ShellSpec; read?: ShellRead; knives?: { id: string; from: number; to: number }[]; message?: string | null; adjust?: { errors?: { message: string }[] } }>('doc.query', { name: 'architecture.adjustShell', args: { id: shellId, spec } });
    if (!r.ok || !r.spec || !r.read) { useShell.setState({ proposal: null, message: r.message ?? r.adjust?.errors?.[0]?.message ?? t('Adjust found nothing to do.') }); return; }
    useShell.setState({ proposal: { spec: r.spec, read: r.read, knives: r.knives ?? [], message: r.message }, message: null });
  } catch (e) { useShell.setState({ message: errorOf(e) }); }
}

/** Adjust's proposal kept as the draft (still applied only on leaving edit mode). */
export function acceptAdjust() {
  const st = useShell.getState();
  const p = st.proposal;
  if (!p) return;
  useShell.setState({ spec: p.spec, read: p.read, proposal: null, ...(st.spec ? { history: recordDraft(st.history, st.spec) } : {}) });
  livePreview(p.spec);
}

export const shellEditOn = () => useScope.getState().scope?.kind === SCOPE;

export function projectShells(nodes = useSession.getState().nodes) {
  return [...nodes.values()].filter((n) => n.type === SHELL_CLASS).sort((a, b) => a.name.localeCompare(b.name));
}

const errorOf = (e: unknown) => (e instanceof Error ? e.message : String(e));

async function readDraft(): Promise<void> {
  const { shellId, spec } = useShell.getState();
  if (!shellId) return;
  const read = await query<ShellRead>('architecture.readShell', spec ? { id: shellId, spec } : { id: shellId });
  if (!read) return;
  const st = useShell.getState();
  useShell.setState({ read, storey: Math.min(st.storey, Math.max(0, read.storeys.length - 1)) });
}

/** An edit made to the draft (a query: nothing in the model changes until edit mode is left). */
export const shellOp = (op: Record<string, unknown>): Promise<boolean> => shellOps([op]);

/**
 * Edits made to the draft as one step of its history (one Ctrl+Z): each op applied to the spec the one before made, the draft
 * changed only when they all go through (a room named: made, then given its cells, decision 3847).
 */
export async function shellOps(ops: Record<string, unknown>[]): Promise<boolean> {
  const { shellId, spec } = useShell.getState();
  if (!shellId || !spec || ops.length === 0) return false;
  try {
    let r = { spec, read: useShell.getState().read! };
    for (const op of ops) r = await engine.call<{ spec: ShellSpec; read: ShellRead }>('doc.query', { name: 'architecture.shellOp', args: { id: shellId, spec: r.spec, op } });
    // A footprint changed renumbers its sides: the split points (kept by side) go with it.
    const reshaped = ops.some((op) => ['push', 'outline', 'reset', 'values', 'source'].includes(String(op.op)));
    const moved = JSON.stringify(r.spec) !== JSON.stringify(spec);
    useShell.setState({ spec: r.spec, read: r.read, message: null, proposal: null, ...(reshaped ? { splits: {}, part: null, selected: null } : {}),
      ...(moved ? { history: recordDraft(useShell.getState().history, spec) } : {}) });
    if (moved) livePreview(r.spec);
    return true;
  } catch (e) {
    useShell.setState({ message: errorOf(e) });
    return false;
  }
}

/**
 * Edit mode on a shell: the project's first (made from the grid's extent, else 12 × 9 m, when there is none). `follow` (a
 * script's show, decision 3776): following the stored spec, on the storey asked, the walls moved by hand not taken in (they
 * would change the draft).
 */
export async function editShell(id?: string | null, follow?: { storey: string | null }): Promise<boolean> {
  let shellId = id ?? useShell.getState().shellId;
  if (!shellId || !useSession.getState().nodes.has(shellId)) shellId = projectShells()[0]?.id ?? null;
  if (!shellId) {
    const made = await execute('architecture.createShell', {}) as { id?: string } | null;
    shellId = made?.id ?? null;
  }
  if (!shellId) return false;
  const read = await query<ShellRead>('architecture.readShell', { id: shellId });
  if (!read) return false;
  const viewStorey = useUi.getState().storeyId;
  const at = storeyIndex(read.storeys, follow?.storey ?? null, viewStorey, 0);
  useShell.setState({ shellId, spec: read.spec, kept: JSON.stringify(read.spec), read, storey: at, selected: null, message: null, knife: null, proposal: null, splits: {}, part: null, follow: !!follow,
    history: { back: [], forward: [] }, building: 'idle', added: [] });
  preview = makePreview(shellId);
  enterScope({
    id: 'shell:' + shellId, kind: SCOPE, label: read.name,
    includes: () => false,
    // The model this shell built is hidden by default (the ribbon's Built model brings it back faded), so the schema shows alone.
    hides: (nodes, relations) => (useBuiltModel.getState().mode === 'hidden' ? builtIds(shellId, nodes, relations) : []),
    properties: ShellPanel,
    tab: SHELL_TAB,
    // Following a script with nothing of the user's own: left as it is (the script applies its own edits).
    onDone: () => doneShell(),
    // Esc with the boundary menu or the name box open closes it, not edit mode.
    holdsEsc: () => { const s = useShell.getState(); return !!(s.roleMenu || s.picker); },
    // Ctrl+Z / Ctrl+Y step through the draft (decision 3844); with no draft to go back to, the project's own undo is not run
    // while the preview's step is open (it would be refused), and runs as usual before the first gesture.
    undo: () => stepDraft('back'),
    redo: () => stepDraft('forward'),
  });
  if (follow) showStoreyInPlan(read.storeys[at]?.storeyId ?? null);
  else await takeMovesIn(shellId);
  return true;
}

/** The plan view moved to the storey a script shows (so the plan's own storey does not take the shell back to another). */
function showStoreyInPlan(storeyId: string | null): void {
  const ui = useUi.getState();
  if (storeyId && ui.view === 'plan' && !ui.planViewId && ui.storeyId !== storeyId) useUi.setState({ storeyId });
}

// ─── Shown by a script (decision 3776) ────────────────────────────────

/**
 * A script's `Shell.show(step, storey)`: the shell's edit mode, following its stored spec, on that step and storey. Another
 * shell's draft with edits of the user's own is kept (nothing opens), and so is any other edit mode; the user is told.
 */
export async function showShell(req: ShowRequest): Promise<void> {
  if (!useSession.getState().nodes.has(req.id)) return;
  const st = useShell.getState();
  const action = showAction(useScope.getState().scope?.kind ?? null, { shellId: st.shellId, dirty: changed(st.spec, st.kept) }, req.id);
  if (action === 'busy') { notify(t('A script shows a shell: leave the edit mode you are in to see it.')); return; }
  if (action === 'keep') { notify(t('A script shows another shell: your changes to this one are not applied yet, so it stays open.')); return; }
  if (action === 'switch') await cancelShell();
  if (action !== 'same') {
    if (!(await editShell(req.id, { storey: req.storey }))) return;
  } else {
    const read = st.read;
    const at = read ? storeyIndex(read.storeys, req.storey, read.storeys[st.storey]?.storeyId ?? null, st.storey) : st.storey;
    const dirty = changed(st.spec, st.kept);
    const to = req.step ? stepOf(req.step) : null;
    useShell.setState({ follow: true, storey: at, step: to?.step ?? st.step, ...(to?.cells ? { cells: true } : {}), selected: null, knife: null, part: null, roleMenu: null, picker: null,
      message: dirty ? t('Your changes are not applied yet, so they are kept: apply or cancel them and the shell follows the script again.') : null });
    if (req.storey && read) showStoreyInPlan(read.storeys[at]?.storeyId ?? null);
    if (!dirty) await reloadFollowed();
    return;
  }
  if (req.step) openStep(req.step);
}

/** The followed shell read again from the project (its stored spec), keeping the storey shown; never over the user's own edits. */
async function reloadFollowed(): Promise<void> {
  const { shellId } = useShell.getState();
  if (!shellId) return;
  const read = await query<ShellRead>('architecture.readShell', { id: shellId }).catch(() => null);
  const st = useShell.getState();
  if (!read || st.shellId !== shellId || !st.follow || changed(st.spec, st.kept)) return;
  const at = storeyIndex(read.storeys, null, st.read?.storeys[st.storey]?.storeyId ?? null, st.storey);
  useShell.setState({ spec: read.spec, kept: JSON.stringify(read.spec), read, storey: at, proposal: null, ...(at !== st.storey ? { selected: null, knife: null, part: null, picker: null } : {}) });
}

let followTimer: ReturnType<typeof setTimeout> | undefined;
let toldKept = false;
let showListening = false;

/** Listens for scripts' shows and follows the project while one is shown (once, with the module). */
function listenShow(): void {
  if (showListening) return;
  showListening = true;
  // A module's tests may mock the session without the engine's events: nothing to follow then.
  try { engine.onEvent('script.output', (d) => { const r = readShow(d); if (r) void showShell(r); }); } catch { /* no events */ }
  // The project changed while following: read again (the script's editShell, a storey, an axis), a few changes at once.
  useSession.subscribe((s, was) => {
    if (s.nodes === was.nodes) return;
    const st = useShell.getState();
    if (!st.follow || !st.shellId || !shellEditOn()) return;
    const what = followAction(st.follow, changed(st.spec, st.kept), s.nodes.has(st.shellId));
    if (what === 'leave') { void cancelShell(); return; }
    if (what === 'keep') {
      if (!toldKept && s.nodes.get(st.shellId) !== was.nodes.get(st.shellId)) {
        toldKept = true;
        useShell.setState({ message: t('Your changes are not applied yet, so they are kept: apply or cancel them and the shell follows the script again.') });
      }
      return;
    }
    toldKept = false;
    clearTimeout(followTimer);
    followTimer = setTimeout(() => void reloadFollowed(), 120);
  });
  // Edit mode left: no longer following.
  useScope.subscribe((s) => { if (s.scope?.kind !== SCOPE && useShell.getState().follow) useShell.setState({ follow: false }); });
}

/** The live preview of this edit-mode session (decision 3843): its builds held in one engine step until Done or Cancel. */
let preview: Preview<ShellSpec> | null = null;

function makePreview(shellId: string): Preview<ShellSpec> {
  return createPreview<ShellSpec>({
    begin: async () => { try { await engine.call('doc.begin', { label: 'Apply shell' }); return true; } catch { return false; } },
    apply: async (spec) => {
      const r = await execute('architecture.applyShell', { id: shellId, spec, conflict: 'auto' });
      if (r == null) { useShell.setState({ message: useSession.getState().error ?? null }); return false; }
      if (useShell.getState().shellId === shellId) await readDraft();
      return true;
    },
    commit: async () => { await engine.call('doc.commit'); },
    rollback: async () => { await engine.call('doc.rollback'); },
    status: (building) => useShell.setState({ building,
      ...(building === 'blocked' ? { message: t('A script is editing the model: the house is built when you press Done.') } : {}) }),
  });
}

/** A gesture changed the draft: the house behind the schema built from it a moment later (not while following a script untouched). */
function livePreview(spec: ShellSpec): void {
  const s = useShell.getState();
  if (!preview || !shellEditOn() || (s.follow && !changed(spec, s.kept))) return;
  preview.schedule(spec);
}

/** Ctrl+Z / Ctrl+Y in edit mode: the draft before (or after) this one, built again by the preview. */
function stepDraft(way: 'back' | 'forward'): boolean {
  const s = useShell.getState();
  if (!s.spec) return false;
  const r = way === 'back' ? undoDraft(s.history, s.spec) : redoDraft(s.history, s.spec);
  if (!r) return !!preview?.open;
  useShell.setState({ spec: r.spec, history: r.history, proposal: null, selected: null, knife: null, part: null, splits: {}, message: null });
  void readDraft();
  livePreview(r.spec);
  return true;
}

/**
 * Done (Esc, Tab, the ribbon): the last draft built and the preview's step kept as one undo step (*Apply shell*). With no step
 * (nothing built yet, or a script held the engine) the draft is applied as one command, as before; nothing is rebuilt when it is
 * what was built. Following a script with nothing of the user's own: left as it is.
 */
export async function doneShell(): Promise<void> {
  const { shellId, spec, follow, kept } = useShell.getState();
  const p = preview;
  preview = null;
  if (!shellId || !spec) { await p?.cancel(); return; }
  if (follow && !changed(spec, kept) && !p?.open) return;
  const had = p ? await p.done(spec) : false;
  if (!had) await execute('architecture.applyShell', { id: shellId, spec, conflict: 'auto' });
  useShell.setState({ kept: JSON.stringify(spec), history: { back: [], forward: [] }, added: [] });
}

/**
 * *Add storey above* (decision 3885): a storey made on top of the shell's highest, as high as it, and that storey's plan copied up
 * into the draft (its lines with their references, its rooms as rooms of their own, the stair going on up, its boundaries' roles;
 * the footprint as below). Made inside the preview's held step: Cancel takes it away, Done keeps it with the house, one undo step.
 */
export async function addStoreyAbove(): Promise<boolean> {
  const st = useShell.getState();
  if (!st.shellId || !st.spec || !preview) return false;
  if (!(await preview.hold())) { useShell.setState({ message: t('A script is editing the model: add the storey when it ends.') }); return false; }
  const r = await execute('architecture.shellAddStorey', { id: st.shellId, spec: st.spec }) as { storeyId: string; name: string; made: boolean; spec: ShellSpec; read: ShellRead } | null;
  if (!r) { useShell.setState({ message: useSession.getState().error ?? null }); return false; }
  const at = Math.max(0, r.read.storeys.findIndex((x) => x.storeyId === r.storeyId));
  const made = r.read.storeys[at];
  useShell.setState({ spec: r.spec, read: r.read, storey: at, selected: null, knife: null, part: null, splits: {}, proposal: null, roleMenu: null, picker: null,
    message: `${t('Storey added above')}: ${r.name}.`, history: recordDraft(st.history, st.spec),
    added: r.made && made ? [...st.added, { id: r.storeyId, name: r.name, elevation: made.elevation, height: made.height }] : st.added });
  showStoreyInPlan(r.storeyId);
  livePreview(r.spec);
  return true;
}

/**
 * *Remove top storey* (decision 3885): the storey this session added last taken away with its copy. The copy leaves the draft
 * first; the preview's step is taken back (the model as before edit mode) and the storeys added under it are made again, their
 * new ids through the draft; then the house is built from the draft once more.
 */
export async function removeTopStorey(): Promise<boolean> {
  const st = useShell.getState();
  const top = removableTop(st.read, st.added);
  if (!top || !st.shellId || !st.spec || !preview) return false;
  try {
    const r = await engine.call<{ spec: ShellSpec }>('doc.query', { name: 'architecture.shellOp', args: { id: st.shellId, spec: st.spec, op: { op: 'dropStorey', storeyId: top.id } } });
    await preview.restart();
    const keep = st.added.slice(0, -1);
    const map: Record<string, string> = {};
    const added: AddedStorey[] = [];
    if (keep.length > 0 && !(await preview.hold())) { useShell.setState({ message: t('A script is editing the model: add the storey when it ends.') }); return false; }
    for (const s of keep) {
      const m = await execute('storey.create', { name: s.name, elevation: s.elevation, height: s.height }) as { id?: string } | null;
      if (!m?.id) break;
      map[s.id] = m.id;
      added.push({ ...s, id: m.id });
    }
    const spec = remapIds(r.spec, map);
    const history = { back: st.history.back.map((x) => remapIds(x, map)), forward: st.history.forward.map((x) => remapIds(x, map)) };
    useShell.setState({ spec, added, history: recordDraft(history, remapIds(st.spec, map)), selected: null, knife: null, part: null, splits: {}, proposal: null, roleMenu: null, picker: null,
      message: `${t('Storey removed')}: ${top.name}.` });
    await readDraft();
    livePreview(spec);
    return true;
  } catch (e) {
    useShell.setState({ message: errorOf(e) });
    return false;
  }
}

/**
 * Edit mode opened on a shell built before the guard whose walls were moved by hand (decisions 3771, 3842): the moves taken into
 * the draft at once and exactly, so the schema shows the knives and sides where the walls are and the house builds the same.
 */
async function takeMovesIn(shellId: string): Promise<void> {
  const r = await query<{ follows?: unknown[] }>('architecture.shellEdited', { id: shellId });
  if (!r?.follows?.length) return;
  if (await shellOp({ op: 'follow', exact: true })) useShell.setState({ message: `${t('Walls moved by hand taken back')}: ${r.follows.length}.` });
}

/** Edit mode left without applying the draft. */
export async function cancelShell(): Promise<void> {
  const p = preview;
  preview = null;
  await p?.cancel();
  useShell.setState({ spec: null, message: null, selected: null, follow: false, history: { back: [], forward: [] }, added: [] });
  await exitScope(false);
}

// Edit mode left another way (another edit scope opened over it): what the preview built is kept, as Done keeps it.
useScope.subscribe((s, was) => {
  if (was.scope?.kind !== SCOPE || s.scope?.kind === SCOPE || !preview) return;
  const p = preview;
  preview = null;
  void p.done(useShell.getState().spec);
});

/**
 * *Edit body* (decision 3752): the shell's source opened in Studio's Parts editor (its sketch, constraints and steps). A source kept
 * inside the shell is moved first into a project part (with the draft, one undo step), so the editor edits it as any part and the
 * shell reads it live; edit mode is left without applying, and entered again (the shell read anew) when the Parts editor closes.
 */
export async function editBody(): Promise<void> {
  const { shellId, spec } = useShell.getState();
  if (!shellId || !spec) return;
  if (!hasPartEditor()) { useShell.setState({ message: t('The Parts editor is Studio\'s, not in this edition.') }); return; }
  const r = await execute('architecture.shellSourceToPart', { id: shellId, spec }) as { partId?: string } | null;
  if (!r?.partId) { useShell.setState({ message: useSession.getState().error ?? t('The body could not be opened.') }); return; }
  // What the preview built, and the body made a part, kept as one undo step before the Parts editor opens.
  const p = preview;
  preview = null;
  await p?.done(null);
  useShell.setState({ spec: null, message: null, selected: null });
  await exitScope(false);
  const placed = await openPartEditor(r.partId);
  if (!placed) { void editShell(shellId); return; }
  bodyReturn = shellId;
}

/** The shell whose body the Parts editor has open: its edit mode comes back when the editor closes. */
let bodyReturn: string | null = null;
useScope.subscribe((st) => {
  if (!bodyReturn || st.scope) return;
  const id = bodyReturn;
  bodyReturn = null;
  void editShell(id).then((ok) => ok && useShell.setState({ message: t('The body was read again from its part.') }));
});

/** Leave edit mode, keeping what was changed (Done, Esc and Tab do the same). */
export const finishShell = () => void exitScope(true);

function setStorey(i: number) { useShell.setState({ storey: i, selected: null, knife: null, part: null, roleMenu: null, picker: null }); }

export const shellTool: ToolDef = {
  id: 'architecture.shell', label: 'Building shell', icon: Box, shortcut: 'AV',
  tooltip: 'The building\'s body by storeys, cut into rooms: edit mode on the abstract model, applied on leaving',
  run: () => void editShell(),
};

/** The contextual tab edit mode shows (decision 3676): the steps, then Done and Cancel (decision 3843: the house follows live). */
export const SHELL_TAB: RibbonTabDef = {
  id: SHELL_TAB_ID, label: 'Shell', i18nCtx: 'envelope', order: 10_000, contextual: true,
  groups: [
    {
      label: 'Steps',
      tools: [
        { id: 'architecture.shell.shape', label: 'Shape', icon: Box, tooltip: 'The body by storeys: push or pull a side, setbacks and cantilevers, "As below", the body\'s parameters', run: () => setStep('shape'), lit: () => useShell.getState().step === 'shape' },
        { id: 'architecture.shell.rooms', label: 'Rooms', icon: LayoutGrid, tooltip: 'Draw a line to split a room, click an area to name it, drag from one area into another to join them; click a line between two rooms to choose its wall', run: () => setStep('rooms'), lit: () => useShell.getState().step === 'rooms' },
        { id: 'architecture.shell.look', label: 'Look', icon: Palette, tooltip: 'The style the shell builds with, and its roof', run: () => setStep('look'), lit: () => useShell.getState().step === 'look' },
      ],
    },
    {
      label: 'Storey',
      tools: [
        { id: 'architecture.shell.addStorey', label: 'Add storey above', icon: ArrowUpFromLine, tooltip: 'A new storey on top of the highest, a copy of it: its footprint, lines, rooms and walls, the stair going on up (Cancel takes it away)',
          run: () => void addStoreyAbove(), enabled: () => !!useShell.getState().read?.storeys.length },
        { id: 'architecture.shell.removeStorey', label: 'Remove top storey', icon: Trash2, tooltip: 'Take away the storey added above in this edit session, with its copy',
          run: () => void removeTopStorey(), enabled: () => { const s = useShell.getState(); return !!removableTop(s.read, s.added); } },
        { id: 'architecture.shell.reset', label: 'Reset to below', icon: RotateCcw, tooltip: 'The storey takes the storey below\'s edits again',
          run: () => { const s = useShell.getState(); const st = s.read?.storeys[s.storey]; if (st) void shellOp({ op: 'reset', storeyId: st.storeyId }); },
          enabled: () => { const s = useShell.getState(); return !!s.read?.storeys[s.storey]?.own; } },
      ],
    },
    {
      label: 'Built model',
      tools: [
        { id: 'architecture.shell.built.hidden', label: 'Hide built', icon: EyeOff, tooltip: 'Hide what this shell built while editing, so only the schema shows (not saved; it comes back on leaving)', run: () => setBuiltModel('hidden'), lit: () => useBuiltModel.getState().mode === 'hidden' },
        { id: 'architecture.shell.built.faded', label: 'Fade built', icon: Eye, tooltip: 'Show what this shell built faded behind the schema', run: () => setBuiltModel('faded'), lit: () => useBuiltModel.getState().mode === 'faded' },
      ],
    },
    {
      label: 'Edit mode',
      tools: [
        { id: 'architecture.shell.done', label: 'Done', icon: Check, tooltip: 'Leave edit mode, applying the changes in one undo step', run: finishShell },
        { id: 'architecture.shell.cancel', label: 'Cancel', icon: X, tooltip: 'Leave edit mode without applying', run: () => void cancelShell() },
      ],
    },
  ],
};

/**
 * Delete shell, keep what it built (architecture.deleteShell, one undo step; decision 3811): asked first, the shell is taken
 * away and its group exploded, its elements plain Lapin elements; plain Delete would take the elements away instead.
 */
export async function deleteShellOf(group: NodeDto): Promise<void> {
  const id = shellGroupShell(group);
  const shell = id ? useSession.getState().nodes.get(id) : undefined;
  if (!id || !shell) return;
  if (!(await confirmAction('Delete the shell „{name}”? What it built stays, as plain elements no longer in its group. Undo brings the shell back.', { name: shell.name }))) return;
  await execute('architecture.deleteShell', { id });
}

let registered = false;
/** Tab: on an element a shell built, its edit mode; in edit mode, leave it applying. */
export function registerShellKeys(): void {
  if (registered) return;
  registered = true;
  listenShow();
  // What a shell built is one group (decision 3811): a double-click on it opens the shell's edit mode; Explode makes its elements plain.
  addGroupKind({
    is: (node) => shellGroupShell(node) != null,
    open: (node) => { const id = shellGroupShell(node); if (id && useSession.getState().nodes.has(id)) void editShell(id); },
    openLabel: 'Edit shell',
    openTitle: 'The shell this group was built by, in its edit mode (double-click the group or Tab do the same)',
    ungroupLabel: 'Explode',
    ungroupConfirm: 'Explode „{name}”? Its elements become plain Lapin elements, no longer the shell\'s: building the shell again makes new ones, so move or delete these first.',
    classless: true,
    remove: { label: 'Delete shell, keep what it built', title: 'The shell taken away: what it built stays, plain elements out of its group (Undo brings the shell back)', run: deleteShellOf },
  });
  tabHandlers.add(() => {
    const target = document.activeElement as HTMLElement | null;
    if (target?.closest?.('input, select, textarea, [contenteditable=true]')) return false;
    if (shellEditOn()) { finishShell(); return true; }
    if (useScope.getState().scope) return false;
    const ui = useUi.getState();
    const id = shellOf(ui.selection ? useSession.getState().nodes.get(ui.selection) : undefined);
    if (!id || !useSession.getState().nodes.has(id)) return false;
    void editShell(id);
    return true;
  });
}

// ─── The panel ─────────────────────────────────────────────────────────

/** The transformation stack, the storeys and their inheritance, the selected side, the source's parameters. */
export function ShellPanel() {
  const st = useShell();
  const nodes = useSession((s) => s.nodes);
  const [by, setBy] = useState('');
  const read = st.read;
  if (!read) return <div className="pad muted small">…</div>;
  const storey = read.storeys[st.storey];
  const seg = storey?.segments.find((s) => s.id === st.selected) ?? null;
  const inh = inheritance(read, st.storey);
  const dirty = changed(st.spec, st.kept);
  const node = st.shellId ? nodes.get(st.shellId) : undefined;
  const push = (above: boolean) => {
    const v = Number(by.replace(',', '.'));
    if (!storey || !seg || !Number.isFinite(v) || v === 0) return;
    void shellOp(pushOp(storey, seg, v, above, st.part)).then((ok) => ok && setBy(''));
  };
  return (
    <div className="pad shell-panel" data-testid="shell-panel">
      <b data-no-i18n>{node?.name ?? read.name}</b>{dirty && <span className="muted small"> · {t('changed, applied on leaving')}</span>}
      <span className="muted small" data-testid="shell-build-state"> · {st.building === 'building' ? t('Updating…') : read.upToDate ? t('built') : read.builtCount ? t('out of date') : t('a room per cell')}</span>
      {st.follow && !dirty && <p className="small muted shell-following" data-testid="shell-following">{t('Following the script: each change it makes is drawn here. Esc leaves; nothing is applied.')}</p>}
      <div className="shell-stack" data-testid="shell-stack">
        {STACK.map((s) => (
          <div key={s.id} className={`shell-step live${s.id === st.step ? ' on' : ''}`} data-step={s.id} role="button" onClick={() => setStep(s.id)}>
            <span>{t(s.label)}</span>
          </div>
        ))}
      </div>
      <div className="row wrap shell-storeys" data-testid="shell-storeys">
        {read.storeys.map((s, i) => (
          <button key={s.storeyId} type="button" className={`btn small${i === st.storey ? ' primary' : ''}`} onClick={() => setStorey(i)} data-storey={s.name}
            title={s.own ? t('Edits of its own') : t('As below')}>
            {!s.own && i > 0 && <Link2 size={11} />}<span data-no-i18n>{s.name}</span>
          </button>
        ))}
      </div>
      {storey && st.step === 'rooms' && <RoomsPanel />}
      {st.step === 'look' && <><StyleCards spec={st.spec} op={shellOp} /><RoofPanel /></>}
      {storey && st.step === 'shape' && <>
        <p className="small" data-testid="shell-inheritance">
          {inh.kind === 'own' ? t('Edits of its own') : inh.kind === 'below' && inh.from ? `${t('As below')} (${inh.from})` : inh.kind === 'below' ? t('As below') : t('The body as cut')}
          {' · '}<span data-no-i18n>{storey.area.toFixed(2)} m²</span>
          {storey.own && <> <button type="button" className="btn small" data-testid="shell-reset" onClick={() => void shellOp({ op: 'reset', storeyId: storey.storeyId })}><RotateCcw size={11} />{t('Reset to below')}</button></>}
        </p>
        <div className="row wrap" data-testid="shell-storey-tools">
          <button type="button" className="btn small" data-testid="shell-add-storey" onClick={() => void addStoreyAbove()}
            title={t('A new storey on top of the highest, a copy of it: its footprint, lines, rooms and walls, the stair going on up (Cancel takes it away)')}><ArrowUpFromLine size={11} />{t('Add storey above')}</button>
          {removableTop(read, st.added) && <button type="button" className="btn small" data-testid="shell-remove-storey" onClick={() => void removeTopStorey()}
            title={t('Take away the storey added above in this edit session, with its copy')}><Trash2 size={11} />{t('Remove top storey')}</button>}
        </div>
        {storey.terraces.length > 0 && <p className="small shell-terrace">{t('Terrace on the roof below')}: <span data-no-i18n>{storey.terraces.reduce((a, r) => a + r.area, 0).toFixed(2)} m²</span></p>}
        {storey.cantilevers.length > 0 && <p className="small shell-cantilever">{t('Cantilever (for the structure)')}: <span data-no-i18n>{storey.cantilevers.reduce((a, r) => a + r.area, 0).toFixed(2)} m²</span></p>}
        {[...read.problems, ...storey.problems].map((p, i) => <p key={i} className="small warn">{p}</p>)}
        {seg ? (
          <div className="shell-side" data-testid="shell-side">
            <div className="small"><b>{t('Side')}</b> <span data-no-i18n>{seg.id} · {seg.facing ?? '—'} · {seg.length.toFixed(2)} m{seg.axis ? ` · ${seg.axis}` : ''}</span></div>
            {st.part && sideParts(seg, st.splits[`${storey.storeyId}:${seg.id}`]).length > 1 && (
              <div className="small" data-testid="shell-side-part"><b>{t('Part of the side')}</b> <span data-no-i18n>{st.part[0].toFixed(2)} – {st.part[1].toFixed(2)} m</span>{' '}
                <button type="button" className="btn small" onClick={() => useShell.setState({ part: null })}>{t('Whole side')}</button></div>
            )}
            <div className="row">
              <input className="input small" value={by} onChange={(e) => setBy(e.target.value)} placeholder={t('Move by (m), + out')} data-testid="shell-by"
                onKeyDown={(e) => { if (e.key === 'Enter') push(e.shiftKey); }} />
              <button type="button" className="btn small" onClick={() => push(false)} data-testid="shell-push">{t('This storey')}</button>
              <button type="button" className="btn small" onClick={() => push(true)} data-testid="shell-push-above">{t('And above')}</button>
            </div>
          </div>
        ) : <p className="muted small">{t('Click a side of the footprint to move it, or drag it (Shift: this storey and above).')}</p>}
        <p className="muted small">{t('Alt-click a side to split it there; then drag one part to push only that part (a step in the footprint).')}</p>
      </>}
      {st.step === 'shape' && (
        <div className="row wrap small shell-source" data-testid="shell-source">
          <span className="grow muted">{(read.spec.source as { partId?: string }).partId
            ? <>{t('The body is the part')} <b data-no-i18n>{nodes.get((read.spec.source as { partId: string }).partId)?.name ?? ''}</b></>
            : t('The body is kept in the shell')}</span>
          <button type="button" className="btn small" onClick={() => void editBody()} disabled={!hasPartEditor()} data-testid="shell-edit-body"
            title={t('Open the body in the Parts editor: its sketch, constraints and steps. The shell reads it again when you come back.')}><PencilRuler size={12} />{t('Edit body…')}</button>
        </div>
      )}
      {st.step === 'shape' && read.params.length > 0 && (
        <div className="shell-params" data-testid="shell-params">
          <div className="small"><b>{t('Parameters')}</b></div>
          {read.params.map((p) => (
            <label key={p.key} className="row small">
              <span className="grow">{t(p.label)}</span>
              {p.derived || p.project
                ? <span className="muted" title={p.project ? t('Given by the project: the top of the highest storey') : undefined} data-no-i18n>{p.value?.toFixed(2)}</span>
                : <ParamInput value={p.value} onSet={(v) => void shellOp({ op: 'values', values: { [p.key]: v } })} testId={`shell-param-${p.key}`} />}
            </label>
          ))}
        </div>
      )}
      {storey && <ShellChecks />}
      {/* Done and Cancel are the ribbon's Edit mode group and the edit bar's Done (Esc, Tab): not repeated here. */}
      {projectShells(nodes).length === 0 && <div className="row wrap"><button type="button" className="btn small" onClick={() => void editShell()}><Plus size={12} />{t('New shell')}</button></div>}
      {st.message && <p className="small" data-testid="shell-message">{st.message}</p>}
    </div>
  );
}

/** Rooms → Advanced → Show cells and lines (decision 3847): a new knife's storeys, the axes, the knives on the storey and the one selected with its reference. */
function KnivesPanel() {
  const st = useShell();
  const read = st.read!;
  const storey = read.storeys[st.storey]!;
  const knives = storey.knives ?? [];
  const k = knives.find((x) => x.id === st.knife) ?? null;
  const spec = (st.spec?.knives ?? []).find((x) => x.id === st.knife) ?? null;
  const axesOn = st.spec?.axes !== false;
  const set = (fields: Record<string, unknown>) => k && void shellOp({ op: 'setKnife', id: k.id, ...fields });
  const axisNames = k ? (k.dir === 'x' ? read.axes.x : read.axes.y).map((a) => a.name) : [];
  const across = knives.filter((x) => k && x.dir !== k.dir);
  return (
    <div className="shell-knives" data-testid="shell-knives">
      <p className="muted small">{t('Draw a line across the footprint to cut it; near an axis it keeps the axis, and an end on another knife stops there. Click a knife to select it, then drag it to move it: Alt detaches it, dropped on an axis it is bound to it.')}</p>
      <label className="row small"><input type="checkbox" checked={st.every} onChange={(e) => useShell.setState({ every: e.target.checked })} data-testid="shell-knife-every" />{t('New knives on every storey')}</label>
      <label className="row small"><input type="checkbox" checked={axesOn} onChange={(e) => void shellOp({ op: 'axes', on: e.target.checked })} data-testid="shell-axes" />{t('The grid\'s axes cut every storey')}</label>
      <div className="small"><b>{t('Cells')}</b> <span data-no-i18n>{(storey.cells ?? []).length}</span></div>
      <div className="shell-knife-list">
        {knives.map((x) => (
          <button key={x.id} type="button" className={`btn small${x.id === st.knife ? ' primary' : ''}`} disabled={x.auto} data-knife={x.id}
            onClick={() => useShell.setState({ knife: x.id })} title={x.auto ? t('A grid axis: it cuts every storey') : undefined}>
            <span data-no-i18n>{x.auto ? x.label : `${x.id} · ${x.label}`}</span>
          </button>
        ))}
      </div>
      {k && spec && k.dir === 'd' && (
        <div className="shell-knife" data-testid="shell-knife">
          <div className="small"><b>{t('Knife')}</b> <span data-no-i18n>{k.id} · {k.label}</span></div>
          <div className="row small">
            <button type="button" className={`btn small${spec.storeys !== 'all' ? ' primary' : ''}`} onClick={() => set({ every: false, storeyId: storey.storeyId })}>{t('This storey')}</button>
            <button type="button" className={`btn small${spec.storeys === 'all' ? ' primary' : ''}`} onClick={() => set({ every: true })}>{t('Every storey')}</button>
          </div>
          <button type="button" className="btn small" onClick={() => void shellOp({ op: 'deleteKnife', id: k.id }).then(() => useShell.setState({ knife: null }))}><X size={12} />{t('Delete knife')}</button>
        </div>
      )}
      {k && spec && k.dir !== 'd' && (
        <div className="shell-knife" data-testid="shell-knife">
          <div className="small"><b>{t('Knife')}</b> <span data-no-i18n>{k.id} · {k.dir === 'x' ? 'x' : 'y'} = {k.at.toFixed(2)} m</span></div>
          <label className="row small"><span className="grow">{t('Reference')}</span>
            <select className="input small" value={spec.axis ?? ''} data-testid="shell-knife-axis"
              onChange={(e) => set(e.target.value ? { axis: e.target.value, at: null } : { axis: null, offset: null })}>
              <option value="">{t('Free (on the module)')}</option>
              {axisNames.map((n) => <option key={n} value={n} data-no-i18n>{n}</option>)}
            </select>
          </label>
          {spec.axis && !spec.value && <label className="row small"><span className="grow">{t('Offset from the axis (m)')}</span>
            <ParamInput value={spec.offset ?? 0} onSet={(v) => set({ offset: v })} testId="shell-knife-offset" /></label>}
          {!spec.axis && !spec.value && <label className="row small"><span className="grow">{t('Position (m)')}</span>
            <ParamInput value={spec.at ?? k.at} onSet={(v) => set({ at: v })} testId="shell-knife-at" /></label>}
          {!spec.axis && !spec.value && <label className="row small" title={t('Kept where it is put or where its walls were moved by hand, to the millimetre; off, it goes onto the 10 cm module')}>
            <input type="checkbox" checked={!!spec.exact} onChange={(e) => set({ exact: e.target.checked })} data-testid="shell-knife-exact" />{t('Exact (not on the 10 cm module)')}</label>}
          <label className="row small"><span className="grow">{t('Notebook value')}</span>
            <TextInput value={spec.value ?? ''} onSet={(v) => set({ value: v || null })} testId="shell-knife-value" /></label>
          {spec.value && <label className="row small"><span className="grow">{t('Its value until Run all (m)')}</span>
            <ParamInput value={st.spec?.inputs?.[spec.value] ?? null} onSet={(v) => void shellOp({ op: 'inputs', inputs: { [spec.value!]: v } })} testId="shell-knife-input" /></label>}
          <div className="row small">
            <button type="button" className={`btn small${spec.storeys !== 'all' ? ' primary' : ''}`} onClick={() => set({ every: false, storeyId: storey.storeyId })} data-testid="shell-knife-this">{t('This storey')}</button>
            <button type="button" className={`btn small${spec.storeys === 'all' ? ' primary' : ''}`} onClick={() => set({ every: true })} data-testid="shell-knife-all">{t('Every storey')}</button>
          </div>
          <label className="row small"><span className="grow">{t('From')}</span>
            <select className="input small" value={spec.from ?? ''} onChange={(e) => set({ from: e.target.value || null })} data-testid="shell-knife-from">
              <option value="">{t('the footprint')}</option>
              {across.map((x) => <option key={x.id} value={x.id} data-no-i18n>{x.auto ? x.label : `${x.id} · ${x.label}`}</option>)}
            </select>
          </label>
          <label className="row small"><span className="grow">{t('To')}</span>
            <select className="input small" value={spec.to ?? ''} onChange={(e) => set({ to: e.target.value || null })} data-testid="shell-knife-to">
              <option value="">{t('the footprint')}</option>
              {across.map((x) => <option key={x.id} value={x.id} data-no-i18n>{x.auto ? x.label : `${x.id} · ${x.label}`}</option>)}
            </select>
          </label>
          <button type="button" className="btn small" onClick={() => void shellOp({ op: 'deleteKnife', id: k.id }).then(() => useShell.setState({ knife: null }))} data-testid="shell-knife-delete"><X size={12} />{t('Delete knife')}</button>
        </div>
      )}
    </div>
  );
}

/**
 * The Rooms step (decision 3847): how the gestures work, the line selected, the rooms of the programme with their area here against
 * their target; under Advanced, *Show cells and lines* (the knives' panel and the cells' ids) and a room added with no area yet.
 */
function RoomsPanel() {
  const st = useShell();
  const read = st.read!;
  const storey = read.storeys[st.storey]!;
  // Only this storey's rooms and those not painted yet (a copied storey's `hall_2` beside `hall`, decision 3885).
  const programme = roomsOnStorey(read.programme ?? [], storey.storeyId);
  const line =(storey.knives ?? []).find((x) => x.id === st.knife && !x.auto) ?? null;
  const [advanced, setAdvanced] = useState(st.cells);
  useEffect(() => { if (st.cells) setAdvanced(true); }, [st.cells]);
  return (
    <div className="shell-rooms" data-testid="shell-rooms">
      <p className="muted small">{t('Draw a line across a room to split it. Click an area to name it; drag from one area into another to join them into one room.')}</p>
      <p className="muted small">{t('Click a line between two rooms to choose its wall (Shift: the whole boundary); click it again and drag it to move it.')}</p>
      {line && (
        <div className="row small shell-line" data-testid="shell-line">
          <span className="grow"><b>{t('Line')}</b> <span data-no-i18n>{line.label}</span></span>
          <button type="button" className="btn small" onClick={() => void shellOp({ op: 'deleteKnife', id: line.id }).then(() => useShell.setState({ knife: null }))} data-testid="shell-line-delete"><X size={12} />{t('Delete line')}</button>
        </div>
      )}
      <div className="shell-palette" data-testid="shell-palette">
        {programme.map((p) => {
          const here = p.storeys[storey.storeyId] ?? 0;
          const ok = targetMet(read.checks, p.id, [storey.name, layoutLabel(st.storey)]);
          return (
            <Fragment key={p.id}>
            <div className="shell-room" data-room={p.id}>
              <span className="shell-swatch" style={{ background: roomColour(p.id, p.kind) }} />
              <span className="grow" data-no-i18n>{p.name}</span>
              <span className="small" data-no-i18n>{here.toFixed(1)}{p.target ? ` / ${p.target}` : ''} m²{ok == null ? '' : ok ? ' ✓' : ' ✗'}</span>
              <button type="button" className="btn small icon" title={t('Take it off the programme')} aria-label={t('Take it off the programme')} onClick={() => void shellOp({ op: 'deleteRoom', id: p.id })} data-testid={`shell-room-delete-${p.id}`}><X size={11} /></button>
            </div>
            {p.bands?.[storey.storeyId] && read.atticLimits && (
              <div className="shell-room-bands small muted" style={{ paddingInlineStart: 22 }} data-testid={`shell-room-bands-${p.id}`} title={t('Its floor by clear height, and what its net area counts')}>
                <span data-no-i18n>{bandsLine(p.bands[storey.storeyId], read.atticLimits)}</span>
                {p.bands[storey.storeyId].counted != null && <> · {t('Net area counted')} <span data-no-i18n>{p.bands[storey.storeyId].counted!.toFixed(1)} m²</span></>}
              </div>
            )}
            </Fragment>
          );
        })}
      </div>
      <details className="small shell-advanced" data-testid="shell-rooms-advanced" open={advanced} onToggle={(e) => setAdvanced(e.currentTarget.open)}>
        <summary>{t('Advanced')}</summary>
        <label className="row small"><input type="checkbox" checked={st.cells} onChange={(e) => useShell.setState({ cells: e.target.checked })} data-testid="shell-show-cells" />{t('Show cells and lines')}</label>
        {st.cells && <KnivesPanel />}
        <AddRoom />
      </details>
    </div>
  );
}

/** A room added to the programme with no area yet (Rooms → Advanced): its kind, function and target. */
function AddRoom() {
  const [fn, setFn] = useState<string>('Bedroom');
  const [kind, setKind] = useState<'room' | 'stair' | 'outdoor'>('room');
  const [target, setTarget] = useState('');
  const add = () => {
    const v = Number(target.replace(',', '.'));
    const op: Record<string, unknown> = { op: 'room', kind, ...(kind === 'outdoor' ? { function: 'terrace' } : kind === 'room' ? { function: fn } : {}) };
    if (Number.isFinite(v) && v > 0) op.target = v;
    if (kind === 'stair') op.id = 'stair';
    void shellOp(op).then((ok) => ok && setTarget(''));
  };
  return (
    <div className="row wrap small shell-room-add">
      <span className="grow">{t('Add a room to the programme')}</span>
      <select className="input small" value={kind} onChange={(e) => setKind(e.target.value as typeof kind)} data-testid="shell-room-kind">
        <option value="room">{t('Room')}</option><option value="stair">{t('Stair')}</option><option value="outdoor">{t('Outdoor space')}</option>
      </select>
      {kind === 'room' && <select className="input small" value={fn} onChange={(e) => setFn(e.target.value)} data-testid="shell-room-function">
        {FUNCTIONS.map((f) => <option key={f} value={f}>{t(f)}</option>)}
      </select>}
      <input className="input small" style={{ width: 60 }} value={target} onChange={(e) => setTarget(e.target.value)} placeholder="m²" data-testid="shell-room-target" />
      <button type="button" className="btn small" onClick={add} data-testid="shell-room-add"><Plus size={12} />{t('Add')}</button>
    </div>
  );
}

/**
 * The name box (decision 3847): a click on an area opens it where it was clicked. An area no room is given gets a new room (a
 * function, a name, a target area); a named one has its room changed; the list gives it to another room of the programme (one room
 * then, no wall between); on an upper storey, *Double height* opens it to the room below. Esc or a click elsewhere closes it.
 */
function NamePicker() {
  const picker = useShell((s) => s.picker);
  const read = useShell((s) => s.read);
  const at = useShell((s) => s.storey);
  const ref = useRef<HTMLDivElement | null>(null);
  const storey = read?.storeys[at];
  const programme = read?.programme ?? [];
  const area = picker && storey ? areaOfCells(storey, picker.cells) : null;
  const room = area?.space ? programme.find((p) => p.id === area.space) : undefined;
  const [use, setUse] = useState('Bedroom');
  const [name, setName] = useState('');
  const [target, setTarget] = useState('');
  useEffect(() => {
    setUse(room ? usageOfRoom(room) : 'Bedroom');
    setName(room?.name ?? '');
    setTarget(room?.target != null ? String(room.target) : '');
    // Opened on another area: its room's fields.
  }, [picker, room?.id]); // eslint-disable-line react-hooks/exhaustive-deps
  useEffect(() => {
    if (!picker) return;
    const away = (e: PointerEvent) => { if (!ref.current?.contains(e.target as Node)) useShell.setState({ picker: null }); };
    // Esc closes the box, not edit mode.
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape') { e.stopPropagation(); e.preventDefault(); useShell.setState({ picker: null }); } };
    window.addEventListener('pointerdown', away, true);
    window.addEventListener('keydown', key, true);
    return () => { window.removeEventListener('pointerdown', away, true); window.removeEventListener('keydown', key, true); };
  }, [picker]);
  if (!picker || !storey || !area) return null;
  const close = () => useShell.setState({ picker: null });
  const run = (ops: Record<string, unknown>[] | null) => { close(); if (ops) void shellOps(ops); };
  const ok = () => {
    const v = Number(target.replace(',', '.'));
    run(nameOps(storey, programme, area, { use, name, target: target.trim() && Number.isFinite(v) && v > 0 ? v : null }));
  };
  const cells = (storey.cells ?? []).filter((c) => area.cells.includes(c.id));
  const voided = cells.length > 0 && cells.every((c) => c.void);
  const others = roomsOnStorey(programme, storey.storeyId, { stairs: true }).filter((p) => p.id !== area.space);
  const style = { left: Math.min(picker.x + 6, window.innerWidth - 280), top: Math.min(picker.y + 6, window.innerHeight - 360), zIndex: 1000 };
  return createPortal(
    <div ref={ref} className="context-menu shell-name-box" onPointerDown={(e) => e.stopPropagation()} style={style} data-testid="shell-name-box">
      <div className="context-heading" data-no-i18n>{room ? room.name : voided ? t('Double height') : t('unnamed')} · {area.area.toFixed(1)} m²</div>
      {!voided && <div className="shell-name-form">
        <label className="row small"><span className="grow">{t('Function')}</span>
          <select className="input small" value={use} onChange={(e) => setUse(e.target.value)} data-testid="shell-name-use">
            {FUNCTIONS.map((f) => <option key={f} value={f}>{t(f)}</option>)}
            <option value={STAIR_USE}>{t('Stair')}</option>
            <option value={OUTDOOR_USE}>{t('Outdoor space')}</option>
          </select>
        </label>
        <label className="row small"><span className="grow">{t('Name')}</span>
          <input className="input small" style={{ width: 120 }} value={name} onChange={(e) => setName(e.target.value)} data-testid="shell-name-name" data-no-i18n
            placeholder={t('as its use')} onKeyDown={(e) => { if (e.key === 'Enter') ok(); }} /></label>
        <label className="row small"><span className="grow">{t('Target area (m²)')}</span>
          <input className="input small" style={{ width: 60 }} value={target} onChange={(e) => setTarget(e.target.value)} data-testid="shell-name-target"
            onKeyDown={(e) => { if (e.key === 'Enter') ok(); }} /></label>
        <div className="row">
          <button type="button" className="btn small primary" onClick={ok} data-testid="shell-name-ok"><Check size={12} />{room ? t('Apply') : t('Name it')}</button>
          {room && <button type="button" className="btn small" onClick={() => run(giveOps(storey, area, null))} data-testid="shell-name-clear" title={t('The area is left with no room')}><X size={12} />{t('Unname')}</button>}
        </div>
      </div>}
      {!voided && others.length > 0 && <>
        <div className="small muted">{t('Or give it to')}</div>
        {others.map((p) => (
          <button key={p.id} type="button" className="context-item" data-name-room={p.id} onClick={() => run(giveOps(storey, area, p.id))}>
            <span className="shell-swatch" style={{ background: roomColour(p.id, p.kind) }} /><span className="grow" data-no-i18n>{p.name}</span>
          </button>
        ))}
      </>}
      {at > 0 && <label className="row small" title={t('Open the area to the room below: a void in this storey\'s floor with a railing round it')}>
        <input type="checkbox" checked={voided} data-testid="shell-name-void" onChange={(e) => run([{ op: 'void', storeyId: storey.storeyId, cells: area.cells, on: e.target.checked }])} />{t('Double height (void)')}</label>}
    </div>,
    document.body,
  );
}

/**
 * The checks panel (decision 3845), always shown under the steps: the needs as sentences with their ✓ / ✗, the other checks, the
 * storey's unassigned cells and its attic's areas, *Add a need…*, and **Improve** (Adjust: a proposal drawn dashed, Accept or
 * Discard). The needs' text (the space layout's lines) is under Advanced.
 */
function ShellChecks() {
  const st = useShell();
  const read = st.read!;
  const storey = read.storeys[st.storey]!;
  const programme = read.programme ?? [];
  const checks = read.checks ?? [];
  const lines = (st.spec?.needs as string[] | undefined) ?? [];
  const needs = lines.join('\n');
  const [needText, setNeedText] = useState(needs);
  useEffect(() => setNeedText(needs), [needs]);
  const [adding, setAdding] = useState(false);
  const [na, setNa] = useState('');
  const [rel, setRel] = useState<NeedRelation>('next');
  const [nb, setNb] = useState('');
  const setNeeds = (next: string[]) => void shellOp({ op: 'needs', needs: next });
  const addNeed = () => {
    const line = needLine(na, rel, nb);
    if (!line) return;
    setNeeds([...lines, line]);
    setAdding(false);
    setNb('');
  };
  const free = unnamedAreas(storey);
  const count = checksCount(checks);
  const rows = needRows(lines, checks);
  // The checks name a storey by the layout's label (L1, L2…): said by the storey's own name.
  const storeyOfLabel = (l: string | undefined) => (l && /^L\d+$/.test(l) ? read.storeys[Number(l.slice(1)) - 1]?.name : undefined) ?? l ?? '';
  const roomOptions = programme.map((p) => <option key={p.id} value={p.id} data-no-i18n>{p.name}</option>);
  return (
    <div className="shell-checks-panel" data-testid="shell-checks-panel">
      <div className="row small">
        <b className="grow">{t('Checks')} <span className="muted" data-testid="shell-checks-count" data-no-i18n>✓ {count.ok} · ✗ {count.bad}</span></b>
        <button type="button" className="btn small" onClick={() => void adjustShell()} data-testid="shell-improve"
          title={t('Propose the lines drawn free or at an offset moved toward the rooms\' targets; axes and the body stay')}><WandSparkles size={12} />{t('Improve')}</button>
      </div>
      {st.proposal && <AdjustProposal />}
      {(rows.length > 0 || checks.length > 0) && (
        <ul className="shell-checks small" data-testid="shell-checks">
          {rows.map((r, i) => (
            <li key={`n${i}`} className={r.check ? (r.check.ok ? 'ok' : 'bad') : 'bad'} title={r.check?.why ?? r.line} data-check={r.check?.kind ?? 'need'} data-need={i}>
              <span data-no-i18n>{r.check ? (r.check.ok ? '✓' : '✗') : '?'} {needSentence(r.line, programme)}</span>
              <button type="button" className="btn small icon" title={t('Remove')} aria-label={t('Remove')} onClick={() => setNeeds(lines.filter((_, k) => k !== i))} data-testid={`shell-need-remove-${i}`}><X size={10} /></button>
              {r.check && !r.check.ok && <div className="muted" data-no-i18n>{r.check.why}</div>}
            </li>
          ))}
          {otherChecks(checks).map((x) => shownCheck(x, programme)).map((c, i) => (
            <li key={`c${i}`} className={c.ok ? 'ok' : 'bad'} title={c.why} data-check={c.kind}>{c.ok ? '✓' : '✗'} {c.unnamed ? <>{t('Areas not named yet')} · <span data-no-i18n>{storeyOfLabel(c.storeys[0])}</span></> : <span data-no-i18n>{c.text}</span>}{!c.ok && <div className="muted" data-no-i18n>{c.why}</div>}</li>
          ))}
        </ul>
      )}
      {free.count > 0 && <p className="small warn" data-testid="shell-unassigned">{t('Areas not named yet')}: <span data-no-i18n>{free.count} · {free.area.toFixed(1)} m²</span></p>}
      {storey.attic && read.atticLimits && (
        <div className="small shell-attic" data-testid="shell-attic">
          <b>{t('Clear height')}</b>{' '}
          <span data-no-i18n>{bandsLine(storey.attic, read.atticLimits)}</span>
          {storey.attic.counted != null && <div data-testid="shell-attic-counted">{t('The rooms\' net areas count')} <span data-no-i18n>{storey.attic.counted.toFixed(1)} m²</span></div>}
          <div className="row">
            <span className="grow muted">{read.atticLimits.own ? t('Your limits (m)') : t('Lapin\'s indicative limits (m)')}</span>
            <ParamInput value={read.atticLimits.low} onSet={(v) => void shellOp({ op: 'attic', low: v })} testId="shell-attic-low" />
            <ParamInput value={read.atticLimits.high} onSet={(v) => void shellOp({ op: 'attic', high: v })} testId="shell-attic-high" />
            {read.atticLimits.own && <button type="button" className="btn small icon" title={t('Back to Lapin\'s indicative limits')} aria-label={t('Back to Lapin\'s indicative limits')} onClick={() => void shellOp({ op: 'attic', low: null, high: null })} data-testid="shell-attic-limits-reset"><RotateCcw size={11} /></button>}
          </div>
          {read.atticLimits.count && (
            <div title={t('The share of each band a room\'s net area counts, 0 to 1: Lapin\'s indicative rule leaves the low band out and counts the reduced band in full. Check your local rule.')}>
              <div className="muted">{read.atticLimits.count.own ? t('Your rule: shares counted') : t('Lapin\'s indicative rule: shares counted')}</div>
              <div className="row">
              <span className="muted" data-no-i18n>&lt; {read.atticLimits.low.toFixed(2)}</span>
              <ParamInput value={read.atticLimits.count.low} onSet={(v) => void shellOp({ op: 'attic', count: { low: v, reduced: read.atticLimits!.count!.reduced } })} testId="shell-attic-count-low" />
              <span className="muted" data-no-i18n>{read.atticLimits.low.toFixed(2)}–{read.atticLimits.high.toFixed(2)}</span>
              <ParamInput value={read.atticLimits.count.reduced} onSet={(v) => void shellOp({ op: 'attic', count: { low: read.atticLimits!.count!.low, reduced: v } })} testId="shell-attic-count-reduced" />
              {read.atticLimits.count.own && <button type="button" className="btn small icon" title={t('Back to Lapin\'s indicative rule')} aria-label={t('Back to Lapin\'s indicative rule')} onClick={() => void shellOp({ op: 'attic', count: null })} data-testid="shell-attic-count-reset"><RotateCcw size={11} /></button>}
              </div>
            </div>
          )}
        </div>
      )}
      {adding ? (
        <div className="row wrap small shell-need-add" data-testid="shell-need-form">
          <select className="input small" value={na} onChange={(e) => setNa(e.target.value)} data-testid="shell-need-a"><option value="">…</option>{roomOptions}</select>
          <select className="input small" value={rel} onChange={(e) => { setRel(e.target.value as NeedRelation); setNb(''); }} data-testid="shell-need-rel">
            {NEED_RELATIONS.map((r) => <option key={r.id} value={r.id}>{t(r.label)}</option>)}
          </select>
          <select className="input small" value={nb} onChange={(e) => setNb(e.target.value)} data-testid="shell-need-b">
            <option value="">…</option>
            {rel === 'facade' ? COMPASS.map((c) => <option key={c} value={c} data-no-i18n>{c}</option>) : <>{roomOptions}<option value="outside">{t('outside')}</option></>}
          </select>
          <button type="button" className="btn small primary" disabled={!needLine(na, rel, nb)} onClick={addNeed} data-testid="shell-need-save"><Plus size={12} />{t('Add')}</button>
          <button type="button" className="btn small icon" onClick={() => setAdding(false)} title={t('Cancel')} aria-label={t('Cancel')}><X size={11} /></button>
        </div>
      ) : <button type="button" className="btn small" onClick={() => setAdding(true)} disabled={programme.length === 0} data-testid="shell-need-add"><Plus size={12} />{t('Add a need…')}</button>}
      <details className="small shell-advanced" data-testid="shell-needs-advanced">
        <summary>{t('Advanced')}</summary>
        <label className="small"><b>{t('Needs', 'envelope')}</b> <span className="muted">{t('one per line, as the space layout\'s: kitchen ~ living')}</span></label>
        <textarea className="input small" rows={3} value={needText} onChange={(e) => setNeedText(e.target.value)} data-testid="shell-needs" data-no-i18n
          onBlur={() => { const next = needText.split('\n').map((x) => x.trim()).filter(Boolean); if (next.join('\n') !== needs) setNeeds(next); }} />
      </details>
    </div>
  );
}

/**
 * The boundary menu (decision 3846): a click on a boundary between two rooms in the Rooms step opens *Wall · Open · Glass ·
 * Railing* where it was clicked; Shift held, the choice goes to the whole boundary between the two rooms. Wall is the role worked
 * out (shell on the outline, structural on an axis, partition elsewhere); its kind set by hand is under Advanced. Esc or a click
 * elsewhere closes it.
 */
function RoleMenu() {
  const menu = useShell((s) => s.roleMenu);
  const read = useShell((s) => s.read);
  const at = useShell((s) => s.storey);
  const ref = useRef<HTMLDivElement | null>(null);
  useEffect(() => {
    if (!menu) return;
    const away = (e: PointerEvent) => { if (!ref.current?.contains(e.target as Node)) useShell.setState({ roleMenu: null }); };
    // Esc closes the menu, not edit mode.
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape') { e.stopPropagation(); e.preventDefault(); useShell.setState({ roleMenu: null }); } };
    window.addEventListener('pointerdown', away, true);
    window.addEventListener('keydown', key, true);
    return () => { window.removeEventListener('pointerdown', away, true); window.removeEventListener('keydown', key, true); };
  }, [menu]);
  const storey = read?.storeys[at];
  const piece = menu && storey ? (storey.roles ?? [])[menu.index] : undefined;
  if (!menu || !storey || !piece) return null;
  const cur = roleMenuCurrent(piece);
  // A cell given no room is its own space (`u2_1_A`): said *unnamed*, not by its cell's id (decision 3847).
  const nameOf = (id: string) => (id === 'outside' ? t('outside') : (read!.programme ?? []).find((p) => p.id === id)?.name ?? (/^u\d+_/.test(id) ? t('unnamed') : id));
  // The line this piece lies on, when it is one drawn (not the grid's axis, not the footprint's side): it can be deleted here.
  const mid = { x: (piece.a[0] + piece.b[0]) / 2, y: (piece.a[1] + piece.b[1]) / 2 };
  const onLine = knifeAt(storey, mid, 0.01);
  const drawn = onLine && !onLine.auto ? onLine : null;
  const choose = (choice: RoleMenuItem | WallKind) => {
    useShell.setState({ roleMenu: null });
    const r = roleMenuOp(storey, piece, choice, menu.whole);
    if (r && 'error' in r) useShell.setState({ message: t(r.error) });
    else if (r) void shellOp(r.op);
  };
  const style = { left: Math.min(menu.x + 6, window.innerWidth - 220), top: Math.min(menu.y + 6, window.innerHeight - 240), zIndex: 1000 };
  return createPortal(
    <div ref={ref} className="context-menu shell-role-menu" onPointerDown={(e) => e.stopPropagation()} style={style} data-testid="shell-role-menu" role="menu">
      <div className="context-heading shell-role-menu-head" data-no-i18n>{nameOf(piece.low)} | {nameOf(piece.high)}{menu.whole ? ` · ${t('the whole boundary')}` : ''}</div>
      {ROLE_MENU.map((m) => {
        const rs = ROLE_STYLE[m.id === 'wall' ? (cur.kind ?? 'partition') : m.brush] ?? ROLE_STYLE.partition!;
        return (
          <button key={m.id} type="button" role="menuitem" className={`context-item${cur.item === m.id ? ' on' : ''}`} data-role-choice={m.id} onClick={() => choose(m.id)}
            title={m.id === 'wall' ? t('As worked out: shell on the outline, structural on an axis, partition elsewhere') : undefined}>
            <svg width="18" height="8" aria-hidden><line x1="1" y1="4" x2="17" y2="4" stroke={rs.color} strokeWidth={Math.min(4, rs.width)} strokeDasharray={rs.dash} /></svg>
            <span className="grow">{t(m.label)}</span>
            {m.id === 'wall' && cur.kind && <span className="muted small">{t(ROLE_LABELS[cur.kind]!)}{cur.own ? '' : ` (${t('as default')})`}</span>}
          </button>
        );
      })}
      {drawn && <button type="button" role="menuitem" className="context-item" data-role-choice="delete-line" onClick={() => { useShell.setState({ roleMenu: null, knife: null }); void shellOp({ op: 'deleteKnife', id: drawn.id }); }}>
        <X size={12} /><span className="grow">{t('Delete line')}</span></button>}
      <details className="small shell-advanced">
        <summary>{t('Wall kind')}</summary>
        {WALL_KINDS.map((k) => (
          <button key={k} type="button" role="menuitem" className={`context-item${cur.own && cur.kind === k ? ' on' : ''}`} data-role-choice={k} onClick={() => choose(k)}>{t(ROLE_LABELS[k]!)}</button>
        ))}
      </details>
    </div>,
    document.body,
  );
}

/** The Roof step (stage 7): the roof the body's sloped faces propose, and the roof the rules ask for. */
function RoofPanel() {
  const st = useShell();
  const read = st.read!;
  const roof = (st.spec?.rules as { roof?: { kind?: string; pitch?: number } } | undefined)?.roof;
  return (
    <div className="shell-roof" data-testid="shell-roof">
      {read.roof ? <>
        <p className="small"><b>{t('Proposed by the body')}</b>: <span data-no-i18n>{read.roof.kind}, {read.roof.pitch.toFixed(1)}°</span></p>
        <p className="muted small" data-no-i18n>{read.roof.why}</p>
        <button type="button" className="btn small primary" onClick={() => void shellOp({ op: 'roofFromBody' })} data-testid="shell-roof-use">{t('Use the body\'s roof')}</button>
      </> : <p className="muted small">{t('The body\'s top is flat: it proposes no roof. A style or the rules may ask for one.')}</p>}
      <p className="small"><b>{t('Roof built')}</b>: <span data-no-i18n>{roof?.kind ? `${roof.kind}${roof.pitch != null ? `, ${roof.pitch}°` : ''}` : '—'}</span></p>
    </div>
  );
}

/** Adjust's proposal: the knives it moves, kept as the draft or dropped. */
function AdjustProposal() {
  const p = useShell((s) => s.proposal)!;
  return (
    <div className="shell-adjust" data-testid="shell-adjust">
      <div className="small"><b>{t('Improve')}</b></div>
      {p.knives.length === 0
        ? <p className="small muted">{t('Improve moves lines drawn free or at an offset from an axis only; none of them needed to move.')}</p>
        : <ul className="small">{p.knives.map((k) => <li key={k.id}>{t('Line')} <span data-no-i18n>{`${k.from.toFixed(2)} → ${k.to.toFixed(2)} m`}</span></li>)}</ul>}
      <div className="row">
        <button type="button" className="btn small primary" disabled={p.knives.length === 0} onClick={acceptAdjust} data-testid="shell-adjust-accept"><Check size={12} />{t('Accept')}</button>
        <button type="button" className="btn small" onClick={() => useShell.setState({ proposal: null })} data-testid="shell-adjust-discard"><X size={12} />{t('Discard')}</button>
      </div>
    </div>
  );
}

function TextInput({ value, onSet, testId }: { value: string; onSet: (v: string) => void; testId: string }) {
  const [text, setText] = useState(value);
  useEffect(() => setText(value), [value]);
  const commit = () => { const v = text.trim(); if (v !== value) onSet(v); };
  return <input className="input small" style={{ width: 90 }} value={text} data-testid={testId} data-no-i18n onChange={(e) => setText(e.target.value)} onBlur={commit} onKeyDown={(e) => { if (e.key === 'Enter') commit(); }} />;
}

function ParamInput({ value, onSet, testId }: { value: number | null; onSet: (v: number) => void; testId: string }) {
  const [text, setText] = useState(value == null ? '' : String(value));
  useEffect(() => setText(value == null ? '' : String(value)), [value]);
  const commit = () => { const v = Number(text.replace(',', '.')); if (Number.isFinite(v) && v !== value) onSet(v); };
  return <input className="input small" style={{ width: 70 }} value={text} data-testid={testId} onChange={(e) => setText(e.target.value)} onBlur={commit} onKeyDown={(e) => { if (e.key === 'Enter') commit(); }} />;
}

// ─── Over the plan ─────────────────────────────────────────────────────

/** Model mode: each shell's thin outline on the plan's storey, with its name; read again as the model changes. */
const useOutlines = create<{ reads: Record<string, ShellRead>; of: unknown }>(() => ({ reads: {}, of: null }));
let outlineTimer: ReturnType<typeof setTimeout> | undefined;
function refreshOutlines(nodes: ReturnType<typeof useSession.getState>['nodes']) {
  if (useOutlines.getState().of === nodes) return;
  useOutlines.setState({ of: nodes });
  clearTimeout(outlineTimer);
  outlineTimer = setTimeout(async () => {
    const reads: Record<string, ShellRead> = {};
    for (const n of projectShells(nodes)) {
      const r = await query<ShellRead>('architecture.readShell', { id: n.id });
      if (r) reads[n.id] = r;
    }
    useOutlines.setState({ reads });
  }, 300);
}

const ringPts = (pts: [number, number][], toScreen: PlanOverlayProps['toScreen']) => pts.map(([x, y]) => { const q = toScreen({ x, y }); return `${q.x},${q.y}`; }).join(' ');

export function ShellPlan(props: PlanOverlayProps) {
  const on = useScope((s) => s.scope?.kind === SCOPE);
  const nodes = useSession((s) => s.nodes);
  const hasShells = projectShells(nodes).length > 0;
  useEffect(() => { if (hasShells && !on) refreshOutlines(nodes); }, [nodes, hasShells, on]);
  if (on) return <ShellEdit {...props} />;
  return hasShells ? <ShellOutlines {...props} /> : null;
}

function ShellOutlines({ toScreen, view }: PlanOverlayProps) {
  const reads = useOutlines((s) => s.reads);
  const items: React.ReactNode[] = [];
  for (const [id, r] of Object.entries(reads)) {
    const s = r.storeys.find((x) => x.storeyId === view.storeyId);
    if (!s) continue;
    s.rings.forEach((ring, i) => items.push(<polygon key={`${id}-${i}`} points={ringPts(ring.points, toScreen)} className="shell-outline" />));
    const first = s.rings[0]?.points[0];
    if (first) { const q = toScreen({ x: first[0], y: first[1] }); items.push(<text key={`${id}-n`} x={q.x + 4} y={q.y - 4} className="shell-outline-name" data-no-i18n>{r.name}</text>); }
  }
  return <g className="shell-outlines" data-testid="shell-outlines" pointerEvents="none">{items}</g>;
}

type Drag = { seg: ShellSegment; at: { x: number; y: number } | null; above: boolean; part: [number, number] | null } | null;
/** A knife being drawn (from where the stroke started) or moved (the knife and where it is dropped, Alt to detach). */
type KnifeDrag = { kind: 'draw'; p0: { x: number; y: number }; p: { x: number; y: number }; pts?: { x: number; y: number }[] }
  | { kind: 'move'; knife: ShellKnife; p: { x: number; y: number } | null; alt: boolean }
  | { kind: 'diagonal'; knife: ShellKnife; grip: DiagonalGrip; p0: { x: number; y: number }; p: { x: number; y: number } | null } | null;

function ShellEdit({ toScreen, toWorld, scale, view }: PlanOverlayProps) {
  const st = useShell();
  const [drag, setDrag] = useState<Drag>(null);
  const [kdrag, setKdrag] = useState<KnifeDrag>(null);
  const svgRef = useRef<SVGSVGElement | null>(null);
  const read = st.read;
  // The plan's storey picks the storey edited when the plan moves to another storey (as the space layout's tool does); a storey
  // picked in the panel stays picked while the plan stays where it is.
  const seen = useRef<string | null>(null);
  useEffect(() => {
    if (!read || !view.storeyId || seen.current === view.storeyId) return;
    seen.current = view.storeyId;
    const i = read.storeys.findIndex((s) => s.storeyId === view.storeyId);
    if (i >= 0 && i !== useShell.getState().storey) setStorey(i);
  }, [view.storeyId, read]);
  if (!read) return null;
  const s = read.storeys[st.storey];
  if (!s) return null;
  const below = st.storey > 0 ? read.storeys[st.storey - 1] : null;
  const px = 1 / scale;
  const world = (e: { clientX: number; clientY: number }) => {
    const m = svgRef.current?.getScreenCTM();
    if (!m) return null;
    const q = new DOMPoint(e.clientX, e.clientY).matrixTransform(m.inverse());
    return toWorld(q.x, q.y);
  };
  const press = (e: React.PointerEvent<SVGLineElement>, seg: ShellSegment) => {
    if (e.button !== 0) return;
    e.stopPropagation();
    svgRef.current = e.currentTarget.ownerSVGElement;
    const p0 = world(e);
    const key = `${s.storeyId}:${seg.id}`;
    // Alt: the side split where it was clicked (on the module or an axis), so a part of it can be pushed (decision 3751).
    if (e.altKey && p0) {
      const at = splitAt(seg, p0, read.axes, 0.1, 12 * px);
      const was = useShell.getState().splits;
      if (at != null) useShell.setState({ splits: { ...was, [key]: [...(was[key] ?? []).filter((v) => Math.abs(v - at) > 1e-9), at] }, selected: seg.id, part: null, message: null });
      return;
    }
    const splits = useShell.getState().splits[key];
    const part = p0 && splits?.length ? partAt(seg, splits, p0) : null;
    useShell.setState({ selected: seg.id, part, message: null });
    let current: Drag = { seg, at: null, above: e.shiftKey, part };
    setDrag(current);
    const move = (ev: PointerEvent) => {
      const p = world(ev);
      if (!p || !p0 || Math.hypot(p.x - p0.x, p.y - p0.y) < 6 * px) return;
      current = { seg, at: p, above: ev.shiftKey, part };
      setDrag(current);
    };
    const up = () => {
      window.removeEventListener('pointermove', move, true);
      window.removeEventListener('pointerup', up, true);
      window.removeEventListener('pointercancel', c1, true);
      const d = current;
      setDrag(null);
      if (!d?.at) return;
      const r = pushTo(d.seg, d.at, read.axes, 0.1, 12 * px);
      if (Math.abs(r.by) >= 0.001) void shellOp(pushOp(s, d.seg, r.by, d.above, d.part));
    };
    window.addEventListener('pointermove', move, true);
    window.addEventListener('pointerup', up, true);
    // A pointer the system cancelled (pen, touch, an OS gesture) ends the drag without doing it.
    const c1 = () => { window.removeEventListener('pointermove', move, true); window.removeEventListener('pointerup', up, true); window.removeEventListener('pointercancel', c1, true); setDrag(null); };
    window.addEventListener('pointercancel', c1, true);
  };
  const roomsStep = st.step === 'rooms';
  const reach = 12 * px, min = 20 * px;
  type Pt = { x: number; y: number };
  // A press followed until it is let go: the points it went through (the stroke drawn as it goes), then `done`.
  const follow = (e: React.PointerEvent<SVGElement>, done: (pts: Pt[], ev: PointerEvent) => void) => {
    svgRef.current = e.currentTarget.ownerSVGElement;
    const p0 = world(e);
    if (!p0) return;
    const pts: Pt[] = [p0];
    setKdrag({ kind: 'draw', p0, p: p0, pts });
    const move = (ev: PointerEvent) => { const p = world(ev); if (p) { pts.push(p); setKdrag({ kind: 'draw', p0, p, pts: [...pts] }); } };
    const up = (ev: PointerEvent) => {
      window.removeEventListener('pointermove', move, true);
      window.removeEventListener('pointerup', up, true);
      window.removeEventListener('pointercancel', c2, true);
      setKdrag(null);
      done(pts, ev);
    };
    window.addEventListener('pointermove', move, true);
    window.addEventListener('pointerup', up, true);
    // A pointer the system cancelled (pen, touch, an OS gesture) ends the drag without doing it.
    const c2 = () => { window.removeEventListener('pointermove', move, true); window.removeEventListener('pointerup', up, true); window.removeEventListener('pointercancel', c2, true); setKdrag(null); };
    window.addEventListener('pointercancel', c2, true);
  };
  // A line drawn: a knife on this storey (on every storey with Advanced's switch), selected once made.
  const addKnife = (k: NonNullable<ReturnType<typeof knifeFromStroke>>) => {
    const ids = new Set((useShell.getState().spec?.knives ?? []).map((x) => x.id));
    void shellOp({ op: 'knife', ...k, ...(useShell.getState().every ? { every: true } : { storeyId: s.storeyId }) }).then((ok) => {
      const made = (useShell.getState().spec?.knives ?? []).find((x) => !ids.has(x.id));
      if (ok && made) useShell.setState({ knife: made.id });
    });
  };
  // Rooms: a stroke from outside the footprint or from a line draws a line (a T from that line); too short, `short` (a click).
  const drawKnife = (e: React.PointerEvent<SVGElement>, short: (ev: PointerEvent) => void = () => useShell.setState({ knife: null, picker: null })) => {
    if (e.button !== 0) return;
    e.stopPropagation();
    follow(e, (pts, ev) => {
      const k = knifeFromStroke(pts[0]!, pts[pts.length - 1]!, s, read.axes, reach, min);
      if (k) addKnife(k); else short(ev);
    });
  };
  // Rooms (decision 3847): a press on an area. A click opens its name box; a stroke from inside one area into another joins them
  // (two unnamed areas: the name box for both); any other stroke draws a line that splits.
  const pressArea = (e: React.PointerEvent<SVGElement>) => {
    if (e.button !== 0) return;
    e.stopPropagation();
    follow(e, (pts, ev) => {
      const g = roomsGesture(s, pts, read.axes, reach, min);
      if (!g) { useShell.setState({ knife: null, picker: null }); return; }
      if (g.kind === 'split') { addKnife(g.knife); return; }
      if (g.kind === 'click') {
        const a = areaOf(s, g.cell);
        if (a) useShell.setState({ picker: { cells: a.cells, x: ev.clientX, y: ev.clientY }, knife: null, roleMenu: null, message: null });
        return;
      }
      const j = joinOps(s, g.cells);
      if (!j) return;
      if ('pick' in j) useShell.setState({ picker: { cells: j.pick, x: ev.clientX, y: ev.clientY }, knife: null, roleMenu: null });
      else void shellOps(j.ops);
    });
  };
  // A line selected and pressed: dragged, it moves (Alt detaches it, dropped on an axis it is bound to it); let go where it was
  // pressed, `tap` (its boundary menu).
  const pressKnife = (e: React.PointerEvent<SVGLineElement>, k: ShellKnife, tap: (ev: PointerEvent) => void) => {
    e.stopPropagation();
    svgRef.current = e.currentTarget.ownerSVGElement;
    const p0 = world(e);
    // A diagonal (decision 3751): its ends dragged, or its body, on the module; an end dropped on a knife stops there.
    if (k.dir === 'd') {
      const grip = p0 ? diagonalGrip(k, p0, 12 * px) : null;
      if (!grip || !p0) { tap(e.nativeEvent); return; }
      let dcur: KnifeDrag = { kind: 'diagonal', knife: k, grip, p0, p: null };
      const dmove = (ev: PointerEvent) => {
        const p = world(ev);
        if (!p || Math.hypot(p.x - p0.x, p.y - p0.y) < 6 * px) return;
        dcur = { kind: 'diagonal', knife: k, grip, p0, p };
        setKdrag(dcur);
      };
      const dup = (ev: PointerEvent) => {
        window.removeEventListener('pointermove', dmove, true);
        window.removeEventListener('pointerup', dup, true);
        window.removeEventListener('pointercancel', c3, true);
        setKdrag(null);
        if (dcur?.kind !== 'diagonal' || !dcur.p) { tap(ev); return; }
        const r = diagonalDrop(k, grip, p0, dcur.p, s, 12 * px);
        if (r) void shellOp(r.op);
      };
      window.addEventListener('pointermove', dmove, true);
      window.addEventListener('pointerup', dup, true);
      // A pointer the system cancelled (pen, touch, an OS gesture) ends the drag without doing it.
      const c3 = () => { window.removeEventListener('pointermove', dmove, true); window.removeEventListener('pointerup', dup, true); window.removeEventListener('pointercancel', c3, true); setKdrag(null); };
      window.addEventListener('pointercancel', c3, true);
      return;
    }
    let cur: KnifeDrag = { kind: 'move', knife: k, p: null, alt: e.altKey };
    const move = (ev: PointerEvent) => {
      const p = world(ev);
      if (!p || !p0 || Math.hypot(p.x - p0.x, p.y - p0.y) < 6 * px) return;
      cur = { kind: 'move', knife: k, p, alt: ev.altKey };
      setKdrag(cur);
    };
    const up = (ev: PointerEvent) => {
      window.removeEventListener('pointermove', move, true);
      window.removeEventListener('pointerup', up, true);
      window.removeEventListener('pointercancel', c4, true);
      setKdrag(null);
      if (cur?.kind !== 'move' || !cur.p) { tap(ev); return; }
      const op = knifeDrop(k, cur.p, read.axes, cur.alt, 12 * px);
      if (op) void shellOp(op);
    };
    window.addEventListener('pointermove', move, true);
    window.addEventListener('pointerup', up, true);
    // A pointer the system cancelled (pen, touch, an OS gesture) ends the drag without doing it.
    const c4 = () => { window.removeEventListener('pointermove', move, true); window.removeEventListener('pointerup', up, true); window.removeEventListener('pointercancel', c4, true); setKdrag(null); };
    window.addEventListener('pointercancel', c4, true);
  };
  // A line pressed in Rooms (a boundary piece, or a line with no piece): a click selects the line drawn there and opens the
  // boundary menu (Shift: the whole boundary, decision 3846); a stroke from it draws a new line, a T; the line selected, dragged,
  // moves (decision 3847).
  const pressLine = (e: React.PointerEvent<SVGLineElement>, k: ShellKnife | null, piece: number | null) => {
    if (e.button !== 0) return;
    const whole = e.shiftKey;
    const tap = (ev: PointerEvent) => useShell.setState({ knife: k && !k.auto ? k.id : null, picker: null, message: null,
      roleMenu: piece != null ? { index: piece, whole, x: ev.clientX, y: ev.clientY } : null });
    if (!k || k.auto || useShell.getState().knife !== k.id) { drawKnife(e, tap); return; }
    pressKnife(e, k, tap);
  };
  const line = (a: [number, number], b: [number, number]) => { const [p, q] = [toScreen({ x: a[0], y: a[1] }), toScreen({ x: b[0], y: b[1] })]; return { x1: p.x, y1: p.y, x2: q.x, y2: q.y }; };
  let preview: React.ReactNode = null;
  if (drag?.at) {
    const r = pushTo(drag.seg, drag.at, read.axes, 0.1, 12 * px);
    const [nx, ny] = [drag.seg.b[1] - drag.seg.a[1], drag.seg.a[0] - drag.seg.b[0]];
    const l = Math.hypot(nx, ny) || 1;
    const off: [number, number] = [nx / l * r.by, ny / l * r.by];
    const [ea, eb] = drag.part ? partEnds(drag.seg, drag.part) : [drag.seg.a, drag.seg.b];
    const a: [number, number] = [ea[0] + off[0], ea[1] + off[1]];
    const b: [number, number] = [eb[0] + off[0], eb[1] + off[1]];
    const mid = toScreen({ x: (a[0] + b[0]) / 2, y: (a[1] + b[1]) / 2 });
    preview = <g data-testid="shell-push-preview">
      <line {...line(a, b)} className="shell-preview" />
      {drag.part && <><line {...line(ea, a)} className="shell-preview" /><line {...line(eb, b)} className="shell-preview" /></>}
      <text x={mid.x + 6} y={mid.y - 6} className="shell-preview-text" data-no-i18n>{`${r.by > 0 ? '+' : ''}${r.by.toFixed(2)} m${r.axis ? ` → ${r.axis}` : ''}${drag.above ? ' ⇡' : ''}`}</text>
    </g>;
  }
  const allPts = s.rings.flatMap((r) => r.points);
  const [bx0, by0, bx1, by1] = [Math.min(...allPts.map((p) => p[0])), Math.min(...allPts.map((p) => p[1])), Math.max(...allPts.map((p) => p[0])), Math.max(...allPts.map((p) => p[1]))];
  const knifeLines = (s.knives ?? []).map((k) => (
    <g key={k.id}>
      <line {...line(k.a, k.b)} className={`shell-knife-line${k.auto ? ' auto' : ''}${k.id === st.knife ? ' on' : ''}`} data-knife={k.id} />
      {roomsStep && <line {...line(k.a, k.b)} className={`shell-knife-hit${k.id === st.knife ? ' on' : ''}`} data-overlay-hit data-knife-hit={k.id} pointerEvents="all" onPointerDown={(e) => pressLine(e, k, null)} />}
    </g>
  ));
  const kindOf = (id: string | null) => (read.programme ?? []).find((p) => p.id === id)?.kind ?? 'room';
  const cellFills = roomsStep ? (s.cells ?? []).flatMap((c) => c.rings ? [
    <path key={c.id} d={c.rings.map((r) => 'M' + ringPts(r, toScreen).replace(/ /g, ' L') + ' Z').join(' ')} fillRule="evenodd"
      className={`shell-cell${c.space ? '' : ' unassigned'}`} style={c.space ? { fill: roomColour(c.space, kindOf(c.space)) } : undefined}
      data-cell-fill={c.id} data-space={c.space ?? ''} data-overlay-hit pointerEvents="all" onPointerDown={pressArea} />,
  ] : c.rects.map(([x1, y1, x2, y2], i) => {
    const a = toScreen({ x: x1, y: y2 }), b = toScreen({ x: x2, y: y1 });
    return <rect key={`${c.id}-${i}`} x={Math.min(a.x, b.x)} y={Math.min(a.y, b.y)} width={Math.abs(b.x - a.x)} height={Math.abs(b.y - a.y)}
      className={`shell-cell${c.void ? ' void' : c.space ? '' : ' unassigned'}`} style={c.space && !c.void ? { fill: roomColour(c.space, kindOf(c.space)) } : undefined}
      data-cell-fill={c.id} data-space={c.space ?? ''} data-overlay-hit pointerEvents="all" onPointerDown={pressArea} />;
  })) : null;
  // Rooms and Look label rooms (decision 3847): a room's name, its area here, its target ✓ / ✗; an unnamed area its area. Only
  // Advanced's *Show cells and lines* labels each cell by its id, as the knives' panel names them.
  const words = { unnamed: t('unnamed'), doubleHeight: t('Double height') };
  const cellLabels = st.step === 'shape' ? null : roomsStep && st.cells ? (s.cells ?? []).map((c) => {
    const q = toScreen({ x: c.seed[0], y: c.seed[1] });
    const room = c.space ? (read.programme ?? []).find((p) => p.id === c.space) : null;
    const h = c.height ? ` · h ${c.height.min.toFixed(2)}–${c.height.max.toFixed(2)}` : '';
    return <text key={c.id} x={q.x} y={q.y} className="shell-cell-label" textAnchor="middle" data-cell={c.id} data-no-i18n>{c.void ? `⇣ ${c.id}` : `${c.id}${room ? ` · ${room.name}` : ''} · ${c.area.toFixed(1)} m²${h}`}</text>;
  }) : roomLabels(s, read, layoutLabel(st.storey)).map((l) => {
    const q = toScreen({ x: l.at[0], y: l.at[1] });
    const [name, areaLine] = labelLines(l, words);
    // Fitted to the area it sits in (never drawn outside it): the area's free width and height at the label point, in px.
    const host = (s.cells ?? []).find((c) => l.cells.includes(c.id) && c.seed[0] === l.at[0] && c.seed[1] === l.at[1]) ?? (s.cells ?? []).find((c) => l.cells.includes(c.id));
    const span = host ? spanAt(host, { x: l.at[0], y: l.at[1] }) : { w: 1e3, h: 1e3 };
    const cut = areaLine.indexOf(' / ');
    const fit = fitLabel(name, cut < 0 ? areaLine : areaLine.slice(0, cut), cut < 0 ? '' : areaLine.slice(cut + 1), span.w / px, span.h / px);
    if (!fit) return null;
    const n = fit.lines.length;
    return (
      <text key={l.key} x={q.x} y={q.y} className="shell-cell-label room" textAnchor="middle" fontSize={fit.font} transform={fit.rotate ? `rotate(-90 ${q.x} ${q.y})` : undefined}
        data-room-label={l.space ?? ''} data-cells={l.cells.join(' ')} data-fit={fit.rotate ? 'rotated' : n === 3 ? 'wrapped' : fit.lines[1] === areaLine ? 'full' : 'short'} data-no-i18n>
        {fit.lines.map((ln, i) => (
          <tspan key={i} x={q.x} dy={i === 0 ? `${0.4 - (n - 1) * 0.6}em` : '1.2em'} className={i === 0 ? 'shell-room-name' : l.ok === false ? 'bad' : undefined}>{ln}</tspan>
        ))}
      </text>
    );
  });
  const sel = (s.knives ?? []).find((k) => k.id === st.knife);
  // The line selected (Rooms) or the façade (Shape): its temporary dimensions with their padlocks (decision 3848, ShellDims.tsx).
  const dimSide = st.step === 'shape' && !drag ? s.segments.find((x) => x.id === st.selected) ?? null : null;
  const dim = !kdrag && ((sel && roomsStep) || dimSide)
    ? <ShellDims storey={s} read={read} knife={roomsStep ? sel : null} side={dimSide} op={shellOp} toScreen={toScreen} scale={scale} /> : null;
  let kpreview: React.ReactNode = null;
  const gesture = kdrag?.kind === 'draw' && kdrag.pts && Math.hypot(kdrag.p.x - kdrag.p0.x, kdrag.p.y - kdrag.p0.y) > 6 * px ? roomsGesture(s, kdrag.pts, read.axes, reach, min) : null;
  if (gesture?.kind === 'join') {
    // A drag from one area into another: the areas it joins lit.
    kpreview = <g data-testid="shell-join-preview">{(s.cells ?? []).filter((c) => gesture.cells.includes(c.id)).flatMap((c) => c.rings
      ? [<path key={c.id} d={c.rings.map((r) => 'M' + ringPts(r, toScreen).replace(/ /g, ' L') + ' Z').join(' ')} fillRule="evenodd" className="shell-join" />]
      : c.rects.map(([x1, y1, x2, y2], i) => { const a = toScreen({ x: x1, y: y2 }), b = toScreen({ x: x2, y: y1 }); return <rect key={`${c.id}-${i}`} x={Math.min(a.x, b.x)} y={Math.min(a.y, b.y)} width={Math.abs(b.x - a.x)} height={Math.abs(b.y - a.y)} className="shell-join" />; }))}
      {(() => { const q = toScreen(kdrag?.p ?? { x: 0, y: 0 }); return <text x={q.x + 8} y={q.y - 8} className="shell-preview-text" data-no-i18n>{`⊕ ${t('Join areas')}`}</text>; })()}</g>;
  } else if (kdrag?.kind === 'draw' && Math.hypot(kdrag.p.x - kdrag.p0.x, kdrag.p.y - kdrag.p0.y) > 6 * px) {
    const k = knifeFromStroke(kdrag.p0, kdrag.p, s, read.axes, 12 * px, 0);
    if (k?.dir === 'd' && k.a && k.b) {
      const q = toScreen({ x: k.b[0], y: k.b[1] });
      kpreview = <g data-testid="shell-knife-preview"><line {...line(k.a, k.b)} className="shell-preview" />
        <text x={q.x + 6} y={q.y - 6} className="shell-preview-text" data-no-i18n>{`${k.a[0].toFixed(1)},${k.a[1].toFixed(1)} → ${k.b[0].toFixed(1)},${k.b[1].toFixed(1)}`}</text></g>;
    } else if (k) {
      const at = k.axis ? (k.dir === 'x' ? read.axes.x : read.axes.y).find((x) => x.name === k.axis)!.at : k.at!;
      const [lo, hi] = k.dir === 'x' ? [Math.min(kdrag.p0.y, kdrag.p.y), Math.max(kdrag.p0.y, kdrag.p.y)] : [Math.min(kdrag.p0.x, kdrag.p.x), Math.max(kdrag.p0.x, kdrag.p.x)];
      const ends: [[number, number], [number, number]] = k.dir === 'x' ? [[at, lo], [at, hi]] : [[lo, at], [hi, at]];
      const q = toScreen({ x: ends[1][0], y: ends[1][1] });
      kpreview = <g data-testid="shell-knife-preview"><line {...line(ends[0], ends[1])} className="shell-preview" />
        <text x={q.x + 6} y={q.y - 6} className="shell-preview-text" data-no-i18n>{k.axis ?? at.toFixed(2)}{k.from ? ' ⊢' : ''}{k.to ? ' ⊣' : ''}</text></g>;
    }
  } else if (kdrag?.kind === 'diagonal' && kdrag.p) {
    const r = diagonalDrop(kdrag.knife, kdrag.grip, kdrag.p0, kdrag.p, s, 12 * px);
    if (r) {
      const q = toScreen({ x: r.b[0], y: r.b[1] });
      kpreview = <g data-testid="shell-knife-preview"><line {...line(r.a, r.b)} className="shell-preview" />
        <text x={q.x + 6} y={q.y - 6} className="shell-preview-text" data-no-i18n>{`${r.a[0].toFixed(1)},${r.a[1].toFixed(1)} → ${r.b[0].toFixed(1)},${r.b[1].toFixed(1)}${typeof r.op.to === 'string' || typeof r.op.from === 'string' ? ' ⊣' : ''}`}</text></g>;
    }
  } else if (kdrag?.kind === 'move' && kdrag.p) {
    const op = knifeDrop(kdrag.knife, kdrag.p, read.axes, kdrag.alt, 12 * px);
    const raw = kdrag.knife.dir === 'x' ? kdrag.p.x : kdrag.p.y;
    const at = op && typeof op.bind === 'string' ? (kdrag.knife.dir === 'x' ? read.axes.x : read.axes.y).find((x) => x.name === op.bind)!.at : typeof op?.to === 'number' ? op.to : raw;
    const k = kdrag.knife;
    const ends: [[number, number], [number, number]] = k.dir === 'x' ? [[at, k.a[1]], [at, k.b[1]]] : [[k.a[0], at], [k.b[0], at]];
    const q = toScreen({ x: ends[1][0], y: ends[1][1] });
    const text = op && typeof op.bind === 'string' ? `→ ${op.bind}` : kdrag.alt ? `${at.toFixed(2)} ✂` : k.axis && k.kind !== 'value' ? `${k.axis} ${at - ((k.dir === 'x' ? read.axes.x : read.axes.y).find((x) => x.name === k.axis)?.at ?? 0) >= 0 ? '+' : '−'} ${Math.abs(at - ((k.dir === 'x' ? read.axes.x : read.axes.y).find((x) => x.name === k.axis)?.at ?? 0)).toFixed(2)}` : at.toFixed(2);
    kpreview = <g data-testid="shell-knife-preview"><line {...line(ends[0], ends[1])} className="shell-preview" />
      <text x={q.x + 6} y={q.y - 6} className="shell-preview-text" data-no-i18n>{text}</text></g>;
  }
  const ghostKnives = st.proposal ? (st.proposal.read.storeys.find((x) => x.storeyId === s.storeyId)?.knives ?? []).filter((k) => st.proposal!.knives.some((m) => m.id === k.id))
    .map((k) => <line key={`p${k.id}`} {...line(k.a, k.b)} className="shell-knife-proposal" data-testid="shell-knife-proposal" />) : null;
  // Rooms (decisions 3846, 3847): each boundary in the plan's line style of its role; a click on one opens its menu there.
  const roleLines = roomsStep ? (s.roles ?? []).map((pc, i) => {
    const rs = ROLE_STYLE[pc.role] ?? ROLE_STYLE.partition!;
    const l = line(pc.a, pc.b);
    const on = st.roleMenu?.index === i;
    return (
      <g key={`r${i}`} data-role={pc.role} data-role-own={pc.override ? '1' : undefined}>
        <g pointerEvents="none">
          {rs.double
            ? <><line {...l} stroke={rs.color} strokeWidth={rs.width + 2.5} /><line {...l} stroke="#fff" strokeWidth={rs.width - 0.8} /></>
            : <line {...l} stroke={rs.color} strokeWidth={rs.width} strokeDasharray={rs.dash} strokeLinecap="square" />}
          {on && <line {...l} className="shell-role-on" stroke="var(--accent)" strokeWidth={rs.width + 4} strokeOpacity={0.35} />}
          {pc.override && <circle cx={(l.x1 + l.x2) / 2} cy={(l.y1 + l.y2) / 2} r={2.2} className="sl-override" />}
        </g>
        <line {...l} className="shell-role-hit" data-overlay-hit data-role-hit={i} pointerEvents="all" onPointerDown={(e) => pressLine(e, knifeAt(s, { x: (pc.a[0] + pc.b[0]) / 2, y: (pc.a[1] + pc.b[1]) / 2 }, 0.01), i)} />
      </g>
    );
  }) : null;
  // The side's split points (Alt-click) and the part picked.
  const splitMarks = st.step === 'shape' ? s.segments.flatMap((seg) => {
    const cuts = st.splits[`${s.storeyId}:${seg.id}`] ?? [];
    const [nx, ny] = [seg.b[1] - seg.a[1], seg.a[0] - seg.b[0]];
    const l = Math.hypot(nx, ny) || 1;
    const tick = 0.25;
    return cuts.map((v) => {
      const [p] = partEnds(seg, [v, v]);
      return <line key={`x${seg.id}${v}`} {...line([p[0] - nx / l * tick, p[1] - ny / l * tick], [p[0] + nx / l * tick, p[1] + ny / l * tick])} className="shell-split" data-split={`${seg.id}@${v}`} />;
    });
  }) : null;
  const selSeg = s.segments.find((x) => x.id === st.selected);
  const partMark = st.step === 'shape' && selSeg && st.part ? (() => { const [a, b] = partEnds(selSeg, st.part); return <line {...line(a, b)} className="shell-part-on" data-testid="shell-part-on" />; })() : null;
  const tl = toScreen({ x: bx0 - 2, y: by1 + 2 }), br = toScreen({ x: bx1 + 2, y: by0 - 2 });
  return (
    <g className="shell-edit" data-testid="shell-edit" data-storey={s.name} data-step={st.step}>
      {/* The axes are the project's grid, which the plan draws already: snapped to, not drawn again. */}
      {below?.rings.map((r, i) => <polygon key={`g${i}`} points={ringPts(r.points, toScreen)} className="shell-ghost" data-testid="shell-ghost" />)}
      <path d={s.rings.map((r) => 'M' + ringPts(r.points, toScreen).replace(/ /g, ' L') + ' Z').join(' ')} className="shell-body" fillRule="evenodd" data-testid="shell-footprint" />
      {s.terraces.map((r, i) => <polygon key={`t${i}`} points={ringPts(r.points, toScreen)} className="shell-terrace-area" />)}
      {s.cantilevers.map((r, i) => <polygon key={`c${i}`} points={ringPts(r.points, toScreen)} className="shell-cantilever-area" />)}
      {roomsStep && <rect x={Math.min(tl.x, br.x)} y={Math.min(tl.y, br.y)} width={Math.abs(br.x - tl.x)} height={Math.abs(br.y - tl.y)} className="shell-knife-pad"
        data-overlay-hit data-testid="shell-knife-pad" pointerEvents="all" onPointerDown={(e) => drawKnife(e)} />}
      {cellFills}
      {cellLabels}
      {knifeLines}
      {ghostKnives}
      {s.segments.map((seg) => (
        <g key={seg.id}>
          <line {...line(seg.a, seg.b)} className={`shell-side-line${seg.id === st.selected ? ' on' : ''}`} />
          {st.step === 'shape' && <line {...line(seg.a, seg.b)} className="shell-side-hit" data-overlay-hit data-segment={seg.id} data-facing={seg.facing ?? ''} pointerEvents="all"
            onPointerDown={(e) => press(e, seg)} />}
        </g>
      ))}
      {roleLines}
      {splitMarks}
      {partMark}
      {preview}
      {kpreview}
      {dim}
      <RoleMenu />
      <NamePicker />
      {sel?.dir === 'd' && roomsStep && sel.pa && sel.pb && [sel.pa, sel.pb].map((q, i) => { const c = toScreen({ x: q[0], y: q[1] }); return <circle key={`g${i}`} cx={c.x} cy={c.y} r={4} className="shell-grip" data-diagonal-grip={i ? 'b' : 'a'} pointerEvents="none" />; })}
    </g>
  );
}

