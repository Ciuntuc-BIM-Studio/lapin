import { describe, expect, it } from 'vitest';
import { defaultHotbarFor, defaultSlots, fitCount, keyReach, MAX_SLOTS, parseSlot, railShown, reach, readHotbars, slotOf, slotsOf, withSlot, withSlotType, withSwap, foldKey, foldOpen, railFit, readFold, RAIL_FOLD_DEFAULT_OPEN, withTrailing, TRAILING_DEFAULTS } from './hotbar';

const known = (id: string) => id !== 'gone';

describe('quick tools', () => {
  it('takes the modules\' own tools in a workspace no one has set, the first nine in the key slots and the rest after them', () => {
    const defaults = ['select', 'wall', 'door', 'a', 'b', 'c', 'd', 'e', 'f', 'g', 'h'];
    expect(slotsOf({}, 'architecture', defaults, known)).toEqual(defaults);
    expect(slotsOf({}, 'architecture', defaults, known).slice(0, 9)).toEqual(defaults.slice(0, 9));
    expect(defaultSlots(['wall'])).toEqual(['wall', null, null, null, null, null, null, null, null]);
  });

  it('keeps one set per workspace and leaves empty a tool the edition lacks', () => {
    const hotbars = { structure: ['column', 'gone', null, 'beam', null, null, null, null, null] };
    expect(slotsOf(hotbars, 'structure', ['wall'], known)).toEqual(['column', null, null, 'beam', null, null, null, null, null]);
    expect(slotsOf(hotbars, 'architecture', ['wall'], known)[0]).toBe('wall');
  });

  it('puts a tool in one slot only: in another, it leaves the first', () => {
    const slots = defaultSlots(['wall', 'door', 'window']);
    expect(withSlot(slots, 5, 'wall')).toEqual([null, 'door', 'window', null, null, 'wall', null, null, null]);
    expect(withSlot(slots, 1, null)).toEqual(['wall', null, 'window', null, null, null, null, null, null]);
    expect(withSlot(slots, MAX_SLOTS, 'roof')).toBe(slots);
  });

  it('swaps two slots, an empty one too', () => {
    const slots = defaultSlots(['wall', 'door']);
    expect(withSwap(slots, 0, 1).slice(0, 2)).toEqual(['door', 'wall']);
    expect(withSwap(slots, 0, 4).slice(0, 5)).toEqual([null, 'door', null, null, 'wall']);
    expect(withSwap(slots, 2, 2)).toBe(slots);
  });

  it('reaches with the number keys up to the last slot holding a tool', () => {
    expect(reach(defaultSlots([]))).toBe(0);
    expect(reach([null, null, 'wall', null, null, null, null, null, null])).toBe(3);
  });

  it('reads what was kept, leaving out what it cannot read', () => {
    expect(readHotbars(null)).toEqual({});
    expect(readHotbars({ mine: ['wall', 3, null], bad: 'x' })).toEqual({ mine: ['wall', null, null, null, null, null, null, null, null] });
  });

  it('holds a tool with a type by its name (decision 260), the same tool with two types in two slots', () => {
    expect(parseSlot('architecture.wall|Brick 285 | plastered')).toEqual({ tool: 'architecture.wall', type: 'Brick 285 | plastered' });
    expect(parseSlot('architecture.wall')).toEqual({ tool: 'architecture.wall', type: null });
    expect(slotOf('architecture.wall', null)).toBe('architecture.wall');
    let slots = withSlot(defaultSlots(['architecture.wall']), 1, slotOf('architecture.wall', 'Partition 125'));
    expect(slots.slice(0, 2)).toEqual(['architecture.wall', 'architecture.wall|Partition 125']);
    slots = withSlotType(slots, 0, 'Brick 285');
    expect(slots.slice(0, 2)).toEqual(['architecture.wall|Brick 285', 'architecture.wall|Partition 125']);
    expect(withSlotType(slots, 0, null)[0]).toBe('architecture.wall');
    expect(withSlotType(slots, 5, 'x')).toBe(slots);
    const kept = { mine: ['architecture.wall|Brick 285', 'gone|X'] };
    expect(slotsOf(kept, 'mine', [], (id) => id !== 'gone').slice(0, 2)).toEqual(['architecture.wall|Brick 285', null]);
  });

  it('gives each discipline workspace its curated default hotbar, topped up from fallback', () => {
    const knownAll = (id: string) => id !== 'structure.pad';
    const struct = defaultHotbarFor('structure', ['architecture.wall', 'extra.tool'], knownAll);
    expect(struct[0]).toBe('drafting.grid');
    expect(struct).toContain('structure.column');
    expect(struct).not.toContain('structure.pad');
    expect(struct).toContain('extra.tool');
    expect(defaultHotbarFor('all', ['a', 'b'], () => true)).toEqual(['a', 'b']);
  });

  it('holds more than nine slots (the rail), the number keys reaching the first nine only', () => {
    const many = Array.from({ length: 14 }, (_, i) => `tool${i}`);
    expect(defaultSlots(many)).toEqual(many);
    expect(defaultSlots(['a', 'b'])).toHaveLength(9);
    expect(defaultSlots(Array.from({ length: 60 }, (_, i) => `t${i}`))).toHaveLength(MAX_SLOTS);
    const slots = withSlot(defaultSlots(many), 20, 'tool99');
    expect(slots).toHaveLength(21);
    expect(slots[14]).toBeNull();
    expect(reach(slots)).toBe(21);
    expect(keyReach(slots)).toBe(9);
    expect(keyReach(defaultSlots(['a', 'b']))).toBe(2);
    expect(withSwap(defaultSlots(many), 0, 12)[12]).toBe('tool0');
  });

  it('keeps a longer saved list whole, and loads one saved with nine slots by an older build with the same nine', () => {
    const long = Array.from({ length: 15 }, (_, i) => (i % 2 ? null : `t${i}`));
    expect(slotsOf({ architecture: long }, 'architecture', ['wall'], known)).toEqual(long);
    expect(readHotbars({ architecture: long }).architecture).toEqual(long);
    const old = ['wall', 'door', null, null, null, null, null, null, 'roof'];
    expect(slotsOf(readHotbars({ architecture: old }), 'architecture', ['x'], known)).toEqual(old);
    expect(readHotbars({ a: Array.from({ length: 100 }, () => 'x') }).a).toHaveLength(MAX_SLOTS);
  });

  it('fits tools by height: the More button takes the last place when they do not all fit', () => {
    expect(fitCount(300, 30, 2, 0)).toBe(9);
    expect(fitCount(10, 30, 2, 0)).toBe(1);
    expect(railShown(5, 9)).toEqual({ shown: 5, more: false });
    expect(railShown(9, 9)).toEqual({ shown: 9, more: false });
    expect(railShown(12, 9)).toEqual({ shown: 8, more: true });
    expect(railShown(12, 1)).toEqual({ shown: 1, more: true });
  });

  it('keeps the fold state of a rail\'s groups: a missing state is the default, an old or broken list loads', () => {
    expect(RAIL_FOLD_DEFAULT_OPEN).toContain(foldKey('right', 'modify.railTransform'));
    expect(foldOpen({}, 'right', 'modify.railTransform')).toBe(true);
    expect(foldOpen({}, 'right', 'modify.railElement')).toBe(false);
    expect(foldOpen({}, 'left', 'modify.railTransform')).toBe(false);
    expect(foldOpen({ 'right:modify.railTransform': false }, 'right', 'modify.railTransform')).toBe(false);
    expect(foldOpen({ 'right:modify.railElement': true }, 'right', 'modify.railElement')).toBe(true);
    expect(readFold(null)).toEqual({});
    expect(readFold([true])).toEqual({});
    expect(readFold({ 'right:a': true, 'left:b': 'yes', c: false })).toEqual({ 'right:a': true, c: false });
  });

  it('fits slots whose open groups take their header and tools: never a header without its tools, unless folded', () => {
    expect(railFit([1, 1, 1], 3)).toEqual({ shown: 3, more: false, folded: false });
    expect(railFit([1, 4, 1], 6)).toEqual({ shown: 3, more: false, folded: false });
    // 1 + 4 + 1 = 6 rows in 5 places: More takes one, the group (4 rows) does not fit whole in the 4 left after the first: shown folded.
    expect(railFit([1, 4, 1], 5)).toEqual({ shown: 2, more: true, folded: true });
    // Whole groups before the cut stay open.
    expect(railFit([1, 1, 4, 1], 6)).toEqual({ shown: 3, more: true, folded: true });
    expect(railFit([2, 2, 2], 5)).toEqual({ shown: 2, more: true, folded: false });
    expect(railFit([1, 1, 1, 1], 1)).toEqual({ shown: 1, more: true, folded: false });
    expect(railFit([4, 1], 1)).toEqual({ shown: 1, more: true, folded: true });
  });
});

