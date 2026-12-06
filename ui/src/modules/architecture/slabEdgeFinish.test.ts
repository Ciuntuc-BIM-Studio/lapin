import { describe, expect, it } from 'vitest';
import type { PaletteEntry } from './finishPainter';
import { edgeChoices, facingWord, finishEdgesArgs, firstEdgeChoice, firstSoffitChoice, initialEdges, soffitChoices, type EdgeRow } from './slabEdgeFinish';
import { menuPickOn, setMenuPick } from '../../viewport/menuPick';

const layer = (material: string, thickness: number) => [{ material, thickness }];
const palette: PaletteEntry[] = [
  { key: 'lib|Lime plaster 25', name: 'Lime plaster 25', kind: 'surface', library: true, use: 'walls', layers: layer('Lime plaster', 0.025) },
  { key: 'rf|floor', name: 'Bathroom · floor', kind: 'room', typeId: 'rf', part: 'floor', use: 'floors', layers: layer('Tiles', 0.01) },
  { key: 'rf|ceiling', name: 'Bathroom · ceiling', kind: 'room', typeId: 'rf', part: 'ceiling', use: 'ceilings', layers: layer('Paint', 0.001) },
  { key: 'st', name: 'Paint', kind: 'surface', typeId: 'st', use: 'any', layers: layer('Paint', 0.001) },
  { key: 'wt|exterior', name: 'Wall 200 · exterior', kind: 'wall', typeId: 'wt', part: 'exterior', use: 'walls', layers: [...layer('Plaster', 0.012), ...layer('Render', 0.001)] },
  { key: 'wt|interior', name: 'Wall 200 · interior', kind: 'wall', typeId: 'wt', part: 'interior', use: 'walls', layers: layer('Plaster', 0.015) },
];

const edge = (i: number): EdgeRow => ({ role: `Edge[${i}]`, label: `Edge ${i + 1}`, length: 4, facing: [0, -1], from: [0, 0], to: [4, 0], zones: 0 });

describe('Finish edges (forum topic 390)', () => {
  it('names the way an edge faces, one of eight', () => {
    expect(facingWord([0, -1])).toBe('Faces south');
    expect(facingWord([1, 0])).toBe('Faces east');
    expect(facingWord([-0.7071, 0.7071])).toBe('Faces north-west');
    expect(facingWord([0.7071, -0.7071])).toBe('Faces south-east');
  });

  it('offers the wall types\' finishes first for the edges, never a room floor, and the facade\'s exterior first', () => {
    const list = edgeChoices(palette);
    expect(list.map((e) => e.key)).toEqual(['wt|exterior', 'wt|interior', 'st', 'rf|ceiling', 'lib|Lime plaster 25']);
    expect(firstEdgeChoice(list)?.key).toBe('wt|exterior');
  });

  it('offers a ceiling\'s finish first for the soffit', () => {
    const list = soffitChoices(palette);
    expect(list[0].key).toBe('rf|ceiling');
    expect(firstSoffitChoice(list)?.key).toBe('rf|ceiling');
    expect(firstSoffitChoice(list.filter((e) => e.use !== 'ceilings'))?.name).toBe('Lime plaster 25');
  });

  it('builds the command: the edges with a type and its part, the soffit with a library finish by name, or both cleared', () => {
    const [ext] = edgeChoices(palette);
    const lime = palette[0];
    expect(finishEdgesArgs('s', ['Edge[0]', 'Edge[1]'], ext, lime)).toEqual({
      id: 's', edges: ['Edge[0]', 'Edge[1]'], finishType: 'wt', part: 'exterior', soffit: { library: 'Lime plaster 25' },
    });
    expect(finishEdgesArgs('s', ['Edge[2]'], ext, false)).toEqual({ id: 's', edges: ['Edge[2]'], finishType: 'wt', part: 'exterior' });
    expect(finishEdgesArgs('s', ['Edge[0]'], null, lime, true)).toEqual({ id: 's', edges: ['Edge[0]'], clear: true, soffit: true });
    expect(finishEdgesArgs('s', [], ext, false)).toBeNull();
    expect(finishEdgesArgs('s', ['Edge[0]'], null, false)).toBeNull();
  });

  it('ticks the edge the right-click was on, none for the soffit, else every edge', () => {
    const edges = [edge(0), edge(1), edge(2)];
    expect(initialEdges(edges, 'Edge[1]')).toEqual(['Edge[1]']);
    expect(initialEdges(edges, 'Soffit')).toEqual([]);
    expect(initialEdges(edges, null)).toEqual(['Edge[0]', 'Edge[1]', 'Edge[2]']);
    expect(initialEdges(edges, 'Top')).toEqual(['Edge[0]', 'Edge[1]', 'Edge[2]']);
  });

  it('ticks a curved edge\'s row when the right-click was on any of its chords (forum topic 370)', () => {
    const curve: EdgeRow = { ...edge(1), curved: true, roles: ['Edge[1]', 'Edge[2]', 'Edge[3]'] };
    const edges = [edge(0), curve, edge(4)];
    expect(initialEdges(edges, 'Edge[3]')).toEqual(['Edge[1]']);
    expect(initialEdges(edges, 'Edge[4]')).toEqual(['Edge[4]']);
  });

  it('keeps the 3D right-click\'s pick for its element, a minute', () => {
    setMenuPick({ id: 'slab', point: [1, 0, 0.1], normal: [0, -1, 0] }, 1000);
    expect(menuPickOn('slab', 2000)?.normal).toEqual([0, -1, 0]);
    expect(menuPickOn('other', 2000)).toBeNull();
    expect(menuPickOn('slab', 1000 + 61_000)).toBeNull();
    setMenuPick(null);
    expect(menuPickOn('slab')).toBeNull();
  });
});
