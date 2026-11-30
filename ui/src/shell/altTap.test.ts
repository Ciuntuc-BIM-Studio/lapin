import { describe, expect, it } from 'vitest';
import { IDLE, nextTips, type TipEvent, type TipMode, type TipState } from './altTap';

const key = (type: 'keydown' | 'keyup', k: string, more: Record<string, boolean> = {}): TipEvent => ({ type, key: k, ...more });
function run(mode: TipMode, events: TipEvent[]) {
  let state: TipState = IDLE;
  const prevented: boolean[] = [];
  for (const e of events) { const r = nextTips(state, e, mode); state = r.state; prevented.push(r.prevent); }
  return { state, prevented };
}

describe('Alt key tips, toggle mode', () => {
  it('a clean tap shows the letters, a second tap hides them', () => {
    expect(run('toggle', [key('keydown', 'Alt'), key('keyup', 'Alt')]).state.shown).toBe(true);
    expect(run('toggle', [key('keydown', 'Alt'), key('keyup', 'Alt'), key('keydown', 'Alt'), key('keyup', 'Alt')]).state.shown).toBe(false);
  });
  it('shows nothing while Alt is only held, and a repeating held Alt still counts as one tap', () => {
    expect(run('toggle', [key('keydown', 'Alt')]).state.shown).toBe(false);
    expect(run('toggle', [key('keydown', 'Alt'), key('keydown', 'Alt'), key('keydown', 'Alt'), key('keyup', 'Alt')]).state.shown).toBe(true);
  });
  it('prevents the default only on the keyup of a clean tap (the browser menu bar)', () => {
    expect(run('toggle', [key('keydown', 'Alt'), key('keyup', 'Alt')]).prevented).toEqual([false, true]);
    expect(run('toggle', [key('keydown', 'Alt'), key('keydown', 'q'), key('keyup', 'Alt')]).prevented).toEqual([false, false, false]);
  });
  it('Alt with another key does not toggle', () => {
    expect(run('toggle', [key('keydown', 'Alt'), key('keydown', 'q'), key('keyup', 'q'), key('keyup', 'Alt')]).state.shown).toBe(false);
  });
  it('any other key, Escape, a click or a blur hides the letters', () => {
    const shown = [key('keydown', 'Alt'), key('keyup', 'Alt')];
    expect(run('toggle', [...shown, key('keydown', 'l')]).state.shown).toBe(false);
    expect(run('toggle', [...shown, key('keydown', 'Escape')]).state.shown).toBe(false);
    expect(run('toggle', [...shown, { type: 'pointer' }]).state.shown).toBe(false);
    expect(run('toggle', [...shown, { type: 'blur' }]).state.shown).toBe(false);
  });
  it('a click between Alt down and up cancels the tap', () => {
    expect(run('toggle', [key('keydown', 'Alt'), { type: 'pointer' }, key('keyup', 'Alt')]).state.shown).toBe(false);
  });
  it('Ctrl, Meta or Shift with Alt are ignored', () => {
    for (const mod of ['ctrlKey', 'metaKey', 'shiftKey']) {
      const r = run('toggle', [key('keydown', 'Alt', { [mod]: true }), key('keyup', 'Alt')]);
      expect(r.state.shown).toBe(false);
      expect(r.prevented).toEqual([false, false]);
    }
  });
  it('is ignored in an input, select, textarea or editable element', () => {
    const r = run('toggle', [key('keydown', 'Alt', { editable: true }), key('keyup', 'Alt', { editable: true })]);
    expect(r.state.shown).toBe(false);
    expect(r.prevented).toEqual([false, false]);
  });
  it('a blur after the Alt keydown (Chrome on Windows) cancels that tap; the next one works', () => {
    expect(run('toggle', [key('keydown', 'Alt'), { type: 'blur' }, key('keydown', 'Alt'), key('keyup', 'Alt')]).state.shown).toBe(true);
  });
});

describe('Alt key tips, the other modes', () => {
  for (const mode of ['alt', 'always'] as const) {
    it(`${mode}: shown while Alt is held alone, hidden on release, never prevented`, () => {
      expect(run(mode, [key('keydown', 'Alt')]).state.shown).toBe(true);
      const r = run(mode, [key('keydown', 'Alt'), key('keyup', 'Alt')]);
      expect(r.state.shown).toBe(false);
      expect(r.prevented).toEqual([false, false]);
    });
    it(`${mode}: another key, a blur or a modifier hides or blocks them; a click changes nothing`, () => {
      expect(run(mode, [key('keydown', 'Alt'), key('keydown', 'q')]).state.shown).toBe(false);
      expect(run(mode, [key('keydown', 'Alt'), { type: 'blur' }]).state.shown).toBe(false);
      expect(run(mode, [key('keydown', 'Alt', { ctrlKey: true })]).state.shown).toBe(false);
      expect(run(mode, [key('keydown', 'Alt', { editable: true })]).state.shown).toBe(false);
      expect(run(mode, [key('keydown', 'Alt'), { type: 'pointer' }]).state.shown).toBe(true);
    });
  }
});
