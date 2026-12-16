import { describe, expect, it } from 'vitest';
import { parseRules, STARTER_RULES } from './StylesDialog';

describe('layout styles (stage 5, decision 3672)', () => {
  it('reads a style\'s rules as a JSON object and says what is wrong', () => {
    expect(parseRules('{"slab": 0.25}')).toEqual({ rules: { slab: 0.25 } });
    expect(parseRules('')).toEqual({ rules: {} });
    expect('error' in parseRules('[1, 2]')).toBe(true);
    expect('error' in parseRules('{"style": "Other"}')).toBe(true);
    expect('error' in parseRules('{slab: }')).toBe(true);
    expect(parseRules(JSON.stringify(STARTER_RULES))).toEqual({ rules: STARTER_RULES });
  });
});
