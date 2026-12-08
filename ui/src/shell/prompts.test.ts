/**
 * The interface's questions in Lapin's own box (decision 1820): `confirmAction`, `promptText` and `promptLength` open the
 * AskBox and answer only when it is answered; Cancel is no / null, never a yes (Tauri's async `window.confirm` read as yes).
 */

import { afterEach, describe, expect, it } from 'vitest';
import { useAsk } from './AskBox';
import { confirmAction, promptLength, promptText } from './prompts';

/** The question open now; fails the test when none is. */
function open() {
  const a = useAsk.getState().asking;
  if (!a) throw new Error('no question is open');
  return a;
}
/** Answers it as the box would: OK with the answers, or Cancel (null). */
function answer(v: Record<string, string | number> | null) {
  const a = open();
  useAsk.setState({ asking: null });
  a.resolve(v);
}

describe('the questions in Lapin\'s own box', () => {
  afterEach(() => { useAsk.getState().asking?.resolve(null); useAsk.setState({ asking: null }); });

  it('confirmAction shows the phrase, its places filled, and is true only for OK', async () => {
    const yes = confirmAction('Delete the pattern {name}?', { name: 'ANSI31' });
    expect(open().message).toBe('Delete the pattern ANSI31?');
    expect(open().fields).toEqual([]);
    answer({});
    await expect(yes).resolves.toBe(true);

    const no = confirmAction('Delete it?');
    answer(null);
    await expect(no).resolves.toBe(false);
  });

  it('confirmAction stays pending until answered (no answer is read as yes)', async () => {
    let settled = false;
    const p = confirmAction('Overwrite it?').then((v) => { settled = true; return v; });
    await Promise.resolve(); await Promise.resolve();
    expect(settled).toBe(false);
    answer(null);
    expect(await p).toBe(false);
  });

  it('promptText offers the initial text and gives back what was typed, null when cancelled', async () => {
    const name = promptText('Name of the view boundary:', 'Detail 1');
    expect(open().message).toBe('Name of the view boundary:');
    expect(open().fields[0]).toMatchObject({ value: 'Detail 1', text: true });
    answer({ v: 'Detail A' });
    await expect(name).resolves.toBe('Detail A');

    const none = promptText('Name:');
    expect(open().fields[0].value).toBe('');
    answer(null);
    await expect(none).resolves.toBeNull();
  });

  it('promptLength asks in the project\'s unit and gives metres; null when cancelled or not a length', async () => {
    const len = promptLength('True distance:', 2);
    expect(open().message).toMatch(/^True distance: \[.+\]$/);
    answer({ v: open().fields[0].value });
    expect(await len).toBeCloseTo(2, 6);

    const bad = promptLength('True distance:');
    answer({ v: 'abc' });
    await expect(bad).resolves.toBeNull();

    const cancelled = promptLength('True distance:', 1);
    answer(null);
    await expect(cancelled).resolves.toBeNull();
  });

  it('a new question drops the one still open (as Cancel)', async () => {
    const first = confirmAction('First?');
    const second = promptText('Second:');
    await expect(first).resolves.toBe(false);
    answer({ v: 'x' });
    await expect(second).resolves.toBe('x');
  });

});
