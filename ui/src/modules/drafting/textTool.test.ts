/**
 * The Text tools take their words on the drawing, where the text goes (forum topic 409), never through the browser's prompt
 * (in-app report #255: the desktop app on macOS runs in WKWebView, where window.prompt answers null without showing anything).
 */

import { beforeEach, describe, expect, it, vi } from 'vitest';

const engine = vi.hoisted(() => ({ executeRewriters: new Set(), execute: vi.fn(), undo: vi.fn(), query: vi.fn(), useSession: Object.assign(() => null, { getState: () => ({ nodes: new Map() }), setState: () => undefined, subscribe: () => () => undefined }) }));
vi.mock('../../engine/session', () => engine);
const asked = vi.hoisted(() => ({ askInPlace: vi.fn() }));
vi.mock('../../viewport/inPlaceText/store', async (orig) => ({ ...(await orig<typeof import('../../viewport/inPlaceText/store')>()), askInPlace: asked.askInPlace }));

// The module list first: drafting's pulldowns (shell/pulldown) import it back (forum topic 439).
import '../../platform/modules';
import drafting from './index';
import { leaderNote } from './sheetAnnotations';
import type { ToolContext, ToolDef } from '../../platform/module';

/** A tool of the module by its id, wherever the ribbon has it. */
function toolOf(id: string): ToolDef {
  const seen = new Set<unknown>();
  const walk = (o: unknown): ToolDef | null => {
    if (!o || typeof o !== 'object' || seen.has(o)) return null;
    seen.add(o);
    if ((o as ToolDef).id === id && typeof (o as ToolDef).complete === 'function') return o as ToolDef;
    for (const v of Object.values(o)) { const t = walk(v); if (t) return t; }
    return null;
  };
  const t = walk(drafting);
  if (!t) throw new Error(`no tool ${id}`);
  return t;
}

const ctx = { viewId: 'v', execute: (c: string, a: Record<string, unknown>) => engine.execute(c, a) } as unknown as ToolContext;

beforeEach(() => {
  engine.execute.mockReset();
  engine.execute.mockResolvedValue({ id: 't' });
  asked.askInPlace.mockReset();
  // WKWebView without a text panel: the browser's own box answers nothing.
  vi.stubGlobal('prompt', () => null);
});

describe('Text, Text box and Leader note (in-app report #255, forum topic 409)', () => {
  it('place what is typed on the drawing, not in the browser\'s prompt', async () => {
    asked.askInPlace.mockResolvedValue({ text: 'Hello' });
    await toolOf('drafting.text').complete!({ points: [{ x: 1, y: 2 }] } as never, ctx);
    expect(engine.execute).toHaveBeenCalledWith('drafting.addText', expect.objectContaining({ viewId: 'v', at: [1, 2], text: 'Hello' }));
    await toolOf('drafting.textBox').complete!({ points: [{ x: 0, y: 0 }, { x: 2, y: 1 }] } as never, ctx);
    expect(engine.execute).toHaveBeenLastCalledWith('drafting.addText', expect.objectContaining({ at: [0, 1], width: 2, text: 'Hello' }));
    await leaderNote.complete!({ points: [{ x: 0, y: 0 }, { x: 3, y: 3 }] } as never, ctx);
    expect(engine.execute).toHaveBeenLastCalledWith('drafting.addText', expect.objectContaining({ at: [3, 3], text: 'Hello', leader: [[0, 0]] }));
    expect(asked.askInPlace).toHaveBeenCalledTimes(3);
    // The editor opens where the text goes: the point, the box's top left and width, the note's end.
    expect(asked.askInPlace.mock.calls.map((c) => c[0])).toEqual([
      expect.objectContaining({ viewId: 'v', at: { x: 1, y: 2 } }), expect.objectContaining({ at: { x: 0, y: 1 }, width: 2 }), expect.objectContaining({ at: { x: 3, y: 3 } })]);
  });

  it('carry the formatting and the box width dragged in the editor', async () => {
    asked.askInPlace.mockResolvedValue({ text: 'Hi there', rich: [{ runs: [{ t: 'Hi', b: true }, { t: ' there' }] }], width: 1.5 });
    await toolOf('drafting.text').complete!({ points: [{ x: 1, y: 2 }] } as never, ctx);
    expect(engine.execute).toHaveBeenCalledWith('drafting.addText', expect.objectContaining({ text: 'Hi there', rich: [{ runs: [{ t: 'Hi', b: true }, { t: ' there' }] }], width: 1.5 }));
  });

  it('place nothing when the box is dropped or left empty', async () => {
    asked.askInPlace.mockResolvedValueOnce(null).mockResolvedValueOnce({ text: '   ' });
    await toolOf('drafting.text').complete!({ points: [{ x: 1, y: 2 }] } as never, ctx);
    await toolOf('drafting.text').complete!({ points: [{ x: 1, y: 2 }] } as never, ctx);
    expect(engine.execute).not.toHaveBeenCalled();
  });
});