describe('the trailing defaults of the left rail (decision 2480)', () => {
  const all = () => true;
  it('puts the Script and Graphs tools after the quick tools, from slot ten on', () => {
    const slots = defaultSlots(withTrailing(['a', 'b', 'c'], all));
    expect(slots.slice(0, 3)).toEqual(['a', 'b', 'c']);
    expect(slots.slice(3, 9)).toEqual([null, null, null, null, null, null]);
    expect(slots.slice(9)).toEqual([...TRAILING_DEFAULTS]);
    const nine = Array.from({ length: 12 }, (_, i) => `t${i}`);
    expect(defaultSlots(withTrailing(nine, all))).toEqual([...nine, ...TRAILING_DEFAULTS]);
    expect(withTrailing(nine, all).slice(0, 9)).toEqual(nine.slice(0, 9));
  });
  it('skips a tool the edition lacks and adds none twice', () => {
    expect(withTrailing(['a'], (id) => id === 'graphs.panel').slice(9)).toEqual(['graphs.panel']);
    expect(withTrailing(['a'], () => false)).toEqual(['a']);
    expect(withTrailing(['a', 'graphs.panel'], all).filter((x) => x === 'graphs.panel')).toHaveLength(1);
  });
  it('lists the annotation Text and the Table after Script and Graphs, only where the edition has them (forum topic 257)', () => {
    expect(TRAILING_DEFAULTS.slice(2)).toEqual(['drafting.text', 'drafting.table']);
    const slots = defaultSlots(withTrailing(['a'], all));
    expect(slots.slice(9)).toEqual(['scripting.panel', 'graphs.panel', 'drafting.text', 'drafting.table']);
    expect(withTrailing(['a'], (id) => id !== 'drafting.table').slice(9)).toEqual(['scripting.panel', 'graphs.panel', 'drafting.text']);
  });
  it('keeps a saved rail without them, and a user\'s own Text slot where it is', () => {
    const saved = { architecture: ['a', null, null, null, null, null, null, null, null, 'drafting.text'] };
    expect(slotsOf(saved, 'architecture', withTrailing(['a'], all), all)).toEqual(saved.architecture);
  });
  it('never overwrites a rail the user saved', () => {
    const saved = { architecture: ['a', null, null, null, null, null, null, null, null] };
    expect(slotsOf(saved, 'architecture', withTrailing(['a', 'b'], all), all)).toEqual(saved.architecture);
    expect(slotsOf(saved, 'structure', withTrailing(['a', 'b'], all), all)).toContain('scripting.panel');
  });
});
