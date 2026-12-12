/** A 3D grip's drag is always let go or cancelled (forum topic 487, ravk: a wall's top point dragged in 3D stayed stuck, Esc did nothing). */

import { describe, expect, it } from 'vitest';
import { drag3Key, dragStillShown, watchDrag3 } from './grip3dDrag';

/** A stand-in for the overlay and the canvas under it: `contains` as the DOM's. */
const node = (name: string, parent?: { contains: (n: unknown) => boolean }) => {
  const self = { name, nodeType: 1, parent, contains: (n: unknown): boolean => n === self || (!!n && (n as { parent?: unknown }).parent === self) };
  return self;
};

function setUp() {
  const win = new EventTarget();
  const overlay = node('overlay');
  const disc = node('grip disc', overlay);
  const canvas = node('canvas');
  const log: string[] = [];
  const state = { dragging: true, typed: false, by: 0 };
  const off = watchDrag3(win, {
    dragging: () => state.dragging,
    typed: () => state.typed,
    overlay: () => overlay as unknown as Element,
    move: (e) => { state.by = (e as unknown as { clientY: number }).clientY; log.push(`move ${state.by}`); },
    drop: () => { log.push(`drop ${state.by}`); state.dragging = false; },
    cancel: () => { log.push('cancel'); state.dragging = false; },
    clearTyped: () => { log.push('clearTyped'); state.typed = false; },
  });
  // An event dispatched at the window as if it came from `target` (its target is read from the event).
  const fire = (type: string, target: unknown, extra: Record<string, unknown> = {}) => {
    const e = new Event(type, { cancelable: true });
    Object.defineProperty(e, 'target', { value: target });
    Object.assign(e, extra);
    win.dispatchEvent(e);
    return e;
  };
  return { win, overlay, disc, canvas, log, state, off, fire };
}

describe('a 3D grip drag held to its end (forum topic 487)', () => {
  it('the button let go over the canvas, not the grip (its capture lost): the drag is dropped where it was taken, not left hanging', () => {
    const { canvas, log, state, fire } = setUp();
    fire('pointermove', canvas, { clientY: 120 });
    fire('pointerup', canvas);
    expect(log).toEqual(['move 120', 'drop 120']);
    expect(state.dragging).toBe(false);
    // Once let go, the window's events are nobody's.
    fire('pointermove', canvas, { clientY: 200 });
    fire('pointerup', canvas);
    expect(log).toEqual(['move 120', 'drop 120']);
  });

  it('moves and letting go over the grip itself stay the overlay\'s own (no double drop)', () => {
    const { disc, log, fire } = setUp();
    fire('pointermove', disc, { clientY: 50 });
    fire('pointerup', disc);
    expect(log).toEqual([]);
  });

  it('Esc cancels the drag before the shortcuts see it (they would let the selection go and leave the drag behind); a typed distance is cleared first', () => {
    const { canvas, log, state, fire } = setUp();
    state.typed = true;
    let e = fire('keydown', canvas, { key: 'Escape' });
    expect(e.defaultPrevented).toBe(true);
    expect(log).toEqual(['clearTyped']);
    expect(state.dragging).toBe(true);
    e = fire('keydown', canvas, { key: 'Escape' });
    expect(log).toEqual(['clearTyped', 'cancel']);
    expect(state.dragging).toBe(false);
    // Not dragging: Esc is the shortcuts' again.
    e = fire('keydown', canvas, { key: 'Escape' });
    expect(e.defaultPrevented).toBe(false);
    expect(log).toEqual(['clearTyped', 'cancel']);
  });

  it('a cancelled pointer or the window losing the focus cancels it; the other keys are the live box\'s', () => {
    const a = setUp();
    a.fire('keydown', a.canvas, { key: '5' });
    a.fire('pointercancel', a.canvas);
    expect(a.log).toEqual(['cancel']);
    const b = setUp();
    b.fire('blur', null);
    expect(b.log).toEqual(['cancel']);
  });

  it('unwatched, the window is left alone', () => {
    const { canvas, log, off, fire } = setUp();
    off();
    fire('pointerup', canvas);
    fire('keydown', canvas, { key: 'Escape' });
    expect(log).toEqual([]);
  });

  it('Esc\'s meaning and the grip still shown', () => {
    expect(drag3Key('Escape', false)).toBe('cancel');
    expect(drag3Key('Escape', true)).toBe('clearTyped');
    expect(drag3Key('Enter', false)).toBeNull();
    expect(dragStillShown(null, [])).toBe(true);
    expect(dragStillShown('w:profile:p1', ['w:profile:p0', 'w:profile:p1'])).toBe(true);
    // The wall let go (Esc reached the shortcuts, it was deleted or undone): its grip is gone, the drag goes with it.
    expect(dragStillShown('w:profile:p1', [])).toBe(false);
  });
});
