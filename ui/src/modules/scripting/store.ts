/**
 * The Script Notebook view's state and its calls to the engine's host
 * (docs/plan-python-scripting.md, decision 489; docs/plan-python-notebook.md):
 * manages notebook cells (`# %%` percent format in `.py` files), per-cell & Run-All
 * execution on the persistent lapinbim kernel, the global Terminal (Console REPL +
 * Recorder with Insert as cell), Ollama AI prompt cell generation, and deterministic
 * / AI-assisted Code Cell → Visual Graph conversion.
 */

import { create } from 'zustand';
import { createMessageLog } from '../../platform/messages';
import { runMessages } from './messages';
import { activeStorey, engine, engineInBrowser, execute, query, useSession } from '../../engine/session';
import { usePrefs } from '../../app/prefs';
import { focusPane, notify, useUi } from '../../app/store';
import { foldOutput, missingText, own, remember as rememberLine, stepName, type Catalogue, type ConsoleLine, type History, type ScriptEvent } from './logic';
import { prefsStart } from '../core/firmFolders';
import { Recording, type RecordedCall } from './recorder';
import { asksTrust, EMPTY_TRUST, remember, sha256, type ScriptSource, type TrustState } from './trust';
import {
  applyAnswer,
  combineCodeCells,
  createCell,
  insertCellAt,
  isRunnable,
  moveCell,
  ownedAnswerIds,
  parseNotebook,
  removeCell,
  renameCellId,
  runCode,
  serializeNotebook,
  splitAnswer,
  type CellKind,
  type NotebookCell,
} from './notebook';
import { generateCellCode, probeOllama } from './ai';
import type { KernelVar } from './contextPack';
import { codeCells, defaultResultId, insertResultCells, resultsFromNodes, withResultSummaries, type ResultState } from './results';
import { convertCellToGraphWithAi, pythonToGraph, type UnsupportedLine } from './toGraph';
import { defaultCodeModel, saveSettings, useAssistantSettings, type OllamaStatus } from '../../assistant/ollama';
import type { GraphJson } from '../graphs/graph';
import { openGraph, openPanel as openGraphsPanel, projectGraphs } from '../graphs/store';
import { openDocuments } from '../core/documents/documents';
import { t, useLang } from '../../i18n';
import { noteCells, remadeMessage } from './note';
import { calcInputsAbove, calcPython, kernelNumbers, type CalcInputs, type CalcResult } from './calc';
import { layoutPython, type LayoutAdjust, type LayoutRead } from './layout';
import { briefVerdictLine, layoutVerdictLine } from './layoutPrompt';

export const VIEW_KIND = 'scripting';

export interface ScriptStatus { enabled: boolean; ok: boolean; python?: string | null; version?: string | null; message?: string | null; alive?: boolean; running?: boolean; scripts?: string | null }
/** One of Mine: its name, and (stage 4) its first lines, where its plug-in header is, and the hash of its code. */
export interface ScriptFile { name: string; modified: string; bytes: number; head?: string; sha256?: string }
/** A project's script (a LapinScript entity) as the panel lists it. */
export interface ProjectScript { id: string; name: string; code: string; sha256: string }

export const SCRIPT_CLASS = 'LapinScript';

export interface GraphWarning {
  cellId: string;
  unsupported: UnsupportedLine[];
  graph: GraphJson;
}

export interface ScriptingState {
  open: boolean;
  lines: ConsoleLine[];
  /** The run going on (its id), its name, and the notebook cell it belongs to (null for console / Run All). */
  running: number | null;
  runningName: string | null;
  runningCellId: string | null;
  status: ScriptStatus | null;
  files: ScriptFile[];
  /** The script in the editor: its file in Mine (null: not one of Mine), or the project's script it is (its id), its code, the code as last saved or read. */
  file: string | null;
  projectId: string | null;
  code: string;
  saved: string;
  modified: string | null;
  /** Notebook cells parsed from `code` (kept in sync on every edit). */
  cells: NotebookCell[];
  activeCellId: string | null;
  /** Monotonic counter for cell execution badges `[1]`, `[2]`, … (reset on Restart). */
  execSeq: number;
  /** The line of the last error in the editor's script, to show. */
  errorLine: number | null;
  history: History;
  /** Terminal height inside the notebook view. */
  height: number;
  terminalOpen: boolean;
  libraryOpen: boolean;
  catalogue: Catalogue | null;
  /** The console's tab: the console itself, or the recorder. */
  tab: 'console' | 'recorder';
  recording: boolean;
  recorded: string[];
  recordSelection: boolean;
  trust: TrustState;
  asking: { code: string; sha: string; name: string; label?: string; cellId?: string | null; echo?: boolean; outputs?: CellOutputs } | null;
  /** Ollama status and AI prompt cell generation state. */
  ollama: OllamaStatus | null;
  aiBusyCellId: string | null;
  aiStatus: string | null;
  /** Pending partial conversion warning when a cell has lines not natively convertible to a graph. */
  graphWarning: GraphWarning | null;
  /** A cell's run waiting for the user's answer: elements its last run made were changed by hand since (decision 3502). */
  conflict: CellConflict | null;
  /** The notebook's results as the engine judges them now (decision 3503): stale or not, and why, by result id. */
  resultStates: Record<string, ResultState>;
  /** The Note view (decision 3513): the notebook as a reviewer reads it, code folded, prompts hidden. */
  noteView: boolean;
}

/** What a cell's run replaces in the engine (decision 3502): one cell with its mode, or a Run all's cells. */
export interface CellOutputs { cell?: string; mode?: 'replace' | 'append'; result?: string; cells?: { id: string; code: string; mode: 'replace' | 'append'; result?: string }[] }
/** An element a cell made that someone changed since, as the engine lists it. */
export interface EditedOutput { id: string; class: string; name: string; cell: string }
export interface CellConflict { items: EditedOutput[]; code: string; name: string; source?: string; cellId: string | null; echo: boolean; outputs: CellOutputs }

export const NEW_SCRIPT = `# %% [markdown]
# ## Lapin Python Notebook
# Run a cell with **Shift+Enter** (one undo step). \`lapin\` is pre-bound to \`lapinbim\`.

# %%
storey = next(s.id for s in lapin.model.storeys if s.elevation == 0)
corners = [(0, 0), (8, 0), (8, 6), (0, 6)]
for (x1, y1), (x2, y2) in zip(corners, corners[1:] + corners[:1]):
    lapin.architecture.add_wall(storey_id=storey, x1=x1, y1=y1, x2=x2, y2=y2, height=2.8)
len(lapin.model.walls)
`;

const HEIGHT_KEY = 'lapin.scriptPanel.terminalHeight';
const readHeight = () => { try { return Math.max(120, Math.min(600, Number(localStorage.getItem(HEIGHT_KEY)) || 200)); } catch { return 200; } };

