import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { hasOwnLetterStyle, letterStyleArgs, ownLetterOffset, ownLetterSize } from './legLetter';

const sw = (props: Record<string, unknown> = {}) => ({ id: 's1', props } as unknown as NodeDto);

describe('a switch leg letter style', () => {
  it('reads what the switch gives, and nothing for what is out of range', () => {
    expect(ownLetterSize(sw({ legLetterSize: 3.5 }))).toBe(3.5);
    expect(ownLetterSize(sw({ legLetterSize: 99 }))).toBeNull();
    expect(ownLetterSize(sw())).toBeNull();
    expect(ownLetterOffset(sw({ legLetterOffset: [1, -3] }))).toEqual([1, -3]);
    expect(ownLetterOffset(sw({ legLetterOffset: 'x' }))).toBeNull();
    expect(hasOwnLetterStyle(sw())).toBe(false);
    expect(hasOwnLetterStyle(sw({ legLetterSize: 4 }))).toBe(true);
  });

  it('sends the size alone, or none to go back to the default', () => {
    expect(letterStyleArgs(sw(), { size: 4 })).toEqual({ switchId: 's1', size: 4 });
    expect(letterStyleArgs(sw({ legLetterSize: 4 }), { size: null })).toEqual({ switchId: 's1', size: null });
  });

  it('changes one axis of the offset and keeps the other as it shows', () => {
    expect(letterStyleArgs(sw(), { axis: 0, value: 5 }).offset).toEqual([5, 2]);
    expect(letterStyleArgs(sw({ legLetterOffset: [5, -1] }), { axis: 1, value: 4 }).offset).toEqual([5, 4]);
  });

  it('clears one axis to its default, the whole offset when the other is the default too', () => {
    expect(letterStyleArgs(sw({ legLetterOffset: [5, -1] }), { axis: 0, value: null }).offset).toEqual([2, -1]);
    expect(letterStyleArgs(sw({ legLetterOffset: [5, 2] }), { axis: 0, value: null }).offset).toBeNull();
  });

  it('resets both', () => {
    expect(letterStyleArgs(sw({ legLetterSize: 4 }), { reset: true })).toEqual({ switchId: 's1', size: null, offset: null });
  });
});
