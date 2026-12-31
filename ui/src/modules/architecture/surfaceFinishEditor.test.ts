import { beforeEach, describe, expect, it, vi } from 'vitest';

const sent: [string, unknown][] = [];
const answer: { v: Record<string, unknown> | null } = { v: null };
vi.mock('../../engine/session', async (orig) => ({ ...(await orig<typeof import('../../engine/session')>()), execute: async (c: string, a: unknown) => { sent.push([c, a]); return c === 'architecture.createSurfaceFinishType' ? { id: 'sf1' } : null; } }));
vi.mock('../../shell/AskBox', async (orig) => ({ ...(await orig<typeof import('../../shell/AskBox')>()), ask: async () => answer.v }));

import { editSurfaceFinish, finishLayersText, parseFinishLayers, usePainter } from './finishPainter';

describe("a surface finish of the user's own (architecture.createSurfaceFinishType, updateSurfaceFinishType)", () => {
  beforeEach(() => { sent.length = 0; usePainter.setState({ finish: null }); });
  it('writes its layers one a line, material then mm, and reads them back', () => {
    const layers = [{ material: 'Adhesive mortar', thickness: 0.005 }, { material: 'EPS insulation', thickness: 0.1 }, { material: 'Paint', thickness: 0 }];
    expect(finishLayersText(layers)).toBe('Adhesive mortar 5\nEPS insulation 100\nPaint 0');
    expect(parseFinishLayers(finishLayersText(layers))).toEqual(layers);
    expect(parseFinishLayers('Lime plaster; 12,5 mm\n\n')).toEqual([{ material: 'Lime plaster', thickness: 0.0125 }]);
    expect(parseFinishLayers('Lime plaster')).toBeNull();
    expect(parseFinishLayers('')).toBeNull();
  });
  it('makes a new one, the brush taking it, or changes one of the project', async () => {
    answer.v = { name: ' Clay plaster ', use: 'walls', layers: 'Clay plaster 30' };
    await editSurfaceFinish();
    expect(sent).toEqual([['architecture.createSurfaceFinishType', { spec: { name: 'Clay plaster', use: 'walls', layers: [{ material: 'Clay plaster', thickness: 0.03 }] } }]]);
    expect(usePainter.getState().finish).toEqual({ name: 'Clay plaster', typeId: 'sf1' });
    sent.length = 0;
    answer.v = { name: 'Clay plaster', use: 'any', layers: 'Clay plaster 30\nClay paint 2' };
    await editSurfaceFinish({ typeId: 'sf1', name: 'Clay plaster', use: 'walls', layers: [{ material: 'Clay plaster', thickness: 0.03 }] });
    expect(sent).toEqual([['architecture.updateSurfaceFinishType', { id: 'sf1', spec: { name: 'Clay plaster', use: 'any', layers: [{ material: 'Clay plaster', thickness: 0.03 }, { material: 'Clay paint', thickness: 0.002 }] } }]]);
  });
  it('sends nothing when cancelled', async () => {
    answer.v = null;
    await editSurfaceFinish();
    expect(sent).toEqual([]);
  });
});
