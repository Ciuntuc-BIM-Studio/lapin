/**
 * Manual drag-and-drop ordering for the Project Browser (forum topic 574, in-app report #268):
 * reorders views, layouts, and sheets within any browser section and reconciles saved order
 * against live project items (new items append, deleted items drop).
 */

export type BrowserOrderGroup = 'views' | 'sheets' | 'layouts' | 'schedules';

export function reorderIds(
  currentIds: readonly string[],
  draggedId: string,
  targetId: string,
  position: 'before' | 'after' = 'before',
): string[] {
  if (draggedId === targetId) return [...currentIds];
  const from = currentIds.indexOf(draggedId);
  if (from < 0) return [...currentIds];
  const next = currentIds.filter((id) => id !== draggedId);
  const to = next.indexOf(targetId);
  if (to < 0) return [...currentIds];
  next.splice(position === 'after' ? to + 1 : to, 0, draggedId);
  return next;
}

export function applySavedOrder<T extends { id: string }>(
  items: readonly T[],
  savedOrder: readonly string[] | undefined,
): T[] {
  if (!savedOrder || savedOrder.length === 0) return [...items];
  const rank = new Map<string, number>();
  savedOrder.forEach((id, i) => rank.set(id, i));
  return [...items].sort((a, b) => {
    const ra = rank.get(a.id);
    const rb = rank.get(b.id);
    if (ra !== undefined && rb !== undefined) return ra - rb;
    if (ra !== undefined) return -1;
    if (rb !== undefined) return 1;
    return 0;
  });
}

const STORAGE_KEY = 'lapin.browser.order.v1';

export function loadBrowserOrder(
  storage: Pick<Storage, 'getItem'> = localStorage,
): Partial<Record<BrowserOrderGroup, string[]>> {
  try {
    const raw = storage.getItem(STORAGE_KEY);
    if (!raw) return {};
    const parsed = JSON.parse(raw);
    return parsed && typeof parsed === 'object' ? parsed : {};
  } catch {
    return {};
  }
}

export function saveBrowserOrder(
  group: BrowserOrderGroup,
  ids: readonly string[],
  storage: Pick<Storage, 'getItem' | 'setItem'> = localStorage,
): void {
  const all = loadBrowserOrder(storage);
  all[group] = [...ids];
  storage.setItem(STORAGE_KEY, JSON.stringify(all));
}
