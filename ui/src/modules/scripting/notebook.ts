/**
 * Python notebook format & pure operations (docs/plan-python-notebook.md):
 * stores notebooks as standard `.py` files using Jupytext / VS Code percent delimiters:
 *
 *   # %%            (or # %% [code])   → Python code cell
 *   # %% [markdown]                    → Markdown text cell (lines prefixed with `# `)
 *   # %% [prompt]                      → AI prompt cell (lines prefixed with `# `), feeds the next code cell
 *   # %% [result] id="loads"           → a result cell (decision 3503): only its marker; what fills it (`lapin.out`) is kept by the engine
 *   # %% [refs]                        → references picked in the model (`lapin.ref.*` lines Lapin writes; Python, runnable: refs.ts)
 *   # %% [calc] id="beam"              → calculation lines with units (lines prefixed with `# `; decision 3506: calc.ts), evaluated by the engine
 *   # %% [layout] id="house"           → a space layout's text (lines prefixed with `# `; docs/plan-space-layout.md: layout.ts), read by the engine
 *
 * A marker may carry Jupytext-style metadata (docs/plan-python-notebook-2.md §1.1, decision 3500):
 * `# %% id="k7f2"`, `# %% [prompt] id="p1" wrote="a1,a2"`, and the flags `nocontext`, `replace`, `append`.
 * Unknown metadata is kept verbatim.
 *
 * Plain `.py` files without `# %%` open as a single code cell and serialize back verbatim without adding markers,
 * keeping 100% compatibility with existing scripts, LapinScript, SHA-256 trust, lapin.ui.tool, and external editors.
 */

import { describeRefs, parseRefs, type RefLookup } from './refs';
import { calcNames, calcPython, calcSummary, type CalcInputs, type CalcResult } from './calc';
import { layoutPython, layoutSummary, type LayoutRead } from './layout';

export type CellKind = 'code' | 'markdown' | 'prompt' | 'result' | 'refs' | 'calc' | 'layout';

/** Whether a cell is Python that runs: a code cell, or a reference cell (decision 3504). */
export const isRunnable = (c: Pick<NotebookCell, 'kind'>): boolean => c.kind === 'code' || c.kind === 'refs';

export interface CellOutput {
  kind: 'out' | 'err' | 'ok';
  text: string;
  /** Lapin's own words (translated), not the script's. */
  own?: boolean;
  /** What the output links to: Preferences → Python (a module the Python lacks). */
  action?: 'python-prefs';
}

export interface NotebookCell {
  id: string;
  kind: CellKind;
  source: string;
  /** Execution counter from the kernel (1, 2, …) for code cells; null if never run or after restart. */
  execCount?: number | null;
  /** True when the cell was edited since its last run. */
  stale?: boolean;
  /** Ephemeral per-cell outputs (never serialized into the .py file). */
  outputs?: CellOutput[];
  /** 1-based line number inside this cell where the last error occurred. */
  errorLine?: number | null;
  /** Summary of the last error in this cell (used by "Fix with AI"). */
  lastError?: string | null;
  /** `# %% nocontext`: the cell is left out of the context a prompt cell below sends to the model. */
  noContext?: boolean;
  /** `# %% replace` / `# %% append`: what a run does with what the cell's last run made (undefined: replace). Stage 2 uses it. */
  runMode?: 'replace' | 'append';
  /** A prompt cell: the ids of the cells it wrote last time (`wrote="a1,a2"`). */
  wrote?: string[];
  /** Metadata tokens of the marker this version does not know, written back as they came. */
  extraMeta?: string[];
  /** The cell came with a marker (or got metadata), so a lone cell is not written as a plain script. */
  marked?: boolean;
  /** A result cell: what a prompt below it sees of it (results.ts `summarize`); never written into the file. */
  summary?: string;
  /** A calc cell: what its lines gave at its last evaluation (calc.ts), and the values from Python it read; never written into the file. */
  calc?: CalcResult | null;
  calcInputs?: CalcInputs;
  /** A layout cell: what the engine read of it at its last Run (layout.ts); never written into the file. */
  layout?: LayoutRead | null;
}

const ID_RE = /^[A-Za-z0-9_-]+$/;
const ID_ALPHABET = 'abcdefghijklmnopqrstuvwxyz0123456789';

