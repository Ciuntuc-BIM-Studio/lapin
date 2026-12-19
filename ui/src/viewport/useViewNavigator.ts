/**
 * A view offers its navigator to the navigation providers (navProviders.ts, SDK 1.6) while its pane is the active one, as it
 * lends its zoom to the zoom commands (zoom.ts, useZoomHost).
 *
 * The 2D views give what they have in their own terms (a FlatSource: the frame as the screen shows it, a setter that keeps
 * the zoom history alone); this makes the navigator of it. The frame is held here between renders: a device moves the view
 * once a display frame, faster than React draws it, and each move must start from the last one, not from the frame drawn.
 */
import { useEffect, useRef } from 'react';
import { offerNavigator, type FlatNavigator, type FlatView, type ViewNavigator } from './navProviders';
// The actions a device's buttons can do are told to navProviders.ts when this loads: in place before any view is offered.
import { startSpaceNav } from './spaceNavButtons';

/** What a 2D view lends: its frame now and how to set it, what it draws, its units. */
export interface FlatSource {
  /** Null while the view has no size. */
  get(): FlatView | null;
  /** Sets the frame directly (its scale clamped to the view's limits), not a zoom-history step; gives the frame set when it differs. */
  set(v: { cx: number; cy: number; scale: number }): { cx: number; cy: number; scale: number } | void;
  bounds(): [number, number, number, number] | null;
  unitsToMeters?: number;
}

/** A point of the screen (client pixels) in a frame's units, the element's box given. */
export function pointIn(v: FlatView, box: { left: number; top: number }, clientX: number, clientY: number): [number, number] {
  return [v.cx + (clientX - box.left - v.w / 2) / v.scale, v.cy - (clientY - box.top - v.h / 2) / v.scale];
}

/** The 2D view's offer: `element` is what it draws in (its pointer followed there). */
export function useFlatNavigator(active: boolean, element: { current: HTMLElement | SVGElement | null }, source: FlatSource): void {
  const src = useRef(source);
  src.current = source;
  // The frame drawn now, unless a move since has not been drawn yet.
  const live = useRef<FlatView | null>(null);
  live.current = source.get();
  // The 3D mouse's buttons work from the first view on, whichever it is (once for the app).
  useEffect(() => { startSpaceNav(); }, []);
  useEffect(() => {
    const el = element.current;
    if (!active || !el) return;
    let pointer: { x: number; y: number } | null = null;
    const onMove = (e: Event) => { const p = e as PointerEvent; pointer = { x: p.clientX, y: p.clientY }; };
    const onLeave = () => { pointer = null; };
    el.addEventListener('pointermove', onMove);
    el.addEventListener('pointerleave', onLeave);
    const nav: FlatNavigator = {
      kind: '2d',
      element: el,
      get unitsToMeters() { return src.current.unitsToMeters ?? 1; },
      view: () => live.current ?? src.current.get(),
      setView: (c) => {
        const now = live.current ?? src.current.get();
        if (!now) return;
        const next = { cx: c.cx ?? now.cx, cy: c.cy ?? now.cy, scale: c.scale ?? now.scale };
        if (![next.cx, next.cy, next.scale].every(Number.isFinite) || next.scale <= 0) return;
        live.current = { ...now, ...(src.current.set(next) ?? next) };
      },
      bounds: () => src.current.bounds(),
      pointer: () => {
        const v = live.current ?? src.current.get();
        if (!pointer || !v) return null;
        return pointIn(v, el.getBoundingClientRect(), pointer.x, pointer.y);
      },
    };
    const withdraw = offerNavigator(nav);
    return () => {
      withdraw();
      el.removeEventListener('pointermove', onMove);
      el.removeEventListener('pointerleave', onLeave);
    };
  }, [active, element]);
}

/** The 3D view's offer: its navigator is made once with the scene (Viewport3D.tsx) and kept in `nav`. */
export function useNavigator3d(active: boolean, nav: { current: ViewNavigator | null }, ready: unknown): void {
  useEffect(() => { startSpaceNav(); }, []);
  useEffect(() => {
    if (!active || !nav.current) return;
    return offerNavigator(nav.current);
  }, [active, nav, ready]);
}
