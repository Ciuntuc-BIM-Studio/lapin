import { describe, expect, it } from 'vitest';
import { structureSummaries, structureTabs, type StructureKind, type StructureSummaryInput } from './structureFrameTabs';

const kinds: StructureKind[] = ['column', 'beam', 'pile', 'strip', 'pad'];
const base: StructureSummaryInput = {
  kind: 'column', shape: 'rectangle', w: 0.3, d: 0.4, sides: 8, material: 'Concrete', pileLength: 12, pileKind: 'BORED', headCapital: 'none', drop: false, wraps: 0,
  stripShape: 'standard', stem: 1.4, fw: 0.6, fh: 0.4, bottom: -1.8, steps: 2,
};

describe('the structure type frame layout', () => {
  it('has unique group ids, no empty tab, and Shape first and Data last for every kind', () => {
    for (const k of kinds) for (const edited of [false, true]) {
      const tabs = structureTabs(k, edited, true);
      const ids = tabs.flatMap((t) => t.groups.map((g) => g.id));
      expect(new Set(ids).size).toBe(ids.length);
      for (const t of tabs) expect(t.groups.length).toBeGreaterThan(0);
      expect(tabs[0].id).toBe('shape');
      expect(tabs[tabs.length - 1].id).toBe('data');
    }
  });
  it('puts each kind\'s own fields on a Construction tab, and a beam\'s lintel and the extensions only once the type is saved', () => {
    const groups = (k: StructureKind, edited: boolean, extras = false) => structureTabs(k, edited, extras).find((t) => t.id === 'build')?.groups.map((g) => g.id) ?? null;
    expect(groups('column', false)).toEqual(['head', 'finish']);
    expect(groups('pile', false)).toEqual(['pile']);
    expect(groups('beam', false)).toBeNull();
    expect(groups('beam', true)).toEqual(['lintel']);
    expect(groups('beam', true, true)).toEqual(['lintel', 'extras']);
    expect(groups('strip', true, true)).toBeNull();
    expect(groups('pad', false)).toBeNull();
  });
  it('shows a foundation, not a section, for a strip or a pad', () => {
    expect(structureTabs('strip', false, false)[0].groups.map((g) => g.id)).toEqual(['foundation', 'material']);
    expect(structureTabs('column', false, false)[0].groups.map((g) => g.id)).toEqual(['section', 'material']);
  });
});

describe('the structure type group summaries', () => {
  it('say a section in millimetres, by its shape', () => {
    expect(structureSummaries(base).section).toEqual(['300 × 400']);
    expect(structureSummaries({ ...base, shape: 'circle' }).section).toEqual(['⌀ 300']);
    expect(structureSummaries({ ...base, shape: 'polygon' }).section).toEqual(['300', '8']);
    expect(structureSummaries({ ...base, shape: 'library', sectionName: 'IPE 300' }).section).toEqual(['IPE 300']);
    expect(structureSummaries({ ...base, shape: 'library' }).section).toEqual([]);
  });
  it('say the material, the head, the finish layers and the pile', () => {
    const s = structureSummaries({ ...base, headCapital: 'flared', drop: true, wraps: 2, material: ' ' });
    expect(s.material).toEqual([]);
    expect(s.head).toEqual(['Flared', 'Drop panel']);
    expect(s.finish).toEqual(['2']);
    expect(structureSummaries(base).head).toEqual([]);
    expect(structureSummaries(base).pile).toEqual(['12000', 'BORED']);
  });
  it('say a foundation by its kind', () => {
    expect(structureSummaries({ ...base, kind: 'strip' }).foundation).toEqual(['600 × 400', '1400']);
    expect(structureSummaries({ ...base, kind: 'strip', stripShape: 'profile' }).foundation).toEqual(['-1800']);
    expect(structureSummaries({ ...base, kind: 'pad' }).foundation).toEqual(['2', '-1800']);
  });
});