/** A stable cell id: 4 characters `[a-z0-9]`, not among `taken`. */
export function makeCellId(taken: Iterable<string> = []): string {
  const used = taken instanceof Set ? taken : new Set(taken);
  for (;;) {
    let id = '';
    for (let i = 0; i < 4; i++) id += ID_ALPHABET[Math.floor(Math.random() * ID_ALPHABET.length)];
    if (!used.has(id)) return id;
  }
}

export function createCell(kind: CellKind, source = '', taken: Iterable<string> = []): NotebookCell {
  return { id: makeCellId(taken), kind, source, execCount: null, stale: false, outputs: [], errorLine: null, lastError: null };
}

/** Whether `id` is a valid cell id (`[A-Za-z0-9_-]+`). */
export const isValidCellId = (id: string): boolean => ID_RE.test(id);

/** Matches a percent-format cell delimiter line: `# %%`, `# %% [markdown]`, `# %% [prompt] id="p1"`, `# %% [code]`. */
const DELIMITER_RE = /^#\s*%%(?:\s+\[(code|markdown|prompt|result|refs|calc|layout)\])?(?:\s+(.*))?$/i;

interface MarkerMeta {
  id?: string;
  noContext?: boolean;
  runMode?: 'replace' | 'append';
  wrote?: string[];
  extraMeta?: string[];
}

