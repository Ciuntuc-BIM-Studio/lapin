/**
 * Reading the model after connecting (session.ts resync): the model is asked in the same breath as the engine's description, so a
 * project opened while the description is on its way is never sent twice (once as its diff, once as the snapshot asked after it:
 * 98 MB instead of 49 MB to open the scale guard's tower, decision 5325).
 */

import { describe, expect, it, vi } from 'vitest';

const calls: string[] = [];
const answers = new Map<string, (v: unknown) => void>();
const status: ((connected: boolean) => void)[] = [];

vi.mock('./client', () => ({
  EngineClient: class {
    retries = true;
    onDiff() {} onEvent() {} onSlow() {} notify() {}
    onStatus(l: (connected: boolean) => void) { status.push(l); }
    start() { return Promise.resolve(); }
    call(method: string) { calls.push(method); return new Promise((resolve) => answers.set(method, resolve)); }
  },
  engineUrl: () => Promise.resolve('ws://test'),
  LONG_TIMEOUT_MS: 1,
}));

import { connect, useSession } from './session';

describe('after connecting', () => {
  it('asks for the model together with the engine\'s description, before either answers', async () => {
    // Not the desktop app (no Tauri in the window).
    vi.stubGlobal('window', {});
    await connect();
    status.forEach((l) => l(true));
    // Both asked at once: a project opened meanwhile comes after the snapshot in the engine's queue, so the snapshot is the empty one.
    expect(calls).toContain('session.info');
    expect(calls).toContain('doc.snapshot');
    // Applied in their order: the description, then the model.
    answers.get('doc.snapshot')!({ version: 3, reset: true, nodes: [], removedNodes: [], render: [], renderRemoved: [], relations: [], removedRelations: [],
      state: { canUndo: false, canRedo: false, undoLabel: null, redoLabel: null, dirty: false, path: null, nodeCount: 0, edgeCount: 0 } });
    answers.get('session.info')!({ engineVersion: 'test', modules: [] });
    await vi.waitFor(() => expect(useSession.getState().version).toBe(3));
    expect(useSession.getState().info).toMatchObject({ engineVersion: 'test' });
    vi.unstubAllGlobals();
  });
});
