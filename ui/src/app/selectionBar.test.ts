import { describe, expect, it } from 'vitest';
import { BAR_DEFAULT, BAR_DIVIDER as D, barCommands, barOf, drawnBar, isDefaultBar, moved, readBar, withAdded, withDividerAfter, withoutAt } from './selectionBar';
import { readPrefs } from './prefs';

describe('the merged selection toolbar\'s list (U3)', () => {
  it('starts with Move, Copy, Rotate, Mirror, Delete, Properties and the divider the suggestions follow', () => {
    expect(barOf(null)).toEqual(['modify.move', 'modify.copy', 'modify.rotate', 'modify.mirror', 'app.delete', 'app.propsOverlay', D]);
    expect(isDefaultBar(BAR_DEFAULT)).toBe(true);
  });
  it('reads a saved list, strings only, and nothing as the default', () => {
    expect(readBar(['a', 3, '', 'b'])).toEqual(['a', 'b']);
    expect(readBar([])).toBeNull();
    expect(readBar('x')).toBeNull();
  });
  it('draws only what applies, with no divider first, last or doubled', () => {
    const items = [D, 'a', 'b', D, D, 'c', D];
    expect(drawnBar(items, () => true)).toEqual(['a', 'b', D, 'c']);
    expect(drawnBar(items, (id) => id === 'c')).toEqual(['c']);
    expect(drawnBar(items, (id) => id === 'a' || id === 'c')).toEqual(['a', D, 'c']);
    expect(drawnBar(items, () => false)).toEqual([]);
  });
  it('adds before the divider, once; removes, reorders and puts dividers', () => {
    expect(withAdded(['a', D], 'b')).toEqual(['a', 'b', D]);
    expect(withAdded(['a', 'b'], 'b')).toEqual(['a', 'b']);
    expect(withAdded(['a'], 'b')).toEqual(['a', 'b']);
    expect(withoutAt(['a', 'b', 'c'], 1)).toEqual(['a', 'c']);
    expect(moved(['a', 'b', 'c'], 1, -1)).toEqual(['b', 'a', 'c']);
    expect(moved(['a', 'b'], 0, -1)).toEqual(['a', 'b']);
    expect(withDividerAfter(['a', 'b'], 0)).toEqual(['a', D, 'b']);
  });
  it('lists the commands without the dividers, for the suggestions to leave out', () => {
    expect(barCommands(BAR_DEFAULT)).toEqual(['modify.move', 'modify.copy', 'modify.rotate', 'modify.mirror', 'app.delete', 'app.propsOverlay']);
  });
});

describe('the saved settings of the two old toolbars', () => {
  it('migrate: Suggest tools on turns the selection toolbar on, even when it was chosen off', () => {
    expect(readPrefs({ flowChosen: true, selectionToolbar: false, suggestTools: true })).toMatchObject({ selectionToolbar: true, suggestTools: true });
    expect(readPrefs({ flowChosen: true, selectionToolbar: false })).toMatchObject({ selectionToolbar: false });
    expect(readPrefs({ flowChosen: true, selectionToolbar: true })).toMatchObject({ selectionToolbar: true, suggestTools: false });
  });
  it('keep the Quick tools edge, the left by default', () => {
    expect(readPrefs({}).quickToolsEdge).toBe('left');
    expect(readPrefs({ quickToolsEdge: 'right' }).quickToolsEdge).toBe('right');
    expect(readPrefs({ quickToolsEdge: 'top' }).quickToolsEdge).toBe('left');
  });
  it('keep the list and the classic switch', () => {
    expect(readPrefs({})).toMatchObject({ selectionBar: null, classicBars: false });
    expect(readPrefs({ selectionBar: ['modify.move', D, 'app.delete'], classicBars: true })).toMatchObject({ selectionBar: ['modify.move', D, 'app.delete'], classicBars: true });
  });
});
