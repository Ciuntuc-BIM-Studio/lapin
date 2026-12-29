import { describe, expect, it, vi } from 'vitest';
import { displayMenuItems, zoomMenuItems } from './viewMenus';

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
    expect(items.filter((i) => !i.heading).map((i) => i.label)).toEqual(['Shaded', 'Shaded with edges', 'Hidden line', 'Wireframe', 'X-ray', 'Fog', 'Display quality…', 'Sky and landscape', 'Sun and shadows']);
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
