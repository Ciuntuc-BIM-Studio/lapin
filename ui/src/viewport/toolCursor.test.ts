/** Forum topic 530: the pointer a tool shows says whether it selects or draws. */

import { describe, expect, it } from 'vitest';
import { canvasCursorClass, selectingGesture } from './toolCursor';

describe('which gestures select', () => {
  it('a face and a plain pick select', () => {
    expect(selectingGesture({ kind: 'face', types: ['*'] })).toBe(true);
    expect(selectingGesture({ kind: 'pick', types: ['IfcWall'] })).toBe(true);
  });
  it('a pick that puts something down (a door on a wall, a ghost) draws', () => {
    expect(selectingGesture({ kind: 'pick', placing: () => null })).toBe(false);
    expect(selectingGesture({ kind: 'pick', ghost: () => [] })).toBe(false);
  });
  it('pick then point selects until the first click', () => {
    expect(selectingGesture({ kind: 'pickThenPoint' }, 0)).toBe(true);
    expect(selectingGesture({ kind: 'pickThenPoint' }, 1)).toBe(false);
  });
  it('points, lines and outlines draw', () => {
    for (const kind of ['point', 'twoPoints', 'rectangle', 'polygon', 'polyline', 'threePoints']) expect(selectingGesture({ kind })).toBe(false);
    expect(selectingGesture(null)).toBe(false);
  });
});

describe('the canvas class', () => {
  const base = { hasTool: true, hasStep: false, hovering: false };
  it('is the hand for a selecting tool and the cross for a drawing one', () => {
    expect(canvasCursorClass({ ...base, gesture: { kind: 'face', types: ['IfcSlab'] } })).toBe(' plan-pick');
    expect(canvasCursorClass({ ...base, gesture: { kind: 'twoPoints' } })).toBe(' plan-tool');
  });
  it('keeps what it was for commands and the idle pointer', () => {
    expect(canvasCursorClass({ ...base, hasTool: false, hasStep: true, stepWant: 'point' })).toBe(' plan-tool');
    expect(canvasCursorClass({ ...base, hasTool: false, hasStep: true, stepWant: 'pick' })).toBe(' plan-pick');
    expect(canvasCursorClass({ hasTool: true, hasStep: false, hovering: false })).toBe(' plan-pick');
    expect(canvasCursorClass({ hasTool: false, hasStep: false, hovering: true })).toBe(' plan-pick');
    expect(canvasCursorClass({ hasTool: false, hasStep: false, hovering: false })).toBe('');
  });
});
