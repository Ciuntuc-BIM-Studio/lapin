import { describe, expect, it } from 'vitest';
import {
  corners, fieldApplies, greenhouseGrips, groupTypes, placedOf, placingRectangle, profileLabel, readTypes, setProfile, shown, taken, TYPE_FIELDS,
  TYPES_FORMAT, writeTypes, type GreenhouseType,
} from './greenhouse';

const type = (key: string, kind: GreenhouseType['kind'], source: GreenhouseType['source'] = 'shipped', more: Partial<GreenhouseType> = {}): GreenhouseType => ({
  key, name: key, ro: `ro ${key}`, kind, width: 6, length: 20, height: 3, side: 0, apex: 20, spacing: 1.5,
  frame: { shape: 'round', d: 0.04, t: 0.0015 }, purlin: { shape: 'round', d: 0.032, t: 0.0015 }, brace: { shape: 'round', d: 0.025, t: 0.0015 }, purlins: 3, bracing: 1,
  covering: 'film', layers: 1, thickness: 0.00018, sheetWidth: 0, sheetLength: 0, bury: 0.3, overlap: 0.5,
  doorsFront: 1, doorsBack: 1, doorWidth: 1.2, doorHeight: 2, doorKind: 'hinged', rollUp: 0, roofVents: 0, endVents: 1,
  anchor: 'stakes', stakeDepth: 0.6, footingWidth: 0.25, footingDepth: 0.5, source, ...more,
});

describe('greenhouse types in the interface', () => {
  it('group by kind in the kinds\' order, named in the language', () => {
    const g = groupTypes([type('b', 'gable'), type('t2', 'tunnel'), type('t1', 'tunnel'), type('l', 'leanto')], 'ro');
    expect(g.map(([k]) => k)).toEqual(['tunnel', 'gable', 'leanto']);
    expect(g[0][1].map((c) => c.key)).toEqual(['t1', 't2']);
  });

  it('show only the fields of their kind and covering, a thickness in millimetres, a count whole, within the engine\'s bounds', () => {
    const keys = (t: GreenhouseType) => TYPE_FIELDS.filter((f) => fieldApplies(f, t)).map((f) => `${String(f.key)}:${f.label}`);
    const tunnel = keys(type('t', 'tunnel'));
    expect(tunnel).toContain('side:Straight legs');
    expect(tunnel).not.toContain('apex:Pitch at the apex');
    expect(tunnel).toContain('bury:Buried at the foot');
    expect(tunnel).not.toContain('sheetWidth:Sheet width');
    expect(tunnel).not.toContain('footingWidth:Footing width');
    const lean = keys(type('l', 'leanto', 'shipped', { covering: 'glass', anchor: 'footing' }));
    expect(lean).toContain('height:Height at the back (the wall)');
    expect(lean).toContain('sheetWidth:Pane width');
    expect(lean).toContain('footingDepth:Footing depth');
    expect(lean).not.toContain('stakeDepth:Stakes into the ground');
    expect(lean).not.toContain('layers:Layers');
    expect(keys(type('g', 'gothic'))).toContain('apex:Pitch at the apex');
    const thick = TYPE_FIELDS.find((f) => f.key === 'thickness')!;
    expect(shown(thick, 0.00018)).toBe(0.18);
    expect(taken(thick, 4)).toBe(0.004);
    const doors = TYPE_FIELDS.find((f) => f.key === 'doorsFront')!;
    expect(taken(doors, 2.6)).toBe(3);
    expect(taken(doors, 9)).toBe(3);
  });

  it('change a profile\'s shape or a size typed in millimetres', () => {
    const round = { shape: 'round' as const, d: 0.04, t: 0.0015 };
    expect(profileLabel(round)).toBe('Ø40×1.5');
    expect(setProfile(round, { mm: { d: 50 } })).toEqual({ shape: 'round', d: 0.05, t: 0.0015 });
    expect(profileLabel(setProfile(round, { shape: 'rect' }))).toBe('40×40×1.5');
    expect(profileLabel(setProfile(round, { shape: 'timber', mm: { b: 50, h: 100 } }))).toBe('timber 50×100');
    expect(setProfile(round, { mm: { t: -1 } })).toEqual(round);
  });

  it('write the project\'s own types and changes to a file and read such a file back, refusing others', () => {
    const lib = [type('tunnel-6', 'tunnel'), type('gable-3x4', 'gable', 'changed'), type('my-tunnel', 'tunnel', 'project')];
    const text = writeTypes(lib);
    const data = JSON.parse(text);
    expect(data.format).toBe(TYPES_FORMAT);
    expect(data.indicative).toBe(true);
    expect(data.types.map((c: GreenhouseType) => c.key)).toEqual(['gable-3x4', 'my-tunnel']);
    expect(data.types[0].source).toBeUndefined();
    const back = readTypes(text);
    expect('types' in back && back.types.length).toBe(2);
    expect(readTypes('{')).toEqual({ error: 'This is not a greenhouse type file (it is not JSON).' });
    expect(readTypes('{"format":"lapin-garden-crops"}')).toEqual({ error: 'This is not a greenhouse type file.' });
    expect(readTypes(`{"format":"${TYPES_FORMAT}","version":2,"types":[]}`)).toEqual({ error: 'This greenhouse type file is from a newer Lapin.' });
    expect(readTypes(`{"format":"${TYPES_FORMAT}","version":1,"types":[{"width":3}]}`)).toEqual({ error: 'This greenhouse type file has no types.' });
  });
});

