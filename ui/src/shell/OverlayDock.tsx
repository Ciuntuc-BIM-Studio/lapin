/**
 * The overlay docks (audit P25): every floating thing a view shows (Zoom and Fit, the selection toolbar, the mode card, the key plan,
 * hints, notices, the tool's chips…) registers into one of seven stacks of its view instead of carrying a pixel offset of its own, so
 * overlays stand one above the other by construction (forum topic 606, reports 379, 380, 382 were such overlaps, fixed one by one).
 *
 *   top:     tl (the mode card, the 3D Display button) · tb (the view's toolbar) · tc (banners under the toolbar) · tr (the key plan, the cube)
 *   bottom:  bl · bc · br: stacks that grow upward from the view's bottom edge (above the command line, whatever its height)
 *
 * `<Docked at="br" order={2}>` puts its children into that stack: a smaller `order` stands nearer the edge the stack grows from.
 * `medium={{ at: 'bl', order: 0 }}` moves it to another stack in a view 900 px wide or less (the live bar stands at the foot in bl, the zoom buttons on its
 * row when they fit; the tool's prompt in bc on a row over them; clear of the plan's middle and of the key plan). `low` marks what may give way when a stack would take over the view's middle (it hides, and returns when there is room); `whenSqueezed`
 * is what stands in its place then (a card's pill).
 * What the user can drag (the floating command line, the panels) keeps its own freedom; only its default place comes from a dock.
 */

