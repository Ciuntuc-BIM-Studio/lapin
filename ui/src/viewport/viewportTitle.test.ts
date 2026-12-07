import { describe, expect, it } from 'vitest';
import { titleArgs, titleTurn, titleTurnGrip, TURN_REACH } from './viewportTitle';

describe('a view title on a sheet (decision 1571)', () => {
  const vp = { x0: 50, y1: 120, title: { x: 50, y: 120, angle: 0, shown: true } };

  it('puts the turning grip along its baseline, up the paper for a turn anticlockwise', () => {
    expect(titleTurnGrip({ x: 50, y: 120, angle: 0 })).toEqual({ x: 50 + TURN_REACH, y: 120 });
    const up = titleTurnGrip({ x: 50, y: 120, angle: 90 });
    expect(up.x).toBeCloseTo(50);
    expect(up.y).toBeCloseTo(120 - TURN_REACH);
  });

  it('turns towards the pointer in 15° steps, Shift free', () => {
    expect(titleTurn(vp.title, { x: 60, y: 110 })).toBe(45);
    expect(titleTurn(vp.title, { x: 60, y: 111 })).toBe(45);
    expect(titleTurn(vp.title, { x: 50, y: 140 })).toBe(-90);
    expect(titleTurn(vp.title, { x: 60, y: 111 }, true)).toBeCloseTo(42);
    expect(titleTurn(vp.title, { x: 30, y: 120 })).toBe(180);
  });

  it('sends the offset from its place, and the angle, only what changed', () => {
    expect(titleArgs(vp, { x: 70, y: 135, angle: 0 })).toEqual({ offset: [20, 15] });
    expect(titleArgs(vp, { x: 50, y: 120, angle: 90 })).toEqual({ angle: 90 });
    expect(titleArgs(vp, { x: 50.1, y: 120, angle: 0 })).toBeNull();
    // A title moved before: the offset is still from its place under the box.
    expect(titleArgs({ ...vp, title: { x: 70, y: 135, angle: 0, shown: true } }, { x: 80, y: 135, angle: 0 })).toEqual({ offset: [30, 15] });
  });
});
