import { afterEach, describe, expect, it, vi } from 'vitest';
import { addPlantCatalogue, missingProviders, searchCatalogue, speciesCopy, useCatalogues, type CatalogueSpecies, type PlantCatalogue } from './plantCatalogues';
import { plantsOf } from './vegetation';
import { speciesKey } from './plantProviders';

const LIME: CatalogueSpecies = { name: 'Small-leaved Lime', latin: 'Tilia cordata', type: 'tree', height: 17, crown: 7.1, color: '#648b30', family: 'broadleaf', ref: 'Small-leaved Lime', kind: 'tree', regions: ['europe'] };
const cat = (over: Partial<PlantCatalogue> = {}): PlantCatalogue => ({
  id: 'ro.example.trees', name: 'Example', search: ({ text }) => [LIME].filter((s) => s.name.toLowerCase().includes(text.toLowerCase())), ...over,
});

let undo: (() => void)[] = [];
afterEach(() => { for (const u of undo.reverse()) u(); undo = []; });

describe('plant catalogues (SDK 1.5, S5)', () => {
  it('are added and taken out; an id twice, none, or no search() is refused', () => {
    const remove = addPlantCatalogue(cat());
    expect(useCatalogues.getState().list.map((c) => c.id)).toEqual(['ro.example.trees']);
    expect(() => addPlantCatalogue(cat())).toThrow(/already/);
    expect(() => addPlantCatalogue({ ...cat(), id: '' })).toThrow(/id/);
    expect(() => addPlantCatalogue({ id: 'x', name: 'X' } as PlantCatalogue)).toThrow(/search/);
    remove(); remove();
    expect(useCatalogues.getState().list).toEqual([]);
  });

  it('copies a species chosen as the planting keeps it: Lapin’s fields, a share of 1 and the catalogue’s tag; out-of-range values held', () => {
    expect(speciesCopy(cat(), LIME)).toEqual({ name: 'Small-leaved Lime', latin: 'Tilia cordata', type: 'tree', height: 17, crown: 7.1, color: '#648b30', share: 1, family: 'broadleaf', provider: 'ro.example.trees', ref: 'Small-leaved Lime' });
    const odd = speciesCopy(cat(), { ...LIME, type: 'liana' as 'tree', height: 900, crown: -1, color: 'green', family: 'palm' });
    expect(odd).toMatchObject({ type: 'tree', height: 150, crown: 0.1, color: '#5a9440', family: 'broadleaf' });
    expect(speciesCopy(cat(), { ...LIME, type: 'grass', family: '' }).family).toBe('ground');
    expect(speciesCopy(cat(), { ...LIME, type: 'bush', family: '' }).family).toBe('shrub');
  });

  it('a catalogue that fails finds nothing, and the picker stays', () => {
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    expect(searchCatalogue(cat({ search: () => { throw new Error('no'); } }), { text: '', region: null, kind: null, limit: 10 })).toEqual([]);
    expect(searchCatalogue(cat(), { text: 'lime', region: null, kind: null, limit: 10 })).toEqual([LIME]);
    expect(warn).toHaveBeenCalledTimes(1);
    warn.mockRestore();
  });

  it('names the tags of a project’s species nothing here answers to, once each', () => {
    const lists = [[{ name: 'A' }, { name: 'B', provider: 'ro.x.trees' }], [{ provider: 'ro.y.more' }, { provider: 'ro.x.trees' }], null, [{ provider: ' ' }]];
    expect(missingProviders(lists, new Set())).toEqual(['ro.x.trees', 'ro.y.more']);
    expect(missingProviders(lists, new Set(['ro.x.trees']))).toEqual(['ro.y.more']);
    expect(missingProviders([[{ name: 'Lime' }]], new Set())).toEqual([]);
  });

  it('the realistic view reads the tag the engine sends, and it is part of the species’ key', () => {
    const [p] = plantsOf({ id: 'z', species: [{ name: 'Small-leaved Lime', kind: 'broadleaf', color: '#648b30', height: 17, crown: 7, latin: 'Tilia cordata', type: 'tree', provider: 'ro.example.trees', ref: 'Small-leaved Lime' }], plants: [0, 1, 2, 0, 17, 3, 5] });
    expect(p.species).toMatchObject({ provider: 'ro.example.trees', ref: 'Small-leaved Lime' });
    const { provider, ref, ...plain } = p.species;
    expect(provider && ref).toBeTruthy();
    expect(speciesKey(p.species)).not.toBe(speciesKey(plain));
  });
});