const initialCells = parseNotebook(NEW_SCRIPT);

export const useScripting = create<ScriptingState>(() => ({
  open: false,
  lines: [],
  running: null,
  runningName: null,
  runningCellId: null,
  status: null,
  files: [],
  file: null,
  projectId: null,
  code: NEW_SCRIPT,
  saved: NEW_SCRIPT,
  modified: null,
  cells: initialCells,
  activeCellId: initialCells[initialCells.length - 1]?.id ?? null,
  execSeq: 0,
  errorLine: null,
  history: { items: [], at: null },
  height: readHeight(),
  terminalOpen: true,
  libraryOpen: true,
  catalogue: null,
  tab: 'console',
  recording: false,
  recorded: [],
  recordSelection: true,
  trust: EMPTY_TRUST,
  asking: null,
  ollama: null,
  aiBusyCellId: null,
  aiStatus: null,
  graphWarning: null,
  conflict: null,
  resultStates: {},
  noteView: false,
}));

/** The panel's messages console (decision 538): kept while the panel is closed, so a tool that failed is there when it opens. */
export const scriptLog = createMessageLog('script');

const set = useScripting.setState;
const get = useScripting.getState;

const say = (kind: ConsoleLine['kind'], text: string) => {
  set({ lines: [...get().lines, own(kind, text)] });
  if (kind === 'err') scriptLog.add({ kind: 'error', source: 'Python', text });
};
const message = (e: unknown) => (e instanceof Error ? e.message : String(e));

export function setHeight(h: number): void {
  const height = Math.max(120, Math.min(Math.round(window.innerHeight * 0.7), Math.round(h)));
  set({ height });
  try { localStorage.setItem(HEIGHT_KEY, String(height)); } catch { /* kept for this session */ }
}

/** Map of runId → cellId so kernel events route into the right cell's output list too. */
const runCellMap = new Map<number, string>();
let pendingCellId: string | null = null;

/** The kernel's events into the console & active cell outputs; started once. */
let listening = false;
export function listen(): void {
  if (listening || engineInBrowser) return;
  listening = true;
  const runs = new Map<number, string | null>();
  engine.onEvent('script.output', (d) => {
    const e = d as ScriptEvent;
    const s = get();
    if (typeof e.id === 'number' && e.type === 'start') {
      runs.set(e.id, e.console ? null : e.name ?? 'Script');
      if (pendingCellId && !e.console) {
        runCellMap.set(e.id, pendingCellId);
        pendingCellId = null;
      }
    }
    // A cell run again (decision 3502): values someone changed since the cell's last run were kept, not put back.
    const kept = (e as { type?: string; kept?: unknown[] }).type === 'outputs' ? (e as { kept?: unknown[] }).kept ?? [] : [];
    if (kept.length) say('info', 'Values the cell changed that were changed again since were kept as they are.');
    // What the cells wrote with lapin.out (decision 3503): a result cell under each cell whose result the notebook has none for.
    // A calculation cell run in Python (decision 3506): what its lines gave, and the values it read, shown under it.
    if ((e as { type?: string }).type === 'calc') {
      const c = e as unknown as { cell?: string; result?: CalcResult; inputs?: CalcInputs };
      if (c.cell && c.result) setCalc(c.cell, c.result, c.inputs ?? {});
      return;
    }
    if ((e as { type?: string }).type === 'results') {
      const madeBy = (e as { cells?: Record<string, string> }).cells ?? {};
      const withResults = insertResultCells(s.cells, madeBy);
      if (withResults.length !== s.cells.length) syncCells(withResults);
      window.setTimeout(() => void refreshResults(), 300);
      return;
    }
    const row = runMessages(e, typeof e.id === 'number' ? runs.get(e.id) ?? (e.type === 'done' && !e.console ? e.name ?? 'Script' : null) : null);
    if (row.length) scriptLog.add(...row);
    const cellId = typeof e.id === 'number' ? runCellMap.get(e.id) ?? s.runningCellId : s.runningCellId;

    const patch: Partial<ScriptingState> = { lines: foldOutput(s.lines, e) };

    if (cellId && (e.type === 'out' || e.type === 'err' || e.type === 'done')) {
      const cells = s.cells.map((c) => {
        if (c.id !== cellId) return c;
        const outputs = [...(c.outputs ?? [])];
        if (e.type === 'out' && e.text) {
          const last = outputs[outputs.length - 1];
          if (last && last.kind === 'out' && !last.text.endsWith('\n')) {
            outputs[outputs.length - 1] = { ...last, text: last.text + e.text };
          } else outputs.push({ kind: 'out', text: e.text });
          return { ...c, outputs };
        }
        if (e.type === 'err' && e.text) {
          outputs.push({ kind: 'err', text: e.text });
          return { ...c, outputs };
        }
        if (e.type === 'done') {
          if (e.ok) {
            return { ...c, outputs, errorLine: null, lastError: null, stale: false };
          }
          const errText = e.traceback?.trim() || e.error || 'The cell failed.';
          outputs.push({ kind: 'err', text: errText });
          // A module the Python lacks: said under the cell too, with the way to Preferences → Python.
          if (e.missing?.module) outputs.push({ kind: 'err', text: missingText(e.missing), action: 'python-prefs', own: true }, ...(e.missing.hint ? [{ kind: 'out' as const, text: e.missing.hint }] : []));
          return { ...c, outputs, errorLine: e.line ?? null, lastError: errText };
        }
        return c;
      });
      patch.cells = cells;
    }

    if (e.type === 'start') {
      patch.running = e.id ?? null;
      patch.runningName = e.name ?? null;
      // A run means Python is started: a calculation cell's Run then goes into it (its names readable by the cells below).
      if (s.status && !s.status.alive) patch.status = { ...s.status, alive: true };
    }
    if (e.type === 'done' && typeof e.id === 'number') {
      runs.delete(e.id);
      runCellMap.delete(e.id);
    }
    if (e.type === 'done' && (s.running === e.id || s.running === null)) {
      patch.running = null;
      patch.runningName = null;
      patch.runningCellId = null;
      if (!e.console) patch.errorLine = e.ok ? null : e.line ?? null;
    }
    if (e.type === 'exit') {
      if (s.status?.alive) patch.status = { ...s.status, alive: false };
      patch.running = null;
      patch.runningName = null;
      patch.runningCellId = null;
      runCellMap.clear();
      pendingCellId = null;
    }
    set(patch);
    // A run over: the layout cells read again, since the values they name (the calc cells' and Python's) are known only now; a
    // Run all's own read comes while the kernel is still busy (docs/plan-space-layout.md, stage 6).
    if (e.type === 'done' && !e.console && get().running == null && get().cells.some((c) => c.kind === 'layout' && c.source.trim())) void readAllLayouts();
  });
}

