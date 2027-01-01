/**
 * Lapin's side of the engine session: the IFC entities, their relationships
 * and the meshes as the Lapin engine last sent them, kept in step by its
 * diffs. An entity travels as a node whose type is its IFC class. Every edit
 * is an engine command (one undo step); nothing is modelled here.
 */

import { trackPending } from './pending';
import { setLibraryApp } from '../platform/libraryFile';
import { create } from 'zustand';
import { EngineClient, engineUrl, LONG_TIMEOUT_MS } from './client';
import { ENGINE_PART_FAILED, workerTransport, type PartState } from './workerTransport';
import { invitation, relayTransport, savedName, setPresenceSender, useShare, type Participant, type ShareStatus } from './share';
import { notify } from '../app/store';
import { NO_TYPE } from '../app/noType';
import { projectOpenedHooks } from './projectOpened';
import { syncProjectFonts } from './projectFonts';
import { withPartRefs } from './partRefs';
import { t } from '../i18n';
import type { Diff, DocState, NodeDto, RelationDto, RenderItem, SessionInfo, SharedMesh } from './protocol';
import { storeys } from './model';
import { problemOf, type EngineProblem } from './engineError';
import { forgetViews, useUi } from '../app/store';
import { DEFAULT_VIEW_SCALES, useStandards, type AreaStep, type AreaUnit, type Unit, type VolumeUnit } from './unitsStore';
import { begin, callLabel, commandLabel, haveCommandLabels, setCommandLabels, SlowCalls, stillRunning } from './running';
import { boundDocument } from './partDocument';

export interface SessionState {
  connected: boolean;
  info: SessionInfo | null;
  nodes: Map<string, NodeDto>;
  relations: Map<string, RelationDto>;
  render: Map<string, RenderItem>;
  /** The shared meshes the render's instances use, by id. */
  meshes: Map<string, SharedMesh>;
  doc: DocState | null;
  version: number;
  error: string | null;
  /**
   * The error contract of the refusal `error` says (audit P16b: its code, user message, focus ids), when the engine gave one;
   * read only while its `error` is the one shown (the 31 places that set `error` themselves leave it as it was).
   */
  errorInfo: EngineProblem | null;
  /**
   * How many edits the engine refused so far (`failed`): a refusal said in the same words as the one before it is a new one all the
   * same, for the banner's time and for a cell that must put its value back.
   */
  refusals: number;
  /** Why the engine is unreachable, once that has lasted (null while it is fine). */
  engineProblem: string | null;
}

export const useSession = create<SessionState>(() => ({
  connected: false, info: null, nodes: new Map(), relations: new Map(), render: new Map(), meshes: new Map(), doc: null, version: -1, error: null, errorInfo: null, refusals: 0, engineProblem: null,
}));

/** The web build runs the engine in a worker (VITE_ENGINE=worker); the desktop app and pnpm dev reach the local engine over its WebSocket. */
export const engineInBrowser = import.meta.env.VITE_ENGINE === 'worker';

/** A guest (docs/plan-multiplayer.md) talks to the host's engine through the relay; otherwise this computer's own engine. */
const guestOf = invitation();
/** A lazy part of the browser's engine on its way, or not come (docs/plan-browser-engine.md, Lazy parts). */
const onPart = (name: string, state: PartState) => {
  if (state === 'loading') notify('Loading a part of Lapin used for the first time…');
  else if (state === 'failed') notify(ENGINE_PART_FAILED);
  else {
    // The parts fetched so far, on the page for the web build's check (scripts/check-web.mjs).
    const root = document.documentElement;
    root.dataset.lapinParts = [...(root.dataset.lapinParts ? root.dataset.lapinParts.split(' ') : []), name].join(' ');
    if (useUi.getState().notice === 'Loading a part of Lapin used for the first time…') notify(null);
  }
};
export const engine = new EngineClient(guestOf ? relayTransport(guestOf, savedName) : engineInBrowser ? workerTransport(undefined, onPart) : engineUrl);

