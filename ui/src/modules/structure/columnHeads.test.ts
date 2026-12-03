import { describe, expect, it } from 'vitest';
import { NO_HEAD, describeHead, headArgs, headDraftOf, takesHead } from './columnHeads';

const mm = (m: number) => String(Math.round(m * 1000));

describe('a column type\'s capital and drop panel', () => {
  it('reads none, or the type\'s parts', () => {
    expect(headDraftOf({})).toEqual(NO_HEAD);
    const h = headDraftOf({ capital: { shape: 'stepped', length: 1, width: 0.8, height: 0.4 }, dropPanel: { length: 2, width: 1.8, thickness: 0.2 } });
    expect(h).toEqual({ capital: 'stepped', capLength: 1, capWidth: 0.8, capHeight: 0.4, drop: true, dropLength: 2, dropWidth: 1.8, dropThickness: 0.2 });
    // A round column's capital keeps its width as its length.
    expect(headDraftOf({ capital: { shape: 'flared', length: 1.2, height: 0.5 } })).toMatchObject({ capital: 'flared', capLength: 1.2, capWidth: 1.2, drop: false });
  });

  it('sends each part, or null for none; a round capital without its width', () => {
    expect(headArgs(NO_HEAD, 'rectangle')).toEqual({ capital: null, dropPanel: null });
    const h = { ...NO_HEAD, capital: 'flared' as const, drop: true };
    expect(headArgs(h, 'rectangle')).toEqual({ capital: { shape: 'flared', length: 1.2, width: 1.2, height: 0.5 }, dropPanel: { length: 2.4, width: 2.4, thickness: 0.25 } });
    expect(headArgs(h, 'circle').capital).toEqual({ shape: 'flared', length: 1.2, height: 0.5 });
  });

  it('only a concrete section takes one', () => {
    expect(['rectangle', 'circle', 'polygon', 'I', undefined].map(takesHead)).toEqual([true, true, true, false, false]);
  });

  it('is described in a few words', () => {
    expect(describeHead({}, false, mm)).toBe('');
    expect(describeHead({ capital: { shape: 'flared', length: 1.2, width: 1.2, height: 0.5 }, dropPanel: { length: 2.4, width: 2.4, thickness: 0.25 } }, false, mm))
      .toBe('flared capital 1200 × 1200 · drop panel 2400 × 2400 × 250');
    expect(describeHead({ capital: { shape: 'stepped', length: 1.2, height: 0.5 } }, true, mm)).toBe('stepped capital Ø1200');
  });
});
