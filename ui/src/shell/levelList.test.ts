import { describe, expect, it } from 'vitest';
import { LEVELS_SCROLL_FROM, levelsShown } from './levelList';

describe('the Levels section of the project browser (forum topic 391, decision 2274)', () => {
  it('folds: no rows while folded', () => {
    expect(levelsShown(28, true, false)).toEqual({ rows: false, scroll: false });
    expect(levelsShown(3, true, false)).toEqual({ rows: false, scroll: false });
  });

  it('scrolls in a list of its own from many levels on, unfolded', () => {
    expect(levelsShown(LEVELS_SCROLL_FROM - 1, false, false)).toEqual({ rows: true, scroll: false });
    expect(levelsShown(LEVELS_SCROLL_FROM, false, false)).toEqual({ rows: true, scroll: true });
    expect(levelsShown(28, false, false)).toEqual({ rows: true, scroll: true });
  });

  it('shows every level when the browser is opened on its levels alone (the rail), folded or not', () => {
    expect(levelsShown(28, true, true)).toEqual({ rows: true, scroll: false });
    expect(levelsShown(28, false, true)).toEqual({ rows: true, scroll: false });
  });
});
