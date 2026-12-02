/** A submenu: an item that opens a menu beside it (File → Import ▸, Help → Language ▸). */

import { useEffect, useRef, useState } from 'react';
import { ChevronRight } from 'lucide-react';

/**
 * A submenu of a menu (File → Import, Help → Language): it opens beside its item on hover, a click, Enter or the right arrow, and closes on the
 * left arrow or Escape (focus back on the item). It is placed by the item's box (fixed), so the menu's own scrolling does not clip it.
 * It opens on the side asked for, or the other one when that has no room, and waits a moment before closing as the pointer leaves, so a
 * pointer crossing a corner on its way to it does not close it (forum topic 327: Help → Language opened at the window's far left, as
 * `.menu`'s `left: 0` won over `right`, and closed on the way there).
 */
export function MenuSub({ label, children, toLeft }: { label: string; children: React.ReactNode; /** Opens to the left of its item (a menu at the window's right edge). */ toLeft?: boolean }) {
  const [open, setOpen] = useState(false);
  const [at, setAt] = useState<React.CSSProperties>({});
  const item = useRef<HTMLButtonElement>(null);
  const box = useRef<HTMLDivElement>(null);
  const closing = useRef<number | undefined>(undefined);
  const stay = () => { window.clearTimeout(closing.current); closing.current = undefined; };
  const leave = () => { stay(); closing.current = window.setTimeout(() => setOpen(false), 250); };
  useEffect(() => stay, []);
  const show = () => {
    stay();
    const r = item.current?.getBoundingClientRect();
    if (r) setAt(subMenuPlace(r, window.innerWidth, window.innerHeight, toLeft));
    setOpen(true);
  };
  const onKey = (e: React.KeyboardEvent) => {
    if (e.key === 'ArrowRight' || e.key === 'Enter' || e.key === ' ') {
      if (e.target !== item.current) return;
      e.preventDefault(); show();
      requestAnimationFrame(() => box.current?.querySelector<HTMLElement>('[role=menuitem]')?.focus());
    } else if (e.key === 'ArrowLeft' || e.key === 'Escape') {
      if (!open) return;
      e.preventDefault(); e.stopPropagation(); stay(); setOpen(false); item.current?.focus();
    } else if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      const inside = box.current?.contains(e.target as Node);
      if (!inside) return;
      const items = [...box.current!.querySelectorAll<HTMLElement>('[role=menuitem]:not(:disabled)')];
      const i = items.indexOf(e.target as HTMLElement);
      e.preventDefault();
      items[(i + (e.key === 'ArrowDown' ? 1 : -1) + items.length) % items.length]?.focus();
    }
  };
  return (
    <div className="menu-sub" data-menu-sub-of={label} onMouseEnter={show} onMouseLeave={leave} onKeyDown={onKey}>
      <button type="button" role="menuitem" data-menu-sub={label} ref={item} className={open ? 'open' : undefined} aria-haspopup="menu" aria-expanded={open} onClick={show}>{label}<ChevronRight size={13} aria-hidden /></button>
      {open && <div className="menu sub" role="menu" ref={box} style={at}>{children}</div>}
    </div>
  );
}

/** The width a submenu is given room for (its CSS min-width, 240 px, and a margin). */
const SUB_WIDTH = 260;

/**
 * Where a submenu opens, fixed on the window: beside its item, to the left when asked (a menu at the window's right edge) or when the
 * right has no room, to the right when the left has none; `left` and `right` both set, one of them `auto`, as `.menu` sets `left: 0`.
 */
export function subMenuPlace(r: { left: number; right: number; top: number }, width: number, height: number, toLeft?: boolean): React.CSSProperties {
  const top = Math.max(0, Math.min(r.top - 6, height - 320));
  const roomRight = width - r.right >= SUB_WIDTH, roomLeft = r.left >= SUB_WIDTH;
  const openLeft = toLeft ? roomLeft || !roomRight : !roomRight && roomLeft;
  return openLeft
    ? { left: 'auto', right: Math.max(0, width - r.left - 2), top }
    : { left: Math.max(0, Math.min(r.right - 2, width - SUB_WIDTH)), right: 'auto', top };
}
