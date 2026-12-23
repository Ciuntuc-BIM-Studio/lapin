/**
 * The assistant's conversation and its changeset (docs/plan-assistant.md), kept
 * while the panel is closed or switched away from; New chat starts over.
 * The tools read the session (the model as the engine last sent it) and ask
 * the engine for quantities and schedules; Apply writes the accepted values
 * as one engine edit (one undo step).
 */

import { create } from 'zustand';
import { engine, execute, query, useSession } from '../engine/session';
import { notify, useUi } from '../app/store';
import { isDesktop } from '../engine/files';
import { changesetSteps, liveRows, mergeActions, mergeRows, type ChangeRow, type ProposedAction, type StandardTable } from './changeset';
import { assistantToolSets } from '../platform/modules';
import { cleanText, runTurn, systemPrompt } from './loop';
import { useLang } from '../i18n';
import { fetchTransport, shellTransport, transportFor, useAssistantSettings, type OllamaMessage, type OllamaTransport } from './ollama';
import type { QuantitySet, Table, ToolContext } from './tools';

/** A step the assistant took, shown in one line ("Listed 12 of 12 · IfcDoor"). */
export interface ToolTrace { name: string; summary: string; error?: boolean; /** The arguments as the model sent them, shown on hover. */ args?: string }

export interface ChatEntry {
  role: 'user' | 'assistant';
  text: string;
  tools: ToolTrace[];
  tables: Table[];
  /** Proposals this answer made (the changeset holds them). */
  proposals?: number;
  error?: string;
  /** Tokens a second, the last round's. */
  speed?: number;
  /** The whole turn, in seconds. */
  seconds?: number;
}

export interface AssistantState {
  entries: ChatEntry[];
  /** What Ollama is sent: the system prompt, then the conversation with the tools' results. */
  history: OllamaMessage[];
  busy: boolean;
  changes: ChangeRow[];
  /** What the modules' tools proposed (elements from a scan), applied with the values as one edit. */
  actions: ProposedAction[];
}

export const useAssistant = create<AssistantState>(() => ({ entries: [], history: [], busy: false, changes: [], actions: [] }));

let controller: AbortController | null = null;
/** The turn running now: a turn New chat left behind writes nothing more. */
let turnId = 0;
let standardTable: Promise<StandardTable> | null = null;

const transport = (): OllamaTransport => (transportFor(location.origin, isDesktop()) === 'shell' ? shellTransport() : fetchTransport());

/** The tools' view of this session. */
function sessionContext(): ToolContext {
  const s = useSession.getState();
  return {
    model: { nodes: s.nodes, relations: s.relations },
    selection: useUi.getState().selected,
    standard: () => (standardTable ??= query<StandardTable>('params.standardSets').then((t) => {
      if (t) return t;
      standardTable = null; // asked again next time
      return { own: 'Lapin_Parameters', reserved: [], sets: [] };
    })),
    quantities: (ids) => engine.call<Record<string, QuantitySet[]>>('quantities.many', { ids }),
    scheduleCsv: (id) => query<string>('schedule.csv', { id }),
    toolSets: assistantToolSets(),
  };
}

function patchLast(f: (e: ChatEntry) => ChatEntry): void {
  const entries = [...useAssistant.getState().entries];
  entries[entries.length - 1] = f(entries[entries.length - 1]);
  useAssistant.setState({ entries });
}

