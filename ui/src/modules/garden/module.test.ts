import { describe, expect, it, vi } from 'vitest';

vi.mock('virtual:lapin-modules', () => ({
  default: [{ id: 'core', name: 'Core', summary: '', tabs: [{ id: 'home', label: 'Home', order: 0, groups: [] }] }],
  product: { id: 't', name: 'T', brand: { name: 'T', short: 'Lapin' }, modules: ['core', 'garden'] },
}));

/**
 * The garden module as the app has it built in (decision 1232; the extension's host test, plugin.host.test.ts, ported): its tools
 * in Site → Garden, its properties sections and dialogs, its grips and references, its three kinds of plant and its source of
 * plants in the realistic view, its phrases in every language.
 */
describe('the garden module in the app', () => {
  it('has its tools in the Site tab, its sections, dialogs, grips, the realistic view\'s plants and its phrases', async () => {
    const garden = (await import('./index')).default;
    const veg = await import('../../viewport/vegetation');
    const sources = await import('../../viewport/plantSources');
    const i18n = await import('../../i18n');

    expect(garden.id).toBe('garden');
    const site = garden.tabs!.find((t) => t.id === 'site')!;
    expect(site.groups[0].label).toBe('Garden');
    // Bed, row and plot share one split button (forum topic 439).
    const tools = site.groups[0].tools.flatMap((t) => t.items ?? [t]);
    expect(site.groups[0].tools.map((t) => t.id)).toEqual(['garden.plantingTools', 'garden.greenhouse']);
    expect(tools.map((t) => t.id)).toEqual(['garden.bed', 'garden.row', 'garden.plot', 'garden.greenhouse']);
    expect(tools.map((t) => t.gesture?.kind)).toEqual(['polygon', 'polyline', 'polygon', 'threePoints']);
    expect(site.groups[0].small!.map((t) => t.id)).toEqual(['garden.library', 'garden.greenhouseTypes']);
    expect(garden.propertySections!.map((s) => s.classes)).toEqual([['LapinGardenBed'], ['LapinGreenhouse']]);
    expect(Object.keys(garden.dialogs ?? {})).toEqual(['garden.library', 'garden.greenhouses']);

    // A tool's click sends one garden.addBed with the crop it sows.
    const sent: [string, Record<string, unknown> | undefined][] = [];
    const execute = async (c: string, a?: Record<string, unknown>) => { sent.push([c, a]); return null; };
    await tools[2].complete!({ points: [{ x: 0, y: 0 }, { x: 4, y: 0 }, { x: 4, y: 3 }] }, { storeyId: 's1', viewId: 'v1', execute });
    expect(sent).toEqual([['garden.addBed', { storeyId: 's1', kind: 'plot', points: [[0, 0], [4, 0], [4, 3]], crop: 'maize' }]]);

    // The Greenhouse tool: three points, one garden.addGreenhouse of the type it draws; the rectangle drawn as the cursor moves.
    sent.length = 0;
    await tools[3].complete!({ points: [{ x: 0, y: 0 }, { x: 20, y: 0 }, { x: 0, y: -6 }] }, { storeyId: 's1', viewId: 'v1', execute });
    expect(sent).toEqual([['garden.addGreenhouse', { storeyId: 's1', type: 'tunnel-6', points: [[0, 0], [20, 0], [0, -6]] }]]);
    const g = tools[3].gesture as { kind: 'threePoints'; preview?: (p: { x: number; y: number }[], a: { x: number; y: number }) => unknown };
    expect(g.preview!([{ x: 0, y: 0 }, { x: 20, y: 0 }], { x: 5, y: -6 })).toHaveLength(5);
    // A greenhouse's grips: its ends and sides; its outline a reference.
    const gh = { id: 'g1', type: 'LapinGreenhouse', name: 'Polytunnel 1', parentId: null, px: 0, py: 0, props: { start: [0, -3], angle: 0, length: 20, width: 6, type: 'tunnel-6' }, editable: true, module: 'garden', storeyId: 's1' };
    expect(garden.grips!.LapinGreenhouse(gh as never).map((x) => x.kind)).toEqual(['edgeMid', 'edgeMid', 'edgeMid', 'edgeMid']);
    expect(garden.references!.LapinGreenhouse(gh as never)[0].points).toHaveLength(4);

    // The grips on a bed's outline move its vertices, one command each.
    const node = { id: 'b1', type: 'LapinGardenBed', name: 'Bed 1', parentId: null, px: 0, py: 0, props: { kind: 'bed', contour: [[0, 0], [2, 0], [2, 1], [0, 1]] }, editable: true, module: 'garden', storeyId: 's1' };
    const grips = garden.grips!.LapinGardenBed(node as never);
    expect(grips).toHaveLength(4);
    expect(grips[2].step!({ x: 3, y: 1 })).toEqual({ command: 'garden.updateBed', args: { id: 'b1', points: [[0, 0], [2, 0], [3, 1], [0, 1]] } });

    // The realistic view: the beds' plants from the engine's garden.plantInstances, grown by the module's three kinds.
    expect(sources.plantSourceOf('LapinGardenBed')?.query).toBe('garden.plantInstances');
    expect(sources.plantSourceOf('LapinGardenBed')?.keepParts?.('soil')).toBe(true);
    for (const k of ['garden-vegetable', 'garden-maize', 'garden-flower']) expect(veg.kindOf(k)).toBe(k);
    const tulip = veg.prototype('garden-flower', 0.4, 0.12, 0, '#e53935');
    expect(tulip.levels[0].leaves.indices.length / 3).toBeLessThanOrEqual(veg.budgetOf('garden-flower'));

    // Its phrases, in Lapin's own tables.
    await i18n.loadLanguage('ro');
    for (const s of ['Crop library', 'Field plot', 'Greenhouse types', 'Garden (experimental)', 'Experimental, non-commercial module.']) expect(i18n.translate(s, 'ro'), s).not.toBe(s);
    expect(i18n.translate('12 crops added to this project\'s library.', 'ro')).toBe('12 culturi adăugate în biblioteca acestui proiect.');
  });
});