/** Fold an engine diff into the session (a reset replaces everything). A diff older than what is shown is skipped. */
export function applyDiff(d: Diff): void {
  const s = useSession.getState();
  if (!d.reset && d.version <= s.version) return;
  const nodes = d.reset ? new Map<string, NodeDto>() : new Map(s.nodes);
  const relations = d.reset ? new Map<string, RelationDto>() : new Map(s.relations);
  const render = d.reset ? new Map<string, RenderItem>() : new Map(s.render);
  for (const id of d.removedNodes) nodes.delete(id);
  for (const n of d.nodes) nodes.set(n.id, n);
  for (const id of d.removedRelations) relations.delete(id);
  for (const r of d.relations) relations.set(r.id, r);
  let meshes = s.meshes;
  if (d.reset || d.meshes?.length || d.meshesRemoved?.length) {
    meshes = d.reset ? new Map() : new Map(s.meshes);
    for (const id of d.meshesRemoved ?? []) meshes.delete(id);
    for (const m of d.meshes ?? []) meshes.set(m.id, m);
  }
  for (const id of d.renderRemoved) render.delete(id);
  // A part sent as another's render placed (decision 3472) reads as one with arrays of its own, its mesh from this diff or one before.
  for (const r of d.render) render.set(r.nodeId, withPartRefs(r, meshes));
  useSession.setState({ nodes, relations, render, meshes, doc: d.state, version: d.version });
  // The standards live on the project node: asked again only when the diff brings it (or everything), not on every drag step.
  if (d.reset || d.nodes.some((n) => n.type === 'IfcProject')) void refreshStandards();
  // The fonts the project keeps (decision 1860), drawn on screen from their files.
  void syncProjectFonts(d, nodes, (id) => query<{ data?: string | null }>('fonts.data', { id }));
  // A selection the edit took away goes too.
  const { selection: sel, selected } = useUi.getState();
  // A grid axis is selected as grid#tag: it stays while its grid does.
  const alive = (id: string) => nodes.has(id) || (id.includes('#') && nodes.has(id.slice(0, id.indexOf('#'))));
  if (sel && !alive(sel)) useUi.setState({ selection: null });
  if (selected.some((id) => !alive(id))) useUi.setState({ selected: selected.filter(alive) });
  const storey = useUi.getState().storeyId;
  if (storey && !nodes.has(storey)) useUi.setState({ storeyId: null });
  // A type that went is no longer what the tools build with (nor a roof the configurator is open on, nor a view an inset was to go on).
  const ui = useUi.getState();
  for (const k of REMEMBERED_IDS)
    if (ui[k] && ui[k] !== NO_TYPE && !nodes.has(ui[k]!)) useUi.setState({ [k]: null });
  if (ui.insetAt && !nodes.has(ui.insetAt.viewId)) useUi.setState({ insetAt: null });
  // A view that went leaves no tab and no pane behind (an undone section, a deleted drawing or plan view).
  if (!d.reset && d.removedNodes.length) forgetViews(new Set(d.removedNodes));
}

/** The ids the interface keeps for the tools (the types they build with, the roof being configured): cleared when their node goes. */
export const REMEMBERED_IDS = ['wallTypeId', 'slabTypeId', 'doorTypeId', 'windowTypeId', 'stairTypeId', 'rampTypeId', 'ceilingTypeId', 'skirtingTypeId', 'roomFinishTypeId', 'curtainTypeId', 'curtainSystemTypeId', 'memberTypeId', 'joistTypeId', 'roofId'] as const;

/** Run an engine command; its diff arrives as an event. Errors land in the session. */
/**
 * What a module sends in place of a command (an array's source edited in its edit mode becomes array.editSource, decision 1183):
 * the first that answers decides; null leaves the command as it is.
 */
export const executeRewriters = new Set<(command: string, args: Record<string, unknown>) => { command: string; args: Record<string, unknown> } | null>();

