import { beforeEach, describe, expect, it } from 'vitest';
import { clampUiTextSize, DEFAULT_PREFS, readPrefs, usePrefs, UI_TEXT_DEFAULT } from './prefs';
import { applyUiTextSize, biggerUiText, resetUiText, smallerUiText } from './uiTextSize';
import { commands } from './commands';

describe('interface text size', () => {
  beforeEach(() => { usePrefs.setState(readPrefs(null), true); });

  it('is 100 % by default, the interface as it always was', () => {
    expect(DEFAULT_PREFS.uiTextSize).toBe(100);
    expect(readPrefs({}).uiTextSize).toBe(100);
    expect(readPrefs({ uiTextSize: 'big' }).uiTextSize).toBe(100);
    expect(readPrefs({ uiTextSize: NaN }).uiTextSize).toBe(100);
  });

  it('is kept within 90 % and 150 %, at the nearest step of 5', () => {
    expect(clampUiTextSize(10)).toBe(90);
    expect(clampUiTextSize(400)).toBe(150);
    expect(clampUiTextSize(113)).toBe(115);
    expect(readPrefs({ uiTextSize: 130 }).uiTextSize).toBe(130);
  });

  it('puts --ui-zoom and data-ui-zoom on the root, and nothing at 100 %', () => {
    const vars = new Map<string, string>();
    const root = { dataset: {} as Record<string, string>, style: { setProperty: (k: string, v: string) => vars.set(k, v), removeProperty: (k: string) => vars.delete(k), getPropertyValue: (k: string) => vars.get(k) ?? '' } } as unknown as HTMLElement;
    applyUiTextSize(130, root);
    expect(root.style.getPropertyValue('--ui-zoom')).toBe('1.3');
    expect(root.dataset.uiZoom).toBe('130');
    applyUiTextSize(UI_TEXT_DEFAULT, root);
    expect(root.style.getPropertyValue('--ui-zoom')).toBe('');
    expect(root.dataset.uiZoom).toBeUndefined();
  });

  it('steps with the keys\' commands and stops at both ends', () => {
    expect(biggerUiText()).toBe(105);
    expect(smallerUiText()).toBe(100);
    for (let i = 0; i < 20; i++) smallerUiText();
    expect(usePrefs.getState().uiTextSize).toBe(90);
    for (let i = 0; i < 20; i++) biggerUiText();
    expect(usePrefs.getState().uiTextSize).toBe(150);
    expect(resetUiText()).toBe(100);
  });

  it('has Ctrl+=, Ctrl+- and Ctrl+0, which no other command takes', () => {
    const keys = (id: string) => commands().find((c) => c.id === id)?.defaults ?? [];
    expect(keys('app.textBigger')).toContain('Ctrl+=');
    expect(keys('app.textSmaller')).toEqual(['Ctrl+-']);
    expect(keys('app.textReset')).toEqual(['Ctrl+0']);
    const mine = ['Ctrl+=', 'Ctrl+Plus', 'Ctrl+-', 'Ctrl+0'];
    for (const c of commands()) if (!c.id.startsWith('app.text')) for (const k of c.defaults ?? []) expect(mine).not.toContain(k);
  });
});
