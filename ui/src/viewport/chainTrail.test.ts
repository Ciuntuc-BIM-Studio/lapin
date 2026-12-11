import { describe, expect, it } from 'vitest';
import { chainBackAction, trailPush, trailTop, trailUndone, TRAIL_MAX, type TrailEntry } from './chainTrail';

const e = (i: number, seq: number): TrailEntry => ({ from: { x: i, y: 0 }, to: { x: i + 1, y: 0 }, prev: i ? { x: i - 1, y: 0 } : null, run: { first: { x: 0, y: 0 }, pieces: i }, seq });

describe('chain trail', () => {
  it('an Undo of the last piece gives its start back and takes it off the trail', () => {
    const t = [e(0, 5), e(1, 6)];
    const r = trailUndone(t, 6, 7);
    expect(r.entry?.from).toEqual({ x: 1, y: 0 });
    expect(r.trail).toEqual([e(0, 7)]);
  });
  it('two Undos walk back piece after piece', () => {
    let t = [e(0, 5), e(1, 6), e(2, 7)];
    const a = trailUndone(t, 7, 8); t = a.trail;
    expect(a.entry?.from.x).toBe(2);
    // the first Undo counted as an edit: the counter reads 8, and the piece before is the top of the model now
    const b = trailUndone(t, 8, 9);
    expect(b.entry?.from.x).toBe(1);
  });
  it('an Undo of something else (another edit came after the piece) leaves the trail and the tool', () => {
    const t = [e(0, 5), e(1, 6)];
    const r = trailUndone(t, 7, 8);
    expect(r.entry).toBeNull();
    expect(r.trail).toEqual(t);
  });
  it('an empty trail undoes to nothing', () => {
    expect(trailUndone([], 1, 2)).toEqual({ trail: [], entry: null });
    expect(trailTop([], 1)).toBeNull();
  });
  it('is capped', () => {
    let t: TrailEntry[] = [];
    for (let i = 0; i < TRAIL_MAX + 10; i++) t = trailPush(t, e(i, i));
    expect(t).toHaveLength(TRAIL_MAX);
    expect(t[0].from.x).toBe(10);
  });
  it('Backspace undoes the last piece, drops a lone start point, else nothing', () => {
    expect(chainBackAction([e(0, 5)], 5, 1)).toBe('undo');
    expect(chainBackAction([e(0, 5)], 6, 1)).toBe('none');
    expect(chainBackAction([], 6, 1)).toBe('drop');
    expect(chainBackAction([], 6, 2)).toBe('none');
  });
});
