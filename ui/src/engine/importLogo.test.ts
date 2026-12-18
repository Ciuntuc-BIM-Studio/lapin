import { describe, expect, it, vi } from 'vitest';

// The title block editor's "Logo or image…" (forum topic 562) picks a file and places it on the board as an opaque picture.
vi.mock('./session', () => ({ activeStorey: () => null, engine: {}, engineInBrowser: false, execute: vi.fn(async () => ({ id: 'img1' })), restartEngine: vi.fn(), useSession: Object.assign(() => null, { getState: () => ({ nodes: new Map() }) }) }));

describe('importLogo', () => {
  it('places the picked picture on the board view, opaque', async () => {
    const { importLogo } = await import('./files');
    const { execute } = await import('./session');
    const bytes = new Uint8Array([137, 80, 78, 71]);
    const input: Record<string, unknown> = { style: {}, remove: () => undefined, click() { Object.defineProperty(this, 'files', { value: [{ name: 'logo.png', arrayBuffer: async () => bytes.buffer }] }); (this.onchange as () => void)(); } };
    vi.stubGlobal('window', {});
    vi.stubGlobal('document', { createElement: () => input, body: { appendChild: (n: unknown) => n } });
    const id = await importLogo('view1', 0.03);
    expect(id).toBe('img1');
    expect(execute).toHaveBeenCalledWith('drafting.placeImage', expect.objectContaining({ name: 'logo.png', viewId: 'view1', width: 0.03, opacity: 1 }));
  });
});
