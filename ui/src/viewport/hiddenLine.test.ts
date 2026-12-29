import { describe, expect, it } from 'vitest';
import { HIDDEN_LINE_FACE, hiddenLineLooks } from './diagram';
import { displayMenuItems } from './viewMenus';

describe('Hidden line (forum topic 551)', () => {
  it('makes every shown element white and leaves a hidden one hidden', () => {
    const looks = hiddenLineLooks({ a: { color: '#ff0000', opacity: 0.4 }, b: { hidden: true } }, ['a', 'b', 'c']);
    expect(looks.a).toMatchObject({ color: HIDDEN_LINE_FACE, opacity: 0.4 });
    expect(looks.b).toEqual({ hidden: true });
    expect(looks.c).toEqual({ color: HIDDEN_LINE_FACE });
  });
  it('keeps the looks it made, so a view repaints only what changed', () => {
    const own = { opacity: 0.5 };
    expect(hiddenLineLooks({ a: own }, ['a']).a).toBe(hiddenLineLooks({ a: own }, ['a']).a);
  });
  it('is in the Display menu beside the other styles', () => {
    const items = displayMenuItems({ visualStyle: 'hidden', fog: false, profile: 'drawing' }, { setStyle() {}, toggleXray() {}, toggleFog() {}, open() {} });
    const hidden = items.find((i) => i.label === 'Hidden line');
    expect(hidden?.checked).toBe(true);
  });
});
