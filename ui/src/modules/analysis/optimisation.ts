/**
 * The section optimisation loop, stage O1 (docs/plan-fem-optimization.md §3, §6): the pure parts of the bands' interface: what
 * analysis.optimisation says, the bands' order, colours and names, the rows grouped by band, and why each element is where it is,
 * as a fixed phrase (translated) and its numbers (not). Indicative: the resizing is the engineer's.
 */

import type { GoverningDto } from './checks';

export const BANDS = ['undersized', 'tight', 'economic', 'oversized', 'unverified'] as const;
export type Band = typeof BANDS[number];

export interface OptimisationRatioDto { value: number; min?: number | null; max?: number | null; minimum: boolean; compressionSteel?: boolean }
export interface OptimisationMemberDto {
  id: string; sourceId: string; name: string; typeId?: string | null; typeName?: string | null; material: string; grade?: string | null; kind: string;
  storeyId?: string | null; pieces?: number; band: Band | string; utilisation: number; governing?: GoverningDto | null;
  /** A concrete element's reinforcement ratio, in per cent, against its kind's economic band. */
  ratio?: OptimisationRatioDto | null;
  limits?: { low: number; high: number };
  reason: string; why: string; locked: boolean;
  /** What a proposal (O2 on) may change to move it out of its band: section, material, reinforcement, reinforcement.stirrups. */
  drivers?: string[];
  /** What it is made of now (O2): null for slabs and walls. */
  current?: CurrentDto | null;
  /** The engine's proposal to move it to the economic band (O2). */
  proposal?: ProposalDto | null;
  /** Why there is none. */
  noProposal?: NoProposalDto | null;
}
export type ChangeParameter = 'section' | 'material';
export type SectionSet = 'steel' | 'timber' | 'glulam';
export interface CurrentDto { section: string; material: string | null; grade: string | null; family: string | null; set: SectionSet | null; mass: number; cost: number | null }
export interface ChangeDto { parameter: ChangeParameter | string; from: string; to: string }
export interface ProposalDto {
  changes: ChangeDto[]; utilisation: number; estimate: number; rechecked: boolean; governing?: GoverningDto | null; band: Band | string; mass: number; cost: number | null;
  reason: string; why: string; scope?: string; rounds?: number; section?: string; grade?: string; family?: string;
}
export interface NoProposalDto { reason: string; why: string }
export interface ProfileChoiceDto { name: string; family: string; mass: number }
export interface OptimisationChoicesDto {
  profiles: ProfileChoiceDto[]; grades: Record<SectionSet, string[]>; sizes: Record<'timber' | 'glulam', { widths: number[]; depths: number[] }>;
}
export interface MassCost { mass: number; cost: number | null }
export interface ProposalTotalsDto { count: number; before: MassCost; after: MassCost }
export interface OptimisationBandsDto {
  undersized: number; low: number; high: number; criterion: string;
  limits: Record<string, { low: number; high: number }>;
  reinforcement: Record<string, { min: number; max: number }>;
  defaults?: { low: number; high: number; criterion: string; reinforcement: Record<string, { min: number; max: number }> };
}
export interface OptimisationDto {
  indicative: boolean; ok?: boolean; bands: OptimisationBandsDto; members: OptimisationMemberDto[];
  totals: Record<Band | 'count', number>; notes: string[];
  proposals?: boolean; scope?: string; currency?: string | null; proposalTotals?: ProposalTotalsDto; choices?: OptimisationChoicesDto;
}

export const BAND_LABEL: Record<Band, string> = {
  undersized: 'Undersized', tight: 'Tight', economic: 'Economic', oversized: 'Oversized', unverified: 'Not verified',
};
/** What each band means, for the legend's and the headings' titles. */
export const BAND_TITLE: Record<Band, string> = {
  undersized: 'Fails a check: it must be made larger',
  tight: 'Passes with no reserve',
  economic: 'The target: it passes with a reasonable reserve',
  oversized: 'Passes, but a lighter section could carry it',
  unverified: 'Not verified, so not classed',
};

