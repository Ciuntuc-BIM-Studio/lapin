import { afterEach, describe, expect, it, vi } from 'vitest';

// SDK 1.4's openProject: the project at a path opened in this window as File → Open does it (engine/files.ts `openProject`), true
// when it opened. The browser edition has no paths and a guest of a shared session never changes the host's project: both are
// refused, as are a missing path and a file File → Open would not offer, before anything is asked of the user or the engine.
async function sdkWith(opts: { desktop: boolean; guest?: boolean; open: (p?: string) => Promise<boolean> }) {
  vi.resetModules();
  vi.doMock('../engine/files', async (orig) => ({ ...(await orig<typeof import('../engine/files')>()), isDesktop: () => opts.desktop, openProject: opts.open }));
  vi.doMock('../engine/share', async (orig) => ({ ...(await orig<typeof import('../engine/share')>()), isGuest: () => !!opts.guest }));
  return (await import('./sdk')).sdk;
}

afterEach(() => { vi.doUnmock('../engine/files'); vi.doUnmock('../engine/share'); });

describe('the SDK\'s openProject', () => {
  it('is part of SDK 1.4', async () => {
    const { SDK_VERSION } = await import('./sdkVersion');
    expect(SDK_VERSION.major).toBe(1);
    expect(SDK_VERSION.minor).toBeGreaterThanOrEqual(4);
    const { sdk } = await import('./sdk');
    expect(typeof sdk.openProject).toBe('function');
  });

  it('refuses outside the desktop app and asks nothing of the engine then', async () => {
    const open = vi.fn(async () => true);
    const sdk = await sdkWith({ desktop: false, open });
    await expect(sdk.openProject('C:/p/House.lapin')).rejects.toThrow(/desktop/i);
    expect(open).not.toHaveBeenCalled();
  });

  it('refuses a guest of a shared session', async () => {
    const open = vi.fn(async () => true);
    const sdk = await sdkWith({ desktop: true, guest: true, open });
    await expect(sdk.openProject('C:/p/House.lapin')).rejects.toThrow(/host/i);
    expect(open).not.toHaveBeenCalled();
  });

  it('refuses a file File → Open would not offer', async () => {
    const open = vi.fn(async () => true);
    const sdk = await sdkWith({ desktop: true, open });
    await expect(sdk.openProject('/Users/me/.ssh/id_rsa')).rejects.toThrow(/not a lapin project/i);
    await expect(sdk.openProject('C:/p/House.ifc')).rejects.toThrow(/not a lapin project/i);
    expect(open).not.toHaveBeenCalled();
  });

  it('hands the path to the app\'s own open and tells whether it opened', async () => {
    const open = vi.fn(async (p?: string) => p === 'C:/p/House.lapin');
    const sdk = await sdkWith({ desktop: true, open });
    await expect(sdk.openProject('C:/p/House.lapin')).resolves.toBe(true);
    await expect(sdk.openProject('C:/p/Other.LAPIN')).resolves.toBe(false);
    await expect(sdk.openProject('/p/Page.html')).resolves.toBe(false);
    await expect(sdk.openProject('  ')).rejects.toThrow(/which/i);
    expect(open.mock.calls.map((c) => c[0])).toEqual(['C:/p/House.lapin', 'C:/p/Other.LAPIN', '/p/Page.html']);
  });
});
