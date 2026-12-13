/**
 * The top bar's menus (File, Edit, Project, Tools) share one place to say which is open, so opening one closes the others;
 * a click anywhere outside a menu closes it, and while one is open the pointer resting on another menu's name opens that one instead,
 * as a menu bar does.
 */

import { useEffect } from 'react';
import { create } from 'zustand';

export const useOpenMenuId = create<{ id: string | null }>(() => ({ id: null }));

/** Opens or closes `id`; closing never closes another menu. */
export function setMenu(id: string, on: boolean): void {
  useOpenMenuId.setState((s) => (on ? { id } : s.id === id ? { id: null } : s));
}

/** The pointer rests on `id`'s name: it takes over only from a menu that is open. */
export function hoverMenu(id: string): void {
  useOpenMenuId.setState((s) => (s.id !== null && s.id !== id ? { id } : s));
}

/** A press at `target`: anything outside the menus closes the open one. */
export function pressAt(target: Element | null): void {
  if (!target?.closest?.('.menu-host')) useOpenMenuId.setState({ id: null });
}

/** One menu's open state: `open`, `set(on)` to open or close it, `hover()` to take over from the menu that is open. */
export function useMenuOpen(id: string) {
  const open = useOpenMenuId((s) => s.id === id);
  useEffect(() => {
    if (!open) return;
    const down = (e: MouseEvent) => pressAt(e.target as Element | null);
    window.addEventListener('mousedown', down, true);
    return () => window.removeEventListener('mousedown', down, true);
  }, [open]);
  return { open, set: (on: boolean) => setMenu(id, on), hover: () => hoverMenu(id) };
}
