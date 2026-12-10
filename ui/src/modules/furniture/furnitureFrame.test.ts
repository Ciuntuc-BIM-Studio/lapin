import { describe, expect, it } from 'vitest';
import { furnitureSummaries, furnitureTabs } from './furnitureFrameTabs';

const input = { name: 'Sofa', width: 2.1, depth: 0.9, height: 0.8, paramCount: 3, planSymbol: null, mask: true, fill: false, viewSymbols: 0, materials: ['Oak', 'Fabric'] };

describe('the furniture type frame layout', () => {
  it('has unique group ids and no empty tab, with Parts only for a kind that has its own editor', () => {
    for (const parts of [false, true]) {
      const tabs = furnitureTabs(parts);
      const ids = tabs.flatMap((t) => t.groups.map((g) => g.id));
      expect(new Set(ids).size).toBe(ids.length);
      for (const t of tabs) expect(t.groups.length).toBeGreaterThan(0);
      expect(tabs.some((t) => t.id === 'parts')).toBe(parts);
    }
  });
  it('says the size in millimetres, and a dash\'s worth (nothing) for what is not set', () => {
    const s = furnitureSummaries(input);
    expect(s.size).toEqual(['Sofa', '2100 × 900 × 800']);
    expect(s.params).toEqual(['3']);
    expect(s.plan).toEqual([]);
    expect(s.views).toEqual([]);
    expect(s.materials).toEqual(['Oak', 'Fabric']);
    expect(furnitureSummaries({ ...input, width: null, paramCount: 0 }).size).toEqual(['Sofa']);
    expect(furnitureSummaries({ ...input, paramCount: 0 }).params).toEqual([]);
  });
  it('names the plan symbol, a mask turned off and a fill, and counts the symbols by view', () => {
    const s = furnitureSummaries({ ...input, planSymbol: 'sofa-2', mask: false, fill: true, viewSymbols: 2 });
    expect(s.plan).toEqual(['sofa-2', 'No mask', 'Plan fill']);
    expect(s.views).toEqual(['2']);
  });
});
