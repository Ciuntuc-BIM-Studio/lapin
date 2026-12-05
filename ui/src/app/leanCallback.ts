/**
 * A useCallback that does not keep the render it was made in (in-app report #230, "slowly, slowly when you work on it").
 *
 * V8 gives all the closures of one function call a single context holding every variable any of them captures. A callback
 * memoized by useCallback is the closure of the render that made it, so it keeps that render's whole context alive, and that
 * context holds the other callbacks of that render, each memoized from an older render, each keeping its own render alive.
 * Two callbacks that change at different times (one with the view, one with the model) chain the renders one after the other:
 * the plan kept every drawing, snap shape and snap index it had made since it opened (heap 32 MB to 209 MB in 30 edits).
 *
 * Here the function handed out is made outside the component (`forwarder`, whose context holds only a ref) and calls the
 * function of the latest render: its identity changes when `deps` do, as useCallback's, so effects and memos keyed on it
 * run as before, but no render is kept by it.
 */

import { useMemo, useRef } from 'react';

// eslint-disable-next-line @typescript-eslint/no-explicit-any
type Fn = (...args: any[]) => any;

/** A function that calls whatever the ref holds when it is called: made here, so it closes over the ref alone. */
export function forwarder<T extends Fn>(ref: { current: T }): T {
  return ((...args: Parameters<T>) => ref.current(...args)) as T;
}

/** useCallback(fn, deps), its identity changing with `deps`, calling the latest render's `fn` and keeping no render alive. */
export function useLeanCallback<T extends Fn>(fn: T, deps: readonly unknown[]): T {
  const ref = useRef(fn);
  ref.current = fn;
  // eslint-disable-next-line react-hooks/exhaustive-deps
  return useMemo(() => forwarder(ref), deps);
}
