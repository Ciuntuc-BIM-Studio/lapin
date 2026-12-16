/** The project map's window state: shown or hidden at any time, folded groups, a place kept inside the window. */

import { afterEach, describe, expect, it } from 'vitest';
import { mapVisible, setProjectMapOpen, setProjectMapRect, toggleMapFold, toggleProjectMap, useProjectMap } from './projectMapState';

afterEach(() => { useProjectMap.setState({ open: null, folded: [] }); });

describe('the project map window', () => {
  it('follows the optional layout until the user chooses, then the user\'s choice', () => {
    expect(mapVisible(null, false)).toBe(false);
    expect(mapVisible(null, true)).toBe(true);
    expect(mapVisible(false, true)).toBe(false);
    expect(mapVisible(true, false)).toBe(true);
  });

  it('starts hidden and is shown or hidden by the command at any time', () => {
    expect(useProjectMap.getState().open).toBeNull();
    toggleProjectMap();
    expect(useProjectMap.getState().open).toBe(true);
    setProjectMapOpen(false);
    expect(useProjectMap.getState().open).toBe(false);
  });

  it('folds a node and opens it again', () => {
    toggleMapFold('sheet');
    toggleMapFold('levels');
    expect(useProjectMap.getState().folded).toEqual(['sheet', 'levels']);
    toggleMapFold('sheet');
    expect(useProjectMap.getState().folded).toEqual(['levels']);
  });

  it('keeps its place inside the window', () => {
    setProjectMapRect({ x: -500, y: 99999, w: 10, h: 99999 });
    const r = useProjectMap.getState().rect;
    expect(r.x).toBeGreaterThanOrEqual(0);
    expect(r.w).toBeGreaterThanOrEqual(220);
    expect(r.y + r.h).toBeLessThanOrEqual(1000);
  });
});
