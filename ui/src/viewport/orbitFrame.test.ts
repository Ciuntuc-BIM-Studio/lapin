/** What a moving 3D frame leaves for the still one (orbitFrame.ts, decision 3552). */

import { describe, expect, it } from 'vitest';
import { perFrame, resortWhileMoving, RESORT_TURN_DEG, StillWork } from './orbitFrame';

describe('the bakes while the camera moves', () => {
  it('wait while it moves and run on the still frame, which is owed only when a moving frame held some', () => {
    const w = new StillWork();
    // Still, wanted: they run.
    expect(w.frame(false, true)).toBe(true);
    expect(w.owed).toBe(false);
    // An orbit: held on every frame, the still frame owed.
    expect(w.frame(true, true)).toBe(false);
    expect(w.frame(true, true)).toBe(false);
    expect(w.owed).toBe(true);
    // The camera stops: they run again, nothing owed any more.
    expect(w.frame(false, true)).toBe(true);
    expect(w.owed).toBe(false);
  });

  it('owe nothing when there is nothing to bake (Drawing, Diagram)', () => {
    const w = new StillWork();
    expect(w.frame(true, false)).toBe(false);
    expect(w.owed).toBe(false);
    expect(w.frame(false, false)).toBe(false);
  });
});

describe('the camera published once a frame', () => {
  const fakeFrames = () => {
    const queue = new Map<number, () => void>();
    let next = 1;
    return {
      raf: (cb: () => void) => { const id = next++; queue.set(id, cb); return id; },
      caf: (id: number) => { queue.delete(id); },
      run: () => { const cbs = [...queue.values()]; queue.clear(); for (const cb of cbs) cb(); },
      waiting: () => queue.size,
    };
  };

  it('however many moves ask for it, one publish in the frame', () => {
    const f = fakeFrames();
    let published = 0;
    const p = perFrame(() => { published++; }, f.raf, f.caf);
    for (let i = 0; i < 9; i++) p.ask();
    expect(published).toBe(0);
    expect(f.waiting()).toBe(1);
    f.run();
    expect(published).toBe(1);
    // A frame with no move publishes nothing.
    f.run();
    expect(published).toBe(1);
  });

  it('flushed by the frame drawn (the interface follows the picture), the frame callback then gone', () => {
    const f = fakeFrames();
    let published = 0;
    const p = perFrame(() => { published++; }, f.raf, f.caf);
    p.ask(); p.ask();
    p.flush();
    expect(published).toBe(1);
    expect(f.waiting()).toBe(0);
    // Nothing asked: a flush does nothing.
    p.flush();
    expect(published).toBe(1);
  });

  it('published at once for a jump, a move still waiting dropped (not published twice)', () => {
    const f = fakeFrames();
    let published = 0;
    const p = perFrame(() => { published++; }, f.raf, f.caf);
    p.ask();
    p.now();
    expect(published).toBe(1);
    f.run();
    expect(published).toBe(1);
    p.ask();
    p.cancel();
    f.run();
    expect(published).toBe(1);
    expect(p.waiting).toBe(false);
  });
});

describe('the glass sorted again while moving', () => {
  const at = (eye: [number, number, number], deg: number) => ({ eye, dir: [Math.cos((deg * Math.PI) / 180), Math.sin((deg * Math.PI) / 180), 0] as [number, number, number] });
  const glass: [number, number, number] = [50, 0, 0];

  it('keeps its order for a small turn and move, sorts it again after a large turn', () => {
    expect(resortWhileMoving(at([0, 0, 0], 0), at([0, 0, 0], RESORT_TURN_DEG - 2), glass)).toBe(false);
    expect(resortWhileMoving(at([0, 0, 0], 0), at([0, 0, 0], RESORT_TURN_DEG + 2), glass)).toBe(true);
  });

  it('sorts it again after a move over a tenth of the distance to the glass', () => {
    expect(resortWhileMoving(at([0, 0, 0], 0), at([0, 4, 0], 0), glass)).toBe(false);
    expect(resortWhileMoving(at([0, 0, 0], 0), at([0, 6, 0], 0), glass)).toBe(true);
  });

  it('sorts it again when the way it looked is not known', () => {
    expect(resortWhileMoving({ eye: [0, 0, 0], dir: [0, 0, 0] }, at([0, 0, 0], 0), glass)).toBe(true);
  });
});
