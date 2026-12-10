/**
 * The pure rules of the frame's rail browser (T2 of docs/plan-ui-consolidation.md): which items a search keeps, how they fall
 * into groups, and where an arrow key moves the choice. `FrameBrowser.tsx` draws it.
 */

export interface BrowserItem {
  id: string;
  label: string;
  /** A short grey note after the label ("unused", a profile's use). */
  note?: string;
  /** A CSS background for the swatch before the label (a colour, a gradient). */
  swatch?: string;
  /** The group it is listed under (items without one come first, ungrouped). */
  group?: string;
  /** More words the search finds it by. */
  keywords?: string;
}

/** The items whose label, group or keywords contain every word of the query (any case); an empty query keeps all. */
export function filterItems(items: readonly BrowserItem[], query: string): BrowserItem[] {
  const words = query.toLowerCase().split(/\s+/).filter(Boolean);
  if (!words.length) return [...items];
  return items.filter((i) => {
    const hay = `${i.label} ${i.group ?? ''} ${i.keywords ?? ''}`.toLowerCase();
    return words.every((w) => hay.includes(w));
  });
}

/** The items in groups, in the order the groups first appear; the ungrouped ones form a group of title null. */
export function groupItems(items: readonly BrowserItem[]): { group: string | null; items: BrowserItem[] }[] {
  const out: { group: string | null; items: BrowserItem[] }[] = [];
  for (const i of items) {
    const g = i.group ?? null;
    let slot = out.find((x) => x.group === g);
    if (!slot) { slot = { group: g, items: [] }; out.push(slot); }
    slot.items.push(i);
  }
  return out;
}

/** The id an arrow key moves the choice to (Up/Down by one without wrapping, Home/End to the ends); null for another key or no items. */
export function stepItem(ids: readonly string[], current: string | null, key: string): string | null {
  if (!ids.length) return null;
  const at = current === null ? -1 : ids.indexOf(current);
  switch (key) {
    case 'ArrowDown': return ids[Math.min(ids.length - 1, at + 1)];
    case 'ArrowUp': return ids[Math.max(0, at < 0 ? 0 : at - 1)];
    case 'Home': return ids[0];
    case 'End': return ids[ids.length - 1];
    default: return null;
  }
}
