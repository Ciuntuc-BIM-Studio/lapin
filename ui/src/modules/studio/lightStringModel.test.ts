import { describe, expect, it } from 'vitest';
import { checkLight, clickedPoints, lightArgs, lightFieldShown } from './lightStringModel';
import { blankRound, roundAddArgs, roundEditOf, roundUpdateArgs } from './roundBodyModel';

const metres = (t: string): number | null => { const n = Number(t.replace(/\s*m$/, '')); return Number.isFinite(n) ? n : null; };
const text = (m: number) => `${m} m`;

describe('the Light string dialog', () => {
  it('shows the fields of the line chosen', () => {
    expect(lightFieldShown('z', { line: 'points' })).toBe(true);
    expect(lightFieldShown('z', { line: 'spiral' })).toBe(false);
    expect(lightFieldShown('turns', { line: 'spiral' })).toBe(true);
    expect(lightFieldShown('sag', { line: 'spiral' })).toBe(false);
    expect(lightFieldShown('count', { by: 'count' })).toBe(true);
    expect(lightFieldShown('spacing', { by: 'count' })).toBe(false);
  });

  it('makes a sagging string by spacing, and a spiral by count with its cable', () => {
    expect(lightArgs({ line: 'points', by: 'spacing', spacing: 0.17, sag: 0.12, sagEvery: 1.25, sagShape: 'parabola', z: 1.2, cable: 0 }))
      .toEqual({ spacing: 0.17, sag: 0.12, sagEvery: 1.25, sagShape: 'parabola', z: 1.2 });
    expect(lightArgs({ line: 'spiral', by: 'count', count: 200, sag: 0.3, cx: 5, cy: 5, sz: 1, height: 4, turns: 7, radius: 1.2, radiusTop: 0.2, cable: 0.003 }))
      .toEqual({ count: 200, spiral: { center: [5, 5], z: 1, height: 4, turns: 7, radius: 1.2, radiusTop: 0.2 }, cable: 0.003 });
    expect(clickedPoints([{ x: 1, y: 2 }], 3)).toEqual([[1, 2, 3]]);
  });

  it('says what is wrong by its field', () => {
    expect(checkLight({ by: 'count', count: 1 })?.key).toBe('count');
    expect(checkLight({ by: 'spacing', spacing: 0 })?.key).toBe('spacing');
    expect(checkLight({ by: 'spacing', spacing: 0.2, line: 'spiral', turns: 0 })?.key).toBe('turns');
    expect(checkLight({ by: 'spacing', spacing: 0.2, line: 'points', sag: 0.1, cable: 0 })).toBeNull();
  });
});

describe('the Parts editor\'s round bodies', () => {
  it('adds a torus standing on y, its numbers lengths or formulas', () => {
    const f = { ...blankRound('torus', text), radius: '=R', tube: '0.05 m', axis: 'y' as const, z: '1.5 m' };
    expect(roundAddArgs('p', f, metres)).toEqual({ args: { partId: 'p', shape: 'torus', radius: 'R', tube: 0.05, axis: 'y', offset: [0, 0, 1.5], mode: 'new' } });
    expect(roundAddArgs('p', { ...f, radius: '0.04 m' }, metres)).toEqual({ problem: 'The tube radius is smaller than the ring radius.' });
  });

  it('sends only what changed on a sphere', () => {
    const was = roundEditOf({ op: 'sphere', radius: 0.02, offset: [0, 0, 0.1] }, text);
    expect(was.z).toBe('0.1 m');
    expect(roundUpdateArgs('p', 'Bulb', was, was, metres)).toBeNull();
    expect(roundUpdateArgs('p', 'Bulb', was, { ...was, radius: '0.03 m' }, metres)).toEqual({ args: { partId: 'p', name: 'Bulb', radius: 0.03 } });
  });
});