/** Open the Scripting Notebook view beside the current view (split on web/desktop, detachable into its own Tauri window). */
export async function openPanel(): Promise<void> {
  set({ open: true });
  const ui = useUi.getState();
  const at = ui.panes.findIndex((p) => p.view === VIEW_KIND);
  if (at >= 0) {
    focusPane(at);
  } else if (ui.panes.length < 2) {
    const first = ui.panes[0]!;
    useUi.setState({ panes: [first, { ...first, view: VIEW_KIND }], split: 'row', pane: 1 });
    useUi.setState({ view: VIEW_KIND });
  } else {
    focusPane(1);
    useUi.setState({ view: VIEW_KIND });
  }
  if (engineInBrowser) return;
  listen();
  await Promise.all([refreshStatus(), refreshFiles(), readCatalogue(), refreshOllama()]);
}

export const closePanel = () => set({ open: false });

/**
 * Preferences → Python chose another Python: the host looks for it again, and a Python already started (idle) is
 * started again with the new one, so the next Run uses it; a run going on is left to end (its next Restart takes it).
 */
export async function pythonChanged(): Promise<void> {
  if (engineInBrowser) return;
  const python = usePrefs.getState().pythonPath;
  try {
    let status = await engine.call<ScriptStatus>('script.status', { python, refresh: true });
    if (status.alive && !status.running) {
      status = await engine.call<ScriptStatus>('script.restart', { python });
      say('info', 'Python restarted with the one chosen in Preferences.');
    }
    set({ status });
  } catch (e) { set({ status: { enabled: false, ok: false, message: message(e) } }); }
}

export async function refreshStatus(refresh = false): Promise<void> {
  try { set({ status: await engine.call<ScriptStatus>('script.status', { python: usePrefs.getState().pythonPath, refresh }) }); }
  catch (e) { set({ status: { enabled: false, ok: false, message: message(e) } }); }
}

export async function refreshOllama(): Promise<void> {
  if (engineInBrowser) return;
  try {
    const status = await probeOllama();
    set({ ollama: status });
    const s = useAssistantSettings.getState();
    if (status.running && !s.codeModel && status.models.length) {
      const picked = defaultCodeModel(status.models);
      if (picked) saveSettings({ codeModel: picked });
    }
  } catch {
    set({ ollama: { running: false, models: [], tools: null, error: 'Ollama is not running: start it with `ollama serve` or the Ollama app.' } });
  }
}

async function readCatalogue(): Promise<Catalogue | null> {
  const had = get().catalogue;
  if (had) return had;
  try { const c = await engine.call<Catalogue>('session.catalogue'); set({ catalogue: c }); return c; } catch { return null; }
}

// ------------------------------------------------------------ notebook cell actions

function syncCells(cells: NotebookCell[], activeCellId?: string | null): void {
  const code = serializeNotebook(cells);
  set({
    cells,
    code,
    ...(activeCellId !== undefined ? { activeCellId } : {}),
  });
}

export function setActiveCell(id: string | null): void {
  set({ activeCellId: id });
}

export function updateCell(id: string, source: string): void {
  const cells = get().cells.map((c) =>
    c.id === id ? { ...c, source, stale: c.execCount != null || c.calc || c.layout ? true : c.stale } : c,
  );
  syncCells(cells);
}

export function addCell(kind: CellKind, afterIndex?: number, source = ''): NotebookCell {
  const s = get();
  const cell = createCell(kind, source, s.cells.map((c) => c.id));
  const idx = afterIndex !== undefined ? afterIndex + 1 : s.cells.length;
  const cells = insertCellAt(s.cells, idx, cell);
  syncCells(cells, cell.id);
  return cell;
}

/** Toggle "Not in context": the cell is left out of what a prompt cell below sends to the model (`# %% nocontext`). */
export function toggleCellContext(id: string): void {
  syncCells(get().cells.map((c) => (c.id === id ? { ...c, noContext: c.noContext ? undefined : true, marked: true } : c)));
}

/** Give a cell another id (`[A-Za-z0-9_-]+`, unique). Returns what was wrong, or null when done. */
export function renameCell(id: string, to: string): 'invalid' | 'taken' | null {
  const r = renameCellId(get().cells, id, to.trim());
  if (r.error) return r.error;
  syncCells(r.cells, get().activeCellId === id ? to.trim() : undefined);
  return null;
}

export function deleteCell(id: string): void {
  const s = get();
  const idx = s.cells.findIndex((c) => c.id === id);
  const cells = removeCell(s.cells, id);
  const nextActive = s.activeCellId === id ? (cells[Math.min(idx, cells.length - 1)]?.id ?? null) : s.activeCellId;
  syncCells(cells, nextActive);
}

export function moveCellBy(index: number, delta: -1 | 1): void {
  const cells = moveCell(get().cells, index, delta);
  syncCells(cells);
}

export function clearCellOutputs(id?: string): void {
  const cells = get().cells.map((c) => (!id || c.id === id ? { ...c, outputs: [], errorLine: null, lastError: null } : c));
  set({ cells });
}

// ------------------------------------------------------------ execution

export function sourceOf(s: ScriptingState = get()): ScriptSource {
  if (s.projectId) return { kind: 'project', id: s.projectId, name: projectScript(s.projectId)?.name ?? 'Script' };
  if (s.file) return { kind: 'mine', name: s.file };
  return { kind: 'new' };
}

export function sourceKeyOf(source: ScriptSource): string | undefined {
  return source.kind === 'mine' ? `mine:${source.name}` : source.kind === 'project' ? `project:${source.name}` : undefined;
}

/** Run arbitrary code (console REPL or whole script). A project's script asks trust first. */
export async function run(code: string, console: boolean, opts?: { cellId?: string | null; echo?: boolean; label?: string; outputs?: CellOutputs }): Promise<void> {
  if (engineInBrowser || get().running != null || !code.trim()) return;
  const s = get();
  const name = opts?.label ?? stepName(s.projectId ? projectScript(s.projectId)?.name ?? null : s.file, console);
  if (!console) {
    const source = sourceOf(s);
    if (source.kind === 'project') {
      // Trust is keyed on the whole project script's SHA-256 (same as before).
      const sha = await sha256(s.code);
      if (asksTrust(source, sha, s.trust)) {
        const known = await engine.call<{ trusted: boolean }>('script.trusted', { sha256: sha }).then((r) => r.trusted, () => false);
        if (!known) { set({ asking: { code, sha, name: source.name, label: name, cellId: opts?.cellId ?? null, echo: opts?.echo, outputs: opts?.outputs } }); return; }
        set({ trust: remember(get().trust, sha, 'trust') });
      }
    }
  }
  await start(code, name, console, console ? undefined : sourceKeyOf(sourceOf(s)), opts?.cellId ?? null, opts?.echo ?? false, console ? undefined : opts?.outputs);
}

