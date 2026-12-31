import { describe, expect, it } from 'vitest';
import { SLAB_TABS, STAIR_TABS, WALL_TABS, layersSummary, stairSummaries, wallSummaries } from './typeFrameTabs';

const layers = [{ material: 'Render', thickness: 0.02, core: false }, { material: 'Brick', thickness: 0.25, core: true }];

describe('the wall, floor and stair frame layouts', () => {
  it('give every group a unique id inside its dialog and have no empty tab', () => {
    for (const tabs of [WALL_TABS, SLAB_TABS, STAIR_TABS]) {
      const ids = tabs.flatMap((t) => t.groups.map((g) => g.id));
      const unique = new Set(ids);
      // 'layers' and 'params' may repeat as a tab and a group name, but a group id is used once per dialog except the shared 'identity'/'params'.
      expect(unique.size).toBe(ids.length);
      for (const t of tabs) expect(t.groups.length).toBeGreaterThan(0);
    }
  });
  it('say what a wall type\'s collapsed groups hold', () => {
    const s = wallSummaries({ rows: layers, zones: [{ name: 'First course' }, { name: 'Masonry' }], sweeps: [{}], finishedFloor: 0.05, endShape: null, topShape: null, bottomShape: null, lean: { lean: 5 }, taper: { thicknessTop: 0.2 } });
    expect(s.layers).toEqual(['2', '270 mm', 'Brick']);
    expect(s.zones).toEqual(['First course', 'Masonry']);
    expect(s.sweeps).toEqual(['1']);
    expect(s.floor).toEqual(['50 mm']);
    expect(s.lean).toEqual(['5°', '200 mm']);
  });
  it('say a dash\'s worth (an empty list) when nothing is set', () => {
    const s = wallSummaries({ rows: [], zones: [], sweeps: [], finishedFloor: null, endShape: null, topShape: null, bottomShape: null, lean: { lean: null }, taper: { thicknessTop: null } });
    expect(s.layers).toEqual([]);
    expect(s.zones).toEqual([]);
    expect(s.sweeps).toEqual([]);
    expect(s.floor).toEqual([]);
    expect(s.lean).toEqual([]);
    expect(layersSummary([])).toEqual([]);
  });
  it('say what a stair\'s groups hold, in the labels the dialog shows', () => {
    const spec = { kind: 'stair', width: 1.0, slope: 0, rise: null, rules: { set: 'residential', riserMin: 0.15, riserMax: 0.18, treadMin: 0.25, treadMax: 0.3, minWidth: 0.9 }, construction: { waist: 0.15 }, finish: { treadThickness: 0.03, treadMaterial: 'Oak' }, railing: { sides: 'both', height: 1.0 }, symbols: { numbers: true, label: false, up: true } };
    const s = stairSummaries(spec, { shape: 'Straight', built: 'Waist slab under the steps', railing: 'Balusters', storey: 'The storey above' });
    expect(s.shape).toEqual(['Straight', '1000 mm']);
    expect(s.climbs).toEqual(['The storey above']);
    expect(s.proportions).toEqual(['150–180', '250–300']);
    expect(s.structure).toEqual(['Waist slab under the steps', '150 mm']);
    expect(s.finish).toEqual(['30 mm', 'Oak']);
    expect(s.plan).toEqual(['numbered', 'UP']);
    expect(stairSummaries({ ...spec, kind: 'ramp', slope: 0.0833, rise: 0.5 }, { shape: 'Straight', built: 'x', railing: 'y', storey: 'z' }).proportions).toEqual(['8.3 %']);
  });
});
