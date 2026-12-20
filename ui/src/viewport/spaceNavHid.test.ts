import { afterEach, describe, expect, it, vi } from 'vitest';

/** A fake WebHID: one device the browser already allowed, its listeners counted. */
function fakeHid() {
  const listeners = { connect: 0, disconnect: 0 };
  const reports = new Set<unknown>();
  const device = {
    productName: 'Test mouse', vendorId: 0x256f, opened: false,
    collections: [{ usagePage: 1, usage: 8 }],
    open: vi.fn(async () => { device.opened = true; }),
    close: vi.fn(async () => { device.opened = false; }),
    addEventListener: (_: string, f: unknown) => { reports.add(f); },
    removeEventListener: (_: string, f: unknown) => { reports.delete(f); },
  };
  const hid = {
    getDevices: async () => [device],
    requestDevice: async () => [device],
    addEventListener: (type: 'connect' | 'disconnect') => { listeners[type]++; },
  };
  return { hid, device, listeners, reports };
}

afterEach(() => { vi.unstubAllGlobals(); vi.resetModules(); });

describe('spaceNav and WebHID', () => {
  it('follows connect and disconnect once, however many views resume it, with one report listener', async () => {
    const f = fakeHid();
    vi.stubGlobal('navigator', { hid: f.hid });
    const { resumeSpaceNav, disconnectSpaceNav, connectSpaceNav, useSpaceNav } = await import('./spaceNav');
    await resumeSpaceNav();
    await resumeSpaceNav();
    await resumeSpaceNav();
    expect(f.listeners).toEqual({ connect: 1, disconnect: 1 });
    expect(f.reports.size).toBe(1);
    expect(useSpaceNav.getState().status).toBe('connected');
    await disconnectSpaceNav();
    expect(f.reports.size).toBe(0);
    await connectSpaceNav();
    await connectSpaceNav();
    expect(f.reports.size).toBe(1);
  });
});
