import { describe, expect, it } from 'vitest';
import { chordOf } from './shortcuts';
import { isX } from './xrayPeek';
import { handleKeydown } from './keys';

// Chrome's autofill and some IMEs dispatch keydown events whose `key` is undefined (report #208).
describe('key events without a key', () => {
  it('chordOf ignores them', () => {
    expect(chordOf({ ctrlKey: false, metaKey: false, shiftKey: false, key: undefined as unknown as string })).toBeNull();
  });
  it('the X peek ignores them', () => {
    expect(isX({ code: '', key: undefined as unknown as string })).toBe(false);
    expect(isX({ code: 'KeyX', key: undefined as unknown as string })).toBe(true);
  });
  it('the window\'s keydown ignores them, whatever is on', () => {
    let acted = false;
    const live = { active: true, text: '12', owner: 'tool', typed: true } as never;
    expect(() => handleKeydown({ key: undefined as unknown as string, code: '', ctrlKey: false, metaKey: false, shiftKey: false, altKey: false, defaultPrevented: false, target: null, preventDefault: () => undefined },
      () => ({ screen: 'workspace', live, buffer: '', keymap: { chords: {} } }) as never, () => { acted = true; })).not.toThrow();
    expect(acted).toBe(false);
  });
});
