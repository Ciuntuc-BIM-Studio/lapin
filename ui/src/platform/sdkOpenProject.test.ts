import { describe, expect, it, vi } from 'vitest';

// SDK 1.4's openProject: the project at a path opened in this window as File → Open does it (engine/files.ts `openProject`), true
// when it opened. The browser edition has no paths: it refuses, and a missing path is refused before anything is asked.
describe('the SDK\'s openProject', () => {
  it('is part of SDK 1.4', async () => {
    const { SDK_VERSION } = await import('./sdkVersion');
    expect(SDK_VERSION.major).toBe(1);
    expect(SDK_VERSION.minor).toBeGreaterThanOrEqual(4);
    const { sdk } = await import('./sdk');
    expect(typeof sdk.openProject).toBe('function');
  });

  it('refuses outside the desktop app and without a path, and asks nothing of the engine then', async () => {
    vi.resetModules();
    const open = vi.fn(async () => true);
    vi.doMock('../engine/files', async (orig) => ({ ...(await orig<typeof import('../engine/files')>()), isDesktop: () => false, openProject: open }));
    const { sdk } = await import('./sdk');
    await expect(sdk.openProject('C:\p\House.lapin')).rejects.toThrow(/desktop/i);
    expect(open).not.toHaveBeenCalled();
    vi.doUnmock('../engine/files');
  });

  it('hands the path to the app\'s own open and tells whether it opened', async () => {
    vi.resetModules();
    const open = vi.fn(async (p?: string) => p === 'C:\p\House.lapin');
    vi.doMock('../engine/files', async (orig) => ({ ...(await orig<typeof import('../engine/files')>()), isDesktop: () => true, openProject: open }));
    const { sdk } = await import('./sdk');
    await expect(sdk.openProject('C:\p\House.lapin')).resolves.toBe(true);
    await expect(sdk.openProject('C:\p\Other.lapin')).resolves.toBe(false);
    await expect(sdk.openProject('  ')).rejects.toThrow(/which/i);
    expect(open.mock.calls.map((c) => c[0])).toEqual(['C:\p\House.lapin', 'C:\p\Other.lapin']);
    vi.doUnmock('../engine/files');
  });
});
