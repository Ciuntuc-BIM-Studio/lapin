import { describe, expect, it } from 'vitest';
import { ctrlEnterAccepts, enterAccepts } from './Dialog';

const base = { key: 'Enter', defaultPrevented: false, mod: false, composing: false, tag: 'INPUT', inputType: 'text', own: false, stillFocused: true };

describe('Enter in a dialog (audit P2)', () => {
  it('accepts from a one-line field', () => {
    expect(enterAccepts(base)).toBe(true);
    expect(enterAccepts({ ...base, inputType: 'number' })).toBe(true);
  });
  it('leaves the key to whoever handled it', () => {
    expect(enterAccepts({ ...base, defaultPrevented: true })).toBe(false);
    expect(enterAccepts({ ...base, stillFocused: false })).toBe(false);
    expect(enterAccepts({ ...base, own: true })).toBe(false);
  });
  it('does not accept from a text area, a select, a button, a checkbox, with a modifier or while composing', () => {
    for (const tag of ['TEXTAREA', 'SELECT', 'BUTTON']) expect(enterAccepts({ ...base, tag })).toBe(false);
    expect(enterAccepts({ ...base, inputType: 'checkbox' })).toBe(false);
    expect(enterAccepts({ ...base, mod: true })).toBe(false);
    expect(enterAccepts({ ...base, composing: true })).toBe(false);
    expect(enterAccepts({ ...base, key: 'a' })).toBe(false);
  });
  it('accepts a text area with Ctrl or Cmd', () => {
    const k = { key: 'Enter', defaultPrevented: false, ctrlOrMeta: true, tag: 'TEXTAREA', own: false };
    expect(ctrlEnterAccepts(k)).toBe(true);
    expect(ctrlEnterAccepts({ ...k, ctrlOrMeta: false })).toBe(false);
    expect(ctrlEnterAccepts({ ...k, tag: 'INPUT' })).toBe(false);
  });
});
