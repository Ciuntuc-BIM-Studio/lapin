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

/** A schedule's choice for a set that lists every option of it (the engine's DesignOptions.AllOptions). */
export const ALL_OPTIONS = 'all';

/** What a schedule lists of a set: its own choice (an option still in the set, or every option), else '' (Automatic: the primary). */
export function scheduleChoice(schedule: { props: Record<string, unknown> }, set: OptionSetDto): string {
  const chosen = schedule.props.designOptions as Record<string, unknown> | undefined;
  const id = chosen && typeof chosen[set.id] === 'string' ? (chosen[set.id] as string) : '';
  return id === ALL_OPTIONS || set.options.some((o) => o.id === id) ? id : '';
}

/** What accepting a set asks first (O6): the option kept, and how many elements of the others go with them. */
export function acceptQuestion(set: OptionSetDto, optionId: string | null): { ask: string; vars: Record<string, string | number> } {
  const kept = set.options.find((o) => o.id === (optionId ?? set.primary)) ?? set.options[0];
  const gone = set.options.filter((o) => o.id !== kept?.id).reduce((n, o) => n + o.count, 0);
  return {
    ask: 'Accept „{option}” of „{set}”? It becomes the main model; the {count} elements of the other options are deleted. A version is saved first.',
    vars: { option: kept?.name ?? '', set: set.name, count: gone },
  };
}

/** The version saved before a set is accepted (docs/plan-design-options.md: "Before accepting Kitchen layout"). */
export const versionBeforeAccepting = (set: OptionSetDto) => `Before accepting ${set.name}`;

/** One option's row in Compare options (options.compare). */
export interface CompareClassDto { class: string; label: string; count: number; length: number; area: number; volume: number }
export interface CompareOptionDto {
  id: string; name: string; primary: boolean; elements: number; classes: CompareClassDto[];
  rooms: { id: string; name: string; area: number }[]; roomArea: number;
  estimate?: { estimate: string; currency: string; direct: number; net: number; total: number; unpriced: number };
}

/** The compare table's rows: every class any option has, in the first option's order then the others', each option's numbers (0 where it has none). */
export function compareRows(options: readonly CompareOptionDto[]): { class: string; label: string; cells: (CompareClassDto | null)[] }[] {
  const order: { class: string; label: string }[] = [];
  for (const o of options) for (const c of o.classes) if (!order.some((x) => x.class === c.class)) order.push({ class: c.class, label: c.label });
  return order.map((r) => ({ ...r, cells: options.map((o) => o.classes.find((c) => c.class === r.class) ?? null) }));
}

/** The elements of a selection that can be in an option: those standing on a storey (a door, by its wall's). */
export function optionable(nodes: ReadonlyMap<string, { storeyId: string | null; type: string }>, ids: readonly string[]): string[] {
  return ids.filter((id) => { const n = nodes.get(id); return !!n && !!n.storeyId && n.type !== 'IfcBuildingStorey' && n.type !== 'LapinView'; });
}

/** The options a selection is in now (its own, as the nodes carry them): what the right-click menu offers to take them out of. */
export function ownOptions(nodes: ReadonlyMap<string, { props: Record<string, unknown> }>, ids: readonly string[]): string[] {
  return [...new Set(ids.map((id) => nodes.get(id)?.props.optionId).filter((x): x is string => typeof x === 'string'))];
}

/** The set Compare options shows (set by the Design options dialog before it opens it). */
export const useCompareSet = create<{ setId: string | null }>(() => ({ setId: null }));
