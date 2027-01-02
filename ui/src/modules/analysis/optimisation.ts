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
}
export interface OptimisationBandsDto {
  undersized: number; low: number; high: number; criterion: string;
  limits: Record<string, { low: number; high: number }>;
  reinforcement: Record<string, { min: number; max: number }>;
  defaults?: { low: number; high: number; criterion: string; reinforcement: Record<string, { min: number; max: number }> };
}
export interface OptimisationDto {
  indicative: boolean; ok?: boolean; bands: OptimisationBandsDto; members: OptimisationMemberDto[];
  totals: Record<Band | 'count', number>; notes: string[];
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
