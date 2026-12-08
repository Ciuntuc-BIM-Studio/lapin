/**
 * The Text tools ask for their words in Lapin's own box (in-app report #255): the desktop app on macOS runs in WKWebView,
 * where window.prompt answers null without showing anything (wry gives no text panel), so a Text placed nothing there.
 */

import { beforeEach, describe, expect, it, vi } from 'vitest';

const engine = vi.hoisted(() => ({ execute: vi.fn(), undo: vi.fn(), query: vi.fn(), useSession: Object.assign(() => null, { getState: () => ({ nodes: new Map() }), setState: () => undefined, subscribe: () => () => undefined }) }));
vi.mock('../../engine/session', () => engine);
const asked = vi.hoisted(() => ({ askText: vi.fn() }));
vi.mock('../../shell/AskBox', async (orig) => ({ ...(await orig<typeof import('../../shell/AskBox')>()), askText: asked.askText }));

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
  asked.askText.mockReset();
  // WKWebView without a text panel: the browser's own box answers nothing.
  vi.stubGlobal('prompt', () => null);
});

describe('Text, Text box and Leader note (in-app report #255)', () => {
  it('place what is typed in Lapin\'s box, not the browser\'s prompt', async () => {
    asked.askText.mockResolvedValue('Hello');
    await toolOf('drafting.text').complete!({ points: [{ x: 1, y: 2 }] } as never, ctx);
    expect(engine.execute).toHaveBeenCalledWith('drafting.addText', expect.objectContaining({ viewId: 'v', at: [1, 2], text: 'Hello' }));
    await toolOf('drafting.textBox').complete!({ points: [{ x: 0, y: 0 }, { x: 2, y: 1 }] } as never, ctx);
    expect(engine.execute).toHaveBeenLastCalledWith('drafting.addText', expect.objectContaining({ at: [0, 1], width: 2, text: 'Hello' }));
    await leaderNote.complete!({ points: [{ x: 0, y: 0 }, { x: 3, y: 3 }] } as never, ctx);
    expect(engine.execute).toHaveBeenLastCalledWith('drafting.addText', expect.objectContaining({ at: [3, 3], text: 'Hello', leader: [[0, 0]] }));
    expect(asked.askText).toHaveBeenCalledTimes(3);
  });

  it('place nothing when the box is dropped or left empty', async () => {
    asked.askText.mockResolvedValueOnce(null).mockResolvedValueOnce('   ');
    await toolOf('drafting.text').complete!({ points: [{ x: 1, y: 2 }] } as never, ctx);
    await toolOf('drafting.text').complete!({ points: [{ x: 1, y: 2 }] } as never, ctx);
    expect(engine.execute).not.toHaveBeenCalled();
  });
});
