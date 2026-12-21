/**
 * Cutter bodies in Properties (decision 1233, docs/plan-cutter-bodies.md §5): what `studio.cutters` says of an element, read for
 * the section's rows, and what the section's controls send (`studio.setCutter`, `studio.insertInto`). Tested in cutterModel.test.ts.
 */

export interface Named {
  id: string;
  name: string;
  /** A native element (a wall, a floor…): cut only when the cutter names it, never by "all it reaches" (decision 4190). */
  named?: boolean;
}

/** `studio.cutters {id}` as the engine gives it. */
export interface CutterInfo {
  cutter: boolean;
  /** The whole element a cutter (`cutter: true` on it), not only its part's cutter bodies. */
  whole: boolean;
  /** Its part has cutter bodies. */
  bodies: boolean;
  assembly: { id: string; name: string; members: number } | null;
  cutOnly?: string[] | null;
  cutFilter?: string | null;
  /** Its part's own filter word, the default. */
  partFilter?: string | null;
  cuts?: Named[];
  cutBy?: Named[];
  /** What it may cut in its assembly. */
  candidates?: Named[];
  /** The values it follows from its assembly's host. */
  follows?: { key: string; value: number }[];
}

/** Whether the section has anything to say: a cutter, something cut, a part that follows its assembly, or a member of an assembly. */
export const cutterSectionShows = (info: CutterInfo | null): boolean =>
  !!info && (info.cutter || (info.cutBy?.length ?? 0) > 0 || (info.follows?.length ?? 0) > 0 || !!info.assembly);

/** The line saying what it cuts or what cuts it, names joined. */
export const namesLine = (list?: Named[]): string => (list ?? []).map((x) => x.name).join(', ');

/** `studio.setCutter`'s arguments for the whole element made a cutter or not. */
export const wholeArgs = (id: string, on: boolean) => ({ ids: [id], cutter: on });

/** `studio.setCutter`'s arguments for the filter typed (empty: none, the part's own then holds). */
export const filterArgs = (id: string, text: string) => ({ ids: [id], cutFilter: text.trim() || null });

/** `studio.setCutter`'s arguments for one target ticked or not among the ones it cuts (none ticked: it cuts all it reaches). */
export function onlyArgs(id: string, info: CutterInfo, target: string, on: boolean) {
  const had = new Set(info.cutOnly ?? []);
  if (on) had.add(target); else had.delete(target);
  return { ids: [id], cutOnly: had.size ? [...had] : null };
}

/** Whether a target is ticked: named among its only ones, or all are when it names none (but a native element, cut only when named). */
export const isTicked = (info: CutterInfo, target: string): boolean =>
  info.cutOnly?.length ? info.cutOnly.includes(target) : !info.candidates?.find((c) => c.id === target)?.named;

/** The followed values as text, the lengths in the project's unit: `W 600 · H 720`. */
export const followsLine = (follows: CutterInfo['follows'], length: (m: number) => string): string =>
  (follows ?? []).map((f) => `${f.key} ${length(f.value)}`).join(' · ');
