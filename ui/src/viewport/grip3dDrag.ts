/**
 * A 3D grip's drag held to its end whatever the pointer does (forum topic 487, ravk; decision 3100). The 3D view's grip overlay
 * lets the pointer through everywhere but on the grips themselves, so a drag relied on the grip's pointer capture to get its moves
 * and its letting go. When the capture was lost (the grip's disc left the overlay, the selection changed, the webview did not keep
 * it) or the button came up where the overlay was not, the drag was never let go: the grip, its ghost and the live box stayed,
 * the grips no longer answered, Esc did nothing, until the view was left.
 *
 * While a grip is dragged, the window watches for it: the pointer's moves and its letting go outside the overlay go to the drag
 * (let go, it is dropped where it was taken, as over the grip); Esc clears a typed distance, else cancels the drag (nothing
 * changed, the ghost gone); a cancelled pointer or the window losing the focus cancels it too.
 */

/** The drag's side of the watch: what it is now and what it does. */
export interface Drag3Watch {
  /** Whether a grip is being dragged now. */
  dragging: () => boolean;
  /** Whether a distance is typed in the live box. */
  typed: () => boolean;
  /** The grip overlay: events inside it are its own handlers'. */
  overlay: () => Element | null;
  move: (e: PointerEvent) => void;
  /** Let go: the grip goes where the drag took it (one undo step), as letting go over the overlay does. */
  drop: () => void;
  /** Nothing changed: the drag forgotten, its ghost and live box gone. */
  cancel: () => void;
  clearTyped: () => void;
}

/** What a key does to a drag: Esc clears what is typed first, then cancels; the other keys are the live box's. */
export function drag3Key(key: string, typed: boolean): 'clearTyped' | 'cancel' | null {
  if (key !== 'Escape') return null;
  return typed ? 'clearTyped' : 'cancel';
}

const inside = (root: Element | null, t: EventTarget | null): boolean =>
  !!root && !!t && typeof (t as Node).nodeType === 'number' && root.contains(t as Node);

const CAPTURE = { capture: true } as const;

/** Watches `target` (the window) for the drag's moves, letting go, Esc and loss; returns the unwatch. */
export function watchDrag3(target: EventTarget, w: Drag3Watch): () => void {
  const onKey = (e: Event) => {
    if (!w.dragging()) return;
    const act = drag3Key((e as KeyboardEvent).key, w.typed());
    if (!act) return;
    // Before the shortcuts (keys.ts: Esc would let the selection go and leave the drag behind).
    e.preventDefault();
    e.stopImmediatePropagation();
    if (act === 'clearTyped') w.clearTyped(); else w.cancel();
  };
  const onMove = (e: Event) => { if (w.dragging() && !inside(w.overlay(), e.target)) w.move(e as PointerEvent); };
  const onUp = (e: Event) => { if (w.dragging() && !inside(w.overlay(), e.target)) w.drop(); };
  const onCancel = () => { if (w.dragging()) w.cancel(); };
  target.addEventListener('keydown', onKey, CAPTURE);
  target.addEventListener('pointermove', onMove, CAPTURE);
  target.addEventListener('pointerup', onUp, CAPTURE);
  target.addEventListener('pointercancel', onCancel, CAPTURE);
  target.addEventListener('blur', onCancel);
  return () => {
    target.removeEventListener('keydown', onKey, CAPTURE);
    target.removeEventListener('pointermove', onMove, CAPTURE);
    target.removeEventListener('pointerup', onUp, CAPTURE);
    target.removeEventListener('pointercancel', onCancel, CAPTURE);
    target.removeEventListener('blur', onCancel);
  };
}

/** Whether the dragged grip is still one of the selection's (else the drag is cancelled: its element let go or gone). */
export const dragStillShown = (dragged: string | null, shown: readonly string[]): boolean => dragged == null || shown.includes(dragged);
