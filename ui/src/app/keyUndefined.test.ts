import { describe, expect, it } from 'vitest';
import { chordOf } from './shortcuts';
import { isX } from './xrayPeek';

// Chrome's autofill and some IMEs dispatch keydown events whose `key` is undefined (report #208).
describe('key events without a key', () => {
  it('chordOf ignores them', () => {
    expect(chordOf({ ctrlKey: false, metaKey: false, shiftKey: false, key: undefined as unknown as string })).toBeNull();
  });
  it('the X peek ignores them', () => {
    expect(isX({ code: '', key: undefined as unknown as string })).toBe(false);
    expect(isX({ code: 'KeyX', key: undefined as unknown as string })).toBe(true);
  });
});
