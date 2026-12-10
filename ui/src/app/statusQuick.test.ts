import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { graphicsGroups, graphicsValue, layerItems, layersValue, ownGraphicsCount, peekFrontView, readQuick, setQuickShown, stepIndex, useStatusQuick } from './statusQuick';

const layers = [{ name: '0', visible: true, locked: false }, { name: 'A-WALL', visible: false, locked: true }, { name: 'Dims', visible: true, locked: false }];

describe('layers pill', () => {
  it('says All when every layer is shown, else how many', () => {
    expect(layersValue([layers[0], layers[2]])).toEqual({ text: 'All', hidden: 0 });
    expect(layersValue(layers)).toEqual({ text: '2/3', hidden: 1 });
  });
  it('lists the layers in order with the current one marked', () => {
    const items = layerItems(layers, 'Dims');
    expect(items.map((i) => i.name)).toEqual(['0', 'A-WALL', 'Dims']);
    expect(items.map((i) => i.current)).toEqual([false, false, true]);
    expect(items[1]).toMatchObject({ visible: false, locked: true });
    expect(layerItems(layers, 'gone').some((i) => i.current)).toBe(false);
  });
});

describe('graphic overrides pill', () => {
  const sets = [{ id: 's1', name: 'Structural' }, { id: 's2', name: 'No finishes' }];
  it('names the set, else Own, else None', () => {
    expect(graphicsValue(null)).toBe('None');
    expect(graphicsValue({ graphicsSet: 's2', ownCount: 0, sets })).toBe('No finishes');
    expect(graphicsValue({ graphicsSet: 's1', fromStyle: true, ownCount: 0, sets })).toBe('Structural');
    expect(graphicsValue({ ownCount: 2, sets })).toBe('Own');
    expect(graphicsValue({ ownCount: 0, sets })).toBe('None');
  });
  it('counts only graphics that say something', () => {
    expect(ownGraphicsCount(null)).toBe(0);
    expect(ownGraphicsCount({ categories: {}, filters: [], links: {} })).toBe(0);
    expect(ownGraphicsCount({ categories: { walls: { hidden: true } }, ownAnnotationsOnly: true })).toBe(2);
  });
  it('groups the view style and the graphics set, each choice one command', () => {
    const g = graphicsGroups('v1', { graphicsSet: 's1', ownCount: 0, sets }, [{ id: 'a', name: 'Architectural' }], { id: 'a', byDiscipline: 'By the discipline: X' });
    expect(g.map((x) => x.heading)).toEqual(['View style', 'Graphics set']);
    expect(g[0].choices.map((c) => [c.label, c.checked])).toEqual([['By the discipline: X', false], ['Architectural', true]]);
    expect(g[0].choices[0]).toMatchObject({ command: 'view.setStyle', args: { id: 'v1', style: null } });
    expect(g[1].choices.map((c) => [c.label, c.checked])).toEqual([['This view’s own', false], ['Structural', true], ['No finishes', false]]);
    expect(g[1].choices[2]).toMatchObject({ command: 'view.useGraphicsSet', args: { id: 'v1', setId: 's2' } });
  });
  it('marks the style\'s set as the current choice while it is in force', () => {
    const g = graphicsGroups('v1', { graphicsSet: 's1', fromStyle: true, ownCount: 0, sets }, [], { id: null, byDiscipline: 'd' });
    expect(g.map((x) => x.heading)).toEqual(['Graphics set']);
    expect(g[0].choices.map((c) => [c.label, c.checked])).toEqual([['The style’s set', true], ['Structural', false], ['No finishes', false]]);
  });
});

describe('front view and keys', () => {
  const ui = { view: 'plan', view3dId: null, drawingViewId: 'dv', planViewId: 'pv' };
  it('reads the view in front without making one', () => {
    expect(peekFrontView({ ...ui, view: '3d' }, null)).toBe('3d');
    expect(peekFrontView({ ...ui, view: '3d', view3dId: 'v3' }, null)).toBe('v3');
    expect(peekFrontView({ ...ui, view: 'drawing' }, null)).toBe('dv');
    expect(peekFrontView(ui, 'storeyPlan')).toBe('storeyPlan');
    expect(peekFrontView({ ...ui, view: 'schedule' }, null)).toBeNull();
  });
  it('steps through rows and wraps', () => {
    expect(stepIndex('ArrowDown', -1, 3)).toBe(0);
    expect(stepIndex('ArrowDown', 2, 3)).toBe(0);
    expect(stepIndex('ArrowUp', 0, 3)).toBe(2);
    expect(stepIndex('End', 0, 3)).toBe(2);
    expect(stepIndex('Home', 2, 3)).toBe(0);
    expect(stepIndex('a', 1, 3)).toBe(1);
    expect(stepIndex('ArrowDown', -1, 0)).toBe(-1);
  });
});

describe('which controls are shown', () => {
  beforeEach(() => {
    const kept = new Map<string, string>();
    vi.stubGlobal('localStorage', { getItem: (k: string) => kept.get(k) ?? null, setItem: (k: string, v: string) => void kept.set(k, v), removeItem: (k: string) => void kept.delete(k) }); useStatusQuick.setState(readQuick(null));
  });
  afterEach(() => vi.unstubAllGlobals());
  it('shows both unless the user hid one', () => {
    expect(readQuick(null)).toEqual({ layers: true, graphics: true });
    expect(readQuick({ graphics: false })).toEqual({ layers: true, graphics: false });
    expect(readQuick('junk')).toEqual({ layers: true, graphics: true });
  });
  it('keeps a choice for the next start', () => {
    setQuickShown('layers', false);
    expect(useStatusQuick.getState()).toMatchObject({ layers: false, graphics: true });
    expect(readQuick(JSON.parse(localStorage.getItem('lapin.statusQuick')!))).toEqual({ layers: false, graphics: true });
  });
});