/** Red, orange, green, blue, grey: the plan's colours (§3). */
export const BAND_COLOUR: Record<Band, string> = {
  undersized: '#d9202c', tight: '#e8890c', economic: '#2e9a4a', oversized: '#2f6fd6', unverified: '#9aa0a6',
};

export const isBand = (b: string): b is Band => (BANDS as readonly string[]).includes(b);

/** A band's colour; anything not classed is grey. */
export function bandColour(b: string | null | undefined): string {
  return b && isBand(b) ? BAND_COLOUR[b] : BAND_COLOUR.unverified;
}

/** Each element's band, by its id, for colouring. */
export function bandBySource(o: OptimisationDto): Map<string, Band> {
  return new Map(o.members.map((m) => [m.sourceId, isBand(m.band) ? m.band : 'unverified']));
}

/** The rows kept by a material and a storey ('' keeps all), grouped by band in the bands' order; empty bands left out. */
export function groupByBand(rows: readonly OptimisationMemberDto[], material = '', storeyId = ''): { band: Band; rows: OptimisationMemberDto[] }[] {
  const kept = rows.filter((r) => (!material || r.material === material) && (!storeyId || r.storeyId === storeyId));
  return BANDS.map((band) => ({ band, rows: kept.filter((r) => (isBand(r.band) ? r.band : 'unverified') === band) })).filter((g) => g.rows.length > 0);
}

/** How many rows each band holds, and all of them. */
export function bandTotals(rows: readonly OptimisationMemberDto[]): Record<Band | 'count', number> {
  const t = { count: rows.length, undersized: 0, tight: 0, economic: 0, oversized: 0, unverified: 0 };
  for (const r of rows) t[isBand(r.band) ? r.band : 'unverified']++;
  return t;
}

const two = (v: number | null | undefined) => (v == null || !Number.isFinite(v) ? '–' : v.toFixed(2));
const pct = (v: number | null | undefined) => (v == null || !Number.isFinite(v) ? '–' : `${+v.toFixed(2)} %`);

/** The reinforcement ratio as the table writes it: "0.13 % (0.8–1.5 %)"; nothing for what is not concrete. */
export function ratioText(r: OptimisationRatioDto | null | undefined): string {
  if (!r) return '';
  return r.min != null && r.max != null ? `${pct(r.value)} (${+r.min.toFixed(2)}–${+r.max.toFixed(2)} %)` : pct(r.value);
}

/** The reasons' phrases: fixed words the interface translates; the numbers go beside them. */
const REASON_PHRASE: Record<string, string> = {
  fails: 'Fails its governing check',
  unverified: 'Its governing check is not verified',
  compressionSteel: 'x/d over its limit: it needs compression steel',
  tight: 'Passes with no reserve',
  ratioHigh: 'Reinforcement ratio over the economic band: heavily reinforced',
  minimumSteel: 'The minimum reinforcement governs: larger than its forces need',
  ratioLow: 'Reinforcement ratio under the economic band',
  ratioEconomic: 'Reinforcement ratio within the economic band',
  governedOther: 'Held by its governing check',
  low: 'Under the oversized limit: a lighter section could carry it',
  economic: 'Within the economic band',
};

/** Why an element is in its band: a phrase (translated) and the numbers beside it (left as they are); the engine's English when the reason is new. */
export function whyParts(m: Pick<OptimisationMemberDto, 'reason' | 'why' | 'utilisation' | 'ratio' | 'limits'>): { phrase: string; detail: string } {
  const phrase = REASON_PHRASE[m.reason];
  if (!phrase) return { phrase: '', detail: m.why };
  const eta = `η ${two(m.utilisation)}`;
  const limits = m.limits ? ` · ${two(m.limits.low)}–${two(m.limits.high)}` : '';
  switch (m.reason) {
    case 'minimumSteel': case 'ratioLow': case 'ratioHigh': case 'ratioEconomic': case 'compressionSteel':
      return { phrase, detail: m.ratio ? `ρ ${ratioText(m.ratio)}` : eta };
    case 'governedOther':
      return { phrase, detail: m.ratio ? `${eta} · ρ ${pct(m.ratio.value)}` : eta };
    case 'unverified':
      return { phrase, detail: '' };
    default:
      return { phrase, detail: `${eta}${limits}` };
  }
}