/**
 * Asked before an edit is sent (forum topic 404: a level move reviewed in 3D first, viewport/impactReview.ts): null lets it through
 * at once; a promise holds it until it says whether to send it (false drops it, and `execute` answers null). A recorder's steps are not held.
 */
export const executeReviewers = new Set<(command: string, args: Record<string, unknown>) => Promise<boolean> | null>();

export async function execute(command: string, args: Record<string, unknown> = {}): Promise<unknown> {
  for (const f of executeRewriters) { const to = f(command, args); if (to) { ({ command, args } = to); break; } }
  if (recording) { recording.push({ command, args }); return null; }
  for (const r of executeReviewers) { const held = r(command, args); if (held && !(await held)) return null; }
  // The same edit asked again while the first still runs (app report #187): said so, not queued behind it a second time.
  const end = begin(command, args);
  if (!end) { notify(stillRunning(commandLabel(command))); return null; }
  void loadCommandLabels();
  const landed = trackPending();
  try {
    const result = await engine.call('doc.execute', { command, args });
    editSeq++;
    useSession.setState({ error: null });
    reportDropped(result);
    return result;
  } catch (e) {
    failed(e);
    return null;
  } finally {
    landed();
    end();
  }
}

/**
 * Adjust last operation (docs/plan-adjust-last.md, decision 4801): the last step done again by the engine with `args` (the values
 * its state's `adjust` offers) in its place, one undo step still. A refusal is said as an edit's is; answers the command's result,
 * or undefined when refused.
 */
export async function amendLast(args: Record<string, unknown>): Promise<unknown> {
  const landed = trackPending();
  try {
    const result = await engine.call('doc.amendLast', { args });
    editSeq++;
    useSession.setState({ error: null });
    return result ?? null;
  } catch (e) {
    failed(e);
    return undefined;
  } finally {
    landed();
  }
}

/** A refused edit, undo or redo said in the session: its text as `error`, its contract (when it has one) as `errorInfo`. */
export function failed(e: unknown): void {
  useSession.setState((s) => ({ error: e instanceof Error ? e.message : String(e), errorInfo: problemOf(e), refusals: s.refusals + 1 }));
}

/**
 * A counter of the edits this window made, undone or redone (never reset): a running tool notes it after its own edit, and an
 * Undo that comes while it still reads the same was of that edit alone (a chain's reference point goes back, viewport/chainTrail.ts).
 */
let editSeq = 0;
export const editSequence = (): number => editSeq;
const undoneListeners = new Set<(seqBefore: number) => void>();
/** Told after each Undo that went through, with the edit counter as it was just before it. Returns the way to stop listening. */
export function onUndone(fn: (seqBefore: number) => void): () => void { undoneListeners.add(fn); return () => { undoneListeners.delete(fn); }; }

/** The commands' readable names, fetched once, the first time an edit is sent (a slow one is then said by name). */
let labelsAsked = false;
async function loadCommandLabels(): Promise<void> {
  if (labelsAsked || haveCommandLabels()) return;
  labelsAsked = true;
  try { setCommandLabels((await engine.call<{ commands?: { name: string; label?: string }[] }>('session.catalogue'))?.commands); } catch { labelsAsked = false; }
}

/** A command that took sketch constraints off shapes it replaced says which and why (`dropped`): shown, never silent. */
function reportDropped(result: unknown): void {
  const dropped = (result as { dropped?: { kind?: string; reason?: string }[] } | null)?.dropped;
  if (!Array.isArray(dropped) || !dropped.length) return;
  const reason = dropped[0].reason ?? 'its shape changed';
  notify(dropped.length === 1 ? `Constraint dropped: ${reason}` : `${dropped.length} constraints dropped: ${reason}`);
}

let recording: { command: string; args: Record<string, unknown> }[] | null = null;

/**
 * The commands `run` would send, kept instead of sent (each answers null), so they go together as one edit.batch: one undo
 * step (Match properties gives a type the way its module does, decision 490). Only the commands `run` sends before it awaits.
 */
