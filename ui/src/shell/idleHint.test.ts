import { describe, expect, it } from 'vitest';
import { idleHint } from './idleHint';

describe('the hint bar without a tool (audit P11)', () => {
  it('names Tab and Alt over a grip shared by several elements', () => {
    expect(idleHint({ tool: null, grip: 'shared', selected: 2 })?.map((k) => k.key)).toEqual(['Tab', 'Alt', 'Shift']);
  });
  it('names Shift and Ctrl over one grip, and the selection keys with a selection', () => {
    expect(idleHint({ tool: null, grip: 'single', selected: 1 })?.map((k) => k.key)).toEqual(['Shift', 'Ctrl', 'Esc']);
    expect(idleHint({ tool: null, grip: null, selected: 1 })?.map((k) => k.key)).toEqual(['Delete', 'Esc', 'Tab']);
  });
  it('is silent with nothing selected, and while a tool runs (its own prompt shows)', () => {
    expect(idleHint({ tool: null, grip: null, selected: 0 })).toBeNull();
    expect(idleHint({ tool: 'architecture.wall', grip: 'shared', selected: 1 })).toBeNull();
  });
});