/** Run a single notebook code cell (with `echo: true` and its own execution count). */
export async function runCell(cellId: string): Promise<void> {
  const s = get();
  if (engineInBrowser || s.running != null) return;
  const idx = s.cells.findIndex((c) => c.id === cellId);
  const cell = s.cells[idx];
  if (!cell || !isRunnable(cell) || !cell.source.trim()) return;

  const nextSeq = s.execSeq + 1;
  const cells = s.cells.map((c) => (c.id === cellId ? { ...c, execCount: nextSeq, stale: false, outputs: [], errorLine: null, lastError: null } : c));
  set({ cells, execSeq: nextSeq, activeCellId: cellId, graphWarning: null });

  const base = stepName(s.projectId ? projectScript(s.projectId)?.name ?? null : s.file, false);
  // Run again, it replaces what its last run made (or adds to it: # %% append), one undo step (decision 3502).
  await run(cell.source, false, { cellId, echo: true, label: `${base} [#${idx + 1}]`, outputs: { cell: cell.id, mode: cell.runMode ?? 'replace', result: defaultResultId(s.cells, idx) } });
}

/** Run all code cells in the notebook as a single atomic undo step (calc cells in their place, in the kernel: decision 3506). */
export async function runAllCells(): Promise<void> {
  const s = get();
  if (s.running != null) return;
  // Without Python the calc cells are still computed, one after the other, by the engine.
  if (engineInBrowser || s.status?.ok === false) {
    await evaluateAllCalc();
    await readAllLayouts();
    if (engineInBrowser || !s.cells.some((c) => isRunnable(c) && c.source.trim())) return;
  }
  const combined = combineCodeCells(s.cells);
  if (!combined.trim()) return;
  let seq = s.execSeq;
  const cells = s.cells.map((c) =>
    isRunnable(c) && c.source.trim()
      ? { ...c, execCount: ++seq, stale: false, outputs: [], errorLine: null, lastError: null }
      : c.kind === 'calc' ? { ...c, outputs: [], errorLine: null, lastError: null } : c,
  );
  set({ cells, execSeq: seq, graphWarning: null });
  // Each cell run in turn in the one step, so the engine knows what each made and replaces it (decision 3502).
  const parts = s.cells.flatMap((c, i) => {
    const code = runCode(c);
    return code != null ? [{ id: c.id, code, mode: c.runMode ?? 'replace' as const, result: defaultResultId(s.cells, i) }] : [];
  });
  await run(combined, false, { echo: true, outputs: { cells: parts } });
  await readAllLayouts();
}

// ------------------------------------------------------------ calc cells (decision 3506)

/** What a calc cell's lines gave, and the values from Python it read: kept on the cell (never in the file). */
function setCalc(cellId: string, result: CalcResult, inputs: CalcInputs): void {
  set({ cells: get().cells.map((c) => (c.id === cellId ? { ...c, calc: result, calcInputs: inputs, stale: false } : c)) });
}

/**
 * Run a calc cell. With Python started and idle, in the kernel (`lapin.calc.run`): it reads the namespace's numbers and its
 * names go into it as floats in SI. Otherwise the engine alone computes it (`calc.evaluate`), reading the calc cells above.
 */
export async function runCalcCell(cellId: string): Promise<void> {
  const s = get();
  const idx = s.cells.findIndex((c) => c.id === cellId);
  const cell = s.cells[idx];
  if (!cell || cell.kind !== 'calc' || !cell.source.trim()) return;
  set({ activeCellId: cellId });
  if (!engineInBrowser && s.status?.alive && s.running == null) {
    set({ cells: s.cells.map((c) => (c.id === cellId ? { ...c, outputs: [], errorLine: null, lastError: null } : c)) });
    const base = stepName(s.projectId ? projectScript(s.projectId)?.name ?? null : s.file, false);
    await run(calcPython(cell), false, { cellId, label: `${base} [#${idx + 1}]` });
    return;
  }
  await evaluateCalc(cellId);
}

/** A calc cell computed by the engine alone: the values of the calc cells above it (and Python's numbers, when it is idle) as its inputs. */
export async function evaluateCalc(cellId: string): Promise<CalcResult | null> {
  const cells = get().cells;
  const idx = cells.findIndex((c) => c.id === cellId);
  const cell = cells[idx];
  if (!cell || cell.kind !== 'calc') return null;
  const python = kernelNumbers(await inspectKernel());
  const inputs: CalcInputs = { ...python, ...calcInputsAbove(cells, idx) };
  try {
    const r = await query<CalcResult>('calc.evaluate', { source: cell.source, inputs });
    if (r) setCalc(cellId, r, python);
    return r ?? null;
  } catch (e) { say('err', message(e)); return null; }
}

/** Every calc cell computed by the engine, top to bottom (each reading those above). */
export async function evaluateAllCalc(): Promise<void> {
  for (const c of get().cells) if (c.kind === 'calc' && c.source.trim()) await evaluateCalc(c.id);
}

// ------------------------------------------------------------ layout cells (docs/plan-space-layout.md, stage 1)

/**
 * A layout cell read by the engine (`architecture.readLayout`) and drawn: the values of the calc cells above (and Python's
 * numbers, when it is idle) are the names its positions may use. Kept on the cell, never in the file.
 */
export async function readLayout(cellId: string): Promise<LayoutRead | null> {
  const cells = get().cells;
  const idx = cells.findIndex((c) => c.id === cellId);
  const cell = cells[idx];
  if (!cell || cell.kind !== 'layout') return null;
  const python = kernelNumbers(await inspectKernel());
  const inputs: CalcInputs = { ...python, ...calcInputsAbove(cells, idx) };
  try {
    const r = await query<LayoutRead>('architecture.readLayout', { text: cell.source, inputs });
    if (r) set({ cells: get().cells.map((c) => (c.id === cellId ? { ...c, layout: r, stale: false } : c)) });
    return r ?? null;
  } catch (e) { say('err', message(e)); return null; }
}

/** Run a layout cell: read and drawn; with Python started and idle, also run in the kernel, its layout bound to the cell's id. */
export async function runLayoutCell(cellId: string): Promise<void> {
  const s = get();
  const idx = s.cells.findIndex((c) => c.id === cellId);
  const cell = s.cells[idx];
  if (!cell || cell.kind !== 'layout' || !cell.source.trim()) return;
  set({ activeCellId: cellId });
  if (!engineInBrowser && s.status?.alive && s.running == null) {
    set({ cells: s.cells.map((c) => (c.id === cellId ? { ...c, outputs: [], errorLine: null, lastError: null } : c)) });
    const base = stepName(s.projectId ? projectScript(s.projectId)?.name ?? null : s.file, false);
    await run(layoutPython(cell), false, { cellId, label: `${base} [#${idx + 1}]` });
  }
  await readLayout(cellId);
}

