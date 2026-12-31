/**
 * What the modules draw inside a plan's SVG (LapinModule.planOverlays), in the plan's own coordinates. The layer takes no
 * pointer by itself; what a module wants clicked carries `data-overlay-hit`, and a press on it stays there, so it starts
 * neither a selection, a grip nor a tool in the plan underneath.
 */

import { planOverlays } from '../platform/modules';
import type { PlanOverlayProps } from '../platform/module';

/** Whether a press on `target` is on something an overlay made clickable. */
export const onOverlayHit = (target: EventTarget | null): boolean => target instanceof Element && target.closest('[data-overlay-hit]') !== null;
/** Whether `target` has a menu of its own (`data-overlay-menu`: a temporary dimension's dot), which a right click opens instead of the plan's. */
export const onOverlayMenu = (target: EventTarget | null): boolean => target instanceof Element && target.closest('[data-overlay-menu]') !== null;
/** Whether an overlay keeps the event: a left press on what it made clickable, a right one on what has its own menu. */
export const overlayKeeps = (target: EventTarget | null, button: number): boolean =>
  onOverlayHit(target) && (!(button > 0) || (button === 2 && onOverlayMenu(target)));

export function PlanOverlays(props: PlanOverlayProps) {
  const list = planOverlays();
  if (!list.length) return null;
  // A middle or right button goes on to the plan (pan, its menu) even over what an overlay takes, but a right one over what has
  // its own menu opens that (a temporary dimension's dot: Make this the default…).
  const keep = (e: React.SyntheticEvent) => { if (overlayKeeps(e.target, (e as React.PointerEvent).button ?? 0)) e.stopPropagation(); };
  return (
    <g className="plan-overlays" style={{ pointerEvents: 'none' }} onPointerDown={keep} onPointerUp={keep} onDoubleClick={keep} onContextMenu={keep}>
      {list.map((Overlay, k) => <Overlay key={k} {...props} />)}
    </g>
  );
}
