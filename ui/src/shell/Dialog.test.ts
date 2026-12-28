import { describe, expect, it } from 'vitest';
import { acceptAsClick, ctrlEnterAccepts, enterAccepts, keyAccepts } from './Dialog';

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
  it('leaves the Enter that takes an input method\'s candidate to the field, in WebKit too (audit 28.12.2026)', () => {
    const key = { key: 'Enter', defaultPrevented: false, ctrlKey: false, metaKey: false, altKey: false, shiftKey: false };
    const field = { tag: 'INPUT', inputType: 'text', own: false, stillFocused: true };
    expect(keyAccepts(key, field)).toBe(true);
    expect(keyAccepts({ ...key, isComposing: true }, field)).toBe(false);
    // The desktop app on macOS (WebKit): the candidate's Enter comes after the composition ended, marked only by keyCode 229.
    expect(keyAccepts({ ...key, isComposing: false, keyCode: 229 }, field)).toBe(false);
  });
  it('accepts once for a key held down: its repeats do not accept the next dialog (audit 28.12.2026)', () => {
    const key = { key: 'Enter', defaultPrevented: false, ctrlKey: false, metaKey: false, altKey: false, shiftKey: false };
    const field = { tag: 'INPUT', inputType: 'text', own: false, stillFocused: true };
    expect(keyAccepts({ ...key, repeat: true }, field)).toBe(false);
    expect(keyAccepts({ ...key, ctrlKey: true, repeat: true }, { ...field, tag: 'TEXTAREA' })).toBe(false);
  });
  it('commits the field before it accepts, as a click on the button would (audit 28.12.2026)', () => {
    // A field that commits when it loses the focus (a pen width in Object styles), in a dialog whose Close takes it off the page:
    // a field taken off the page while it has the focus is never told it lost it (React, in Chrome and WebKit alike).
    const commits: string[] = [];
    let mounted = true;
    const field = { typed: '0.25', blur() { if (mounted) commits.push(this.typed); } };
    acceptAsClick(field, { click() { mounted = false; } });
    expect(commits).toEqual(['0.25']);
    expect(mounted).toBe(false);
    // What the field's commit turned off (a value that does not read) is not clicked.
    let clicked = 0;
    const primary = { disabled: false, click() { clicked++; } };
    acceptAsClick({ blur() { primary.disabled = true; } }, primary);
    expect(clicked).toBe(0);
  });
});
