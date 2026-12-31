import { describe, expect, it } from 'vitest';
import {
  applyRegionBox, applyRegionClick, choiceOfWord, clickWord, cursorSign, picksLabel, rayOnPlane, regionChoices, regionPickArgs, samePlane,
  type RegionPick,
} from './regionPicks';

const sq = (x0: number, x1: number, z = 0): number[][] => [[x0, 0, z], [x1, 0, z], [x1, 2, z], [x0, 2, z]];
const left: RegionPick = { viewId: 'v', point: [0.5, 1, 0], normal: [0, 0, 1], outline: sq(0, 1), holes: [], area: 2 };
const right: RegionPick = { viewId: 'v', point: [3, 1, 0], normal: [0, 0, 1], outline: sq(1, 4), holes: [], area: 6 };
const above: RegionPick = { viewId: 'w', point: [3, 1, 3], normal: [0, 0, 1], outline: sq(1, 4, 3), holes: [], area: 6 };
const none = { shift: false, ctrl: false }, shift = { shift: true, ctrl: false }, ctrl = { shift: false, ctrl: true }, both = { shift: true, ctrl: true };

describe('region picks (docs/plan-sketch-regions-parts.md §1, R1)', () => {
  it('a plain click picks a region alone and goes on at once, as before', () => {
    expect(clickWord(none)).toBe('alone');
    expect(applyRegionClick([left], right, none)).toEqual({ picks: [right], go: true });
  });

  it('Shift or Ctrl adds a region, and on one picked takes it off', () => {
    const two = applyRegionClick([left], right, shift);
    expect(two).toEqual({ picks: [left, right], go: false });
    expect(applyRegionClick(two.picks, left, ctrl).picks).toEqual([right]);
    expect(applyRegionClick([], left, ctrl).picks).toEqual([left]);
  });

  it('Ctrl+Shift only takes off, never adds', () => {
    expect(applyRegionClick([left], right, both).picks).toEqual([left]);
    expect(applyRegionClick([left, right], right, both).picks).toEqual([left]);
  });

  it('a region on another plane is refused with a word, the picks kept', () => {
    const r = applyRegionClick([left], above, shift);
    expect(r.picks).toEqual([left]);
    expect(r.refused).toBeTruthy();
    expect(samePlane(left, right)).toBe(true);
    expect(samePlane(left, above)).toBe(false);
  });

  it('a box with Shift adds the regions inside it, with Ctrl+Shift takes them off', () => {
    expect(applyRegionBox([left], [left, right, above], shift)).toEqual([left, right]);
    expect(applyRegionBox([left, right], [right], both)).toEqual([left]);
  });

  it('the cursor says + where a click adds and − where it takes off', () => {
    expect(cursorSign([left], right, shift)).toBe('+');
    expect(cursorSign([left], left, shift)).toBe('−');
    expect(cursorSign([left], left, both)).toBe('−');
    expect(cursorSign([left], right, both)).toBeNull();
    expect(cursorSign([left], right, none)).toBeNull();
  });

  it('the chip counts the picks and their area', () => {
    expect(picksLabel([left, right])).toBe('2 regions, 8.00 m²');
    expect(picksLabel([left])).toBe('1 region, 2.00 m²');
  });

  it('the engine gets each pick by its view and point, or its element, point and normal', () => {
    const face: RegionPick = { id: 'e1', point: [0.5, 0.5, 1], normal: [0, 0, 1], outline: sq(0, 1, 1), holes: [], area: 2 };
    expect(regionPickArgs([left, face])).toEqual([{ viewId: 'v', point: [0.5, 1, 0] }, { id: 'e1', point: [0.5, 0.5, 1], normal: [0, 0, 1] }]);
  });

  it('Join, Cut and Intersect are offered only with a solid to work on; Push/Pull on a face adds out and cuts in first', () => {
    expect(regionChoices([left], null, 'dme').values.map((v) => v.value)).toEqual(['new', 'each']);
    expect(regionChoices([left], 'sel', 'dme').values.map((v) => v.value)).toEqual(['join', 'cut', 'intersect', 'new', 'each']);
    const face: RegionPick = { ...left, viewId: undefined, id: 'e1' };
    const pp = regionChoices([face], null, 'pushPull');
    expect(pp.value).toBe('auto');
    expect(pp.values[0]!.value).toBe('auto');
    expect(choiceOfWord('each', pp.keys)).toBe('each');
    expect(choiceOfWord('j', pp.keys)).toBe('join');
    expect(choiceOfWord('0.5', pp.keys)).toBeNull();
  });

  it('a ray meets the region\'s plane where the click is', () => {
    expect(rayOnPlane({ origin: [3, 1, 10], dir: [0, 0, -1] }, [0, 0, 1], [0, 0, 0])).toEqual([3, 1, 0]);
    expect(rayOnPlane({ origin: [3, 1, 10], dir: [1, 0, 0] }, [0, 0, 1], [0, 0, 0])).toBeNull();
  });
});