// ---- O2: proposals, the editable rows, Apply (docs/plan-fem-optimization.md §5, §7) ----

/** What the user changed on a row: a parameter's value in place of the proposal's. */
export type RowEdit = Partial<Record<ChangeParameter, string>>;
export interface ChangeItem { parameter: ChangeParameter; to: string }
export interface ApplyItem { id: string; changes: ChangeItem[] }
/** What analysis.optimisationCheck said of an edited row. */
export interface CheckItemDto { id: string; utilisation: number; band: Band | string; reason: string; why: string; governing?: GoverningDto | null; mass: number; cost: number | null }

/** Reasons after which no edit can help: the row is not offered for resizing at all. */
const CLOSED = ['locked', 'notResizable', 'notChecked'];

/** Whether the row's values can be changed by hand: it has a current section and is neither locked nor closed. */
export function isEditable(m: OptimisationMemberDto): boolean {
  return !!m.current && !m.locked && !(m.noProposal && CLOSED.includes(m.noProposal.reason));
}

/** The value a parameter has now. */
export function currentValue(m: OptimisationMemberDto, parameter: ChangeParameter): string {
  if (parameter === 'section') return m.current?.section ?? '';
  return m.current?.grade ?? m.proposal?.changes.find((c) => c.parameter === parameter)?.from ?? '';
}

/** The value a parameter is to have: the user's edit, else the proposal's, else what it is now. */
export function valueOf(m: OptimisationMemberDto, parameter: ChangeParameter, edit?: RowEdit): string {
  return edit?.[parameter] ?? m.proposal?.changes.find((c) => c.parameter === parameter)?.to ?? currentValue(m, parameter);
}

/** Puts a value into a row's edit; a value equal to the proposal's (or to the current one when there is no proposal) is no edit, so it is dropped. */
export function withEdit(m: OptimisationMemberDto, edit: RowEdit | undefined, parameter: ChangeParameter, value: string): RowEdit {
  const next: RowEdit = { ...edit };
  const base = m.proposal?.changes.find((c) => c.parameter === parameter)?.to ?? currentValue(m, parameter);
  if (value === base) delete next[parameter]; else next[parameter] = value;
  return next;
}

/** The changes a row would make: the proposal's with the edits over them; a parameter set back to its current value is dropped. */
export function effectiveChanges(m: OptimisationMemberDto, edit?: RowEdit): ChangeItem[] {
  const out: ChangeItem[] = [];
  for (const parameter of ['section', 'material'] as const) {
    const to = valueOf(m, parameter, edit);
    if (to && to !== currentValue(m, parameter)) out.push({ parameter, to });
  }
  return out;
}

/** Whether a row carries hand edits (so the proposal's own figures no longer describe it). */
export const isEdited = (edit?: RowEdit): boolean => !!edit && Object.keys(edit).length > 0;

/** A row's key for what was asked of the engine: the same changes, the same answer. */
export const changesKey = (changes: readonly ChangeItem[]): string => changes.map((c) => `${c.parameter}=${c.to}`).join('|');

/** Ticked by default: every row with a proposal; never a locked row or one with no proposal. */
export function defaultTicked(m: OptimisationMemberDto): boolean {
  return !!m.proposal && !m.locked && !m.noProposal;
}

/** The ticked rows: the user's ticks over the defaults. */
export function tickedIds(rows: readonly OptimisationMemberDto[], ticks: Readonly<Record<string, boolean>>): Set<string> {
  return new Set(rows.filter((m) => !m.locked && (ticks[m.id] ?? defaultTicked(m))).map((m) => m.id));
}

/** What Apply sends: the rows chosen, each element (its sourceId) with its changes; a row with none left is not sent. */
export function itemsFor(rows: readonly OptimisationMemberDto[], chosen: ReadonlySet<string>, edits: Readonly<Record<string, RowEdit>>): ApplyItem[] {
  const items: ApplyItem[] = [];
  for (const m of rows) {
    if (!chosen.has(m.id) || m.locked) continue;
    const changes = effectiveChanges(m, edits[m.id]);
    if (changes.length > 0) items.push({ id: m.sourceId, changes }); // the engine names elements, not pieces
  }
  return items;
}

