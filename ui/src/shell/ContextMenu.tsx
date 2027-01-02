/**
 * The right-click menu: one for the whole window, opened at the cursor with
 * the entries the caller gives, kept on screen, closed by a choice, Esc, a
 * click elsewhere, the window losing focus or resizing.
 */

import { useEffect, useLayoutEffect, useRef, useState, type ReactNode } from 'react';
import { create } from 'zustand';

export interface MenuItem {
  label: string;
  icon?: ReactNode;
  /** A tick before it (a toggle that is on). */
  checked?: boolean;
  disabled?: boolean;
  onSelect: () => void;
  /** The keys that do the same, shown at the end of the entry (HH). */
  shortcut?: string;
  /** The translation's context for the label (a tab's i18nCtx: the Construction tab is not a stair's construction). */
  ctx?: string;
  /** The label is the user's own text (a group's name): never translated. */
  raw?: boolean;
  /** A line under the label saying more (a navigation style's main gestures), translated. */
  hint?: string;
  /** A section label, not an entry: shown as a small heading over the entries after it, never chosen (its onSelect is never called). */
  heading?: boolean;
  /** Entries of its own, opened beside it (Select all with the same…): a click or the pointer over it opens them. */
  submenu?: MenuItem[];
}

interface MenuState { at: { x: number; y: number } | null; items: MenuItem[] }

export const useContextMenu = create<MenuState>(() => ({ at: null, items: [] }));

/** Open the menu at a point of the window (client px); with no entries it stays shut. */
export function openContextMenu(x: number, y: number, items: MenuItem[]): void {
  useContextMenu.setState(items.length ? { at: { x, y }, items } : { at: null, items: [] });
}

export function closeContextMenu(): void {
  useContextMenu.setState({ at: null, items: [] });
}

/** Where a menu of `size` opened at `at` goes so it stays inside the window: flipped to the cursor's other side when it would run off, else pushed in. */
export function placeMenu(at: { x: number; y: number }, size: { w: number; h: number }, win: { w: number; h: number }, margin = 4): { x: number; y: number } {
  const fit = (p: number, s: number, max: number) => {
    if (p + s <= max - margin) return p;
    if (p - s >= margin) return p - s;
    return Math.max(margin, max - margin - s);
  };
  return { x: fit(at.x, size.w, win.w), y: fit(at.y, size.h, win.h) };
}

/** Where a submenu `h` tall starts, from its row's top (`row`, window px): level with it, or up as far as it takes to end inside the window. */
export function submenuTop(row: number, h: number, win: number, margin = 4): number {
  return Math.max(margin, Math.min(row - 4, win - margin - h)) - row;
}

export function ContextMenuHost() {
  const { at, items } = useContextMenu();
  const ref = useRef<HTMLDivElement>(null);
  const [pos, setPos] = useState<{ x: number; y: number } | null>(null);
  const [sub, setSub] = useState<number | null>(null);
  const subRef = useRef<HTMLDivElement>(null);
  const [subTop, setSubTop] = useState(-4);

  useLayoutEffect(() => {
    const el = ref.current;
    setSub(null);
    if (!at || !el) { setPos(null); return; }
    setPos(placeMenu(at, { w: el.offsetWidth, h: el.offsetHeight }, { w: window.innerWidth, h: window.innerHeight }));
  }, [at, items]);

  // A submenu opened from a row low in the window (More, the last one) goes up, so all of it can be reached; taller than the window, it scrolls.
  useLayoutEffect(() => {
    const el = subRef.current;
    const row = el?.parentElement;
    if (el && row) setSubTop(submenuTop(row.getBoundingClientRect().top, el.offsetHeight, window.innerHeight));
  }, [sub, pos]);

  useEffect(() => {
    if (!at) return;
    const away = (e: PointerEvent) => { if (!ref.current?.contains(e.target as Node)) closeContextMenu(); };
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); closeContextMenu(); } };
    window.addEventListener('pointerdown', away, true);
    window.addEventListener('keydown', key, true);
    window.addEventListener('blur', closeContextMenu);
    window.addEventListener('resize', closeContextMenu);
    return () => {
      window.removeEventListener('pointerdown', away, true);
      window.removeEventListener('keydown', key, true);
      window.removeEventListener('blur', closeContextMenu);
      window.removeEventListener('resize', closeContextMenu);
    };
  }, [at]);

  if (!at) return null;
  // Fixed on the window, inside the app's root, where the translator puts its entries into the language chosen.
  return (
    <div ref={ref} className={`context-menu${items.length > 16 && !items.some((x) => x.submenu) ? ' long' : ''}`} role="menu" style={{ left: (pos ?? at).x, top: (pos ?? at).y, visibility: pos ? 'visible' : 'hidden' }}
      onContextMenu={(e) => e.preventDefault()}>
      {items.map((it, i) => it.heading ? (
        <div key={i} className="context-heading" role="presentation" data-i18n-ctx={it.ctx} data-no-i18n={it.raw ? '' : undefined}>{it.label}</div>
      ) : (
        <div key={i} className="context-row" onPointerEnter={() => setSub(it.submenu ? i : null)}>
          <button type="button" role="menuitem" className="context-item" disabled={it.disabled} aria-haspopup={it.submenu ? 'menu' : undefined}
            onClick={() => { if (it.submenu) { setSub(sub === i ? null : i); return; } closeContextMenu(); it.onSelect(); }}>
            <span className="context-icon">{it.checked ? '✓' : it.icon}</span>
            {it.hint
              ? <span className="context-text"><span data-i18n-ctx={it.ctx} data-no-i18n={it.raw ? '' : undefined}>{it.label}</span><span className="context-hint">{it.hint}</span></span>
              : <span data-i18n-ctx={it.ctx} data-no-i18n={it.raw ? '' : undefined}>{it.label}</span>}
            {it.shortcut && <span className="context-keys">{it.shortcut}</span>}
            {it.submenu && <span className="context-keys">▸</span>}
          </button>
          {it.submenu && sub === i && (
            <div ref={subRef} className={`context-menu context-sub${(pos ?? at).x + 420 > window.innerWidth ? ' left' : ''}`} role="menu" style={{ top: subTop }}>
              {it.submenu.map((x, j) => (
                <button key={j} type="button" role="menuitem" className="context-item" disabled={x.disabled} onClick={() => { closeContextMenu(); x.onSelect(); }}>
                  <span className="context-icon">{x.checked ? '✓' : x.icon}</span>
                  {x.hint
                    ? <span className="context-text"><span data-no-i18n={x.raw ? '' : undefined}>{x.label}</span><span className="context-hint" data-no-i18n="">{x.hint}</span></span>
                    : <span data-no-i18n={x.raw ? '' : undefined}>{x.label}</span>}
                </button>
              ))}
            </div>
          )}
        </div>
      ))}
    </div>
  );
}