import { useEffect, useLayoutEffect, useRef, type ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { create } from 'zustand';
import { useUi } from '../app/store';
import { InPaneContext, PaneContext } from '../app/pane';
import { useContext } from 'react';

export type DockSlot = 'tf' | 'tl' | 'tb' | 'tc' | 'tr' | 'bl' | 'bc' | 'br';
export const DOCK_SLOTS: readonly DockSlot[] = ['tf', 'tl', 'tb', 'tc', 'tr', 'bl', 'bc', 'br'];

type Hosts = Partial<Record<DockSlot, HTMLElement>>;
const useDocks = create<{ hosts: Record<number, Hosts>; mounted: boolean; medium: Record<number, boolean> }>(() => ({ hosts: {}, mounted: false, medium: {} }));

/** The width (px) at and under which a view is "medium" (theme.css's `@container (max-width: 900px)`): what is marked `medium` moves to its other dock. */
export const MEDIUM_MAX = 900;
/** Whether a view whose dock area is this wide (content box, px) is medium or narrower. */
export const isMedium = (contentWidth: number): boolean => contentWidth <= MEDIUM_MAX;

function setMedium(pane: number, on: boolean) {
  if (!!useDocks.getState().medium[pane] === on) return;
  useDocks.setState((s) => ({ medium: { ...s.medium, [pane]: on } }));
}

function setHost(pane: number, at: DockSlot, el: HTMLElement | null) {
  const cur = useDocks.getState().hosts[pane]?.[at] ?? null;
  if (cur === el) return;
  useDocks.setState((s) => {
    const mine = { ...(s.hosts[pane] ?? {}) };
    if (el) mine[at] = el; else delete mine[at];
    return { hosts: { ...s.hosts, [pane]: mine }, mounted: true };
  });
}

/**
 * Registers the stacks found under `root` as the pane's docks and returns what undoes it. Done in the layout effect, not only by the
 * stacks' `ref`s: React 18's StrictMode (dev) runs a mounted effect's cleanup and setup again without calling the refs again, so the
 * cleanup alone left every dock unregistered, and the overlays stayed empty until the view was switched (an empty Zoom, toolbar and key
 * plan after a fresh `pnpm dev`; decision 5392).
 */
export function attachDocks(pane: number, root: Pick<HTMLElement, 'querySelectorAll'>): () => void {
  for (const el of Array.from(root.querySelectorAll<HTMLElement>('[data-dock]'))) {
    const at = el.getAttribute('data-dock') as DockSlot | null;
    if (at && DOCK_SLOTS.includes(at)) setHost(pane, at, el);
  }
  return () => { for (const at of DOCK_SLOTS) setHost(pane, at, null); setMedium(pane, false); };
}

/** The docks registered for a pane (for tests). */
export const registeredDocks = (pane: number): DockSlot[] => Object.keys(useDocks.getState().hosts[pane] ?? {}) as DockSlot[];

/** How much of the view's height a stack may take before what is marked `low` gives way. */
export const SQUEEZE_AT = 0.4;

/** The dock a `Docked` puts its children in: the pane's own when it is in one, else the active pane's (the app's root overlays), else the first. */
export function pickHost(hosts: Record<number, Hosts>, where: { inPane: boolean; pane: number; active: number }, at: DockSlot): HTMLElement | undefined {
  return (hosts[where.inPane ? where.pane : where.active] ?? hosts[where.active] ?? hosts[0])?.[at];
}

/** The height the foot's stacks share out: the view's, less the command line under them (never under 40 % of it). */
export const footRoom = (viewHeight: number, lineHeight: number): number => Math.max(viewHeight - lineHeight, viewHeight * SQUEEZE_AT);

/** Whether a stack of this natural height must give up its `low` slots in a view of that height. */
export const squeezes = (stackHeight: number, viewHeight: number, share: number): boolean => stackHeight > viewHeight * share;

/** The stacks of one pane's view area; rendered once in it, empty stacks take no room and no pointer. */
export function OverlayDocks() {
  const pane = useContext(PaneContext);
  const root = useRef<HTMLDivElement>(null);
  const ref = (at: DockSlot) => (el: HTMLElement | null) => setHost(pane, at, el);
  useLayoutEffect(() => (root.current ? attachDocks(pane, root.current) : undefined), [pane]);
  // A stack that would pass its share of the view's height is squeezed: its `low` slots hide (and what is marked `whenSqueezed` shows in
  // their place) until it fits again. Measured with the squeeze off, in one frame, so nothing flickers.
  useEffect(() => {
    const area = root.current?.parentElement;
    const el = root.current;
    if (!area || !el) return;
    let raf = 0;
    const measure = () => {
      raf = 0;
      const H = area.clientHeight;
      const check = (dock: HTMLElement, share: number, height = H) => {
        const was = dock.hasAttribute('data-squeezed');
        if (was) dock.removeAttribute('data-squeezed');
        const over = squeezes(dock.offsetHeight, height, share);
        if (over) dock.setAttribute('data-squeezed', '');
        return over !== was;
      };
      const top = el.querySelector<HTMLElement>('.odock-top');
      if (top) check(top, 0.5);
      // The foot's stacks stand above the command line, so their share is of what it leaves (a tall tool line over a short view).
      const line = parseFloat(area.style.getPropertyValue('--cad-line-h')) || 0;
      const room = footRoom(H, line);
      for (const dock of el.querySelectorAll<HTMLElement>('.odock-bl,.odock-bc,.odock-br')) check(dock, SQUEEZE_AT, room);
    };
    const width = () => { const cs = getComputedStyle(el); return el.clientWidth - (parseFloat(cs.paddingLeft) || 0) - (parseFloat(cs.paddingRight) || 0); };
    const queue = () => { const w = width(); if (w > 0) setMedium(pane, isMedium(w)); if (!raf) raf = requestAnimationFrame(measure); };
    const ro = typeof ResizeObserver === 'undefined' ? null : new ResizeObserver(queue);
    ro?.observe(area);
    const mo = new MutationObserver((records) => { if (records.some((r) => r.type === 'childList' || r.target !== el)) queue(); });
    mo.observe(el, { childList: true, subtree: true });
    queue();
    return () => { ro?.disconnect(); mo.disconnect(); if (raf) cancelAnimationFrame(raf); };
  }, [pane]);
  return (
    <div ref={root} className="odocks" data-testid="overlay-docks">
      <div className="odock odock-tf" data-dock="tf" ref={ref('tf')} />
      <div className="odock-top">
        <div className="odock odock-tl" data-dock="tl" ref={ref('tl')} />
        <div className="odock odock-tb" data-dock="tb" ref={ref('tb')} />
        <div className="odock odock-tc" data-dock="tc" ref={ref('tc')} />
        <div className="odock odock-tr" data-dock="tr" ref={ref('tr')} />
      </div>
      <div className="odock-bottom">
        <div className="odock odock-bl" data-dock="bl" ref={ref('bl')} />
        <div className="odock odock-bc" data-dock="bc" ref={ref('bc')} />
        <div className="odock odock-br" data-dock="br" ref={ref('br')} />
      </div>
    </div>
  );
}

/**
 * Puts its children into a dock of the pane (the pane it is in, the active one outside the panes). With no docks on the screen at all
 * (a part shown alone in a test) the children stand where they are, unwrapped.
 */
export function Docked({ at, order = 50, low = false, whenSqueezed = false, off = false, medium, id, children }: { at: DockSlot; order?: number; low?: boolean; whenSqueezed?: boolean; off?: boolean; medium?: { at: DockSlot; order?: number }; id?: string; children: ReactNode }) {
  const paneIndex = useContext(PaneContext);
  const inPane = useContext(InPaneContext);
  const active = useUi((s) => s.pane);
  const hosts = useDocks((s) => s.hosts);
  const mounted = useDocks((s) => s.mounted);
  const isMid = useDocks((s) => !!s.medium[inPane ? paneIndex : active]);
  if (medium && isMid) { at = medium.at; if (medium.order != null) order = medium.order; }
  if (off) return <>{children}</>;
  if (!mounted && (typeof document === 'undefined' || !document.querySelector('.odocks'))) return <>{children}</>;
  // Outside any pane the active one's dock; a pane whose docks are not there yet (the first commit) shows nothing for that moment.
  const host = pickHost(hosts, { inPane, pane: paneIndex, active }, at);
  if (!host) return null;
  return createPortal(<div className="odock-slot" style={{ order }} data-slot={id} {...(low ? { 'data-low': '' } : {})} {...(whenSqueezed ? { 'data-when-squeezed': '' } : {})}>{children}</div>, host);
}
