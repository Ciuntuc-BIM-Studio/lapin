import { describe, expect, it } from 'vitest';
import { edgeArgs, guessRoles, roleArgs } from './setbacks';

/** A parcel's setbacks in the terrain's inspector (forum topic 384, decision 1168). */
describe('setbacks', () => {
  it('gives the edges their roles from the front edge', () => {
    const rect: [number, number][] = [[0, 0], [30, 0], [30, 20], [0, 20]];
    expect(guessRoles(rect, 0)).toEqual(['front', 'side', 'rear', 'side']);
    expect(guessRoles(rect, 1)).toEqual(['side', 'front', 'side', 'rear']);
    // A five-sided parcel: the edge facing away from the front is the rear, the rest sides.
    expect(guessRoles([[0, 0], [20, 0], [20, 15], [10, 22], [0, 15]], 0)).toEqual(['front', 'side', 'rear', 'rear', 'side']);
    expect(guessRoles(rect, 7)).toEqual([null, null, null, null]);
  });

  it('builds one change as the command takes it', () => {
    expect(roleArgs('t', 'front', 5)).toEqual({ terrainId: 't', roles: { front: 5 } });
    expect(roleArgs('t', 'rear', null)).toEqual({ terrainId: 't', roles: { rear: null } });
    expect(edgeArgs('t', 2, 'role', 'none')).toEqual({ terrainId: 't', edge: 2, role: null });
    expect(edgeArgs('t', 2, 'distance', 0)).toEqual({ terrainId: 't', edge: 2, distance: 0 });
    expect(edgeArgs('t', 0, 'label', '')).toEqual({ terrainId: 't', edge: 0, label: null });
  });
});
