import { describe, expect, it } from 'vitest';
import { codeFields, codeKey, codeUses, sameCodes, type JobCode } from './surveyCodes';

describe('the survey codes of a job (issue #293, step 2)', () => {
  const codes: JobCode[] = [{ code: 'ground', points: 5, use: 'ground' }, { code: 'wall', points: 2, use: 'feature' }, { code: '', points: 1, use: null }];

  it('offers each code as the project has it, one it does not have into the surface, and asks whether to keep them', () => {
    const fields = codeFields(codes);
    expect(fields.map((f) => f.value)).toEqual(['ground', 'feature', 'ground', '1']);
    expect(fields.map((f) => f.label)).toEqual(['ground (5)', 'wall (2)', '(no code) (1)', 'Keep these for the project']);
  });

  it('gives the import the exact codes, the points without one included', () => {
    expect(codeUses(codes, { c0: 'ground', c1: 'ignore', c2: 'feature', keep: '0' })).toEqual({ uses: { ground: 'ground', wall: 'ignore', '': 'feature' }, remember: false });
  });

  it('takes codes that differ in capitals or spaces for one, as the engine does', () => {
    expect(sameCodes([{ code: 'Wall', points: 2 }, { code: 'tree', points: 1 }, { code: ' WALL ', points: 3 }])).toEqual([{ code: 'Wall', points: 5 }, { code: 'tree', points: 1 }]);
  });

  it('keeps apart the codes the engine keeps apart (ß is not SS), and any name is a code', () => {
    expect(sameCodes([{ code: 'straße', points: 3 }, { code: 'STRASSE', points: 1 }, { code: 'Straße', points: 1 }])).toEqual([{ code: 'straße', points: 4 }, { code: 'STRASSE', points: 1 }]);
    expect(codeKey(' però ')).toBe('PERÒ');
    const { uses } = codeUses([{ code: '__proto__', points: 1 }], { c0: 'ignore', keep: '1' });
    expect(JSON.stringify(uses)).toBe('{"__proto__":"ignore"}');
  });
});
