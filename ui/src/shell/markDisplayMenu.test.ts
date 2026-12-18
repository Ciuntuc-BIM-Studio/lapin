import { describe, expect, it, vi } from 'vitest';
import { markDisplayEntries } from './viewHideMenu';

// Forum topic 552 (decision PLACEHOLDER-MARKS): grid axes and levels drawn in part per view.
describe('a grid axis or a level drawn in part in a view', () => {
  it('offers its ends, its line and the default, the current ones ticked', () => {
    const run = vi.fn();
    const items = markDisplayEntries('grids', { ends: 'start' }, run);
    expect(items.map((i) => [i.label, !!i.checked])).toEqual([
      ['Bubble at the start', true], ['Bubble at the end', false], ['Bubbles at both ends', false], ['No bubble', false], ['Line drawn', true], ['As drawn by default', false],
    ]);
    items[2].onSelect();
    items[4].onSelect();
    items[5].onSelect();
    expect(run.mock.calls).toEqual([[{ ends: 'both' }], [{ line: false }], [{ reset: true }]]);
  });

  it('never lets a mark lose both its ends and its line', () => {
    const level = markDisplayEntries('levels', { line: false }, vi.fn());
    expect(level.find((i) => i.label === 'No marker')!.disabled).toBe(true);
    const grid = markDisplayEntries('grids', { ends: 'none' }, vi.fn());
    expect(grid.find((i) => i.label === 'Line drawn')!.disabled).toBe(true);
    expect(markDisplayEntries('grids', {}, vi.fn()).at(-1)!.disabled).toBe(true);
  });
});
