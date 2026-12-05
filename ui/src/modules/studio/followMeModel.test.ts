import { describe, expect, it } from 'vitest';
import { followMeArgs } from './followMeModel';

const base = { profile: 'face' as const, library: '', section: '', rotation: 0, upright: false, hidePath: false };

/** Forum topic 381 (decision 1177): Follow Me's profile, path and options as the engine takes them. */
describe('Follow Me\'s arguments', () => {
  it('a face or a sketch picked, the path as given', () => {
    expect(followMeArgs(base, { id: 'e', point: [0, 0, 0], normal: [0, 0, 1] }, { id: 'p' })).toEqual({ profile: { id: 'e', point: [0, 0, 0], normal: [0, 0, 1] }, path: { id: 'p' } });
    expect(followMeArgs({ ...base, profile: 'sketch', upright: true, hidePath: true }, { sketchId: 's' }, { edges: [] })).toEqual({ profile: { sketchId: 's' }, path: { edges: [] }, upright: true, hidePath: true });
  });

  it('a project profile first, else a steel section by name, turned', () => {
    expect(followMeArgs({ ...base, profile: 'library', library: 'P1', section: 'IPE 200', rotation: 90 }, null, { id: 'p' })).toEqual({ profile: { profileId: 'P1', rotation: 90 }, path: { id: 'p' } });
    expect(followMeArgs({ ...base, profile: 'library', section: ' HEA 160 ' }, null, { id: 'p' })).toEqual({ profile: { section: 'HEA 160' }, path: { id: 'p' } });
    expect(followMeArgs({ ...base, profile: 'library' }, null, { id: 'p' })).toBeNull();
  });
});
