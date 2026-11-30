import { beforeEach, describe, expect, it, vi } from 'vitest';

// Forum topic 320: a project said nothing while it saved, a failed save's message went in four seconds, and the window could
// close (taking the engine with it) while the file was being written.
const calls: { method: string; resolve: (v: unknown) => void; reject: (e: Error) => void }[] = [];
vi.mock('./session', async (orig) => {
  const real = await orig<typeof import('./session')>();
  return {
    ...real,
    engineInBrowser: false,
    engine: { ...real.engine, call: (method: string) => new Promise((resolve, reject) => { calls.push({ method, resolve, reject }); }) },
  };
});

const { saveProject, saveDone } = await import('./files');
const { useSession } = await import('./session');
const { useUi } = await import('../app/store');

const flush = () => new Promise((r) => setTimeout(r, 0));

describe('saving the project on the desktop (forum topic 320)', () => {
  beforeEach(() => {
    calls.length = 0;
    useSession.setState({ doc: { ...(useSession.getState().doc ?? {}), path: '/projects/house.lapin', dirty: true } as never });
    useUi.setState({ notice: null, noticeStays: false });
  });

  it('says it is saving until the file is written, then that it saved', async () => {
    const saved = saveProject();
    await flush();
    expect(calls.map((c) => c.method)).toEqual(['project.save']);
    expect(useUi.getState()).toMatchObject({ notice: 'Saving the project…', noticeStays: true });
    calls[0].resolve({});
    expect(await saved).toBe(true);
    expect(useUi.getState()).toMatchObject({ notice: 'Saved house.', noticeStays: false });
  });

  it('keeps a failed save\'s message until it is closed', async () => {
    const saved = saveProject();
    await flush();
    calls[0].reject(new Error('Access to the path is denied.'));
    expect(await saved).toBe(false);
    expect(useUi.getState()).toMatchObject({ notice: 'Access to the path is denied.', noticeStays: true });
  });

  it('lets the window wait for a save on its way, and a second save wait for the first', async () => {
    const first = saveProject();
    await flush();
    let done = false;
    void saveDone().then(() => { done = true; });
    const second = saveProject();
    await flush();
    expect(calls).toHaveLength(1);
    expect(done).toBe(false);
    calls[0].resolve({});
    await first;
    await flush();
    expect(done).toBe(true);
    expect(calls).toHaveLength(2);
    calls[1].resolve({});
    expect(await second).toBe(true);
    expect(await saveDone()).toBe(true);
  });
});
