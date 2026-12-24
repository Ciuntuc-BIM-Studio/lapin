import { describe, expect, it } from 'vitest';
import { boardLine, grainArg, grainOf, partTypes } from './boardModel';

describe('a board\'s grain (decision 1573)', () => {
  it('reads a stored grain: a word, a drawn direction, or none', () => {
    expect(grainOf('vertical')).toEqual({ mode: 'vertical', direction: [1, 0, 0] });
    expect(grainOf([0, 1, 0])).toEqual({ mode: 'direction', direction: [0, 1, 0] });
    expect(grainOf(undefined)).toBeNull();
    expect(grainOf('diagonal')).toBeNull();
  });

  it('sends its part\'s again as null, a word as it is, a drawn direction when it has a length', () => {
    expect(grainArg('', [1, 0, 0])).toBeNull();
    expect(grainArg('horizontal', [])).toBe('horizontal');
    expect(grainArg('direction', [0, 2, 0])).toEqual([0, 2, 0]);
    expect(grainArg('direction', [0, 0, 0])).toEqual({ problem: 'Type a direction: x, y and z, not all zero.' });
  });

  it('lists a board as length × width × thickness', () => {
    expect(boardLine({ board: 'Left side', material: '', length: 0.72, width: 0.56, thickness: 0.018, grain: 'longest', grainLabel: 'Longest side', grainSet: false }, (m) => `${Math.round(m * 1000)}`)).toBe('720 × 560 × 18');
  });
});

describe('partTypes', () => {
  it('reads the engine\'s list from the session\'s catalogues, and nothing before it answers', () => {
    expect(partTypes({ 'studio.partTypes': ['Top', 'Shelf', 3] })).toEqual(['Top', 'Shelf']);
    expect(partTypes(undefined)).toEqual([]);
    expect(partTypes({})).toEqual([]);
  });
});
