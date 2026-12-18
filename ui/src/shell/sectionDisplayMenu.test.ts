import { describe, expect, it, vi } from 'vitest';
import { sectionDisplayEntries } from './viewHideMenu';

// Forum topic 565: a section's marker drawn its own way in a view, its heads and its cut line.
describe("a section's marker in a view", () => {
  it('offers its heads, its cut line and the default in a plan, the current ones ticked', () => {
    const run = vi.fn();
    const items = sectionDisplayEntries({ ends: 'end', cut: 'ends' }, true, run);
    expect(items.map((i) => [i.label, !!i.checked])).toEqual([
      ['Head at the start', false], ['Head at the end', true], ['Heads at both ends', false], ['No head', false],
      ['Cut line drawn whole', false], ['Cut line at its ends only', true], ['No cut line', false], ['As drawn by default', false],
    ]);
    items[0].onSelect();
    items[6].onSelect();
    items[7].onSelect();
    expect(run.mock.calls).toEqual([[{ ends: 'start' }], [{ cut: 'none' }], [{ reset: true }]]);
  });

  it('counts from the bottom to the top in a section or an elevation it crosses', () => {
    expect(sectionDisplayEntries({}, false, vi.fn()).slice(0, 2).map((i) => i.label)).toEqual(['Head at the bottom', 'Head at the top']);
  });

  it('never lets a marker lose both its heads and its line', () => {
    expect(sectionDisplayEntries({ cut: 'none' }, true, vi.fn()).find((i) => i.label === 'No head')!.disabled).toBe(true);
    expect(sectionDisplayEntries({ ends: 'none' }, true, vi.fn()).find((i) => i.label === 'No cut line')!.disabled).toBe(true);
    expect(sectionDisplayEntries({}, true, vi.fn()).at(-1)!.disabled).toBe(true);
  });
});
