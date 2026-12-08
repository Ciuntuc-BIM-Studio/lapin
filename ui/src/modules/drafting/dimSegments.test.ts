import { describe, expect, it } from 'vitest';
import { drawnArgs, drawnOf, segLooks, segmentMenu } from './dimSegments';

/** A dimension string's segments drawn each its own way (forum topic 415, decision 1780). */
describe('dimension segments', () => {
  it('reads the looks a dimension keeps, one per segment, ignoring what it does not know', () => {
    expect(segLooks([null, { hide: true }, { line: 'second', arrows: 'outside' }, { line: 'middle' }], 5)).toEqual([{}, { hide: true }, { line: 'second', arrows: 'outside' }, {}, {}]);
    expect(segLooks(undefined, 2)).toEqual([{}, {}]);
  });

  it('turns one choice into the command\'s arguments and back', () => {
    expect(drawnArgs('hide')).toEqual({ hide: true });
    expect(drawnArgs('whole')).toEqual({ hide: false, line: '' });
    expect(drawnArgs('first')).toEqual({ hide: false, line: 'first' });
    expect(drawnOf({ hide: true, line: 'first' })).toBe('hide');
    expect(drawnOf({ line: 'both' })).toBe('both');
    expect(drawnOf({})).toBe('whole');
  });

  it('offers hiding a segment unless it is the last drawn, and showing a hidden one', () => {
    const labels = (looks: Parameters<typeof segmentMenu>[2], i: number) => segmentMenu('d', i, looks).map((x) => x.label);
    expect(labels([{}, {}], 0)).toContain('Hide segment');
    expect(labels([{}, { hide: true }], 0)).not.toContain('Hide segment');
    expect(labels([{}, { hide: true }], 1)).toEqual(['Show segment']);
    expect(labels([{ line: 'first' }, {}], 0)).toContain('Whole dimension line');
    const hide = segmentMenu('d', 1, [{}, {}]).find((x) => x.label === 'Hide segment')!;
    expect(hide.run()).toEqual({ command: 'drafting.setDimensionSegment', args: { id: 'd', segment: 1, hide: true } });
  });
});