export function stepsOf(run: () => unknown): { command: string; args: Record<string, unknown> }[] {
  const was = recording;
  const steps: { command: string; args: Record<string, unknown> }[] = [];
  recording = steps;
  try { void Promise.resolve(run()).catch(() => undefined); } finally { recording = was; }
  return steps;
}

/**
 * A command tried before it is made (forum topic 421, decision 1792): what it would change, the model left as it is (the engine
 * runs it on a copy). Null when the engine cannot answer; `{problem}` when the command refuses.
 */
export async function previewCommand<T = unknown>(command: string, args: Record<string, unknown> = {}): Promise<T | null> {
  for (const f of executeRewriters) { const to = f(command, args); if (to) { ({ command, args } = to); break; } }
  try { return await engine.call<T>('doc.preview', { command, args }); } catch { return null; }
}

/**
 * A command tried on the engine's copy with what it would do to what the model builds (forum topic 404, Session.PreviewImpact):
 * `{changed, removed, impact: {elements, counts, considered}}`, `{problem}` when the command refuses, null when the engine cannot answer.
 */
export async function previewImpact<T = unknown>(command: string, args: Record<string, unknown> = {}): Promise<T | null> {
  try { return await engine.call<T>('doc.preview', { command, args, impact: true }); } catch { return null; }
}

/** Ask the engine a question (no edit): null when it cannot answer. */
export async function query<T = unknown>(name: string, args: Record<string, unknown> = {}): Promise<T | null> {
  try { return await engine.call<T>('doc.query', { name, args }); } catch { return null; }
}

/**
 * Undo or redo one step, or `count` of them in one go (the Undo and Redo lists, forum topic 555, decision 3872):
 * a failure is said the way an edit's is (the session's `error`), never swallowed.
 */
async function step(method: 'doc.undo' | 'doc.redo', count = 1): Promise<unknown> {
  try {
    const before = editSeq;
    const result = await engine.call(method, count > 1 ? { count } : {});
    editSeq++;
    useSession.setState({ error: null });
    if (method === 'doc.undo') for (const f of [...undoneListeners]) f(before);
    return result;
  } catch (e) {
    failed(e);
    return undefined;
  }
}
export const undo = () => step('doc.undo');
export const redo = () => step('doc.redo');

/** Run an undo and say whether the engine took it (a refused undo answers undefined and leaves the version as it was). */
export async function undoWorked(run: () => Promise<unknown> = undo): Promise<boolean> {
  const before = useSession.getState().version;
  const r = await run();
  return r !== undefined && useSession.getState().version !== before;
}
/** `count` steps undone (or done again) in one call: the Undo and Redo lists' pick. */
export const undoSteps = (count: number) => step('doc.undo', count);
export const redoSteps = (count: number) => step('doc.redo', count);

/**
 * How long a refused edit's banner stays over the view when nothing else clears it (the film findings of 06.12.2026: a
 * refusal stayed on screen through later work). The next edit that goes through, an undo or redo, a click on the banner,
 * or another selection clears it sooner. A failure that must stay until closed is a sticky notice (app/store.ts), not this.
 */
export const ERROR_SHOWN_MS = 12_000;
let errorTimer: ReturnType<typeof setTimeout> | null = null;
useSession.subscribe((s, was) => {
  if (s.error === was.error && s.refusals === was.refusals) return;
  if (errorTimer) { clearTimeout(errorTimer); errorTimer = null; }
  const shown = s.error;
  if (shown) errorTimer = setTimeout(() => { errorTimer = null; if (useSession.getState().error === shown) useSession.setState({ error: null }); }, ERROR_SHOWN_MS);
});
useUi.subscribe((s, was) => {
  if (s.selection !== was.selection && useSession.getState().error) useSession.setState({ error: null });
});

/** The storey the plan shows and new elements go on: the chosen one, else the lowest. */
export function activeStorey(s: SessionState = useSession.getState()): NodeDto | null {
  const chosen = useUi.getState().storeyId;
  // None chosen: the ground floor (the lowest at or above ±0.00), not the foundations below it.
  const all = storeys(s);
  return (chosen ? s.nodes.get(chosen) : undefined) ?? all.find((n) => Number(n.props.elevation ?? 0) >= -1e-6) ?? all[0] ?? null;
}

