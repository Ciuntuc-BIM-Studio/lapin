import { describe, expect, it } from 'vitest';
import { POLISH_SPOT_MARKS, spotMarkChoice } from './spotMark';

/** A spot level's mark (forum topic 364, decision 1123): what the choice shows for a stored mark. */
describe('spotMarkChoice', () => {
  it('shows none as inherited, Lapin\'s triangles by name and anything else as a symbol', () => {
    expect(spotMarkChoice(null)).toBe('');
    expect(spotMarkChoice(undefined)).toBe('');
    expect(spotMarkChoice('')).toBe('');
    expect(spotMarkChoice('open')).toBe('open');
    expect(spotMarkChoice('filled')).toBe('filled');
    expect(spotMarkChoice('half')).toBe('half');
    expect(spotMarkChoice('builtin:sym:spot-level')).toBe('symbol');
    expect(spotMarkChoice('sym-1234')).toBe('symbol');
  });

  it('the Polish practice: open on a finish, filled on the structure', () => {
    expect(POLISH_SPOT_MARKS).toEqual({ spotMarkFinish: 'open', spotMarkStructure: 'filled' });
  });
});
