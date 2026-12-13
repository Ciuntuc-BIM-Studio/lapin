import { describe, expect, it } from 'vitest';
import { frameTotals, memberRows, profileChoices, type FrameMemberDto } from './memberFrames';

const m = (key: string, role: string, a: [number, number], b: [number, number], length = 1, volume = 0.01, sectionLabel = '45x95 mm'): FrameMemberDto => ({
  key, role, roleLabel: role, section: sectionLabel, sectionLabel, grade: null, effectiveGrade: 'C24', offset: 0, rank: 1, startJoint: 'auto', endJoint: 'auto', a, b, length, volume, problem: null,
});

/** Members from lines (decision 3266): the properties panel's rows, totals and profile choices. */
describe('member frames in the properties panel', () => {
  it('lists chords first, then by role, each left to right', () => {
    const rows = memberRows([m('m5', 'web', [6, 1], [4, 0]), m('m1', 'bottomChord', [0, 0], [8, 0]), m('m4', 'post', [4, 0], [4, 2]), m('m3', 'topChord', [4, 2], [8, 0]),
      m('m2', 'topChord', [0, 0], [4, 2]), m('m6', 'web', [2, 1], [4, 0])]);
    expect(rows.map((r) => r.key)).toEqual(['m2', 'm3', 'm1', 'm6', 'm5', 'm4']);
  });

  it('adds up the members, their length and volume', () => {
    expect(frameTotals([m('a', 'web', [0, 0], [1, 0], 1.5, 0.02), m('b', 'web', [0, 0], [1, 0], 2.5, 0.03)])).toEqual({ count: 2, length: 4, volume: 0.05 });
  });

  it('offers the profiles in use first, then timber sizes and steel names, without repeats', () => {
    const catalog = { timber: ['45x95 mm', '45x145 mm'], steel: ['IPE 200'], grades: [], roles: [], joints: [] };
    expect(profileChoices(catalog, ['70x145 mm', '45x95 mm'])).toEqual(['70x145 mm', '45x95 mm', '45x145 mm', 'IPE 200']);
    expect(profileChoices(null, ['45x95 mm'])).toEqual(['45x95 mm']);
  });
});
