import { describe, expect, it } from 'vitest';
import { displayOf, indicesText, parseIndices, readDisplay, withMode } from './display';

describe('which bars a distribution shows', () => {
  it('reads its own display, an old show, the project\'s, the default', () => {
    expect(displayOf({ display: { mode: 'middle', count: 5 } }, 'sets')).toEqual({ display: { mode: 'middle', count: 5 }, own: true });
    expect(displayOf({ show: 'ends' }, 'runs')).toEqual({ display: { mode: 'ends' }, own: true });
    expect(displayOf({}, 'freeSets', { freeSets: { mode: 'one', index: 0 } })).toEqual({ display: { mode: 'one', index: 0 }, own: false });
    expect(displayOf({}, 'sets')).toEqual({ display: { mode: 'one' }, own: false });
    expect(displayOf({}, 'runs')).toEqual({ display: { mode: 'all' }, own: false });
    expect(readDisplay({ mode: 'some' })).toBeNull();
  });

  it('switches mode keeping what it can', () => {
    expect(withMode({ mode: 'one', index: 4 }, 'list')).toEqual({ mode: 'list', indices: [4] });
    expect(withMode({ mode: 'list', indices: [2, 7] }, 'one')).toEqual({ mode: 'one', index: 2 });
    expect(withMode({ mode: 'all' }, 'middle')).toEqual({ mode: 'middle', count: 3 });
    expect(withMode({ mode: 'middle', count: 3 }, 'ends')).toEqual({ mode: 'ends' });
  });

  it('reads the bars typed from 1 and writes them back', () => {
    expect(parseIndices('1 4, 9;4')).toEqual([0, 3, 8]);
    expect(parseIndices('')).toEqual([]);
    expect(parseIndices('0')).toBeNull();
    expect(parseIndices('two')).toBeNull();
    expect(indicesText([0, 3, 8])).toBe('1 4 9');
  });
});