/**
 * Adjust a layout cell (stage 3, decision 3588): the engine's proposal (`architecture.adjustLayout`, the cell's text and the
 * values it names), read too so the cell can draw it over the drawing; nothing is written until it is accepted.
 */
export async function adjustLayout(cellId: string): Promise<{ adjust: LayoutAdjust; read: LayoutRead } | null> {
  const cells = get().cells;
  const idx = cells.findIndex((c) => c.id === cellId);
  const cell = cells[idx];
  if (!cell || cell.kind !== 'layout' || !cell.source.trim()) return null;
  const python = kernelNumbers(await inspectKernel());
  const inputs: CalcInputs = { ...python, ...calcInputsAbove(cells, idx) };
  try {
    const adjust = await query<LayoutAdjust>('architecture.adjustLayout', { text: cell.source, inputs });
    if (!adjust?.ok || adjust.text == null) { if (adjust?.errors?.length) say('err', adjust.errors[0].message); return null; }
    const read = await query<LayoutRead>('architecture.readLayout', { text: adjust.text, inputs });
    return read?.ok ? { adjust, read } : null;
  } catch (e) { say('err', message(e)); return null; }
}

/** Adjust's proposal taken: its text written into the cell (one edit of the notebook), then the cell run again. */
export async function acceptLayoutProposal(cellId: string, text: string): Promise<void> {
  updateCell(cellId, text);
  await runLayoutCell(cellId);
}

/** Every layout cell read again (after a Run all: the calc values it names may have changed). */
export async function readAllLayouts(): Promise<void> {
  for (const c of get().cells) if (c.kind === 'layout' && c.source.trim()) await readLayout(c.id);
}

export async function restartAndRunAll(): Promise<void> {
  await restart();
  await runAllCells();
}

async function start(code: string, name: string, console: boolean, source?: string, cellId: string | null = null, echo = false, outputs?: CellOutputs, confirm?: 'replace' | 'keep'): Promise<void> {
  const s = get();
  pendingCellId = cellId;
  if (console) set({ lines: [...s.lines, { kind: 'in', text: code }], history: rememberLine(s.history, code) });
  else set({ errorLine: null, runningCellId: cellId, lines: [...s.lines, { kind: 'info', text: `▶ ${name}` }] });
  try {
    const r = await engine.call<{ run: number | null; conflicts?: EditedOutput[] }>('script.run', {
      code,
      name,
      console,
      echo,
      python: usePrefs.getState().pythonPath,
      ...(source && !console ? { source } : {}),
      ...(outputs && !console ? outputs : {}),
      ...(confirm ? { confirm } : {}),
    });
    // Elements the cell made were changed by hand since: asked once (Replace / Keep mine / Stop), nothing run meanwhile.
    if (r && r.run == null && r.conflicts?.length && outputs) {
      pendingCellId = null;
      set({ runningCellId: null, conflict: { items: r.conflicts, code, name, source, cellId, echo, outputs } });
    }
  } catch (e) {
    pendingCellId = null;
    set({ runningCellId: null });
    say('err', message(e));
    void refreshStatus();
  }
}

export async function answerTrust(answer: 'trust' | 'once' | 'cancel'): Promise<void> {
  const a = get().asking;
  const source = sourceKeyOf(sourceOf());
  set({ asking: null });
  if (!a || answer === 'cancel') return;
  if (answer === 'trust') {
    try { await engine.call('script.trust', { sha256: a.sha }); } catch (e) { say('err', message(e)); return; }
    set({ trust: remember(get().trust, a.sha, 'trust') });
  }
  await start(a.code, a.label ?? stepName(a.name, false), false, source, a.cellId ?? null, a.echo ?? false, a.outputs);
}

/** The answer to a cell's run that would replace elements changed by hand (decision 3502): replace them, keep the user's, or stop. */
export async function answerConflict(answer: 'replace' | 'keep' | 'stop'): Promise<void> {
  const c = get().conflict;
  set({ conflict: null });
  if (!c || answer === 'stop') return;
  await start(c.code, c.name, false, c.source, c.cellId, c.echo, c.outputs, answer);
}

/** The notebook's key for what its cells made (the engine's `new:` for one saved nowhere). */
export const outputsSource = () => sourceKeyOf(sourceOf()) ?? 'new:';

/** Select what this cell made: its last run's elements still in the model. */
export async function selectCellOutputs(cellId: string): Promise<void> {
  const r = await query<{ ids?: string[] }>('scripting.cellOutputs', { source: outputsSource(), cell: cellId }).catch((e) => { say('err', message(e)); return null; });
  const ids = r?.ids ?? [];
  if (!ids.length) { notify('This cell has made nothing that is still in the model.'); return; }
  useUi.setState({ selected: ids, selection: ids[ids.length - 1] ?? null });
}

/** Delete what this cell made: one undo step (Undo brings it back). */
export async function deleteCellOutputs(cellId: string): Promise<void> {
  try { await execute('scripting.deleteCellOutputs', { source: outputsSource(), cell: cellId }); }
  catch (e) { say('err', message(e)); }
}

/** Ask the engine which of the notebook's results are stale now (their cell's code, or the model, changed since; decision 3503). */
export async function refreshResults(): Promise<void> {
  const s = get();
  const source = outputsSource();
  const r = await query<{ id: string; stale: boolean; why: ResultState['why'] }[]>('scripting.results', { source, codes: codeCells(s.cells) }).catch(() => null);
  if (!r || outputsSource() !== source) return;
  const resultStates: Record<string, ResultState> = {};
  for (const x of r) resultStates[x.id] = { stale: x.stale, why: x.why ?? [] };
  set({ resultStates });
}

/** Clear a result: its content goes from the project (one undo step); its cell stays in the notebook, empty. */
export async function clearResult(id: string): Promise<void> {
  try { await execute('scripting.deleteResult', { source: outputsSource(), id }); }
  catch (e) { say('err', message(e)); }
}

export async function stop(): Promise<void> {
  try { await engine.call('script.stop'); } catch (e) { say('err', message(e)); }
}

export async function restart(): Promise<void> {
  try {
    const status = await engine.call<ScriptStatus>('script.restart', { python: usePrefs.getState().pythonPath });
    const cells = get().cells.map((c) => ({ ...c, execCount: null, stale: false }));
    set({ status, execSeq: 0, cells, runningCellId: null });
    say('info', 'Python restarted: the notebook’s variables are cleared.');
  } catch (e) { say('err', message(e)); }
}

export const clearConsole = () => set({ lines: [] });

/** Preferences, on its Python page: where a missing module's message sends the user (another Python, a conda environment). */
export function openPythonPrefs(): void {
  prefsStart.page = 'python';
  useUi.setState({ dialog: 'preferences' });
}

