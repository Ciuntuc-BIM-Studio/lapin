import { describe, expect, it } from 'vitest';
import { levelData, levelMoveFor, neighbours } from './LevelDimsInView';

describe('A level\'s temporary distances in a section (forum topic 404, decision 4984)', () => {
  const levels = [{ id: 'l2', z: 6 }, { id: 'l0', z: 0 }, { id: 'l1', z: 3 }];
  it('finds the nearest level below and above, whatever their order', () => {
    expect(neighbours(levels, 'l1')).toEqual({ below: { id: 'l0', z: 0 }, above: { id: 'l2', z: 6 } });
    expect(neighbours(levels, 'l0')).toEqual({ below: null, above: { id: 'l1', z: 3 } });
    expect(neighbours(levels, 'l2').above).toBeNull();
    expect(neighbours(levels, 'gone')).toEqual({ below: null, above: null });
  });
  it('moves this level by the distance to the level below, the levels above with it when shifting', () => {
    expect(levelMoveFor('below', 'l1', 3, { id: 'l0', z: 0 }, 3.25, false)).toEqual({ command: 'storey.moveLevel', args: { id: 'l1', elevation: 3.25, shift: false } });
    expect(levelMoveFor('below', 'l1', 3, { id: 'l0', z: 0 }, 2.8, true)).toEqual({ command: 'storey.moveLevel', args: { id: 'l1', elevation: 2.8, shift: true } });
  });
  it('moves this level under the one above, or (shifting) the levels above over this one', () => {
    expect(levelMoveFor('above', 'l1', 3, { id: 'l2', z: 6 }, 2.5, false)).toEqual({ command: 'storey.moveLevel', args: { id: 'l1', elevation: 3.5, shift: false } });
    expect(levelMoveFor('above', 'l1', 3, { id: 'l2', z: 6 }, 2.5, true)).toEqual({ command: 'storey.moveLevel', args: { id: 'l2', elevation: 5.5, shift: true } });
  });
  it('reads the level from the engine\'s mark, and nothing from another mark', () => {
    expect(levelData({ id: 'l1', segments: [], data: { level: { z: 3, y: 3, x0: -1, x1: 9 } } })?.z).toBe(3);
    expect(levelData({ id: 'w', segments: [], data: { heads: [] } })).toBeNull();
    expect(levelData(undefined)).toBeNull();
  });
});
