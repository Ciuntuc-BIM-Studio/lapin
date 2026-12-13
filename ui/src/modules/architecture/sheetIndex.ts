/**
 * The sheet index's settings (in-app idea #300, decision 3320): which columns it shows, the order of its disciplines and the
 * kinds of drawing it leaves out, as the schedule keeps them (sheetColumns, disciplineOrder, excludeKinds); the engine works
 * the table out from the sheets on every ask.
 */

export interface SheetIndexOptions {
  columns: { id: string; label: string }[];
  defaultColumns: string[];
  kinds: { id: string; name: string; count: number }[];
  disciplines: { name: string; code: string; count: number }[];
}

/** The columns shown: the schedule's own choice, else the defaults. */
export function shownColumns(chosen: unknown, defaults: readonly string[]): string[] {
  const list = Array.isArray(chosen) ? chosen.filter((x): x is string => typeof x === 'string' && x.length > 0) : [];
  return list.length ? list : [...defaults];
}

/**
 * A column ticked or unticked: added at the end, or taken out (the last one stays). Null when the result is the defaults,
 * so the schedule keeps none of its own and follows the defaults.
 */
export function toggleColumn(chosen: unknown, id: string, defaults: readonly string[]): string[] | null {
  const now = shownColumns(chosen, defaults);
  const next = now.includes(id) ? now.filter((c) => c !== id) : [...now, id];
  if (next.length === 0) return now;
  return next.length === defaults.length && next.every((c, i) => c === defaults[i]) ? null : next;
}

/** The discipline order as typed („A, P, M, E, G” or names): its parts, trimmed, empty ones left out; none, null. */
export function parseOrder(text: string): string[] | null {
  const parts = text.split(/[,;]/).map((s) => s.trim()).filter(Boolean);
  return parts.length ? parts : null;
}

/** The order as the field shows it. */
export function orderText(order: unknown): string {
  return Array.isArray(order) ? order.filter((x) => typeof x === 'string').join(', ') : '';
}

/** A kind of drawing left out or put back; none left out, null. */
export function toggleKind(excluded: unknown, id: string): string[] | null {
  const now = Array.isArray(excluded) ? excluded.filter((x): x is string => typeof x === 'string') : [];
  const next = now.includes(id) ? now.filter((k) => k !== id) : [...now, id];
  return next.length ? next : null;
}

/** Whether the index is grouped by discipline: unless its groupBy is a list without „discipline”. */
export function groupedByDiscipline(groupBy: unknown): boolean {
  return !Array.isArray(groupBy) || groupBy.includes('discipline');
}