/** Read the metadata after the marker's tag: `id="k7f2" wrote="a,b" nocontext append other=1`. */
function parseMeta(rest: string | undefined): MarkerMeta {
  const meta: MarkerMeta = {};
  if (!rest) return meta;
  const extra: string[] = [];
  for (const tok of rest.match(/(?:[^\s"]|"[^"]*")+/g) ?? []) {
    const eq = tok.indexOf('=');
    const key = eq > 0 ? tok.slice(0, eq) : tok;
    const val = eq > 0 ? tok.slice(eq + 1).replace(/^"(.*)"$/, '$1') : '';
    if (key === 'id' && eq > 0 && ID_RE.test(val) && meta.id === undefined) meta.id = val;
    else if (key === 'wrote' && eq > 0 && meta.wrote === undefined) meta.wrote = val.split(',').filter((x) => ID_RE.test(x));
    else if (tok === 'nocontext') meta.noContext = true;
    else if (tok === 'replace' || tok === 'append') meta.runMode = tok;
    else extra.push(tok);
  }
  if (extra.length) meta.extraMeta = extra;
  return meta;
}

/** The marker line of a cell, with its metadata. */
function markerLine(cell: NotebookCell): string {
  const parts = ['# %%'];
  if (cell.kind !== 'code') parts.push(`[${cell.kind}]`);
  parts.push(`id="${cell.id}"`);
  if (cell.kind === 'prompt' && cell.wrote?.length) parts.push(`wrote="${cell.wrote.join(',')}"`);
  if (cell.noContext) parts.push('nocontext');
  if (cell.runMode) parts.push(cell.runMode);
  if (cell.extraMeta?.length) parts.push(...cell.extraMeta);
  return parts.join(' ');
}

/** Strip leading `# ` or `#` comment prefix from a markdown/prompt cell body. */
function uncommentBlock(lines: string[]): string {
  const out = lines.map((line) => {
    if (line.startsWith('# ')) return line.slice(2);
    if (line === '#') return '';
    if (line.startsWith('#')) return line.slice(1);
    return line;
  });
  return trimBlankEdges(out).join('\n');
}

/** Prefix every line with `# ` (or `#` for empty lines) for markdown/prompt serialization. */
function commentBlock(text: string): string {
  if (!text) return '#';
  return text.split('\n').map((line) => (line.length ? `# ${line}` : '#')).join('\n');
}

function trimBlankEdges(lines: string[]): string[] {
  let start = 0;
  let end = lines.length;
  while (start < end && lines[start].trim() === '') start++;
  while (end > start && lines[end - 1].trim() === '') end--;
  return lines.slice(start, end);
}

/** Whether raw `.py` text uses percent-format cell delimiters. */
export function hasCellMarkers(code: string): boolean {
  return code.split(/\r?\n/).some((l) => DELIMITER_RE.test(l));
}

/**
 * Parse a `.py` file into notebook cells.
 * Plain scripts without `# %%` become a single code cell with the exact source preserved.
 */
export function parseNotebook(code: string): NotebookCell[] {
  const normalized = code.replace(/\r\n/g, '\n');
  const lines = normalized.split('\n');
  const markers: { index: number; kind: CellKind; meta: MarkerMeta }[] = [];

  for (let i = 0; i < lines.length; i++) {
    const m = DELIMITER_RE.exec(lines[i]);
    if (m) {
      const tag = (m[1]?.toLowerCase() as CellKind | undefined) ?? 'code';
      markers.push({ index: i, kind: tag, meta: parseMeta(m[2]) });
    }
  }

  if (markers.length === 0) {
    return [createCell('code', normalized)];
  }

  // Ids written in the file are kept (first one wins); the cells without one get a new id, made once.
  const taken = new Set<string>();
  for (const mk of markers) {
    if (mk.meta.id !== undefined && taken.has(mk.meta.id)) delete mk.meta.id;
    else if (mk.meta.id !== undefined) taken.add(mk.meta.id);
  }
  const cells: NotebookCell[] = [];
  // Any non-empty preamble before the first `# %%` (e.g. `# lapin: tool=...` header) stays as a leading code cell.
  if (markers[0].index > 0) {
    const pre = trimBlankEdges(lines.slice(0, markers[0].index));
    if (pre.length > 0) cells.push(createCell('code', pre.join('\n'), taken));
    for (const c of cells) taken.add(c.id);
  }

  for (let i = 0; i < markers.length; i++) {
    const start = markers[i].index + 1;
    const end = i + 1 < markers.length ? markers[i + 1].index : lines.length;
    const raw = lines.slice(start, end);
    const kind = markers[i].kind;
    const source = isRunnable({ kind }) ? trimBlankEdges(raw).join('\n') : uncommentBlock(raw);
    const meta = markers[i].meta;
    const cell = createCell(kind, source, taken);
    if (meta.id !== undefined) cell.id = meta.id;
    taken.add(cell.id);
    cell.marked = true;
    if (meta.noContext) cell.noContext = true;
    if (meta.runMode) cell.runMode = meta.runMode;
    if (kind === 'prompt' && meta.wrote?.length) cell.wrote = meta.wrote;
    if (meta.extraMeta) cell.extraMeta = meta.extraMeta;
    cells.push(cell);
  }

  return cells.length ? cells : [createCell('code', '')];
}

/**
 * Serialize notebook cells back to a valid `.py` file.
 * A single code cell without markers serializes as plain Python (no `# %%` added).
 */
export function serializeNotebook(cells: readonly NotebookCell[]): string {
  if (cells.length === 0) return '';
  const only = cells[0];
  if (cells.length === 1 && only.kind === 'code' && !only.marked && !only.noContext && !only.runMode && !only.extraMeta && !hasCellMarkers(only.source)) {
    return cells[0].source;
  }
  const parts: string[] = [];
  for (const cell of cells) {
    const marker = markerLine(cell);
    if (isRunnable(cell)) {
      parts.push(cell.source.length ? `${marker}\n${cell.source}` : marker);
    } else if (cell.kind === 'result' && !cell.source.trim()) {
      // A result cell is its marker: what fills it is kept by the engine, in the project.
      parts.push(marker);
    } else {
      parts.push(`${marker}\n${commentBlock(cell.source)}`);
    }
  }
  return `${parts.join('\n\n')}\n`;
}

/** A cell's Python for a run: its source, or for a calc cell the call that evaluates it in the kernel (decision 3506); null when it runs nothing. */
export function runCode(c: NotebookCell): string | null {
  if (!c.source.trim()) return null;
  if (isRunnable(c)) return c.source;
  return c.kind === 'calc' ? calcPython(c) : c.kind === 'layout' ? layoutPython(c) : null;
}

/** Combine all non-empty code cells (and calc cells, as their call) into a single executable Python script (for Run All in one undo step). */
export function combineCodeCells(cells: readonly NotebookCell[]): string {
  return cells
    .map(runCode)
    .filter((code): code is string => code != null)
    .join('\n\n');
}

/**
 * Find the target code cell index for a prompt cell at `promptIndex`:
 * returns the immediately following code cell if one exists (skipping markdown cells is not done—it must be next),
 * or null if a new code cell should be inserted right after `promptIndex`.
 */
export function targetCodeCellIndex(cells: readonly NotebookCell[], promptIndex: number): number | null {
  const next = promptIndex + 1;
  if (next < cells.length && cells[next].kind === 'code') return next;
  return null;
}

/**
 * Collect the Python code from all code cells strictly above `cellId`,
 * so the AI prompt cell knows which variables and imports are already in the notebook's namespace.
 */
export function codeContextAbove(cells: readonly NotebookCell[], cellId: string, maxChars = 4000): string {
  const idx = cells.findIndex((c) => c.id === cellId);
  const limit = idx >= 0 ? idx : cells.length;
  const chunks: string[] = [];
  for (let i = 0; i < limit; i++) {
    const c = cells[i];
    if (c.kind === 'code' && c.source.trim()) {
      chunks.push(`# Cell ${i + 1}\n${c.source.trim()}`);
    }
  }
  const joined = chunks.join('\n\n');
  return joined.length > maxChars ? joined.slice(joined.length - maxChars) : joined;
}

/** Default budget of the notebook transcript in a prompt: ~3000 tokens. */
export const CONTEXT_CHARS = 12_000;

/** The transcript budget for a model: small local models (up to 9B parameters by their name) get half. */
export function contextBudgetFor(model: string | null | undefined): number {
  const m = /(\d+(?:\.\d+)?)\s*b\b/i.exec(model ?? '');
  return m && Number(m[1]) <= 9 ? CONTEXT_CHARS / 2 : CONTEXT_CHARS;
}

interface Entry { full: string; short: string }

const firstLine = (text: string): string => (text.split('\n').find((l) => l.trim()) ?? '').trim();
const fence = (code: string): string => `\`\`\`python\n${code.trim()}\n\`\`\``;

/**
 * The prompt's context (decision 3501): everything above the cell `cellId`, in order, as one transcript.
 * Markdown as notes; a reference cell as what each of its names holds (`lookup`: the model's elements); each earlier prompt with the cells it wrote as request → answer; other code as code;
 * cells marked `nocontext` are skipped; cells below are never sent. Within `budget` characters the nearest
 * cells stay whole, older ones shrink to their first line, then drop, with a line counting what was left out.
 */
export function promptContext(cells: readonly NotebookCell[], cellId: string, budget = CONTEXT_CHARS, lookup?: RefLookup): string {
  const idx = cells.findIndex((c) => c.id === cellId);
  const limit = idx >= 0 ? idx : cells.length;
  const consumed = new Set<number>();
  const entries: Entry[] = [];
  for (let i = 0; i < limit; i++) {
    const c = cells[i];
    if (c.kind === 'result' && !consumed.has(i) && !c.noContext) {
      // A result: its summary (results.ts), never its whole table.
      const summary = (c.summary ?? '').trim();
      if (summary) entries.push({ full: `Result ${c.id}:\n${summary}`, short: `Result ${c.id}: ${firstLine(summary)}` });
      continue;
    }
    if (consumed.has(i) || c.noContext || !c.source.trim()) continue;
    if (c.kind === 'markdown') {
      entries.push({ full: `Note:\n${c.source.trim()}`, short: `Note: ${firstLine(c.source)}` });
    } else if (c.kind === 'calc') {
      // A calculation (decision 3506): its lines with their values; the names it defines are Python floats in SI below it.
      const names = calcNames(c.source);
      entries.push({
        full: `Calculation (its names are Python floats in SI below it${names.length ? `: ${names.join(', ')}` : ''}):\n${calcSummary(c)}`,
        short: `Calculation: ${names.join(', ') || firstLine(c.source)}`,
      });
    } else if (c.kind === 'layout') {
      // A space layout (docs/plan-space-layout.md): its text, the name it binds, its spaces' areas when read.
      entries.push({ full: layoutSummary(c), short: `Space layout ${c.id}: ${firstLine(c.source)}` });
    } else if (c.kind === 'refs') {
      // A reference cell: what each name holds (decision 3504), so a prompt may name them.
      const about = describeRefs(c.source, lookup);
      const names = parseRefs(c.source).map((r) => r.name);
      if (names.length) entries.push({ full: `References picked in the model (Python names defined by the cell above):\n${about}`, short: `References: ${names.join(', ')}` });
    } else if (c.kind === 'prompt') {
      // The cells it wrote: by the ids it remembers, else the code cell right below.
      const answer: number[] = [];
      const ids = c.wrote ?? [];
      if (ids.length) {
        for (let j = i + 1; j < limit; j++) if (ids.includes(cells[j].id) && cells[j].kind !== 'prompt') answer.push(j);
      } else if (i + 1 < limit && cells[i + 1].kind === 'code') answer.push(i + 1);
      const parts: string[] = [];
      for (const j of answer) {
        consumed.add(j);
        const a = cells[j];
        if (a.kind === 'result' && !a.noContext && a.summary?.trim()) { parts.push(`Result ${a.id}:\n${a.summary.trim()}`); continue; }
        if (a.noContext || !a.source.trim()) continue;
        // A layout it wrote is told as a layout cell is (its name, areas and failing checks), so a prompt can fix it.
        parts.push(a.kind === 'markdown' ? `Note:\n${a.source.trim()}` : a.kind === 'layout' ? layoutSummary(a) : fence(a.source));
      }
      const req = `Request: ${c.source.trim()}`;
      const firstCode = answer.map((j) => cells[j]).find((a) => a.kind === 'code' && a.source.trim());
      entries.push({
        full: parts.length ? `${req}\nAnswer:\n${parts.join('\n')}` : req,
        short: firstCode ? `Request: ${firstLine(c.source)}\nAnswer: ${firstLine(firstCode.source)} …` : `Request: ${firstLine(c.source)}`,
      });
    } else {
      entries.push({ full: `Code:\n${fence(c.source)}`, short: `Code: ${firstLine(c.source)} …` });
    }
  }
  const kept: string[] = [];
  let used = 0;
  let shrinking = false;
  let dropped = 0;
  for (let i = entries.length - 1; i >= 0; i--) {
    const e = entries[i];
    let text: string | null = null;
    if (!shrinking && used + e.full.length + 2 <= budget) text = e.full;
    else {
      shrinking = true;
      if (used + e.short.length + 2 <= budget) text = e.short;
    }
    if (text === null) { dropped++; continue; }
    used += text.length + 2;
    kept.push(text);
  }
  kept.reverse();
  if (dropped) kept.unshift(`(${dropped} earlier ${dropped === 1 ? 'cell' : 'cells'} left out to fit the model)`);
  return kept.join('\n\n');
}

/** One cell of an answer made of several cells; a layout cell (docs/plan-space-layout.md, stage 4) may name its id. */
export interface AnswerPart { kind: 'code' | 'markdown' | 'result' | 'layout'; source: string; id?: string }

/** Split a model's answer at its `# %%` markers into cells (a plain answer is one code cell). */
export function splitAnswer(code: string): AnswerPart[] {
  const parts: AnswerPart[] = parseNotebook(code).map((c) => (
    c.kind === 'layout'
      ? { kind: 'layout' as const, source: c.source, ...(hasMarkerId(code, c.id) ? { id: c.id } : {}) }
      : { kind: c.kind === 'markdown' || c.kind === 'result' ? c.kind : 'code', source: c.source }));
  while (parts.length > 1 && parts[parts.length - 1].kind !== 'result' && !parts[parts.length - 1].source.trim()) parts.pop();
  return parts.length ? parts : [{ kind: 'code', source: '' }];
}

/** Whether the answer's text gave a cell this id on its marker (parseNotebook makes one up otherwise). */
function hasMarkerId(code: string, id: string): boolean {
  return new RegExp(`^#\\s*%%.*\\bid="${id.replace(/[^A-Za-z0-9_-]/g, '')}"`, 'm').test(code);
}

/**
 * Put an answer's cells right below the prompt `promptId`, in place of the `owned` cells it wrote before
 * (an owned cell of the same kind at the same position keeps its id). The prompt remembers the new ids.
 * A layout part naming the id of a layout cell the prompt did not write (one above it: "fix the failing checks")
 * rewrites that cell in place; naming a free id, the new cell takes it, so the code below finds it by its name.
 */
export function applyAnswer(
  cells: readonly NotebookCell[],
  promptId: string,
  owned: readonly string[],
  parts: readonly AnswerPart[],
): { cells: NotebookCell[]; ids: string[] } {
  const pIdx = cells.findIndex((c) => c.id === promptId);
  if (pIdx < 0) return { cells: [...cells], ids: [...owned] };
  const old = new Map(cells.filter((c) => owned.includes(c.id)).map((c) => [c.id, c]));
  let rest = cells.filter((c) => !old.has(c.id));
  // Layout parts that rewrite a layout cell outside the answer, in place.
  const inPlace = new Map<string, string>();
  for (const part of parts) {
    if (part.kind === 'layout' && part.id && !old.has(part.id) && rest.some((c) => c.id === part.id && c.kind === 'layout' && c.id !== promptId)) {
      inPlace.set(part.id, part.source);
    }
  }
  if (inPlace.size) {
    rest = rest.map((c) => (inPlace.has(c.id) && c.source !== inPlace.get(c.id)
      ? { ...c, source: inPlace.get(c.id)!, stale: c.layout || c.execCount != null ? true : c.stale } : c));
    parts = parts.filter((p) => !(p.kind === 'layout' && p.id && inPlace.has(p.id)));
  }
  const taken = new Set(rest.map((c) => c.id));
  const made: NotebookCell[] = parts.map((part, i) => {
    const prev = old.get(owned[i] ?? '');
    if (prev && prev.kind === part.kind) {
      taken.add(prev.id);
      return prev.source === part.source ? prev : { ...prev, source: part.source, stale: prev.execCount != null ? true : prev.stale };
    }
    const cell = createCell(part.kind, part.source, taken);
    if (part.id && isValidCellId(part.id) && !taken.has(part.id) && !old.has(part.id)) cell.id = part.id;
    else if (part.id && prev?.id === part.id) cell.id = part.id;
    taken.add(cell.id);
    return cell;
  });
  // A layout cell right below the prompt, rewritten in place: the answer's other cells (the code that builds it) go after it,
  // so a Run all reads the layout before building it (docs/plan-space-layout.md, stage 6).
  const below = rest.findIndex((c) => c.id === promptId) + 1;
  const at = rest[below] && inPlace.has(rest[below].id) ? below + 1 : below;
  const ids = made.map((c) => c.id);
  const next = [...rest.slice(0, at), ...made, ...rest.slice(at)].map((c) => (c.id === promptId ? { ...c, wrote: ids } : c));
  return { cells: next, ids };
}

/** The cells the prompt at `promptIndex` wrote last time and still owns: its remembered ids, in a run right below it; else the code cell right below. */
export function ownedAnswerIds(cells: readonly NotebookCell[], promptIndex: number): string[] {
  const wrote = cells[promptIndex]?.wrote ?? [];
  const ids: string[] = [];
  // Past a layout cell right below the prompt that the answer rewrote in place (applyAnswer puts the rest after it).
  const start = cells[promptIndex + 1]?.kind === 'layout' && !wrote.includes(cells[promptIndex + 1].id) && wrote.includes(cells[promptIndex + 2]?.id ?? '') ? promptIndex + 2 : promptIndex + 1;
  for (let j = start; j < cells.length && wrote.includes(cells[j].id); j++) ids.push(cells[j].id);
  if (ids.length) return ids;
  const t = targetCodeCellIndex(cells, promptIndex);
  return t === null ? [] : [cells[t].id];
}

/** Give a cell a new id: `[A-Za-z0-9_-]+`, unique in the notebook. A prompt's remembered ids follow it. */
export function renameCellId(cells: readonly NotebookCell[], id: string, to: string): { cells: NotebookCell[]; error?: 'invalid' | 'taken' } {
  if (!isValidCellId(to)) return { cells: [...cells], error: 'invalid' };
  if (to !== id && cells.some((c) => c.id === to)) return { cells: [...cells], error: 'taken' };
  return {
    cells: cells.map((c) => {
      const w = c.wrote?.includes(id) ? c.wrote.map((x) => (x === id ? to : x)) : c.wrote;
      return c.id === id ? { ...c, id: to, marked: true, wrote: w } : w !== c.wrote ? { ...c, wrote: w } : c;
    }),
  };
}

/** Insert a new cell at `index` (clamped). */
export function insertCellAt(cells: readonly NotebookCell[], index: number, cell: NotebookCell): NotebookCell[] {
  const at = Math.max(0, Math.min(cells.length, index));
  return [...cells.slice(0, at), cell, ...cells.slice(at)];
}

/** Move a cell from `index` by `delta` (-1 up, +1 down). */
export function moveCell(cells: readonly NotebookCell[], index: number, delta: -1 | 1): NotebookCell[] {
  const to = index + delta;
  if (index < 0 || index >= cells.length || to < 0 || to >= cells.length) return [...cells];
  const next = [...cells];
  const [item] = next.splice(index, 1);
  next.splice(to, 0, item);
  return next;
}

/** Remove a cell by id, ensuring at least one code cell remains. */
export function removeCell(cells: readonly NotebookCell[], id: string): NotebookCell[] {
  const next = cells.filter((c) => c.id !== id);
  return next.length ? next : [createCell('code', '')];
}
