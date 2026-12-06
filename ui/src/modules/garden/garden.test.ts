import { describe, expect, it } from 'vitest';
import {
  addZone, areaText, countText, cropName, groupCrops, LIBRARY_FORMAT, pointsOf, readLibrary, removeZone, searchCrops, setZone, sharePercent,
  vertexGrips, writeLibrary, zonesOf, type Crop,
} from './garden';

const crop = (key: string, name: string, ro: string, group: Crop['group'], source: Crop['source'] = 'shipped'): Crop => ({
  key, name, ro, latin: null, family: 'Apiaceae', group, habit: 'vegetable', height: 0.3, spread: 0.1, inRow: 0.05, between: 0.3,
  days: 75, from: 'sow', sun: 'full', frost: 'hardy', phMin: 6, phMax: 6.8, color: '#5f9e3f', bloom: null, source,
});
const LIB = [crop('carrot', 'Carrot', 'Morcov', 'vegetable'), crop('dill', 'Dill', 'Mărar', 'herb', 'changed'), crop('marigold', 'Marigold', 'Crăițe', 'flower'),
  crop('ardei-capia', 'Capia pepper', 'Ardei capia', 'vegetable', 'project'), crop('maize', 'Maize', 'Porumb', 'field')];

describe('the crop library in the interface', () => {
  it('names a crop in Romanian when the interface is, and groups the library in its order, by name', () => {
    expect(cropName(LIB[1], 'ro')).toBe('Mărar');
    expect(cropName(LIB[1], 'de')).toBe('Dill');
    const g = groupCrops(LIB, 'ro');
    expect(g.map(([k]) => k)).toEqual(['vegetable', 'herb', 'flower', 'field']);
    expect(g[0][1].map((c) => c.key)).toEqual(['ardei-capia', 'carrot']);
  });

  it('finds crops by any of their names, without diacritics', () => {
    expect(searchCrops(LIB, 'craite').map((c) => c.key)).toEqual(['marigold']);
    expect(searchCrops(LIB, 'ARDEI').map((c) => c.key)).toEqual(['ardei-capia']);
    expect(searchCrops(LIB, 'apiaceae dill').map((c) => c.key)).toEqual(['dill']);
    expect(searchCrops(LIB, '  ')).toHaveLength(LIB.length);
  });

  it('writes the project\'s own crops and changes to a file and reads such a file back, refusing others', () => {
    const text = writeLibrary(LIB);
    const data = JSON.parse(text);
    expect(data.format).toBe(LIBRARY_FORMAT);
    expect(data.indicative).toBe(true);
    expect(data.crops.map((c: Crop) => c.key)).toEqual(['dill', 'ardei-capia']);
    expect(data.crops[0].source).toBeUndefined();
    const back = readLibrary(text);
    expect('crops' in back && back.crops.map((c) => c.name)).toEqual(['Dill', 'Capia pepper']);
    expect(readLibrary('not json')).toEqual({ error: 'This is not a crop library file (it is not JSON).' });
    expect(readLibrary('{"format":"other"}')).toEqual({ error: 'This is not a crop library file.' });
    expect(readLibrary(`{"format":"${LIBRARY_FORMAT}","version":2,"crops":[]}`)).toEqual({ error: 'This crop library file is from a newer Lapin.' });
    expect(readLibrary(`{"format":"${LIBRARY_FORMAT}","version":1,"crops":[{"name":" "}]}`)).toEqual({ error: 'This crop library file has no crops.' });
  });
});

describe('a bed\'s zones', () => {
  it('are read from its props, a bed without any sown with lettuce', () => {
    expect(zonesOf({})).toEqual([{ crop: 'lettuce', share: 1 }]);
    expect(zonesOf({ zones: [{ crop: 'carrot', share: 2, inRow: 0.04 }, { crop: '' }, { crop: 'dill', share: -1 }] })).toEqual([{ crop: 'carrot', share: 2, inRow: 0.04 }, { crop: 'dill', share: 1 }]);
  });

  it('change one at a time: a new crop drops the old one\'s spacing, a spacing cleared goes back to its crop\'s', () => {
    const z = [{ crop: 'carrot', share: 1, inRow: 0.04, between: 0.25 }, { crop: 'dill', share: 1 }];
    expect(setZone(z, 0, { crop: 'onion' })[0]).toEqual({ crop: 'onion', share: 1 });
    expect(setZone(z, 0, { inRow: null })[0]).toEqual({ crop: 'carrot', share: 1, between: 0.25 });
    expect(setZone(z, 1, { share: 3, between: 0.4 })[1]).toEqual({ crop: 'dill', share: 3, between: 0.4 });
    expect(setZone(z, 1, { share: 0, inRow: 0.001 })[1]).toEqual({ crop: 'dill', share: 1 });
    expect(z[0].inRow).toBe(0.04);
    expect(sharePercent([{ crop: 'a', share: 1 }, { crop: 'b', share: 3 }], 1)).toBe(75);
  });

  it('are added beside the last as wide as the average and taken out down to one', () => {
    const z = addZone([{ crop: 'carrot', share: 1 }, { crop: 'dill', share: 2 }], 'onion');
    expect(z[2]).toEqual({ crop: 'onion', share: 1.5 });
    expect(removeZone(z, 0).map((x) => x.crop)).toEqual(['dill', 'onion']);
    expect(removeZone([{ crop: 'carrot', share: 1 }], 0)).toEqual([{ crop: 'carrot', share: 1 }]);
  });
});

describe('a bed on the plan', () => {
  it('has a grip on each vertex of its outline (a row: of its path) that moves it, or takes it out while enough are left', () => {
    const props = { contour: [[0, 0], [4, 0], [4, 2]], path: [[0, 0], [5, 0]] };
    const g = vertexGrips('b1', 'bed', pointsOf(props, 'bed'));
    expect(g).toHaveLength(3);
    expect(g[1].step({ x: 5, y: 0 })).toEqual({ command: 'garden.updateBed', args: { id: 'b1', points: [[0, 0], [5, 0], [4, 2]] } });
    expect(g[1].remove?.()).toBeNull();
    const r = vertexGrips('r1', 'row', pointsOf(props, 'row'));
    expect(r.map((x) => x.at)).toEqual([{ x: 0, y: 0 }, { x: 5, y: 0 }]);
  });

  it('says its plants and area in a few words', () => {
    expect(countText(35500)).toBe('35 500');
    expect(areaText(20)).toBe('20 m²');
    expect(areaText(4.567)).toBe('4.57 m²');
    expect(areaText(5000)).toBe('5000 m²');
    expect(areaText(50000)).toBe('5.00 ha');
  });
});