export async function showScriptAt(target: { script?: string; line?: number; prefs?: string } | undefined): Promise<void> {
  if (target?.prefs === 'python') { openPythonPrefs(); return; }
  const name = target?.script;
  if (!name) return;
  const base = (x: string) => x.replace(/\.py$/i, '');
  const s = get();
  const open = s.projectId ? projectScript(s.projectId)?.name ?? null : s.file;
  if (!(open !== null && base(open) === name)) {
    const mine = s.files.find((f) => base(f.name) === name);
    const project = projectScripts().find((p) => base(p.name) === name);
    if (mine) await openScript(mine.name);
    else if (project) openProjectScript(project.id);
    else return;
  }
  set({ errorLine: target?.line ?? null });
}

// ------------------------------------------------------------ Ollama AI prompt cell

let aiAbort: AbortController | null = null;

export function stopAi(): void {
  aiAbort?.abort();
  aiAbort = null;
  set({ aiBusyCellId: null, aiStatus: null });
}

/** Snapshot the live user variables in the running Python kernel (read-only, never starts Python). */
async function inspectKernel(): Promise<KernelVar[]> {
  if (engineInBrowser || get().running != null) return [];
  try {
    const r = await engine.call<{ vars?: KernelVar[] }>('script.inspect');
    return Array.isArray(r?.vars) ? r.vars : [];
  } catch {
    return [];
  }
}

/** Run an AI prompt cell: generates Python code with Ollama and streams it into the code cell below. */
export async function runPromptCell(promptCellId: string): Promise<void> {
  const s = get();
  if (s.aiBusyCellId) return;
  const pIdx = s.cells.findIndex((c) => c.id === promptCellId);
  const promptCell = s.cells[pIdx];
  if (!promptCell || promptCell.kind !== 'prompt' || !promptCell.source.trim()) return;

  // The cells this prompt wrote last time (or the code cell right below) are replaced by the new answer.
  let owned = ownedAnswerIds(s.cells, pIdx);
  let targetId = owned[0] ?? '';
  const writeAnswer = (code: string) => {
    const r = applyAnswer(get().cells, promptCellId, owned, splitAnswer(code));
    owned = r.ids;
    if (!targetId || !owned.includes(targetId)) targetId = owned[0];
    syncCells(r.cells);
  };
  if (!owned.length) writeAnswer('');

  const [catalogue, kernelVars] = await Promise.all([readCatalogue(), inspectKernel()]);
  const currentTarget = get().cells.find((c) => c.id === targetId);

  aiAbort = new AbortController();
  set({ aiBusyCellId: promptCellId, aiStatus: 'Asking Ollama…', activeCellId: targetId });
  try {
    const res = await generateCellCode({
      prompt: promptCell.source,
      catalogue,
      contextCells: withResultSummaries(get().cells, resultsFromNodes(useSession.getState().nodes, outputsSource())),
      contextCellId: promptCellId,
      kernelVars,
      supportsTools: get().ollama?.tools,
      currentCode: currentTarget?.source ?? '',
      signal: aiAbort.signal,
      onCode: writeAnswer,
      onStatus: (aiStatus) => set({ aiStatus }),
      // A layout the answer writes is read by the engine before it stays (docs/plan-space-layout.md, stage 4).
      checkLayout: (text) => query<LayoutRead>('architecture.readLayout', {
        text, inputs: { ...kernelNumbers(kernelVars), ...calcInputsAbove(get().cells, get().cells.findIndex((c) => c.id === promptCellId)) },
      }),
    });
    if (res.code) writeAnswer(res.code);
    // The layout cells it wrote (or rewrote above) drawn with their checks.
    if (res.layouts?.length) {
      const ids = new Set([...owned, ...res.layouts.map((v) => v.id).filter((x): x is string => !!x)]);
      for (const c of get().cells) if (c.kind === 'layout' && ids.has(c.id) && c.source.trim()) await readLayout(c.id);
      const line = layoutVerdictLine(res.layouts);
      if (line) say('info', line);
      // The brief, summarised at the top of the layout cell, and how much of it the layout holds (stage 6 follow-up).
      for (const note of res.briefNotes ?? []) say('info', note);
      const briefLine = briefVerdictLine(res.layouts);
      if (briefLine) say('info', res.briefRepaired ? `${briefLine} Repaired once against the brief.` : briefLine);
    }
    // Lapin's own lines, each one phrase the interface translates (its patterns): the model and the numbers in them.
    const stats = res.tokens && res.seconds ? ` in ${res.seconds.toFixed(1)} s (${res.tokens} tokens)` : '';
    say('info', `Cell written by ${res.model}${stats}: review it, then Shift+Enter runs it.`);
    if (res.repaired) say('info', `${res.repaired} call(s) to Lapin repaired against the catalogue.`);
  } catch (e) {
    if (!aiAbort?.signal.aborted) say('err', `Ollama: ${message(e)}`);
  } finally {
    aiAbort = null;
    set({ aiBusyCellId: null, aiStatus: null });
  }
}

/** Ask Ollama to fix the last error of a code cell and stream the fix directly into it. */
export async function fixCellWithAi(codeCellId: string): Promise<void> {
  const s = get();
  if (s.aiBusyCellId) return;
  const cell = s.cells.find((c) => c.id === codeCellId);
  if (!cell || cell.kind !== 'code' || !cell.lastError) return;

  const [catalogue, kernelVars] = await Promise.all([readCatalogue(), inspectKernel()]);
  aiAbort = new AbortController();
  set({ aiBusyCellId: codeCellId, aiStatus: 'Asking Ollama for a fix…', activeCellId: codeCellId });
  try {
    const res = await generateCellCode({
      prompt: '',
      catalogue,
      contextCells: s.cells,
      contextCellId: codeCellId,
      kernelVars,
      supportsTools: get().ollama?.tools,
      currentCode: cell.source,
      errorText: cell.lastError,
      signal: aiAbort.signal,
      onCode: (code) => updateCell(codeCellId, code),
      onStatus: (aiStatus) => set({ aiStatus }),
    });
    if (res.code) updateCell(codeCellId, res.code);
    say('info', `Fix proposed by ${res.model}: Shift+Enter runs the cell again.`);
  } catch (e) {
    if (!aiAbort?.signal.aborted) say('err', `Ollama: ${message(e)}`);
  } finally {
    aiAbort = null;
    set({ aiBusyCellId: null, aiStatus: null });
  }
}

// ------------------------------------------------------------ Code cell → Visual Graph

