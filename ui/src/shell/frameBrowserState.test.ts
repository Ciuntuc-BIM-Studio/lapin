import { describe, expect, it } from 'vitest';
import { filterItems, groupItems, stepItem, type BrowserItem } from './frameBrowserState';

const items: BrowserItem[] = [
  { id: 'a', label: 'Brick', group: 'Masonry', keywords: 'clay' },
  { id: 'b', label: 'Concrete', group: 'Masonry' },
  { id: 'c', label: 'Oak', group: 'Timber' },
  { id: 'd', label: 'Glass' },
];

describe('filterItems', () => {
  it('keeps everything for an empty query and needs every word, in any case, in the label, group or keywords', () => {
    expect(filterItems(items, '  ')).toHaveLength(4);
    expect(filterItems(items, 'BRICK').map((i) => i.id)).toEqual(['a']);
    expect(filterItems(items, 'masonry conc').map((i) => i.id)).toEqual(['b']);
    expect(filterItems(items, 'clay').map((i) => i.id)).toEqual(['a']);
    expect(filterItems(items, 'brick oak')).toEqual([]);
  });
});

describe('groupItems', () => {
  it('lists the groups in the order they first appear, the ungrouped ones as a group of null', () => {
    expect(groupItems(items).map((g) => [g.group, g.items.map((i) => i.id)])).toEqual([['Masonry', ['a', 'b']], ['Timber', ['c']], [null, ['d']]]);
  });
});

describe('stepItem', () => {
  const ids = ['a', 'b', 'c'];
  it('moves by one without wrapping, to the ends with Home and End, and starts at the first when nothing is chosen', () => {
    expect(stepItem(ids, 'a', 'ArrowDown')).toBe('b');
    expect(stepItem(ids, 'c', 'ArrowDown')).toBe('c');
    expect(stepItem(ids, 'a', 'ArrowUp')).toBe('a');
    expect(stepItem(ids, 'c', 'ArrowUp')).toBe('b');
    expect(stepItem(ids, null, 'ArrowDown')).toBe('a');
    expect(stepItem(ids, null, 'ArrowUp')).toBe('a');
    expect(stepItem(ids, 'b', 'Home')).toBe('a');
    expect(stepItem(ids, 'b', 'End')).toBe('c');
  });
  it('says nothing for another key or an empty list', () => {
    expect(stepItem(ids, 'a', 'x')).toBeNull();
    expect(stepItem([], null, 'ArrowDown')).toBeNull();
  });
});