/** The ids of every undersized row that has a proposal (or hand edits), whatever its tick. */
export function undersizedIds(rows: readonly OptimisationMemberDto[], edits: Readonly<Record<string, RowEdit>> = {}): Set<string> {
  return new Set(rows.filter((m) => m.band === 'undersized' && !m.locked && (m.proposal || isEdited(edits[m.id]))).map((m) => m.id));
}

const sum = (xs: (number | null | undefined)[]): number | null => {
  const v = xs.filter((x): x is number => x != null && Number.isFinite(x));
  return v.length === 0 ? null : v.reduce((a, b) => a + b, 0);
};

/** The mass and cost of the ticked rows before and after: after is the rechecked figure of an edited row, else the proposal's, else what it has now. */
export function totalsOver(
  rows: readonly OptimisationMemberDto[], chosen: ReadonlySet<string>, edits: Readonly<Record<string, RowEdit>>, checks: Readonly<Record<string, CheckItemDto | undefined>>,
): { count: number; before: MassCost; after: MassCost } {
  const used = rows.filter((m) => chosen.has(m.id) && m.current);
  const after = used.map((m) => {
    const changes = effectiveChanges(m, edits[m.id]);
    if (changes.length === 0) return { mass: m.current!.mass, cost: m.current!.cost };
    const c = isEdited(edits[m.id]) ? checks[m.id] : undefined;
    if (c) return { mass: c.mass, cost: c.cost };
    if (m.proposal && !isEdited(edits[m.id])) return { mass: m.proposal.mass, cost: m.proposal.cost };
    return { mass: m.current!.mass, cost: m.current!.cost };
  });
  return {
    count: used.filter((m) => effectiveChanges(m, edits[m.id]).length > 0).length,
    before: { mass: sum(used.map((m) => m.current!.mass)) ?? 0, cost: sum(used.map((m) => m.current!.cost)) },
    after: { mass: sum(after.map((a) => a.mass)) ?? 0, cost: sum(after.map((a) => a.cost)) },
  };
}

/** A timber or glulam section as "b×h" in millimetres: null when it is not one. */
export function parseSize(text: string): { b: number; h: number } | null {
  const m = /^\s*(\d+(?:[.,]\d+)?)\s*[×xX*]\s*(\d+(?:[.,]\d+)?)\s*$/.exec(text);
  if (!m) return null;
  const b = Number(m[1].replace(',', '.')), h = Number(m[2].replace(',', '.'));
  return b > 0 && h > 0 ? { b, h } : null;
}

export function formatSize(b: number, h: number): string {
  return `${+b.toFixed(1)}×${+h.toFixed(1)}`;
}

/** The profiles grouped by family, the families and their profiles in the library's order. */
export function profilesByFamily(profiles: readonly ProfileChoiceDto[]): { family: string; profiles: ProfileChoiceDto[] }[] {
  const out = new Map<string, ProfileChoiceDto[]>();
  for (const p of profiles) { const f = p.family || ''; if (!out.has(f)) out.set(f, []); out.get(f)!.push(p); }
  return [...out].map(([family, list]) => ({ family, profiles: list }));
}

/** Mass in kilograms as the table writes it: kilograms under a tonne, tonnes above. */
export function massText(kg: number | null | undefined): string {
  if (kg == null || !Number.isFinite(kg)) return '–';
  return Math.abs(kg) >= 10000 ? `${+(kg / 1000).toFixed(2)} t` : `${Math.round(kg)} kg`;
}

/** A cost with its currency ("1 250 EUR"); '–' when the project is not priced. */
export function costText(cost: number | null | undefined, currency: string | null | undefined): string {
  if (cost == null || !Number.isFinite(cost) || !currency) return '–';
  return `${Math.round(cost).toLocaleString('en-US').replace(/,/g, ' ')} ${currency}`;
}