/** Save a generated GraphJson as a new LapinGraph entity and open it in the Graphs panel. */
export async function openConvertedGraph(graph: GraphJson, baseName = 'From script'): Promise<void> {
  const taken = new Set(projectGraphs(useSession.getState().nodes).map((g) => g.name.toLowerCase()));
  let name = baseName;
  let i = 2;
  while (taken.has(name.toLowerCase())) name = `${baseName} ${i++}`;
  const r = await execute('graphs.save', { name, graph }) as { id?: string } | null;
  if (r?.id) {
    set({ graphWarning: null });
    openGraphsPanel();
    openGraph(r.id);
    notify(`Graph „${name}” made from the Python cell.`);
  }
}

/** Convert a code cell deterministically into a native Lapin Visual Graph. */
export async function cellToGraph(cellId: string): Promise<void> {
  const s = get();
  const idx = s.cells.findIndex((c) => c.id === cellId);
  const cell = s.cells[idx];
  if (!cell || cell.kind !== 'code' || !cell.source.trim()) return;

  const catalogue = await readCatalogue();
  const res = pythonToGraph(cell.source, catalogue);
  const base = (s.projectId ? projectScript(s.projectId)?.name : s.file)?.replace(/\.py$/i, '') || 'Notebook';
  const graphName = `${base} cell ${idx + 1}`;

  if (res.unsupported.length === 0 && res.graph.nodes.length > 0) {
    await openConvertedGraph(res.graph, graphName);
    return;
  }
  if (res.graph.nodes.length === 0 && res.unsupported.length === 0) {
    notify('Nothing to convert: the cell has no parameters or lapin.* commands.');
    return;
  }
  set({ graphWarning: { cellId, unsupported: res.unsupported, graph: res.graph } });
}

/** Fallback: ask Ollama to convert a complex Python cell into a GraphJson and validate it via graphs.evaluate. */
export async function cellToGraphWithOllama(cellId: string): Promise<void> {
  const s = get();
  if (s.aiBusyCellId) return;
  const idx = s.cells.findIndex((c) => c.id === cellId);
  const cell = s.cells[idx];
  if (!cell || cell.kind !== 'code') return;

  const catalogue = await readCatalogue();
  aiAbort = new AbortController();
  set({ aiBusyCellId: cellId, aiStatus: 'Converting the cell to a graph with Ollama…' });
  try {
    const graph = await convertCellToGraphWithAi(cell.source, catalogue, aiAbort.signal);
    // Validate the generated graph against the engine before saving.
    await query('graphs.evaluate', { graph });
    const base = (s.projectId ? projectScript(s.projectId)?.name : s.file)?.replace(/\.py$/i, '') || 'Notebook';
    await openConvertedGraph(graph, `${base} cell ${idx + 1}`);
  } catch (e) {
    if (!aiAbort?.signal.aborted) say('err', `The graph could not be made: ${message(e)}`);
  } finally {
    aiAbort = null;
    set({ aiBusyCellId: null, aiStatus: null });
  }
}

export const dismissGraphWarning = () => set({ graphWarning: null });

// ------------------------------------------------------------ Mine: the user's scripts

export async function refreshFiles(): Promise<void> {
  try { set({ files: (await engine.call<{ files: ScriptFile[] }>('script.files')).files }); } catch { set({ files: [] }); }
}

export const dirty = (s: ScriptingState = get()) => s.code !== s.saved;

function loadDocument(patch: Partial<ScriptingState> & { code: string }): void {
  const cells = parseNotebook(patch.code);
  set({
    ...patch,
    cells,
    activeCellId: cells[0]?.id ?? null,
    errorLine: null,
    graphWarning: null,
    resultStates: {},
  });
  // Its results, kept by the engine, are judged when it opens (decision 3503).
  if (!engineInBrowser) void refreshResults();
}

export function newScript(code = NEW_SCRIPT): void {
  loadDocument({ file: null, projectId: null, code, saved: code === NEW_SCRIPT ? NEW_SCRIPT : '', modified: null });
}

export async function openScript(name: string): Promise<void> {
  try {
    const r = await engine.call<{ name: string; code: string; modified: string }>('script.load', { name });
    loadDocument({ file: r.name, projectId: null, code: r.code, saved: r.code, modified: r.modified });
  } catch (e) { say('err', message(e)); }
}

export async function saveScript(name?: string): Promise<boolean> {
  const s = get();
  const as = name ?? s.file;
  if (!as) return false;
  try {
    const r = await engine.call<{ name: string; modified: string }>('script.save', { name: as, code: s.code });
    set({ file: r.name, projectId: null, saved: s.code, modified: r.modified });
    await refreshFiles();
    return true;
  } catch (e) { say('err', message(e)); return false; }
}

const deletedListeners = new Set<(name: string) => void>();
export const onScriptDeleted = (l: (name: string) => void): (() => void) => { deletedListeners.add(l); return () => deletedListeners.delete(l); };

export async function deleteScript(): Promise<void> {
  const s = get();
  if (!s.file) return;
  const name = s.file;
  try {
    await engine.call('script.delete', { name });
    newScript();
    await refreshFiles();
    for (const l of deletedListeners) l(name);
  } catch (e) { say('err', message(e)); }
}

export async function reveal(): Promise<void> {
  const s = get();
  if (!s.file) return;
  if (dirty(s) && !(await saveScript())) return;
  try { await engine.call('script.reveal', { name: s.file, editor: usePrefs.getState().externalEditor }); } catch (e) { say('err', message(e)); }
}

export async function follow(): Promise<void> {
  const s = get();
  if (!s.open || !s.file || dirty(s) || engineInBrowser) return;
  try {
    const r = await engine.call<{ name: string; code: string; modified: string }>('script.load', { name: s.file });
    const now = get();
    if (now.file === r.name && !dirty(now) && r.modified !== now.modified) {
      loadDocument({ code: r.code, saved: r.code, modified: r.modified });
    }
  } catch { /* gone: left as it is */ }
}

// ------------------------------------------------------------ the project's scripts (LapinScript)

export function projectScripts(nodes = useSession.getState().nodes): ProjectScript[] {
  const o: ProjectScript[] = [];
  for (const n of nodes.values())
    if (n.type === SCRIPT_CLASS) o.push({ id: n.id, name: n.name, code: String(n.props.code ?? ''), sha256: String(n.props.sha256 ?? '') });
  return o.sort((a, b) => a.name.localeCompare(b.name));
}

export const projectScript = (id: string) => projectScripts().find((x) => x.id === id) ?? null;

export function openProjectScript(id: string): void {
  const p = projectScript(id);
  if (!p) return;
  loadDocument({ file: null, projectId: p.id, code: p.code, saved: p.code, modified: null });
}

/**
 * A document's Update on a result block (decision 3505): the notebook opened on the project's script that wrote it and the
 * cell run there, with the trust prompt as for any project script; another notebook with unsaved edits is never replaced.
 */
