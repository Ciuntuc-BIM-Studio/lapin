/** The dialog frame's pure rules (T2 of docs/plan-ui-consolidation.md): summaries, what differs from a style, what is remembered. */

import { describe, expect, it } from 'vitest';
import { anyDiffers, differingKeys, EMPTY_FRAME, isCollapsed, mmText, parseStored, revealPart, shownTab, summaryLine, tabKeyTarget, toggleGroup, withHidden, withTab } from './dialogFrameState';

describe('summaryLine', () => {
  it('joins what is worth saying with a middle dot and leaves the empty parts out', () => {
    expect(summaryLine(['70 × 60', null, '', undefined, false, 'PVC'])).toBe('70 × 60 · PVC');
  });
  it('says a dash when nothing is left', () => {
    expect(summaryLine([])).toBe('—');
    expect(summaryLine([null, ' '])).toBe('—');
  });
  it('cuts a long line with an ellipsis within its limit', () => {
    const line = summaryLine(['a'.repeat(50), 'b'.repeat(50)], 30);
    expect(line.length).toBeLessThanOrEqual(30);
    expect(line.endsWith('…')).toBe(true);
  });
  it('writes millimetres whole, one decimal under 10 mm', () => {
    expect(mmText(0.07)).toBe('70');
    expect(mmText(0.0045)).toBe('4.5');
    expect(mmText(null)).toBeNull();
    expect(mmText(Number.NaN)).toBeNull();
  });
});

describe('what differs from a style', () => {
  const same = (a: unknown, b: unknown) => JSON.stringify(a) === JSON.stringify(b);
  it('names the keys the style sets that the values no longer have, and no others', () => {
    expect(differingKeys({ shape: 1, muntins: 2 }, { shape: 1, muntins: 3, other: 9 }, same)).toEqual(['muntins']);
    expect(differingKeys({ shape: 1 }, { shape: 1, other: 9 }, same)).toEqual([]);
  });
  it('asks whether a group reads any of the differing keys', () => {
    expect(anyDiffers(['muntins'], ['shape', 'muntins'])).toBe(true);
    expect(anyDiffers(['muntins'], ['columns'])).toBe(false);
    expect(anyDiffers([], ['columns'])).toBe(false);
  });
});

describe('what the frame remembers', () => {
  it('collapses and opens a group against its default, the other groups untouched', () => {
    const a = toggleGroup(EMPTY_FRAME, 'frame');
    expect(isCollapsed(a, 'frame')).toBe(true);
    expect(isCollapsed(a, 'glass')).toBe(false);
    expect(isCollapsed(toggleGroup(a, 'frame'), 'frame')).toBe(false);
    expect(isCollapsed(toggleGroup(EMPTY_FRAME, 'sash', true), 'sash', true)).toBe(false);
  });
  it('keeps the tab and the hidden list', () => {
    expect(withTab(EMPTY_FRAME, 'look').tab).toBe('look');
    expect(withHidden(EMPTY_FRAME, true).hidden).toBe(true);
    expect(withHidden(EMPTY_FRAME, false)).toBe(EMPTY_FRAME);
  });
  it('brings the tab of a picked part up and opens its group', () => {
    const parts = { glass: { tab: 'geometry', group: 'glass' } };
    const s = revealPart(toggleGroup({ ...EMPTY_FRAME, tab: 'data' }, 'glass', false), parts, 'glass');
    expect(s.tab).toBe('geometry');
    expect(isCollapsed(s, 'glass', true)).toBe(false);
    expect(revealPart(EMPTY_FRAME, parts, 'unknown')).toBe(EMPTY_FRAME);
  });
  it('reads what was kept, leaving out whatever is unreadable', () => {
    expect(parseStored(null)).toEqual({});
    expect(parseStored('not json')).toEqual({});
    const s = parseStored(JSON.stringify({ newFrame: true, dialogs: { joinery: { hidden: true, tab: 'look', collapsed: { 'joinery.frame': true, bad: 'x' } }, broken: 5 } }));
    expect(s.newFrame).toBe(true);
    expect(s.dialogs?.joinery).toEqual({ hidden: true, rail: null, tab: 'look', view: null, collapsed: { 'joinery.frame': true } });
    expect(s.dialogs?.broken).toBeUndefined();
    expect(parseStored(JSON.stringify({ newFrame: 'yes', chosen: true })).newFrame).toBe(false);
    // Not chosen by the user (an older build stored its default, off): the frame is on, the default since the audit P3.
    expect(parseStored(JSON.stringify({ newFrame: false })).newFrame).toBe(true);
    expect(parseStored(JSON.stringify({ newFrame: false, chosen: true })).newFrame).toBe(false);
    expect(parseStored(null).newFrame ?? true).toBe(true);
  });
});

describe('tabs by keyboard', () => {
  const ids = ['geometry', 'look', 'data'];
  it('moves with the arrows, wrapping, and to the ends with Home and End', () => {
    expect(tabKeyTarget(ids, 'geometry', 'ArrowRight')).toBe('look');
    expect(tabKeyTarget(ids, 'data', 'ArrowRight')).toBe('geometry');
    expect(tabKeyTarget(ids, 'geometry', 'ArrowLeft')).toBe('data');
    expect(tabKeyTarget(ids, 'look', 'Home')).toBe('geometry');
    expect(tabKeyTarget(ids, 'look', 'End')).toBe('data');
  });
  it('leaves every other key alone, and an empty list', () => {
    expect(tabKeyTarget(ids, 'look', 'a')).toBeNull();
    expect(tabKeyTarget([], null, 'ArrowRight')).toBeNull();
  });
  it('shows the remembered tab if the dialog still has it, else the first', () => {
    expect(shownTab(ids, 'look')).toBe('look');
    expect(shownTab(ids, 'gone')).toBe('geometry');
    expect(shownTab([], 'look')).toBeNull();
  });
});
