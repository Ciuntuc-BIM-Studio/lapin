import { describe, expect, it } from 'vitest';
import { bimifyRequest, initialChoices, shapeLabel, shortClass, type ClassifyItem, type ClassifySurvey } from './bimifyModel';

const item = (over: Partial<ClassifyItem>): ClassifyItem => ({
  id: 'a', name: 'Box 1', kind: 'solid', current: 'IfcBuildingElementProxy', class: 'IfcWall', suggested: 'IfcWall', confidence: 1,
  shape: 'plate', stands: 'standing', classed: false, thickness: 0.3, lengths: [5, 3], fill: 1, convertible: true, ...over,
});

const survey = (items: ClassifyItem[]): ClassifySurvey => ({ items, skipped: {}, native: ['IfcWall', 'IfcSlab', 'IfcColumn', 'IfcBeam'] });

/** 3D to BIM's dialog (decision 1193): its first choices and what it sends. */
describe('Classify and convert', () => {
  it('names the shape the engine read', () => {
    expect(shapeLabel({ shape: 'plate', stands: 'standing', classed: false })).toBe('Standing plate');
    expect(shapeLabel({ shape: 'plate', stands: 'leaning', classed: false })).toBe('Leaning plate');
    expect(shapeLabel({ shape: 'bar', stands: 'upright', classed: false })).toBe('Upright bar');
    expect(shapeLabel({ shape: 'block', stands: '', classed: false })).toBe('Block');
    expect(shortClass('IfcColumn')).toBe('Column');
  });

  it('ticks what it is sure of, leaves a block and an unsure shape for the user, and tries as native only what can be', () => {
    const s = survey([
      item({ id: 'w' }),
      item({ id: 'b', class: 'IfcBuildingElementProxy', shape: 'block', stands: '', confidence: 0.3 }),
      item({ id: 'u', class: 'IfcSlab', confidence: 0.4 }),
      item({ id: 'r', class: 'IfcRoof', stands: 'leaning' }),
      item({ id: 'k', class: 'IfcWall', convertible: false, why: 'it takes part in a boolean' }),
    ]);
    const c = initialChoices(s);
    expect(c.w).toEqual({ on: true, cls: 'IfcWall', native: true });
    expect(c.b.on).toBe(false);
    expect(c.u.on).toBe(false);
    expect(c.r).toEqual({ on: true, cls: 'IfcRoof', native: false });
    expect(c.k).toEqual({ on: true, cls: 'IfcWall', native: false });
    const req = bimifyRequest(s, c)!;
    expect(req.items).toEqual([
      { id: 'w', class: 'IfcWall', native: true },
      { id: 'r', class: 'IfcRoof', native: false },
      { id: 'k', class: 'IfcWall', native: false },
    ]);
    expect(req.convert).toBe(true);
  });

  it('sends nothing when no row is ticked', () => {
    const s = survey([item({ id: 'b', class: 'IfcBuildingElementProxy', confidence: 0.2 })]);
    expect(bimifyRequest(s, initialChoices(s))).toBeNull();
  });
});
