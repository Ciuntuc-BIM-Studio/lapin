/**
 * A board's grain and part type (decision 1573, docs/plan-woodworking.md §3.1–3.2): the choices, how a stored grain reads, and the
 * arguments of `studio.setBoard`. The engine measures the boards (`studio.boards`); this only holds the rules of the Board section.
 */

export type GrainMode = 'longest' | 'vertical' | 'horizontal' | 'direction';

export const GRAIN_CHOICES: { value: GrainMode; label: string; hint: string }[] = [
  { value: 'longest', label: 'Along the longest side', hint: 'The grain runs along the longer side of each board\'s face (the default)' },
  { value: 'vertical', label: 'Vertical', hint: 'Up a standing board; front to back on a lying one (a shelf, a top)' },
  { value: 'horizontal', label: 'Horizontal', hint: 'Across a standing board; across the cabinet on a lying one' },
  { value: 'direction', label: 'Drawn direction', hint: 'A direction in the part\'s own axes (x, y, z), laid on each board\'s face' },
];

/**
 * The part types offered (indicative: any word is kept): the engine's list (`StudioBoards.Suggested`, published as the catalogue
 * `studio.partTypes` in the session's info), the one source of them; none while the engine has not answered.
 */
export function partTypes(catalogs: Record<string, unknown> | undefined): string[] {
  const list = catalogs?.['studio.partTypes'];
  return Array.isArray(list) ? list.filter((x): x is string => typeof x === 'string') : [];
}

/** A stored grain as the section shows it: its mode and, drawn, its direction; none set: null. */
export function grainOf(v: unknown): { mode: GrainMode; direction: [number, number, number] } | null {
  if (Array.isArray(v) && v.length === 3 && v.every((x) => typeof x === 'number' && Number.isFinite(x))) return { mode: 'direction', direction: [v[0], v[1], v[2]] as [number, number, number] };
  if (v === 'longest' || v === 'vertical' || v === 'horizontal') return { mode: v, direction: [1, 0, 0] };
  return null;
}

/** `studio.setBoard`'s grain for a choice ('' or 'part': its part's again, null); a drawn direction needs a length. */
export function grainArg(mode: GrainMode | '', direction: readonly number[]): string | number[] | null | { problem: string } {
  if (!mode) return null;
  if (mode !== 'direction') return mode;
  if (direction.length !== 3 || direction.some((x) => !Number.isFinite(x)) || Math.hypot(direction[0], direction[1], direction[2]) < 1e-9) return { problem: 'Type a direction: x, y and z, not all zero.' };
  return [direction[0], direction[1], direction[2]];
}

/** A board's sizes as the section lists them: length × width × thickness in the units' text, its grain. */
export interface BoardDto { board: string; partType?: string | null; material: string; length: number; width: number; thickness: number; grain: unknown; grainLabel: string; grainSet: boolean }

export const boardLine = (b: BoardDto, length: (m: number) => string): string => `${length(b.length)} × ${length(b.width)} × ${length(b.thickness)}`;
