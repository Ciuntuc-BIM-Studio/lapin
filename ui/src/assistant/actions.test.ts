import { beforeEach, describe, expect, it, vi } from 'vitest';

// The engine's edit, as the session sends it: recorded here, answered as edit.batch answers (one result a step).
const executed: { command: string; args: Record<string, unknown> }[] = [];
vi.mock('../engine/session', async (importOriginal) => {
  const real = await importOriginal<typeof import('../engine/session')>();
  return {
    ...real,
    execute: vi.fn(async (command: string, args: Record<string, unknown>) => {
      executed.push({ command, args });
      return (args.steps as unknown[]).map((_, i) => ({ step: i }));
    }),
  };
});

import type { NodeDto } from '../engine/protocol';
import { useSession } from '../engine/session';
import type { ProposedAction, StandardTable } from './changeset';
import type { AssistantToolSet } from './contract';
import { useAssistantSettings, type OllamaMessage, type OllamaTransport } from './ollama';
import { applyChanges, newChat, rejectChanges, send, toggleActionRow, useAssistant } from './store';
import type { ToolContext } from './tools';

const node = (id: string, type: string): NodeDto => ({ id, type, name: id, parentId: null, px: 0, py: 0, props: {}, editable: true, module: 'architecture', storeyId: 's0' });
const TABLE: StandardTable = { own: 'Lapin_Parameters', reserved: [], sets: [] };

/** A module's tools: one that proposes two elements (as the scan's does), never running anything. */
function moduleTools(applied: unknown[]): AssistantToolSet {
  return {
    id: 'scan',
    prompt: 'Scan to BIM. Propose, never apply.',
    defs: [{ type: 'function', function: { name: 'scan_propose_accept', description: 'Propose candidates as elements; not applied.', parameters: { type: 'object', properties: {} } } }],
    async run() {
      const action: ProposedAction = {
        key: 'scan-accept-1', title: 'Elements from the scan',
        rows: [{ key: 'w0', label: 'Wall', detail: '4.20 m', accepted: true }, { key: 'w1', label: 'Wall', detail: '3.00 m', accepted: true }],
        step: (ticked) => (ticked.length ? { command: 'scan.accept', args: { candidates: ticked } } : null),
        applied: (r) => { applied.push(r); },
      };
      return { content: JSON.stringify({ proposed: 2 }), summary: 'Proposed 2 element(s) from the scan', actions: [action] };
    },
  };
}

const ctxOf = (sets: AssistantToolSet[]): ToolContext => ({
  model: { nodes: new Map([['e1', node('e1', 'IfcWall')]]), relations: new Map() }, selection: [],
  standard: async () => TABLE, quantities: async () => ({}), scheduleCsv: async () => null, toolSets: sets,
});

/** A model that calls the module's tool once, then answers. */
function scripted(seen: OllamaMessage[][]): OllamaTransport {
  let round = 0;
  return {
    json: async () => ({}),
    stream: async (_base, _path, body, onChunk) => {
      seen.push((body as { messages: OllamaMessage[] }).messages);
      if (round++ === 0) onChunk({ message: { role: 'assistant', content: '', tool_calls: [{ function: { name: 'scan_propose_accept', arguments: {} } }] } });
      else onChunk({ message: { role: 'assistant', content: 'They wait in Proposed changes.' } });
      onChunk({ done: true });
    },
  };
}

beforeEach(() => {
  executed.length = 0;
  newChat();
  rejectChanges();
  useAssistantSettings.setState({ url: 'http://127.0.0.1:11434', model: 'm' });
  useSession.setState({ error: null });
});

describe('proposals of a module\'s tools in the assistant (Scan to BIM, S3)', () => {
  it('the system prompt carries the module\'s rules, the changeset its rows, and nothing is executed until Apply', async () => {
    const applied: unknown[] = [];
    const seen: OllamaMessage[][] = [];
    await send('Detect and propose the walls.', { transport: scripted(seen), ctx: ctxOf([moduleTools(applied)]) });
    expect(seen[0]![0]!.content).toContain('Scan to BIM. Propose, never apply.');
    const s = useAssistant.getState();
    expect(s.actions).toHaveLength(1);
    expect(s.entries.at(-1)!.proposals).toBe(2);
    expect(executed).toEqual([]);

    // The user unticks one wall and applies: one edit, named, one undo step; the module hears what its step returned.
    toggleActionRow('scan-accept-1', 'w1');
    expect(await applyChanges()).toBe(true);
    expect(executed).toEqual([{ command: 'edit.batch', args: { steps: [{ command: 'scan.accept', args: { candidates: ['w0'] } }], label: 'Elements from the scan' } }]);
    expect(applied).toEqual([{ step: 0 }]);
    expect(useAssistant.getState().actions).toEqual([]);
  });

  it('a question asked once the module\'s tools are gone (no cloud) gets the assistant\'s rules only', async () => {
    const seen: OllamaMessage[][] = [];
    await send('Detect the walls.', { transport: scripted(seen), ctx: ctxOf([moduleTools([])]) });
    const later: OllamaMessage[][] = [];
    await send('And now?', { transport: scripted(later), ctx: ctxOf([]) });
    expect(later[0]![0]!.content).not.toContain('Scan to BIM.');
    // The conversation is kept, only its system prompt follows the tools there are.
    expect(later[0]!.filter((m) => m.role === 'user').map((m) => m.content)).toEqual(['Detect the walls.', 'And now?']);
  });

  it('Reject empties the proposed elements too, and Apply with nothing ticked does nothing', async () => {
    await send('Propose.', { transport: scripted([]), ctx: ctxOf([moduleTools([])]) });
    toggleActionRow('scan-accept-1', 'w0');
    toggleActionRow('scan-accept-1', 'w1');
    expect(await applyChanges()).toBe(false);
    expect(executed).toEqual([]);
    rejectChanges();
    expect(useAssistant.getState().actions).toEqual([]);
  });
});
