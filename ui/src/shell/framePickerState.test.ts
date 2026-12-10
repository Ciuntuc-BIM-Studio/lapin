import { describe, expect, it } from 'vitest';
import { filterPickItems, moveActive, placePopover } from './framePickerState';

const items = [{ id: 'a', label: 'Brick', hint: '12 uses' }, { id: 'b', label: 'Reinforced concrete' }, { id: 'c', label: 'Concrete block' }];

describe('the frame picker', () => {
  it('keeps the items that hold every word typed, in their order', () => {
    expect(filterPickItems(items, '').map((i) => i.id)).toEqual(['a', 'b', 'c']);
    expect(filterPickItems(items, 'conc').map((i) => i.id)).toEqual(['b', 'c']);
    expect(filterPickItems(items, 'concrete block').map((i) => i.id)).toEqual(['c']);
    expect(filterPickItems(items, 'uses').map((i) => i.id)).toEqual(['a']);
    expect(filterPickItems(items, 'zzz')).toEqual([]);
  });
  it('moves the active item with the arrows, wrapping, and to the ends', () => {
    expect(moveActive(3, 2, 'ArrowDown')).toBe(0);
    expect(moveActive(3, 0, 'ArrowUp')).toBe(2);
    expect(moveActive(3, 1, 'Home')).toBe(0);
    expect(moveActive(3, 1, 'End')).toBe(2);
    expect(moveActive(3, 1, 'x')).toBe(1);
    expect(moveActive(0, 0, 'ArrowDown')).toBe(-1);
  });
  it('opens under its button, over it when there is no room, inside the window', () => {
    expect(placePopover({ left: 100, top: 100, bottom: 120 }, { w: 260, h: 200 }, { w: 1000, h: 800 })).toEqual({ left: 100, top: 124 });
    expect(placePopover({ left: 100, top: 700, bottom: 720 }, { w: 260, h: 200 }, { w: 1000, h: 800 }).top).toBe(496);
    expect(placePopover({ left: 950, top: 100, bottom: 120 }, { w: 260, h: 200 }, { w: 1000, h: 800 }).left).toBe(732);
  });
});