/** Ask: the question goes to the model with the tools; its answer streams into the last entry. */
export async function send(text: string, deps: { transport?: OllamaTransport; ctx?: ToolContext } = {}): Promise<void> {
  const question = text.trim();
  const { url, model } = useAssistantSettings.getState();
  if (!question || useAssistant.getState().busy || !model) return;
  const s = useAssistant.getState();
  const language = ({ en: 'English', ro: 'Romanian', es: 'Spanish', de: 'German', fr: 'French', da: 'Danish', it: 'Italian', pl: 'Polish', pt: 'Brazilian Portuguese', 'pt-PT': 'European Portuguese', lo: 'Lao', zh: 'Simplified Chinese', el: 'Greek', sv: 'Swedish', th: 'Thai', ru: 'Russian', uk: 'Ukrainian', lt: 'Lithuanian', ja: 'Japanese', he: 'Hebrew', vi: 'Vietnamese' } as const)[useLang.getState().lang];
  const ctx = deps.ctx ?? sessionContext();
  // The system prompt as the tools are now (a point cloud linked since the last question brings the scan's tools and rules).
  const system: OllamaMessage = { role: 'system', content: systemPrompt(language, (ctx.toolSets ?? []).map((x) => x.prompt)) };
  const history: OllamaMessage[] = s.history.length ? [system, ...s.history.slice(1)] : [system];
  const asked: OllamaMessage = { role: 'user', content: question };
  useAssistant.setState({
    busy: true,
    entries: [...s.entries, { role: 'user', text: question, tools: [], tables: [] }, { role: 'assistant', text: '', tools: [], tables: [] }],
  });
  const turn = ++turnId;
  const current = () => turn === turnId;
  // Only this turn's answer is written, and only while it is the conversation's (New chat started another).
  const patch = (f: (e: ChatEntry) => ChatEntry) => { if (current()) patchLast(f); };
  const mine = new AbortController();
  controller = mine;
  const started = performance.now();
  // What the model says after a tool call starts a paragraph of its own.
  let afterTool = false;
  try {
    const added = await runTurn({
      transport: deps.transport ?? transport(), url, model, messages: [...history, asked], ctx, signal: mine.signal,
      onEvent: (e) => {
        if (!current()) return;
        if (e.type === 'text') { const gap = afterTool && useAssistant.getState().entries.at(-1)!.text ? '\n\n' : ''; afterTool = false; patch((x) => ({ ...x, text: x.text + gap + e.delta })); }
        else if (e.type === 'stats') patch((x) => ({ ...x, speed: e.seconds > 0 ? e.tokens / e.seconds : undefined }));
        else {
          const o = e.outcome;
          afterTool = true;
          patch((x) => ({
            ...x,
            tools: [...x.tools, { name: e.name, summary: o.summary, error: o.error, args: typeof e.args === 'string' ? e.args : JSON.stringify(e.args) }],
            tables: o.table && o.table.rows.length ? [...x.tables, o.table] : x.tables,
            proposals: o.proposals?.length || o.actions?.length ? (x.proposals ?? 0) + (o.proposals?.length ?? 0) + (o.actions ?? []).reduce((n, a) => n + a.rows.length, 0) : x.proposals,
          }));
          if (o.proposals?.length) useAssistant.setState((st) => ({ changes: mergeRows(st.changes, o.proposals!) }));
          if (o.actions?.length) useAssistant.setState((st) => ({ actions: mergeActions(st.actions, o.actions!) }));
        }
      },
    });
    if (current()) useAssistant.setState({ history: [...history, asked, ...added] });
  } catch (e) {
    if (current()) {
      patch((x) => ({ ...x, error: e instanceof Error ? e.message : String(e) }));
      // The question stays in the conversation only with an answer to it (what came before the failure), never alone.
      const said = useAssistant.getState().entries.at(-1)?.text ?? '';
      useAssistant.setState({ history: said ? [...history, asked, { role: 'assistant', content: cleanText(said) }] : history });
    }
  } finally {
    if (current()) {
      patch((x) => ({ ...x, seconds: (performance.now() - started) / 1000 }));
      controller = null;
      useAssistant.setState({ busy: false });
    }
  }
}

/** Stop the answer coming in (what came so far stays). */
export function stop(): void { controller?.abort(); }

/** A new conversation; the changeset stays until it is applied or rejected. */
export function newChat(): void {
  stop();
  // The turn under way (if any) is left behind: what it still brings is dropped.
  turnId++;
  controller = null;
  useAssistant.setState({ entries: [], history: [], busy: false });
}

export function toggleChange(key: string, accepted?: boolean): void {
  useAssistant.setState((s) => ({ changes: s.changes.map((c) => (c.key === key ? { ...c, accepted: accepted ?? !c.accepted } : c)) }));
}

export function toggleAll(accepted: boolean): void {
  useAssistant.setState((s) => ({
    changes: s.changes.map((c) => ({ ...c, accepted })),
    actions: s.actions.map((a) => ({ ...a, rows: a.rows.map((r) => ({ ...r, accepted })) })),
  }));
}

/** A row of a proposed action ticked or unticked. */
export function toggleActionRow(action: string, row: string): void {
  useAssistant.setState((s) => ({ actions: s.actions.map((a) => (a.key === action ? { ...a, rows: a.rows.map((r) => (r.key === row ? { ...r, accepted: !r.accepted } : r)) } : a)) }));
}

/** Write the accepted values: one engine edit, one undo step. The changeset empties when it went through. */
export async function applyChanges(): Promise<boolean> {
  // An element deleted since it was proposed is left out (said), so the rest still goes through.
  const { kept, dropped } = liveRows(useAssistant.getState().changes, (id) => useSession.getState().nodes.has(id));
  if (dropped.length) {
    useAssistant.setState({ changes: kept });
    notify(`${dropped.length} proposed change(s) left out: their element is no longer in the project.`);
  }
  const { actions } = useAssistant.getState();
  const { steps, owners } = changesetSteps(kept, actions);
  if (!steps.length) return false;
  // Values and proposed elements together: one edit, one undo step.
  const label = owners.find((o) => o)?.title;
  const result = await execute('edit.batch', label ? { steps, label } : { steps });
  if (useSession.getState().error) return false;
  useAssistant.setState({ changes: [], actions: [] });
  const results = Array.isArray(result) ? result : [];
  for (const [i, owner] of owners.entries()) if (owner?.applied) await owner.applied(results[i]);
  return true;
}

export function rejectChanges(): void { useAssistant.setState({ changes: [], actions: [] }); }

// Another project (opened, or a new one: its document changes, its version starts again): the proposals were for the last one.
useSession.subscribe((s, prev) => {
  const a = useAssistant.getState();
  if ((s.doc?.path !== prev.doc?.path || s.version < prev.version) && (a.changes.length || a.actions.length)) useAssistant.setState({ changes: [], actions: [] });
});