export async function openAndRunCell(ref: { source: string; cell: string }): Promise<void> {
  if (engineInBrowser) { notify('Python runs in the desktop app: a result is made again there.'); return; }
  const name = ref.source.startsWith('project:') ? ref.source.slice('project:'.length) : null;
  const script = name != null ? projectScripts().find((p) => p.name === name) : null;
  if (!script) { notify('The project has no such script any more: its result cannot be made again.'); return; }
  const s = get();
  if (s.projectId !== script.id) {
    const open = s.projectId ? projectScript(s.projectId) : null;
    if (open ? open.code !== s.code : dirty(s) && s.code !== NEW_SCRIPT) {
      notify('The notebook has unsaved changes: save it first, then Update again.');
      await openPanel();
      return;
    }
    openProjectScript(script.id);
  }
  await openPanel();
  if (!get().cells.some((c) => c.id === ref.cell)) { notify('The cell that wrote this result is no longer in the notebook.'); return; }
  await runCell(ref.cell);
}

/**
 * Make a document (decision 3513): the notebook as a calculation note, a `LapinDocument` the engine makes of its Markdown and
 * result cells (`document.fromNotebook`), opened in the document editor so it prints and exports through the documents' one
 * path. Made again, the same document is updated: its id, the blocks added by hand and the cells edited by hand are kept.
 * Only a notebook saved in the project: a loose one keeps its results for the session only.
 */
export async function makeDocument(): Promise<void> {
  const s = get();
  if (!s.projectId) { notify('Save the notebook in the project first: a document shows the results the project keeps.'); return; }
  const lang = useLang.getState().lang === 'ro' ? 'ro' : 'en';
  try {
    const r = await execute('document.fromNotebook', { source: outputsSource(), cells: noteCells(s.cells), lang }) as { id?: string; created: boolean; added: number; kept: string[] } | null;
    if (!r?.id) return;
    openDocuments(r.id, { edit: true });
    const said = remadeMessage(r, t);
    if (said) notify(said);
  } catch (e) { notify(message(e)); }
}

async function command<T>(name: string, args: Record<string, unknown>): Promise<T | null> {
  try { return await engine.call<T>('doc.execute', { command: name, args }); } catch (e) { say('err', message(e)); return null; }
}

export async function saveToProject(name: string): Promise<boolean> {
  const s = get();
  const open = s.projectId ? projectScript(s.projectId) : null;
  const r = open && open.code === s.code && open.name !== name
    ? await command<{ id: string; name: string; sha256: string }>('scripting.rename', { id: open.id, name })
    : await command<{ id: string; name: string; sha256: string }>('scripting.save', { ...(open ? { id: open.id } : {}), name, code: s.code });
  if (!r) return false;
  set({ projectId: r.id, file: null, saved: s.code, modified: null });
  const sha = r.sha256 || await sha256(s.code);
  try { await engine.call('script.trust', { sha256: sha }); set({ trust: remember(get().trust, sha, 'trust') }); } catch { /* asked at its first run */ }
  return true;
}

export async function deleteFromProject(): Promise<void> {
  const id = get().projectId;
  if (!id) return;
  if (await command('scripting.delete', { id }) !== null || !projectScript(id)) newScript();
}

// ------------------------------------------------------------ the recorder

let recording: Recording | null = null;
let stopHearing: (() => void) | null = null;

function knownCommands(c: Catalogue | null): ((command: string) => boolean) | null {
  if (!c) return null;
  const names = new Set(c.commands.map((x) => x.name));
  return (command) => names.has(command);
}

function contextNow(c: Catalogue | null) {
  const nodes = useSession.getState().nodes;
  const categories = new Map((useSession.getState().info?.nodeTypes ?? []).map((t) => [t.type, t.category]));
  const ui = useUi.getState();
  const selection = ui.selected.length ? [...ui.selected] : ui.selection ? [ui.selection] : [];
  return {
    node: (id: string) => { const n = nodes.get(id); return n ? { type: n.type, name: n.name, props: n.props as Record<string, unknown>, category: categories.get(n.type) } : undefined; },
    known: knownCommands(c),
    carries: (command: string, arg: string) => c?.commands.find((x) => x.name === command)?.adjust?.find((a) => a.name === arg)?.carries ?? null,
    selection,
    useSelection: get().recordSelection,
  };
}

export async function startRecording(): Promise<void> {
  if (get().recording) return;
  const catalogue = await readCatalogue();
  recording = new Recording();
  set({ recording: true, recorded: [], tab: 'recorder', terminalOpen: true });
  stopHearing?.();
  stopHearing = engine.onCall((method, params) => {
    if (!recording || (method !== 'doc.execute' && method !== 'doc.amendLast' && method !== 'doc.undo' && method !== 'doc.redo')) return;
    if (method === 'doc.execute' && typeof params.command === 'string' && params.command.startsWith('scripting.')) return;
    const ctx = contextNow(catalogue);
    const rec = recording;
    return ({ result, error }) => {
      if (error || rec !== recording) return;
      const call: RecordedCall = { method, params, result };
      if (rec.add(call, ctx).length) set({ recorded: [...rec.lines] });
    };
  });
}

export function stopRecording(): void {
  stopHearing?.();
  stopHearing = null;
  set({ recording: false });
}

export const recordedText = (): string => Recording.text(get().recorded);

export async function copyRecording(): Promise<void> {
  try { await navigator.clipboard.writeText(recordedText()); say('info', 'The recorded script is copied.'); } catch (e) { say('err', message(e)); }
}

/** Insert the recorded steps as a new code cell in the current notebook. */
export function insertRecordingAsCell(): void {
  const lines = get().recorded;
  if (!lines.length) return;
  const activeIdx = get().cells.findIndex((c) => c.id === get().activeCellId);
  addCell('code', activeIdx >= 0 ? activeIdx : undefined, lines.join('\n'));
}

export async function saveRecording(): Promise<void> {
  const taken = new Set(get().files.map((f) => f.name.toLowerCase()));
  let n = 1;
  while (taken.has(`recorded ${n}.py`)) n++;
  newScript(recordedText());
  await saveScript(`Recorded ${n}.py`);
}

export const clearRecording = () => { if (recording) recording = new Recording(); set({ recorded: [] }); };

// ------------------------------------------------------------ the window's selection, for lapin.selection()

let lastSent = '';
export function tellSelection(): void {
  if (engineInBrowser) return;
  const ui = useUi.getState();
  const ids = ui.selected.length ? ui.selected : ui.selection ? [ui.selection] : [];
  const storey = activeStorey()?.id ?? '';
  const text = ids.join('\n') + '\u0001' + storey;
  if (text === lastSent) return;
  lastSent = text;
  // The storey new elements go on goes with it: lapinbim.easy builds there by default.
  engine.notify('script.selected', { ids: ids.slice(0, 100_000), storey });
}

export const forgetSentSelection = () => { lastSent = '\u0000'; };
