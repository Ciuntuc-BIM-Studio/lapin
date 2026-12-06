import { describe, expect, it } from 'vitest';
import { cleanRows, duplicateClasses, filedClass, rowsChanged, validRow } from './classLayersModel';

describe('layers by IFC class (decision 1400)', () => {
  it('keeps the rows the engine keeps: trimmed, complete, a class once', () => {
    const rows = [
      { class: ' IfcWall ', layer: ' Väggar ' },
      { class: 'IfcSlab', layer: '' },
      { class: 'Wall', layer: 'Walls' },
      { class: 'ifcwall', layer: 'Twice' },
      { class: 'IfcDoor', layer: 'Dörrar' },
    ];
    expect(cleanRows(rows)).toEqual([{ class: 'IfcWall', layer: 'Väggar' }, { class: 'IfcDoor', layer: 'Dörrar' }]);
    expect(validRow({ class: 'IfcWall', layer: 'x'.repeat(65) })).toBe(false);
    expect([...duplicateClasses(rows)]).toEqual(['ifcwall']);
  });

  it('says whether the rows edited differ from the stored ones', () => {
    const stored = [{ class: 'IfcWall', layer: 'Walls' }];
    expect(rowsChanged([{ class: 'IfcWall ', layer: 'Walls' }, { class: '', layer: '' }], stored)).toBe(false);
    expect(rowsChanged([{ class: 'IfcWall', layer: 'Väggar' }], stored)).toBe(true);
  });

  it('offers a layer to elements, not to types or the spatial structure', () => {
    expect(filedClass('IfcWall')).toBe(true);
    expect(filedClass('IfcGroup')).toBe(true);
    expect(filedClass('IfcWallType')).toBe(false);
    expect(filedClass('IfcBuildingStorey')).toBe(false);
    expect(filedClass('LapinSheet')).toBe(false);
  });
});
