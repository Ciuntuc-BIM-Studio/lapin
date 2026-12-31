import { describe, expect, it } from 'vitest';
import { isImeEnter } from './ime';

describe('isImeEnter', () => {
  it('is true while composing or for keyCode 229', () => {
    expect(isImeEnter({ nativeEvent: { isComposing: true }, keyCode: 13 })).toBe(true);
    expect(isImeEnter({ isComposing: true })).toBe(true);
    expect(isImeEnter({ nativeEvent: { isComposing: false }, keyCode: 229 })).toBe(true);
  });
  it('is false for a plain Enter', () => {
    expect(isImeEnter({ nativeEvent: { isComposing: false }, keyCode: 13 })).toBe(false);
    expect(isImeEnter({})).toBe(false);
  });
});
