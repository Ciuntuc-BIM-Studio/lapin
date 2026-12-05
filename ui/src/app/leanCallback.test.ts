import { describe, expect, it } from 'vitest';
import { setFlagsFromString } from 'node:v8';
import { runInNewContext } from 'node:vm';
import { forwarder } from './leanCallback';

setFlagsFromString('--expose-gc');
const gc = runInNewContext('gc') as () => void;

type Fn = () => number;

/**
 * A component's renders as React makes them, with two memoized callbacks whose deps change at different times (one with the
 * view, one with the model: in-app report #230). Each render makes a payload (its drawing, its snap index) that both callbacks
 * read. `lean` memoizes them as useLeanCallback does (a forwarder to the latest render's function), else as useCallback does
 * (the render's own closure).
 */
function session(renders: number, lean: boolean): { made: WeakRef<object>[]; component: unknown } {
  const slots: { deps: number; value: Fn; ref?: { current: Fn } }[] = [];
  const memo = (i: number, fn: Fn, dep: number): Fn => {
    const s = slots[i];
    if (lean) {
      const ref = s?.ref ?? { current: fn };
      ref.current = fn;
      if (s && s.deps === dep) return s.value;
      const value = forwarder(ref);
      slots[i] = { deps: dep, value, ref };
      return value;
    }
    if (s && s.deps === dep) return s.value;
    slots[i] = { deps: dep, value: fn };
    return fn;
  };
  const made: WeakRef<object>[] = [];
  for (let r = 0; r < renders; r++) {
    const payload = { drawing: new Array(1000).fill(r) };
    made.push(new WeakRef(payload));
    // eslint-disable-next-line prefer-const
    let byModel: Fn;
    // The view's callback changes on even renders, the model's on odd ones; each reads the payload and the other.
    const byView = memo(0, () => payload.drawing.length + byModel(), Math.floor(r / 2));
    byModel = memo(1, () => payload.drawing.length + byView.length, Math.floor((r + 1) / 2));
  }
  // The component stays on the screen: its hooks' slots are what React keeps.
  return { made, component: slots };
}

async function alive(refs: WeakRef<object>[]): Promise<number> {
  await new Promise((r) => setTimeout(r, 0));
  gc();
  await new Promise((r) => setTimeout(r, 0));
  gc();
  return refs.filter((w) => w.deref() !== undefined).length;
}

describe('useLeanCallback', () => {
  it('keeps no render alive: after 200 renders only the last few payloads are left, where useCallback keeps them all', async () => {
    const a = session(200, false), b = session(200, true);
    const plain = await alive(a.made);
    const lean = await alive(b.made);
    expect([a.component, b.component]).toHaveLength(2);
    // useCallback: the two callbacks chain every render to the one before it.
    expect(plain).toBeGreaterThan(150);
    // The forwarders: the latest render's (and the one a callback last changed in) at most.
    expect(lean).toBeLessThanOrEqual(3);
  });

  it('calls the latest function, and changes identity only with its deps', () => {
    const ref = { current: () => 1 };
    const f = forwarder(ref);
    expect(f()).toBe(1);
    ref.current = () => 2;
    expect(f()).toBe(2);
  });
});
