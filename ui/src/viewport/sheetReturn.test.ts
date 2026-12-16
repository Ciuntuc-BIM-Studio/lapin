import { describe, expect, it } from 'vitest';
import { backToSheet, stillThere, type SheetReturn } from './sheetReturn';

const back = (to: SheetReturn['to']): SheetReturn => ({ sheetId: 'S1', to });

describe('sheet return', () => {
  it('lasts while the opened view is the one shown', () => {
    const b = back({ view: 'plan', planViewId: 'V1', storeyId: 'L0' });
    expect(stillThere(b, { view: 'plan', planViewId: 'V1', storeyId: 'L0', selected: ['x'] })).toBe(true);
    expect(stillThere(b, { view: 'plan', planViewId: 'V2' })).toBe(false);
    expect(stillThere(b, { view: 'sheet', planViewId: 'V1' })).toBe(false);
  });
  it('follows a level plan (no plan view id) and a drawing', () => {
    expect(stillThere(back({ view: 'plan', storeyId: 'L0', planViewId: null }), { view: 'plan', planViewId: null, storeyId: 'L0' })).toBe(true);
    expect(stillThere(back({ view: 'plan', storeyId: 'L0', planViewId: null }), { view: 'plan', planViewId: null, storeyId: 'L1' })).toBe(false);
    expect(stillThere(back({ view: 'drawing', drawingViewId: 'D1' }), { view: 'drawing', drawingViewId: 'D2' })).toBe(false);
  });
  it('goes back to its sheet', () => {
    expect(backToSheet(back({ view: '3d' }))).toEqual({ view: 'sheet', sheetId: 'S1' });
  });
});