/** The storey to build on: the active one, or a new one when the project has none yet. */
export async function ensureStorey(): Promise<string | null> {
  const existing = activeStorey();
  if (existing) return existing.id;
  const result = await execute('storey.create', {}) as { id?: string } | null;
  return activeStorey()?.id ?? result?.id ?? null;
}

/** How long the engine may be unreachable before the window says so. */
/** Said when the desktop shell gives up on the engine; the shell's own message (with the log file's path) follows. */
const ENGINE_FAILED = 'The engine could not start. The usual cause is an antivirus or a firewall blocking lapin-host.exe (allow it, then reopen Lapin). What happened:';
const LOST_NOTICE_MS = 10_000;
const LOST_NOTICE = 'The engine stopped; restarting…';
/** Said when the transport does not retry (the engine in a worker): nothing is restarting. */
const STOPPED_NOTICE = 'The engine stopped: reload the page to start it again.';

/** While the engine is being started again on purpose (`restartEngine`): its connection is down, and nothing is said of it. */
let restarting = false;

/**
 * Stops a long call the engine in a worker cannot be reached in (an SDNF import, report #148, decision 1361): the engine is
 * started again and the project brought back from its recovery journal, as it was before the call; the call fails with
 * `reason`. Rejects when the work could not be brought back (Recover on the start screen still has it).
 */
export async function restartEngine(reason: string): Promise<void> {
  restarting = true;
  try { await engine.restart(reason); } finally { restarting = false; }
}

/**
 * Whether a diff the engine pushed brings another saved project than the one shown: a reset with a path, after a project with
 * another (or none). The interface's own Open does so too; `project.open` called by something else (the MCP bridge, a Python
 * program, a script's engine call) does only this, and the start screen must not stay over it (the film findings of 06.12.2026).
 */
export function opensAnotherProject(was: DocState | null, d: Diff): boolean {
  return d.reset && was != null && !!d.state?.path && d.state.path !== was.path;
}
function applyPushed(d: Diff): void {
  const was = useSession.getState().doc;
  applyDiff(d);
  if (opensAnotherProject(was, d)) for (const f of projectOpenedHooks) f();
}

/** Connect to the engine and keep the session in step with it. */
export async function connect(): Promise<void> {
  engine.onDiff(applyPushed);
  engine.onEvent('presence', (d) => useShare.setState({ participants: (d as { participants: Participant[] }).participants }));
  engine.onEvent('share', (d) => useShare.setState({ status: d as ShareStatus }));
  engine.onEvent('ended', (d) => useShare.setState({ ended: String(d) }));
  setPresenceSender((p) => engine.notify('presence.update', p as Record<string, unknown>));
  // An edit is waited for while the engine is connected (it finishes it whatever the window does): past the usual wait, said so.
  // It names the edit (app report #187). Slow edits can overlap: the newest still running is named, and the notice goes
  // only when the last of them has landed (and only if it is still the one shown).
  const slowCalls = new SlowCalls();
  let shown: string | null = null;
  engine.onSlow((method, slow, params) => {
    const text = slowCalls.change(callLabel(method, params), slow);
    if (text) notify(shown = text);
    else if (shown && useUi.getState().notice === shown) { shown = null; notify(null); }
  });
  let lost: ReturnType<typeof setTimeout> | undefined;
  engine.onStatus((connected) => {
    useSession.setState({ connected });
    clearTimeout(lost);
    if (connected) {
      useSession.setState({ engineProblem: null });
      // The main window says who works here: it is the host among a shared session's participants.
      // A Parts editor window (bound to a part document) is not a participant: the main window is.
      if (!guestOf && useUi.getState().windowRole === 'main' && !boundDocument()) engine.notify('presence.hello', { name: savedName() });
      void resync();
    } else {
      lost = setTimeout(() => { if (!restarting && !useSession.getState().engineProblem) useSession.setState({ engineProblem: engine.retries ? LOST_NOTICE : STOPPED_NOTICE }); }, LOST_NOTICE_MS);
    }
  });
  void watchDesktopEngine();
  try {
    await engine.start();
  } catch (e) {
    // A start that cannot be retried (the engine in a worker) fails for good: the real reason is shown, not "restarting…".
    clearTimeout(lost);
    useSession.setState({ engineProblem: e instanceof Error ? e.message : String(e) });
  }
}

