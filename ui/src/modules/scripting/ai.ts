/**
 * AI code generation for Python notebook prompt cells using local Ollama models
 * (docs/plan-python-notebook.md). Engineered specifically so small local models
 * (e.g. gemma4:12b, qwen2.5-coder:7b/14b) produce reliable `lapinbim` code:
 *
 *   1. Proactive Smart Context Pack (contextPack.ts): bilingual RO+EN pre-retrieval
 *      of top 10 exact `lapin.*` signatures, top 2–3 verified cookbook recipes, live
 *      BIM model + selection attributes, and live Python kernel variables (`script.inspect`).
 *   2. Capability-aware tool loop: uses `search_catalogue` / `model_overview` only when
 *      the selected Ollama model supports tools (`/api/show` capabilities).
 *   3. Static pre-flight validator + 1-shot auto-repair (validate.ts): catches hallucinated
 *      command names or wrong keyword arguments and fixes them automatically before Run.
 *
 * Generated code is streamed into the target code cell and NEVER auto-executed.
 */

import { cleanText } from '../../assistant/loop';
import {
  checkStatus,
  defaultCodeModel,
  fetchTransport,
  shellTransport,
  transportFor,
  useAssistantSettings,
  type OllamaChunk,
  type OllamaMessage,
  type OllamaStatus,
  type OllamaToolCall,
  type OllamaTransport,
} from '../../assistant/ollama';
import { isDesktop } from '../../engine/files';
import { useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { type Catalogue } from './logic';
import { contextBudgetFor, promptContext, type NotebookCell } from './notebook';
import { buildContextPack, matchCatalogue, type KernelVar } from './contextPack';
import { formatRepairPrompt, validateLapinCode, type ValidationIssue } from './validate';
import {
  BRIEF_SYSTEM, briefFailures, briefHints, fixAnswerCuts, briefSummaryPrompt, briefTaskLines, checkLayoutParts, formatBriefRepairPrompt, formatLayoutRepairPrompt, injectBrief,
  isFixPrompt, isLayoutPrompt, LAYOUT_SYSTEM_RULES, layoutParts, layoutTaskHint, parseBriefLines, reconcileBrief, type LayoutVerdict,
} from './layoutPrompt';
import type { LayoutReadChecked } from '../architecture/spaceLayout/checks';

const MAX_TOOL_ROUNDS = 2;

export const NOTEBOOK_SYSTEM_PROMPT = `You are a Python coding assistant inside Lapin, a BIM modeller built on IFC.
You write concise, runnable Python code for a notebook cell using the pre-bound \`lapin\` package (\`lapinbim\`).
Rules:
- Output ONLY valid Python code (no prose outside comments).
- \`lapin\` is already imported and bound in the notebook namespace.
- Units are metres and degrees.
- The short API of \`lapinbim.easy\` is already imported: write \`wall((0, 0), (5, 0), h=3)\`, \`slab(points, t=20*cm)\`, \`column((x, y), h=2.8)\`, \`beam(a, b)\`, \`door(w, at=1.2)\`, \`window(w, at=3, sill=0.9)\`, \`room(points, name="Kitchen")\`, \`walls(storey="Ground floor")\`, \`selected(walls)\`, \`storey("Ground floor")\` and units as numbers (\`30*cm\`, \`12*kN/m\`) in preference to the long calls. They build on the current storey (the window's, else the Ground floor) unless \`storey=\` is given; never look a storey up just to pass it. Use the full \`lapin.<module>.<command>(...)\` only for what has no short form; there always pass \`storey_id\` explicitly (pick the storey with \`elevation == 0\` for Ground floor; \`storeys[0]\` may be Foundations at -1.5m).
- Use ONLY the exact \`lapin.<module>.<command>(...)\` signatures provided in the context (or found via \`search_catalogue\`). Never invent command or keyword argument names.
- Prefer variables already defined in the live Python kernel when relevant.
- Keep key dimensions as clean variables at the top of the cell so the cell is easy to tweak or convert to a Visual Graph.
- Normally answer with one code cell. Only when the task clearly has separate steps, separate cells with a line \`# %%\`; a text cell starts with \`# %% [markdown]\` and its lines start with \`# \`.
- The notebook above the prompt is given in order: earlier requests with the code that answered them, notes and code. Follow their style and reuse their variables.
- References picked in the model (\`name = lapin.ref.elements(...)\`, \`.edge\`, \`.face\`, \`.point\`) are variables already defined: use them by their names, never repeat their GlobalIds.`;

const CODE_TOOLS = [
  {
    type: 'function',
    function: {
      name: 'search_catalogue',
      description: 'Search Lapin commands and queries to get exact Python function names and keyword arguments.',
      parameters: {
        type: 'object',
        properties: {
          query: { type: 'string', description: 'English or Romanian BIM keywords (e.g. "wall", "column", "slab", "door", "roof").' },
        },
        required: ['query'],
      },
    },
  },
  {
    type: 'function',
    function: {
      name: 'model_overview',
      description: 'Get the open BIM model summary: storeys (id, name, elevation), element counts by class, and current selection.',
      parameters: { type: 'object', properties: {} },
    },
  },
];

/** Search the engine's command catalogue (bilingual RO+EN) and format matching calls as Python signatures. */
export function searchCatalogue(catalogue: Catalogue | null, query: string, limit = 15): string {
  if (!catalogue) return JSON.stringify({ error: 'Command catalogue is not loaded yet.' });
  const matches = matchCatalogue(catalogue, query, limit);
  return JSON.stringify({ matches, total: matches.length });
}

/** Compact summary of the open BIM model for code generation. */
export function modelOverview(): string {
  const nodes = useSession.getState().nodes;
  const storeys: { id: string; name: string; elevation: unknown }[] = [];
  const counts: Record<string, number> = {};
  for (const n of nodes.values()) {
    counts[n.type] = (counts[n.type] ?? 0) + 1;
    if (n.type === 'IfcBuildingStorey') {
      storeys.push({ id: n.id, name: n.name, elevation: n.props.elevation ?? 0 });
    }
  }
  const ui = useUi.getState();
  const selection = ui.selected.length ? ui.selected.slice(0, 20) : ui.selection ? [ui.selection] : [];
  return JSON.stringify({
    storeys,
    classes: counts,
    selectionCount: ui.selected.length || (ui.selection ? 1 : 0),
    selectionSample: selection,
  });
}

/** Strip markdown code fences from an LLM response to extract clean Python code. */
export function extractPythonCode(raw: string): string {
  const cleaned = cleanText(raw).trim();
  // An answer of several cells (`# %%` markers): keep the markers, drop the fences around the parts.
  if (/^#\s*%%/m.test(cleaned)) {
    return cleaned.split('\n').filter((l) => !/^\s*```/.test(l)).join('\n').replace(/\n+$/, '');
  }
  const fenced = /```(?:python|py)?\s*\n([\s\S]*?)(?:\n```|$)/i.exec(cleaned);
  if (fenced) return fenced[1].replace(/\n+$/, '');
  return cleaned.replace(/^```(?:python|py)?\s*/i, '').replace(/\s*```$/, '');
}

/** Pick the active Ollama transport for the current window. */
export function ollamaTransport(): OllamaTransport {
  const kind = transportFor(typeof window !== 'undefined' ? window.location.origin : '', isDesktop());
  return kind === 'shell' ? shellTransport() : fetchTransport();
}

/** Probe Ollama status and installed models for the notebook toolbar. */
export async function probeOllama(): Promise<OllamaStatus> {
  const s = useAssistantSettings.getState();
  const model = s.codeModel ?? s.model;
  return checkStatus(ollamaTransport(), s.url, model);
}

export interface GenerateCodeOptions {
  prompt: string;
  catalogue: Catalogue | null;
  contextAbove?: string;
  /** The notebook and the cell the context is taken above; turned into the transcript within the model's budget (decision 3501). */
  contextCells?: readonly NotebookCell[];
  contextCellId?: string;
  kernelVars?: readonly KernelVar[];
  currentCode?: string;
  errorText?: string;
  model?: string | null;
  /** Whether the chosen model supports tool calling (null/undefined: unknown, assume true). */
  supportsTools?: boolean | null;
  url?: string;
  transport?: OllamaTransport;
  signal?: AbortSignal;
  onCode: (code: string) => void;
  onStatus?: (status: string) => void;
  /**
   * The engine's reading of a layout's text (`architecture.readLayout`, docs/plan-space-layout.md stage 4): an answer's
   * layout cells are read with it before they stay, and repaired once when they do not read.
   */
  checkLayout?: (text: string) => Promise<LayoutReadChecked | null>;
}

export interface GenerateCodeResult {
  code: string;
  model: string;
  tokens?: number;
  seconds?: number;
  repaired?: number;
  remainingIssues?: ValidationIssue[];
  /** The answer's layout cells as the engine read them (after the repair round, when there was one). */
  layouts?: LayoutVerdict[];
  /** Whether the layout cells were repaired once. */
  layoutRepaired?: boolean;
  /** The brief, summarised (`brief …` lines put at the top of the layout cells), and what was corrected in it from the text. */
  brief?: string[];
  briefNotes?: string[];
  /** Whether the layout was repaired once against its brief (and the repair kept: fewer brief checks failing). */
  briefRepaired?: boolean;
  /** How many cuts had their positions counted again without a model (`fixCutCounts`). */
  cutsFixed?: number;
}

/**
 * Generate (or fix) Python code for a notebook cell using Ollama.
 * Injects the Smart Context Pack, runs optional tool lookup, validates against `session.catalogue`,
 * and performs 1-shot deterministic auto-repair if any hallucinated command or kwarg is found.
 */
export async function generateCellCode(opts: GenerateCodeOptions): Promise<GenerateCodeResult> {
  const settings = useAssistantSettings.getState();
  const url = opts.url ?? settings.url;
  const transport = opts.transport ?? ollamaTransport();
  let model = opts.model ?? settings.codeModel ?? settings.model;
  let supportsTools = opts.supportsTools;

  if (!model) {
    const status = await checkStatus(transport, url, null);
    if (!status.running) throw new Error(status.error || 'Ollama is not running: start it with `ollama serve` or the Ollama app.');
    model = defaultCodeModel(status.models);
    if (!model) throw new Error('Ollama has no model: install one with `ollama pull qwen3-coder:30b`.');
    if (supportsTools === undefined) supportsTools = status.tools;
  }

  const effectivePrompt = opts.errorText
    ? `${opts.prompt} ${opts.currentCode ?? ''} ${opts.errorText}`
    : opts.prompt;

  const contextAbove = opts.contextCells && opts.contextCellId
    ? promptContext(opts.contextCells, opts.contextCellId, contextBudgetFor(model), (id) => useSession.getState().nodes.get(id))
    : opts.contextAbove;
  // A layout's prompt (a brief, a plan, the checks of a layout above): the grammar, an example, and the rules for its cell.
  const layoutMode = !opts.errorText?.trim() && isLayoutPrompt(opts.prompt, contextAbove ?? '');
  const system = layoutMode ? `${NOTEBOOK_SYSTEM_PROMPT}\n${LAYOUT_SYSTEM_RULES}` : NOTEBOOK_SYSTEM_PROMPT;

  const pack = buildContextPack({
    prompt: effectivePrompt,
    catalogue: opts.catalogue,
    contextAbove,
    kernelVars: opts.kernelVars,
    layout: layoutMode,
  });

  const userParts: string[] = [];
  if (pack) userParts.push(pack);

  // A brief (not "fix the checks above"): the model summarises it as brief lines first (a short call), corrected by the counts
  // the text states; the layout must hold them, and the engine checks it does (docs/plan-space-layout.md, stage 6 follow-up).
  let brief: string[] = [];
  let briefNotes: string[] = [];
  if (layoutMode && opts.checkLayout && !isFixPrompt(opts.prompt, contextAbove ?? '') && !opts.signal?.aborted) {
    opts.onStatus?.('Summarising the brief…');
    let content = '';
    try {
      await transport.stream(
        url,
        '/api/chat',
        { model, messages: [{ role: 'system', content: BRIEF_SYSTEM }, { role: 'user', content: briefSummaryPrompt(opts.prompt) }], stream: true, think: false, options: { temperature: 0.1, num_ctx: 4096 } },
        (c: OllamaChunk) => { if (c.message?.content) content += c.message.content; },
        opts.signal,
      );
    } catch (e) {
      if (opts.signal?.aborted) throw e;
    }
    const r = reconcileBrief(parseBriefLines(content), briefHints(opts.prompt));
    brief = r.lines;
    briefNotes = r.notes;
  }

  if (opts.errorText?.trim()) {
    userParts.push(`Current cell code:\n\`\`\`python\n${opts.currentCode ?? ''}\n\`\`\`\n\nError to fix:\n\`\`\`\n${opts.errorText.trim()}\n\`\`\``);
    userParts.push(`Task: Fix the error above. ${opts.prompt ? `Additional instruction: ${opts.prompt}` : ''}`);
  } else {
    if (opts.currentCode?.trim()) {
      userParts.push(`Existing code in target cell (update or replace as needed):\n\`\`\`python\n${opts.currentCode.trim()}\n\`\`\``);
    }
    userParts.push(`Task: ${opts.prompt.trim()}${layoutMode ? `\n${layoutTaskHint(opts.prompt, contextAbove ?? '')}` : ''}${brief.length ? `\n${briefTaskLines(brief)}` : ''}`);
  }

  const messages: OllamaMessage[] = [
    { role: 'system', content: system },
    { role: 'user', content: userParts.join('\n\n') },
  ];

  const useTools = supportsTools !== false;
  let finalCode = '';
  let tokens: number | undefined;
  let seconds: number | undefined;

  const maxRounds = useTools ? MAX_TOOL_ROUNDS : 1;
  for (let round = 0; round < maxRounds; round++) {
    if (opts.signal?.aborted) break;
    opts.onStatus?.(round === 0 ? `Generating with ${model}…` : `Refining with ${model}…`);
    let content = '';
    const calls: OllamaToolCall[] = [];
    let failed: string | null = null;

    const body: Record<string, unknown> = {
      model,
      messages,
      stream: true,
      think: false,
      options: { temperature: 0.15, num_ctx: 16384 },
    };
    if (useTools) body.tools = CODE_TOOLS;

    await transport.stream(
      url,
      '/api/chat',
      body,
      (c: OllamaChunk) => {
        if (c.error) { failed = c.error; return; }
        const m = c.message;
        if (m?.content) {
          content += m.content;
          finalCode = extractPythonCode(content);
          opts.onCode(finalCode);
        }
        if (m?.tool_calls?.length) calls.push(...m.tool_calls);
        if (c.done && c.eval_count && c.eval_duration) {
          tokens = c.eval_count;
          seconds = c.eval_duration / 1e9;
        }
      },
      opts.signal,
    );

    if (failed) throw new Error(failed);
    if (opts.signal?.aborted) break;
    if (!calls.length) {
      finalCode = extractPythonCode(content);
      opts.onCode(finalCode);
      break;
    }

    messages.push({ role: 'assistant', content, tool_calls: calls });
    for (const call of calls) {
      const fn = call.function.name;
      const args = typeof call.function.arguments === 'string'
        ? (() => { try { return JSON.parse(call.function.arguments) as Record<string, unknown>; } catch { return {}; } })()
        : (call.function.arguments ?? {});
      opts.onStatus?.(`Looking up ${fn}…`);
      let result: string;
      if (fn === 'search_catalogue') result = searchCatalogue(opts.catalogue, String(args.query ?? ''));
      else if (fn === 'model_overview') result = modelOverview();
      else result = JSON.stringify({ error: `Unknown tool: ${fn}` });
      messages.push({ role: 'tool', tool_name: fn, content: result });
    }
  }

  // If tool rounds exhausted without final code, ask once more with no tools.
  if (!opts.signal?.aborted && !finalCode) {
    let content = '';
    messages.push({ role: 'user', content: 'Output only the final Python code now, with no tool calls.' });
    await transport.stream(
      url,
      '/api/chat',
      { model, messages, stream: true, think: false, options: { temperature: 0.15, num_ctx: 16384 } },
      (c: OllamaChunk) => {
        if (c.message?.content) {
          content += c.message.content;
          finalCode = extractPythonCode(content);
          opts.onCode(finalCode);
        }
      },
      opts.signal,
    );
  }

  // Layer 4: Static pre-flight validation + 1-shot deterministic auto-repair.
  let repaired = 0;
  let remainingIssues: ValidationIssue[] = [];
  if (!opts.signal?.aborted && finalCode && opts.catalogue) {
    const issues = validateLapinCode(finalCode, opts.catalogue);
    if (issues.length > 0) {
      opts.onStatus?.(`Repairing ${issues.length} call(s) to Lapin…`);
      let repairedContent = '';
      const repairMessages: OllamaMessage[] = [
        { role: 'system', content: system },
        { role: 'user', content: formatRepairPrompt(finalCode, issues) },
      ];
      await transport.stream(
        url,
        '/api/chat',
        { model, messages: repairMessages, stream: true, think: false, options: { temperature: 0.1, num_ctx: 16384 } },
        (c: OllamaChunk) => {
          if (c.message?.content) {
            repairedContent += c.message.content;
            const candidate = extractPythonCode(repairedContent);
            if (candidate) opts.onCode(candidate);
          }
        },
        opts.signal,
      );
      if (repairedContent.trim()) {
        finalCode = extractPythonCode(repairedContent);
        opts.onCode(finalCode);
        repaired = issues.length;
        remainingIssues = validateLapinCode(finalCode, opts.catalogue);
      }
    }
  }

  // The brief's lines at the top of every layout cell of the answer: the code's, whatever the model copied of them.
  const withBriefLines = (code: string) => (brief.length ? injectBrief(code, brief) : code);
  if (brief.length && finalCode && layoutParts(finalCode).length) {
    finalCode = withBriefLines(finalCode);
    opts.onCode(finalCode);
  }

  // Layer 5: the answer's layout cells read by the engine's parser; one repair round when they do not read.
  let layouts: LayoutVerdict[] | undefined;
  let layoutRepaired = false;
  let briefRepaired = false;
  let cutsFixed = 0;
  const check = opts.checkLayout;
  if (!opts.signal?.aborted && finalCode && check && layoutParts(finalCode).length) {
    const errors = (v: LayoutVerdict[]) => v.reduce((n, x) => n + x.errors.length, 0);
    const miscounted = (v: LayoutVerdict[]) => v.some((x) => x.errors.some((e) => /cuts in \d+ parts?, but \d+ (are|is) given/.test(e.message)));
    // An answer read; a cut whose positions do not match its parts (the commonest error of a small model, which its repair
    // round rarely fixes) counted again without a model, kept when it reads better.
    const read = async (code: string): Promise<{ code: string; v: LayoutVerdict[]; fixed: number }> => {
      const v = await checkLayoutParts(code, check);
      if (!miscounted(v)) return { code, v, fixed: 0 };
      const fix = fixAnswerCuts(code);
      if (!fix.fixed) return { code, v, fixed: 0 };
      const w = await checkLayoutParts(fix.answer, check);
      return errors(w) < errors(v) ? { code: fix.answer, v: w, fixed: fix.fixed } : { code, v, fixed: 0 };
    };
    const repairRound = async (prompt: string): Promise<string> => {
      let content = '';
      await transport.stream(
        url,
        '/api/chat',
        { model, messages: [{ role: 'system', content: system }, { role: 'user', content: prompt }], stream: true, think: false, options: { temperature: 0.1, num_ctx: 16384 } },
        (c: OllamaChunk) => { if (c.message?.content) content += c.message.content; },
        opts.signal,
      );
      return withBriefLines(extractPythonCode(content));
    };

    opts.onStatus?.('Reading the layout…');
    const first = await read(finalCode);
    layouts = first.v;
    cutsFixed = first.fixed;
    if (first.code !== finalCode) { finalCode = first.code; opts.onCode(finalCode); }
    if (errors(layouts) && !opts.signal?.aborted) {
      opts.onStatus?.('Repairing the layout…');
      const candidate = await repairRound(formatLayoutRepairPrompt(finalCode, layouts));
      if (candidate.trim() && layoutParts(candidate).length) {
        const again = await read(candidate);
        // The repair stays when it reads better (fewer errors) than the first answer.
        if (errors(again.v) < errors(layouts)) {
          finalCode = again.code;
          layouts = again.v;
          cutsFixed += again.fixed;
          opts.onCode(finalCode);
        }
        layoutRepaired = true;
      }
    }
    // The layout reads but does not hold what its brief asks: one round told what the brief asked and what the layout has.
    if (!opts.signal?.aborted && errors(layouts) === 0 && briefFailures(layouts).length) {
      opts.onStatus?.('Repairing the layout against the brief…');
      const lines = brief.length ? brief : layouts.flatMap((v) => v.read?.brief?.storeys.map((s) => s.text) ?? []);
      const candidate = await repairRound(formatBriefRepairPrompt(finalCode, layouts, lines));
      if (!opts.signal?.aborted && candidate.trim() && layoutParts(candidate).length) {
        const again = await read(candidate);
        // The repair stays when it still reads and fails fewer of the brief's checks.
        if (errors(again.v) === 0 && briefFailures(again.v).length < briefFailures(layouts).length) {
          finalCode = again.code;
          layouts = again.v;
          cutsFixed += again.fixed;
          opts.onCode(finalCode);
          briefRepaired = true;
        }
      }
    }
  }

  return {
    code: finalCode, model, tokens, seconds, repaired, remainingIssues, layouts, layoutRepaired,
    ...(brief.length ? { brief, briefNotes } : {}), briefRepaired, cutsFixed,
  };
}
