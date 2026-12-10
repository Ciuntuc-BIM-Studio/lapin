import { describe, expect, it } from 'vitest';
import { parseBars, railCollapsed } from './bars';

describe('rail collapse', () => {
  it('starts expanded, and a state saved before the right rail could collapse loads unchanged', () => {
    const none = parseBars(null);
    expect(railCollapsed(none, 'left', 'model') || railCollapsed(none, 'right', 'model')).toBe(false);
    const old = parseBars(JSON.stringify({ quickToolsHidden: { model: true }, scheduleEditor: false }));
    expect(railCollapsed(old, 'left', 'model')).toBe(true);
    expect(railCollapsed(old, 'left', 'docs')).toBe(false);
    expect(railCollapsed(old, 'right', 'model')).toBe(false);
    expect(old.scheduleEditor).toBe(false);
  });

  it('keeps the rails apart: the left per view kind, the right once', () => {
    const s = parseBars(JSON.stringify({ rightRailCollapsed: true }));
    expect(railCollapsed(s, 'right', 'model') && railCollapsed(s, 'right', 'docs')).toBe(true);
    expect(railCollapsed(s, 'left', 'model') || railCollapsed(s, 'left', 'docs')).toBe(false);
  });

  it('survives damaged storage', () => {
    expect(railCollapsed(parseBars('{oops'), 'right', 'model')).toBe(false);
  });
});
