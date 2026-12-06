import { describe, expect, it } from 'vitest';
import { divisionsOf, endJson, gridOf, nextId, ruleText, type Grid } from './CurtainDivisions';

// Forum topic 401, decision 1253: a direction's grid as a table of named divisions, the first one today's rule.
describe('curtain grid divisions', () => {
  it('lists the first division first and gives back the grid a type keeps, a plain one unchanged', () => {
    const plain: Grid = { mode: 'max', spacing: 1.5 };
    expect(divisionsOf(plain)).toEqual([{ mode: 'max', spacing: 1.5 }]);
    expect(gridOf(divisionsOf(plain))).toEqual(plain);
    const two: Grid = { mode: 'max', spacing: 1.5, divisions: [{ id: 'b', mode: 'spacing', spacing: 0.6, start: { from: 'end', at: 3 } }] };
    expect(divisionsOf(two).map((d) => d.id ?? 'first')).toEqual(['first', 'b']);
    expect(gridOf(divisionsOf(two))).toEqual(two);
    expect(gridOf(divisionsOf(two).slice(0, 1))).toEqual(plain);
  });

  it('takes the next free id and keeps an end at the edge as none', () => {
    expect(nextId([{ mode: 'max' }, { id: 'b', mode: 'count' }])).toBe('c');
    expect(nextId([{ mode: 'max' }, { id: 'c', mode: 'count' }])).toBe('b');
    expect(endJson({ from: 'start', at: 0 }, 'start')).toBeNull();
    expect(endJson({ from: 'end', at: 0 }, 'end')).toBeNull();
    expect(endJson({ from: 'end', at: 3 }, 'start')).toEqual({ from: 'end', at: 3 });
  });

  it('tells a rule shortly for the board', () => {
    const len = (m: number) => `${m * 1000}`;
    expect(ruleText({ mode: 'count', count: 3 }, len)).toBe('3 ×');
    expect(ruleText({ mode: 'max', spacing: 1.5 }, len)).toBe('≤ 1500');
    expect(ruleText({ mode: 'offsets', offsets: [1, 2] }, len)).toBe('1000 2000');
  });
});
