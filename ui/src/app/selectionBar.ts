/**
 * The merged selection toolbar's list (docs/plan-ui-consistency.md, U3; forum topic 661): the fixed commands first, always in the
 * same order, a divider, then the suggested ones (learned on this computer, never sent). The fixed part is the user's to edit: add,
 * remove, reorder, dividers, reset. Items are command ids (`modify.move`, `app.delete`) or any tool's id; `|` is a divider.
 * Pure: what an item is and whether it applies now is asked of the caller.
 */

export const BAR_DIVIDER = '|';

/** Move, Copy, Rotate, Mirror, Delete, Properties, then the divider the suggestions follow. */
export const BAR_DEFAULT: readonly string[] = ['modify.move', 'modify.copy', 'modify.rotate', 'modify.mirror', 'app.delete', 'app.propsOverlay', BAR_DIVIDER];

/** The list as saved: strings only; nothing (or no list) is the default. */
export function readBar(raw: unknown): string[] | null {
  if (!Array.isArray(raw)) return null;
  const items = raw.filter((x): x is string => typeof x === 'string' && x.length > 0 && x.length < 120);
  return items.length ? items.slice(0, 40) : null;
}

export const barOf = (saved: readonly string[] | null | undefined): string[] => [...(saved ?? BAR_DEFAULT)];

/** The commands of a list, dividers left out (what suggestions must not repeat). */
export const barCommands = (items: readonly string[]): string[] => items.filter((x) => x !== BAR_DIVIDER);

/** What is drawn: the items that apply, no divider first, last or twice in a row. */
export function drawnBar(items: readonly string[], applies: (id: string) => boolean): string[] {
  const out: string[] = [];
  for (const id of items) {
    if (id === BAR_DIVIDER) { if (out.length && out[out.length - 1] !== BAR_DIVIDER) out.push(id); continue; }
    if (applies(id)) out.push(id);
  }
  while (out[out.length - 1] === BAR_DIVIDER) out.pop();
  return out;
}

export function withoutAt(items: readonly string[], at: number): string[] {
  return items.filter((_, i) => i !== at);
}

/** An item added at the end of the fixed commands (before the first divider, so it stays among them); not twice. */
export function withAdded(items: readonly string[], id: string): string[] {
  if (items.includes(id)) return [...items];
  const d = items.indexOf(BAR_DIVIDER);
  return d < 0 ? [...items, id] : [...items.slice(0, d), id, ...items.slice(d)];
}

export function withDividerAfter(items: readonly string[], at: number): string[] {
  const out = [...items];
  out.splice(at + 1, 0, BAR_DIVIDER);
  return out;
}

/** An item moved one place (-1 earlier, +1 later); unchanged at the ends. */
export function moved(items: readonly string[], at: number, by: -1 | 1): string[] {
  const to = at + by;
  if (to < 0 || to >= items.length) return [...items];
  const out = [...items];
  [out[at], out[to]] = [out[to], out[at]];
  return out;
}

/** Whether a list is the default (saved as nothing). */
export const isDefaultBar = (items: readonly string[]): boolean => items.length === BAR_DEFAULT.length && items.every((x, i) => x === BAR_DEFAULT[i]);
