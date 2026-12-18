import { beforeEach, describe, expect, it, vi } from 'vitest';

// The title block editor's "Logo or image…" (forum topic 562) picks a file and places it on the board as an opaque picture.
vi.mock('./session', () => ({
  activeStorey: () => null, engine: {}, engineInBrowser: false, execute: vi.fn(async () => ({ id: 'img1' })), restartEngine: vi.fn(),
  query: vi.fn(async () => ({ name: 'logo.svg', svg: '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 2 1"/>', width: 200, height: 100 })),
  useSession: Object.assign(() => null, { getState: () => ({ nodes: new Map() }) }),
}));
vi.mock('./svgRaster', async (orig) => ({ ...(await orig<typeof import('./svgRaster')>()), rasteriseSvg: vi.fn(async () => new Uint8Array([137, 80, 78, 71])) }));

function pick(name: string, bytes: Uint8Array) {
  const input: Record<string, unknown> = { style: {}, remove: () => undefined, click() { Object.defineProperty(this, 'files', { value: [{ name, arrayBuffer: async () => bytes.buffer }] }); (this.onchange as () => void)(); } };
  vi.stubGlobal('window', {});
  vi.stubGlobal('document', { createElement: () => input, body: { appendChild: (n: unknown) => n } });
}

describe('importLogo', () => {
  beforeEach(() => vi.clearAllMocks());

  it('places the picked picture on the board view, opaque', async () => {
    const { importLogo } = await import('./files');
    const { execute } = await import('./session');
    pick('logo.png', new Uint8Array([137, 80, 78, 71]));
    const id = await importLogo('view1', 0.03);
    expect(id).toBe('img1');
    expect(execute).toHaveBeenCalledWith('drafting.placeImage', expect.objectContaining({ name: 'logo.png', viewId: 'view1', width: 0.03, opacity: 1 }));
  });

  it('places an SVG as its safe text and a picture made at 600 dpi for its width on paper (decision PLACEHOLDER-SVG)', async () => {
    const { importLogo } = await import('./files');
    const { execute, query } = await import('./session');
    const { rasteriseSvg } = await import('./svgRaster');
    pick('logo.svg', new TextEncoder().encode('<svg/>'));
    expect(await importLogo('view1', 0.03)).toBe('img1');
    expect(query).toHaveBeenCalledWith('drafting.svgSource', expect.objectContaining({ name: 'logo.svg' }));
    // 30 mm at 600 dpi: 709 px wide, the SVG's 2 : 1 kept.
    expect(rasteriseSvg).toHaveBeenCalledWith(expect.stringContaining('<svg'), 709, 355, 200, 100);
    expect(execute).toHaveBeenCalledWith('drafting.placeImage', expect.objectContaining({
      name: 'logo.svg', data: 'iVBORw==', svg: '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 2 1"/>', viewId: 'view1', width: 0.03, opacity: 1,
    }));
  });
});
