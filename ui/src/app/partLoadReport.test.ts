import { describe, expect, it } from 'vitest';
import { needsReview, reportLines, resourceChoices, summaryLine, type LoadReport } from './partLoadReport';

const base = (over: Partial<LoadReport> = {}): LoadReport => ({
  name: 'Table', target: { id: 't', name: 'Table', hash: 'h', uses: 14 }, added: false, placed: 14,
  values: { carried: [], dropped: [] }, sizes: { renamed: [], removed: [] }, outOfRange: [], notBuilding: [],
  resources: { conflicts: [], added: [] }, lossy: false, ...over,
});

describe('the Load into project report', () => {
  it('goes straight through when nothing is lost', () => {
    const r = base({ values: { carried: [{ from: 'Depth', to: 'D', count: 14 }], dropped: [] } });
    expect(needsReview(r)).toBe(false);
    expect(reportLines(r).map((l) => l.text)).toEqual(['{n} placed object(s) updated, their ids kept.', 'Renamed: {from} → {to} ({n} value(s) followed).']);
    expect(summaryLine(r).vars).toEqual({ name: 'Table', n: 14 });
  });

  it('is shown first when values are dropped, sizes removed, objects do not build, a resource conflicts or the project changed', () => {
    const lossy = base({
      lossy: true,
      values: { carried: [], dropped: [{ key: 'Shelf', why: 'removed', count: 3 }] },
      sizes: { renamed: [], removed: [{ name: 'Large', count: 2 }] },
      notBuilding: [{ id: 'x7', name: 'Table 7', reason: 'W is at least 0.4, not 0.2.' }],
    });
    expect(needsReview(lossy)).toBe(true);
    const lines = reportLines(lossy);
    expect(lines.filter((l) => l.lost).map((l) => l.vars)).toEqual([{ n: 3, key: 'Shelf' }, { name: 'Large', n: 2 }, { name: 'Table 7', reason: 'W is at least 0.4, not 0.2.' }]);
    expect(lines.find((l) => l.id === 'x7')).toBeTruthy();
    expect(summaryLine(lossy).vars).toMatchObject({ lost: 5, bad: 1 });
    expect(needsReview(base({ conflict: 'changed' }))).toBe(true);
    expect(needsReview(base({ resources: { conflicts: [{ key: 'material:Oak', class: 'IfcMaterial', name: 'Oak', differs: ['color'], choice: 'keep' }], added: [] } }))).toBe(true);
  });

  it('sends each resource conflict as chosen, the project\'s kept by default', () => {
    const r = base({ resources: { conflicts: [
      { key: 'material:Oak', class: 'IfcMaterial', name: 'Oak', differs: [], choice: 'keep' },
      { key: 'type:abc', class: 'IfcWallType', name: 'Brick', differs: [], choice: 'keep' },
    ], added: [] } });
    expect(resourceChoices(r, { 'type:abc': 'rename' })).toEqual({ 'material:Oak': 'keep', 'type:abc': 'rename' });
  });

  it('says a new part changes no placed object', () => {
    const r = base({ added: true, target: null, placed: 0 });
    expect(reportLines(r)[0].text).toBe('A new part: no placed object changes.');
    expect(summaryLine(r).text).toBe('„{name}” loaded into the project as a new part.');
  });
});
