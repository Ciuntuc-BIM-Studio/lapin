import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { spotGrips, spotPlaces, spotReadings, type SpotReading } from './spotLevels';

// In-app report 388: the spot levels (SP) editable, moved by a grip and their elevation set (the ground there takes it).
const terrain = (spots: unknown[], editable = true): NodeDto =>
  ({ id: 't1', type: 'IfcGeographicElement', name: 'Terrain', editable, props: { predefinedType: 'TERRAIN', points: [], datum: 0, spots } } as unknown as NodeDto);
const read = (list: SpotReading[]) => () => list;
const ask = async () => 2.5;

describe('a terrain\'s spot level grips', () => {
  it('stand on each spot, a drag moving it as one command and Delete over it removing it', () => {
    const n = terrain([[3, 4], [10, 2, 'absolute'], 'bad']);
    expect(spotPlaces(n)).toEqual([{ x: 3, y: 4 }, { x: 10, y: 2 }]);
    const g = spotGrips(n, ask, read([{ index: 0, x: 3, y: 4, elevation: 1.2 }, { index: 1, x: 10, y: 2, elevation: null }]));
    expect(g.map((x) => x.at)).toEqual([{ x: 3, y: 4 }, { x: 10, y: 2 }]);
    expect(g[0].step!({ x: 5, y: 6 })).toEqual({ command: 'civil.moveSpot', args: { id: 't1', index: 0, x: 5, y: 6 } });
    expect(g[1].remove!()).toEqual({ command: 'civil.removeSpot', args: { id: 't1', index: 1 } });
    expect(g[1].removeLabel).toBe('Remove spot level');
  });

  it('give the elevation each reads to the edge palette, a new one setting the ground there', () => {
    const g = spotGrips(terrain([[3, 4], [10, 2]]), ask, read([{ index: 0, x: 3, y: 4, elevation: 1.2 }, { index: 1, x: 10, y: 2, elevation: null }]));
    expect(g[0].elevation?.z).toBe(1.2);
    expect(g[0].elevation?.set(1.75)).toEqual({ command: 'civil.setSpotElevation', args: { id: 't1', index: 0, z: 1.75 } });
    // Off the ground it reads nothing: no elevation to offer.
    expect(g[1].elevation).toBeUndefined();
    expect(g[0].menu?.map((m) => m.label)).toEqual(['Set spot elevation…', 'Remove spot level']);
  });

  it('are none on a terrain that cannot be edited or has no spot', () => {
    expect(spotGrips(terrain([[3, 4]], false), ask, read([]))).toEqual([]);
    expect(spotGrips(terrain([]), ask, read([]))).toEqual([]);
  });

  it('ask the engine what a state of the terrain reads once, and know it after', async () => {
    const n = terrain([[3, 4]]);
    let asked = 0;
    const engine = async () => { asked++; return [{ index: 0, x: 3, y: 4, elevation: 0.4 }]; };
    expect(spotReadings(n, engine)).toBeNull();
    expect(spotReadings(n, engine)).toBeNull();
    await Promise.resolve(); await Promise.resolve();
    expect(spotReadings(n, engine)).toEqual([{ index: 0, x: 3, y: 4, elevation: 0.4 }]);
    expect(asked).toBe(1);
  });
});
