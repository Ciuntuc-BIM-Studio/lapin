/** The pure rules of the frame's floating picker: which items a search keeps, which one the arrow keys land on, where the popover opens. */

export interface PickItem { id: string; label: string; /** A second, quieter line (a count, a kind). */ hint?: string }

/** The items whose label or hint holds every word typed, in their order; all of them for an empty search. */
export function filterPickItems(items: readonly PickItem[], query: string): PickItem[] {
  const words = query.toLowerCase().split(/\s+/).filter(Boolean);
  if (words.length === 0) return [...items];
  return items.filter((it) => { const hay = `${it.label} ${it.hint ?? ''}`.toLowerCase(); return words.every((w) => hay.includes(w)); });
}

/** The active index after a key (arrows wrap, Home and End go to the ends), −1 for no items. */
export function moveActive(count: number, active: number, key: string): number {
  if (count <= 0) return -1;
  if (key === 'ArrowDown') return (active + 1) % count;
  if (key === 'ArrowUp') return (active - 1 + count) % count;
  if (key === 'Home') return 0;
  if (key === 'End') return count - 1;
  return active;
}

/** Where a popover of `size` opens for an anchor at `at` (screen px): under it, else over it; kept inside the window with an 8 px margin. */
export function placePopover(at: { left: number; top: number; bottom: number }, size: { w: number; h: number }, screen: { w: number; h: number }): { left: number; top: number } {
  const m = 8;
  const left = Math.max(m, Math.min(at.left, screen.w - size.w - m));
  const below = at.bottom + 4;
  const top = below + size.h + m <= screen.h ? below : Math.max(m, at.top - 4 - size.h);
  return { left, top };
}
