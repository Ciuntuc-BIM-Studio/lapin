import { describe, expect, it } from 'vitest';
import { addLayer, canShift, layerSummary, removeLayer, setCore, shiftLayer, totalThickness, type StackLayer } from './layerStackOps';

const rows: StackLayer[] = [{ material: 'Render', thickness: 0.02, core: false }, { material: 'Brick', thickness: 0.25, core: true }, { material: 'Plaster', thickness: 0.015, core: false }];

describe('layer stack operations', () => {
  it('adds a layer at the end, or after a row, and never mutates', () => {
    const l = { material: 'Insulation', thickness: 0.1, core: false };
    expect(addLayer(rows, l).map((r) => r.material)).toEqual(['Render', 'Brick', 'Plaster', 'Insulation']);
    expect(addLayer(rows, l, 0).map((r) => r.material)).toEqual(['Render', 'Insulation', 'Brick', 'Plaster']);
    expect(addLayer(rows, l, 9)).toHaveLength(4);
    expect(rows).toHaveLength(3);
  });
  it('removes a layer, and leaves the rows when there is none there', () => {
    expect(removeLayer(rows, 1).map((r) => r.material)).toEqual(['Render', 'Plaster']);
    expect(removeLayer(rows, 7)).toEqual(rows);
    expect(removeLayer(rows, -1)).toEqual(rows);
  });
  it('moves a layer one place, not past the ends', () => {
    expect(shiftLayer(rows, 2, -1).map((r) => r.material)).toEqual(['Render', 'Plaster', 'Brick']);
    expect(shiftLayer(rows, 0, -1)).toEqual(rows);
    expect(shiftLayer(rows, 2, 1)).toEqual(rows);
    expect(canShift(3, 0, -1)).toBe(false);
    expect(canShift(3, 1, 1)).toBe(true);
    expect(canShift(3, 2, 1)).toBe(false);
  });
  it('makes one layer the core and the others not', () => {
    const next = setCore(rows, 2);
    expect(next.map((r) => r.core)).toEqual([false, false, true]);
    expect(rows[1].core).toBe(true);
  });
  it('adds the thicknesses up', () => {
    expect(totalThickness(rows)).toBeCloseTo(0.285, 10);
    expect(totalThickness([])).toBe(0);
    expect(totalThickness([{ thickness: Number.NaN }, { thickness: 0.1 }])).toBe(0.1);
  });
  it('says its count, total and core in a line, nothing for no layers', () => {
    expect(layerSummary(rows)).toEqual(['3', '285 mm', 'Brick']);
    expect(layerSummary([{ material: 'Glass', thickness: 0.006, core: false }])).toEqual(['1', '6 mm']);
    expect(layerSummary([])).toEqual([]);
  });
});
