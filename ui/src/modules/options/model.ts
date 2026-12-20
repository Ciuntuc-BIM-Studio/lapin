/**
 * Design options as the interface sees them (docs/plan-design-options.md, O3): the project's sets as the engine reports them
 * (`options.sets`, read again after every change), and the pure helpers the dialog, the status chip, the view's table and the
 * right-click menu share. Kept free of React so vitest reads them directly.
 */

import { create } from 'zustand';

export interface OptionDto { id: string; name: string; count: number }
export interface OptionSetDto { id: string; name: string; primary: string | null; options: OptionDto[] }
export interface OptionSetsDto { sets: OptionSetDto[]; active?: string }

/** What the background component last read (empty before the first answer, and in a product without the module). */
export const useOptionSets = create<OptionSetsDto>(() => ({ sets: [] }));

/** The set an option belongs to, with the option itself. */
export function findOption(s: OptionSetsDto, optionId: string | null | undefined): { set: OptionSetDto; option: OptionDto } | null {
  if (!optionId) return null;
  for (const set of s.sets) {
    const option = set.options.find((o) => o.id === optionId);
    if (option) return { set, option };
  }
  return null;
}

/** "Kitchen layout: B", the name of an option with its set's. */
export function optionLabel(s: OptionSetsDto, optionId: string | null | undefined): string | null {
  const f = findOption(s, optionId);
  return f ? `${f.set.name}: ${f.option.name}` : null;
}

/**
 * The status bar's chip: nothing while the project has no set; "Main model" while no option is being edited; else the option
 * edited, with its set's name.
 */
export function chipText(s: OptionSetsDto): { label: string; raw: boolean; editing: boolean } | null {
  if (!s.sets.length) return null;
  const label = optionLabel(s, s.active);
  return label ? { label, raw: true, editing: true } : { label: 'Main model', raw: false, editing: false };
}

/** Whether an option may be deleted from the dialog: not its set's primary, nor a set's last; and the question asked first. */
export function deletable(set: OptionSetDto, option: OptionDto): { ok: boolean; why?: string; ask?: string; vars?: Record<string, string | number> } {
  if (set.primary === option.id) return { ok: false, why: 'The primary option cannot be deleted: make another one primary first.' };
  if (set.options.length <= 1) return { ok: false, why: 'A set keeps at least one option.' };
  return option.count > 0 ? { ok: true, ask: 'Delete the option „{name}” and the {count} elements in it?', vars: { name: option.name, count: option.count } } : { ok: true };
}

/** What a view shows of a set: its own choice (an option still in the set), else '' (Automatic). */
export function viewChoice(view: { props: Record<string, unknown> }, set: OptionSetDto): string {
  const chosen = view.props.designOptions as Record<string, unknown> | undefined;
  const id = chosen && typeof chosen[set.id] === 'string' ? (chosen[set.id] as string) : '';
  return id && set.options.some((o) => o.id === id) ? id : '';
}

/** The elements of a selection that can be in an option: those standing on a storey (a door, by its wall's). */
export function optionable(nodes: ReadonlyMap<string, { storeyId: string | null; type: string }>, ids: readonly string[]): string[] {
  return ids.filter((id) => { const n = nodes.get(id); return !!n && !!n.storeyId && n.type !== 'IfcBuildingStorey' && n.type !== 'LapinView'; });
}

/** The options a selection is in now (its own, as the nodes carry them): what the right-click menu offers to take them out of. */
export function ownOptions(nodes: ReadonlyMap<string, { props: Record<string, unknown> }>, ids: readonly string[]): string[] {
  return [...new Set(ids.map((id) => nodes.get(id)?.props.optionId).filter((x): x is string => typeof x === 'string'))];
}
