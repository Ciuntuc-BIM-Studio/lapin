import { afterEach, describe, expect, it, vi } from 'vitest';

const call = vi.fn();
vi.mock('../../engine/session', async () => {
  const { create } = await import('zustand');
  const useSession = create(() => ({ nodes: new Map(), relations: [] as unknown[], doc: undefined as { path?: string } | undefined }));
  return { engine: { call: (...a: unknown[]) => call(...a) }, useSession };
});

import { useSession } from '../../engine/session';
import { cleanFolder, defaultFolder, keepSyncing, rememberFolder, rememberedFolder, sendToBlender, stopSyncing, SYNC_DEBOUNCE_MS, useBlenderSync } from './blenderSync';

const store = new Map<string, string>();
vi.stubGlobal('localStorage', { getItem: (k: string) => store.get(k) ?? null, setItem: (k: string, v: string) => void store.set(k, v) });

afterEach(() => { stopSyncing(); call.mockReset(); vi.useRealTimers(); });

describe('Send to Blender', () => {
  it('puts the folder beside the project, and none for a project not saved yet', () => {
    expect(defaultFolder('/Users/a/house.lapin')).toBe('/Users/a/blender-sync');
    expect(defaultFolder('C:\\work\\house.lapin')).toBe('C:\\work\\blender-sync');
    expect(defaultFolder(null)).toBeNull();
    expect(cleanFolder('  /x  ')).toBe('/x');
    expect(cleanFolder('   ')).toBeNull();
  });

  it('remembers the folder for each project', () => {
    rememberFolder('/a/one.lapin', '/blender/one');
    rememberFolder('/a/two.lapin', '/blender/two');
    expect(rememberedFolder('/a/one.lapin')).toBe('/blender/one');
    expect(rememberedFolder('/a/two.lapin')).toBe('/blender/two');
    expect(rememberedFolder('/a/three.lapin')).toBeNull();
  });

  it('writes now and says how many elements went, or what failed', async () => {
    call.mockResolvedValueOnce({ elements: 12 });
    expect(await sendToBlender('/f')).toBe(true);
    expect(call).toHaveBeenCalledWith('project.blenderSync', { folder: '/f' });
    expect(useBlenderSync.getState()).toMatchObject({ state: 'written', elements: 12, message: null });
    call.mockRejectedValueOnce(new Error('The folder is not writable.'));
    expect(await sendToBlender('/f')).toBe(false);
    expect(useBlenderSync.getState()).toMatchObject({ state: 'failed', message: 'The folder is not writable.' });
  });

  it('keeps syncing: writes at once, then once after a burst of changes', async () => {
    vi.useFakeTimers();
    call.mockResolvedValue({ elements: 1 });
    keepSyncing('/f');
    await vi.advanceTimersByTimeAsync(0);
    expect(call).toHaveBeenCalledTimes(1);
    expect(useBlenderSync.getState().keeping).toBe(true);
    useSession.setState({ nodes: new Map() });
    await vi.advanceTimersByTimeAsync(SYNC_DEBOUNCE_MS - 200);
    useSession.setState({ nodes: new Map() });
    await vi.advanceTimersByTimeAsync(SYNC_DEBOUNCE_MS - 200);
    expect(call).toHaveBeenCalledTimes(1);
    await vi.advanceTimersByTimeAsync(400);
    expect(call).toHaveBeenCalledTimes(2);
    stopSyncing();
    useSession.setState({ nodes: new Map() });
    await vi.advanceTimersByTimeAsync(SYNC_DEBOUNCE_MS * 2);
    expect(call).toHaveBeenCalledTimes(2);
    expect(useBlenderSync.getState().keeping).toBe(false);
  });

  it('stops when another project opens', async () => {
    vi.useFakeTimers();
    call.mockResolvedValue({ elements: 1 });
    keepSyncing('/f');
    await vi.advanceTimersByTimeAsync(0);
    useSession.setState({ doc: { path: '/other.lapin' } as never });
    expect(useBlenderSync.getState().keeping).toBe(false);
    useSession.setState({ doc: undefined as never });
  });
});
