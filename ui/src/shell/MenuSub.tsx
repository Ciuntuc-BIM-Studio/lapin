/** A submenu: an item that opens a menu beside it (File → Import ▸, Help → Language ▸). */

import { useEffect, useRef, useState } from 'react';
import { ChevronRight } from 'lucide-react';

type Pt = { x: number; y: number };
type Rect = { left: number; right: number; top: number; bottom: number };

/** The pointer's last few places on the window, for telling where it is heading (a submenu's aim). */
const trail: Pt[] = [];
if (typeof window !== 'undefined') {
  window.addEventListener('pointermove', (e) => {
    const last = trail[trail.length - 1];
    if (last && Math.abs(last.x - e.clientX) + Math.abs(last.y - e.clientY) < 2) return;
    trail.push({ x: e.clientX, y: e.clientY });
    if (trail.length > 4) trail.shift();
  }, { capture: true, passive: true });
}

/**
 * Whether a pointer moving from `from` to `to` is heading into a submenu's box (`sub`): `to` lies in the triangle from `from` to
 * the box's near side (its corners widened a little), the safe triangle of menus (filming, decision 1148: a diagonal from File →
 * Export to its submenu crossed Collaborate and opened that one instead). Standing still is not heading anywhere.
 */
export function aimingAt(from: Pt, to: Pt, sub: Rect, slack = 12): boolean {
  if (Math.hypot(to.x - from.x, to.y - from.y) < 1) return false;
  const nearX = sub.left >= from.x ? sub.left : sub.right <= from.x ? sub.right : null;
  if (nearX == null) return false;
  // Moving away from the box's side, or already past it, is not aiming at it.
  if ((nearX - from.x) * (to.x - from.x) <= 0 && to.x !== nearX) return false;
  const a = from, b = { x: nearX, y: sub.top - slack }, c = { x: nearX, y: sub.bottom + slack };
  const side = (p: Pt, q: Pt, r: Pt) => (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x);
  const d1 = side(a, b, to), d2 = side(b, c, to), d3 = side(c, a, to);
  const neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
  return !(neg && pos);
}

/** The submenu open now, one at a time across the menus: its box, and how it closes. */
let current: { id: object; close: () => void; box: () => HTMLElement | null } | null = null;
/** How long a pointer heading to the open submenu may cross another item before that item opens its own (ms). */
const AIM_MS = 320;

/** Whether the pointer, as it moves now, is heading into the open submenu (none other than `id`'s). */
function headingToOpen(id: object): boolean {
  const box = current && current.id !== id ? current.box() : null;
  if (!box || trail.length < 2) return false;
  return aimingAt(trail[0], trail[trail.length - 1], box.getBoundingClientRect());
}

/**
 * A submenu of a menu (File → Import, Help → Language): it opens beside its item on hover, a click, Enter or the right arrow, and closes on the
 * left arrow or Escape (focus back on the item). It is placed by the item's box (fixed), so the menu's own scrolling does not clip it.
 * It opens on the side asked for, or the other one when that has no room, and waits a moment before closing as the pointer leaves, so a
 * pointer crossing a corner on its way to it does not close it (forum topic 327: Help → Language opened at the window's far left, as
 * `.menu`'s `left: 0` won over `right`, and closed on the way there). One submenu is open at a time; a pointer heading for the open one
 * may cross other items on its way without opening theirs (`aimingAt`).
 */
export function MenuSub({ label, children, toLeft }: { label: string; children: React.ReactNode; /** Opens to the left of its item (a menu at the window's right edge). */ toLeft?: boolean }) {
  const [open, setOpen] = useState(false);
  const [at, setAt] = useState<React.CSSProperties>({});
  const item = useRef<HTMLButtonElement>(null);
  const box = useRef<HTMLDivElement>(null);
  const closing = useRef<number | undefined>(undefined);
  const opening = useRef<number | undefined>(undefined);
  const me = useRef<object>({});
  const stay = () => { window.clearTimeout(closing.current); closing.current = undefined; };
  const hide = () => { stay(); setOpen(false); if (current?.id === me.current) current = null; };
  // Leaving towards its own submenu (crossing other items on the way), it waits longer: the submenu's own hover keeps it.
  const leave = () => {
    window.clearTimeout(opening.current);
    stay();
    const own = open && box.current && trail.length >= 2 && aimingAt(trail[0], trail[trail.length - 1], box.current.getBoundingClientRect());
    closing.current = window.setTimeout(hide, own ? 700 : 250);
  };
  useEffect(() => () => { stay(); window.clearTimeout(opening.current); if (current?.id === me.current) current = null; }, []);
  const show = () => {
    stay();
    window.clearTimeout(opening.current);
    if (current && current.id !== me.current) current.close();
    current = { id: me.current, close: hide, box: () => box.current };
    const r = item.current?.getBoundingClientRect();
    if (r) setAt(subMenuPlace(r, window.innerWidth, window.innerHeight, toLeft));
    setOpen(true);
  };
  // Hovered: opens now, unless the pointer is on its way to another submenu, open beside; then once it has stayed a moment.
  const enter = () => {
    stay();
    if (open) return;
    window.clearTimeout(opening.current);
    if (!headingToOpen(me.current)) { show(); return; }
    opening.current = window.setTimeout(() => { if (item.current?.parentElement?.matches(':hover')) show(); }, AIM_MS);
  };
  const onKey = (e: React.KeyboardEvent) => {
    if (e.key === 'ArrowRight' || e.key === 'Enter' || e.key === ' ') {
      if (e.target !== item.current) return;
      e.preventDefault(); show();
      requestAnimationFrame(() => box.current?.querySelector<HTMLElement>('[role=menuitem]')?.focus());
    } else if (e.key === 'ArrowLeft' || e.key === 'Escape') {
      if (!open) return;
      e.preventDefault(); e.stopPropagation(); hide(); item.current?.focus();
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
    <div className="menu-sub" data-menu-sub-of={label} onMouseEnter={enter} onMouseLeave={leave} onKeyDown={onKey}>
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