/** In the desktop app the shell restarts a stopped engine and says how it went. */
async function watchDesktopEngine(): Promise<void> {
  if (!(window as unknown as { __TAURI_INTERNALS__?: unknown }).__TAURI_INTERNALS__) return;
  const { listen } = await import('@tauri-apps/api/event');
  await listen('engine-restarted', () => notify('The engine stopped and was restarted.'));
  await listen<string>('engine-failed', (e) => useSession.setState({ engineProblem: e.payload ? `${t(ENGINE_FAILED)} ${e.payload}` : t('The engine could not be restarted: quit and reopen Lapin.') }));
}

/**
 * After (re)connecting: the engine's description and the whole model. A
 * connection that drops meanwhile is left to the next status change; any
 * other failure is said, and tried again shortly, so the screen never keeps
 * a previous engine's model for good.
 */
async function resync(attempt = 0): Promise<void> {
  try {
    // The Parts editor window's connection bound to its part document first (docs/plan-parts-editor-window.md §2.1): every call
    // after it, and every diff it gets, is the part's. A document gone (the engine restarted) is said, and the window shows nothing of the project.
    const document = boundDocument();
    if (document) {
      try { await engine.call('session.bind', { document }); }
      catch (e) { useSession.setState({ engineProblem: e instanceof Error ? e.message : String(e) }); return; }
    }
    // Both asked at once (decision 5325): asked one after the other, a project opened while the description (0.6 MB) was on its way
    // reached the engine's queue before the snapshot, and the whole model came twice, as the open's diff and as the snapshot
    // (98 MB instead of 49 MB for the scale guard's tower). Asked together, the snapshot is the model as it was when connecting.
    const [info, snapshot] = await Promise.all([
      engine.call<SessionInfo>('session.info'),
      engine.call<Diff>('doc.snapshot', {}, { timeoutMs: LONG_TIMEOUT_MS }),
    ]);
    useSession.setState({ info });
    setLibraryApp(info.engineVersion ?? null);
    applyDiff(snapshot);
  } catch (e) {
    if (!useSession.getState().connected) return;
    if (attempt >= 5) { notify(`The engine's model could not be read: ${e instanceof Error ? e.message : String(e)}`); return; }
    setTimeout(() => void resync(attempt + 1), 500 * (attempt + 1));
  }
}

/** The project's units and line caps (its drafting standards), for the panels and the live input. */
let standardsPending = false;
/** A refresh asked for while one was on its way: asked again when it lands, so a units change is never missed. */
let standardsAgain = false;
async function refreshStandards(): Promise<void> {
  if (standardsPending) { standardsAgain = true; return; }
  standardsPending = true;
  try {
    do {
      standardsAgain = false;
      const b = await query<{ units?: Unit; lineCap?: 'round' | 'square'; areaRounding?: AreaStep; scaleChoices?: number[]; areaUnit?: AreaUnit; volumeUnit?: VolumeUnit; slopeInput?: string }>('standards.get');
      if (b) useStandards.setState({ units: b.units ?? 'mm', lineCap: b.lineCap ?? 'round', areaRounding: b.areaRounding ?? null, scales: b.scaleChoices?.length ? b.scaleChoices : DEFAULT_VIEW_SCALES, areaUnit: b.areaUnit ?? null, volumeUnit: b.volumeUnit ?? null, slopeInput: b.slopeInput === 'percent' ? 'percent' : 'deg' });
    } while (standardsAgain);
  } catch { /* no project open */ } finally { standardsPending = false; }
}