describe('a greenhouse placed', () => {
  it('stands where its props say: its footprint from its first end\'s middle, along its angle', () => {
    const p = placedOf({ start: [0, -3], angle: 0, length: 20, width: 6 });
    expect(corners(p)).toEqual([{ x: 0, y: -6 }, { x: 20, y: -6 }, { x: 20, y: 0 }, { x: 0, y: 0 }]);
    expect(placedOf({})).toEqual({ start: { x: 0, y: 0 }, angle: 0, length: 20, width: 6 });
  });

  it('is drawn as a rectangle from a long side to the cursor\'s distance, on the cursor\'s side', () => {
    expect(placingRectangle([{ x: 0, y: 0 }], { x: 3, y: 3 })).toBeNull();
    expect(placingRectangle([{ x: 0, y: 0 }, { x: 10, y: 0 }], { x: 4, y: -3 })).toEqual([{ x: 0, y: 0 }, { x: 10, y: 0 }, { x: 10, y: -3 }, { x: 0, y: -3 }, { x: 0, y: 0 }]);
  });

  it('changes its length by its ends and its width by its sides, the other end or side staying, never under a metre', () => {
    const p = placedOf({ start: [0, -3], angle: 0, length: 20, width: 6 });
    const g = greenhouseGrips('g1', p);
    expect(g.map((x) => x.key)).toEqual(['end0', 'end1', 'side0', 'side1']);
    expect(g[1].at).toEqual({ x: 20, y: -3 });
    expect(g[1].step({ x: 24, y: 7 })).toEqual({ command: 'garden.updateGreenhouse', args: { id: 'g1', start: [0, -3], length: 24, width: 6 } });
    expect(g[0].step({ x: 5, y: 0 })).toEqual({ command: 'garden.updateGreenhouse', args: { id: 'g1', start: [5, -3], length: 15, width: 6 } });
    // Its right side (y = −6) dragged to y = −8: 8 m wide, its middle a metre further right.
    expect(g[2].step({ x: 3, y: -8 })).toEqual({ command: 'garden.updateGreenhouse', args: { id: 'g1', start: [0, -4], length: 20, width: 8 } });
    expect(g[3].step({ x: 3, y: -5.5 })).toBeNull();
  });
});
