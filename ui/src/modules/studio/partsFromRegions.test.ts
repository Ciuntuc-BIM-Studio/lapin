import { describe, expect, it } from 'vitest';
import { groupsOf, partsArgs } from './partsFromRegions';
import type { RegionPick } from './regionPicks';

const pick = (x: number): RegionPick => ({ viewId: 'plan:s', point: [x, 1, 0], normal: [0, 0, 1], outline: [], holes: [], area: 1 });

describe('Make parts from regions (stage R3)', () => {
  it('gathers the picks in groups at the G breaks, empty runs dropped', () => {
    expect(groupsOf(5, [])).toEqual([[0, 1, 2, 3, 4]]);
    expect(groupsOf(5, [2, 2, 4])).toEqual([[0, 1], [2, 3], [4]]);
    expect(groupsOf(3, [0, 3])).toEqual([[0, 1, 2]]);
  });

  it('sends the groups only for GROUPS, the part only for INTO, publish as all', () => {
    const picks = [pick(1), pick(3), pick(5)];
    expect(partsArgs(picks, { how: 'each', depth: 0.2, breaks: [1], into: 'p1', publish: false })).toEqual({ picks: picks.map((p) => ({ viewId: p.viewId, point: p.point })), depth: 0.2, how: 'each' });
    const g = partsArgs(picks, { how: 'groups', depth: 0.2, breaks: [1], into: null, publish: true });
    expect(g.groups).toEqual([[0], [1, 2]]);
    expect(g.publish).toBe('all');
    expect(partsArgs(picks, { how: 'into', depth: 0.2, breaks: [], into: 'p1', publish: false }).partId).toBe('p1');
  });
});
