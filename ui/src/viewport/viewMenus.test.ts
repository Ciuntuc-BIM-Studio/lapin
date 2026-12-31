import { describe, expect, it, vi } from 'vitest';
import { display2dItems, displayMenuItems, zoomMenuItems } from './viewMenus';

describe('the Zoom menu, the same in every view (forum topic 551)', () => {
  it('lists the zoom commands in a fixed order, and runs the one chosen', () => {
    const run = vi.fn();
    const items = zoomMenuItems({ paper: false, hasSelection: true }, run, vi.fn());
    expect(items.map((i) => i.label)).toEqual(['Zoom to fit', 'Zoom to the selection', 'Zoom region', 'Zoom in', 'Zoom out', 'Zoom before']);
    items[0].onSelect();
    items[3].onSelect();
    expect(run.mock.calls).toEqual([['app.zoomFit'], ['app.zoomIn']]);
  });
  it('adds the paper size to a drawing\'s, and waits for a selection to zoom to it', () => {
    const paper = vi.fn();
    const items = zoomMenuItems({ paper: true, hasSelection: false }, vi.fn(), paper);
    expect(items.at(-1)?.label).toBe('Paper size');
    items.at(-1)!.onSelect();
    expect(paper).toHaveBeenCalled();
    expect(items.find((i) => i.label === 'Zoom to the selection')?.disabled).toBe(true);
  });
});

describe('the 3D view\'s Display menu', () => {
  const act = () => ({ setStyle: vi.fn(), toggleXray: vi.fn(), toggleFog: vi.fn(), open: vi.fn() });
  it('gathers the visual style, X-ray, fog, display quality, sky and sun in one list', () => {
    const items = displayMenuItems({ visualStyle: 'edges', fog: true, profile: 'realistic' }, act());
    expect(items.filter((i) => !i.heading).map((i) => i.label)).toEqual(['Shaded', 'Shaded with edges', 'Hidden line', 'Wireframe', 'X-ray', 'Fog', 'Sky and landscape', 'Sun and shadows', 'Display quality…']);
    expect(items.find((i) => i.checked && i.label !== 'Fog')?.label).toBe('Shaded with edges');
    expect(items.find((i) => i.label === 'Fog')?.checked).toBe(true);
    expect(items.find((i) => i.label === 'Display quality…')?.hint).toBe('Realistic');
  });
  it('ticks X-ray on its own, over no style, and each entry does what its ribbon button does', () => {
    const a = act();
    const items = displayMenuItems({ visualStyle: 'xray', fog: false, profile: 'drawing' }, a);
    expect(items.filter((i) => i.checked).map((i) => i.label)).toEqual(['X-ray']);
    items.find((i) => i.label === 'Wireframe')!.onSelect();
    items.find((i) => i.label === 'X-ray')!.onSelect();
    items.find((i) => i.label === 'Fog')!.onSelect();
    items.find((i) => i.label === 'Display quality…')!.onSelect();
    items.find((i) => i.label === 'Sky and landscape')!.onSelect();
    expect(a.setStyle).toHaveBeenCalledWith('wireframe');
    expect(a.toggleXray).toHaveBeenCalled();
    expect(a.toggleFog).toHaveBeenCalled();
    expect(a.open.mock.calls).toEqual([['displayQuality'], ['sun']]);
  });
});

describe('the 3D Display menu\'s white model and its computer settings (U5)', () => {
  it('offers the white model with its tick, ahead of the sky and the sun, and the quality apart under This computer', () => {
    const a = { setStyle: vi.fn(), toggleXray: vi.fn(), toggleFog: vi.fn(), open: vi.fn(), toggleWhite: vi.fn() };
    const items = displayMenuItems({ visualStyle: 'edges', fog: false, profile: 'diagram', whiteModel: true }, a);
    expect(items.filter((i) => !i.heading).map((i) => i.label)).toEqual(['Shaded', 'Shaded with edges', 'Hidden line', 'Wireframe', 'X-ray', 'Fog', 'White model', 'Sky and landscape', 'Sun and shadows', 'Display quality…']);
    expect(items.find((i) => i.label === 'White model')?.checked).toBe(true);
    items.find((i) => i.label === 'White model')!.onSelect();
    expect(a.toggleWhite).toHaveBeenCalled();
    expect(items.filter((i) => i.heading).map((i) => i.label)).toEqual(['Visual style', 'Look', 'This computer']);
    expect(items.at(-1)?.label).toBe('Display quality…');
  });
});

describe('the Display menu of a plan, a section and an elevation (U5)', () => {
  it('lists what the ribbon\'s Graphics group has, with the range and the storeys for a plan only', () => {
    const open = vi.fn();
    const plan = display2dItems({ plan: true }, open);
    expect(plan.filter((i) => !i.heading).map((i) => i.label)).toEqual(['Visibility / Graphics…', 'View range…', 'View settings…', 'Storeys shown…', 'Object styles…']);
    const section = display2dItems({ plan: false }, open);
    expect(section.filter((i) => !i.heading).map((i) => i.label)).toEqual(['Visibility / Graphics…', 'View settings…', 'Object styles…']);
    plan.find((i) => i.label === 'View range…')!.onSelect();
    section.find((i) => i.label === 'Object styles…')!.onSelect();
    expect(open.mock.calls).toEqual([['viewRange'], ['objectStyles']]);
  });

  it('offers the grid axes in 3D (forum topic 663) only when the view gives their state', () => {
    const a = { setStyle: vi.fn(), toggleXray: vi.fn(), toggleFog: vi.fn(), open: vi.fn() };
    const labels = (state: Parameters<typeof displayMenuItems>[0]) => displayMenuItems(state, { ...a, toggleGridAtStorey() {}, toggleGridSphere() {} }).map((i) => i.label);
    expect(labels({ visualStyle: 'edges', fog: false, profile: 'drawing' })).not.toContain('Axes at the working storey');
    const items = displayMenuItems({ visualStyle: 'edges', fog: false, profile: 'drawing', gridAxes: { atStorey: true, sphere: false } }, { ...a, toggleGridAtStorey() {}, toggleGridSphere() {} });
    expect(items.find((i) => i.label === 'Axes at the working storey')?.checked).toBe(true);
    expect(items.find((i) => i.label === 'Axis bubbles as spheres')?.checked).toBe(false);
  });
});
