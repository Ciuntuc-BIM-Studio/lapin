/**
 * A space layout's requirements checked (docs/plan-space-layout.md §1.7, decision 3587, stage 4): the `need …` lines of a
 * `[layout]` cell, the programme's target areas, the stair through the floors and Lapin's indicative minimums, each ✓/✗ as
 * the engine read them (`architecture.readLayout` → `checks`). What the list beside the plan shows, which spaces a check
 * lights in the drawing, and what a prompt below the cell is told of them ("fix the failing checks").
 */

import type { LayoutRead } from './read';

/** One check as `architecture.readLayout` answers it. */
export interface LayoutCheck {
  /** The requirement as the text writes it (`kitchen ~ living: open`), or what the programme or the plan asks (`living ≈ 28 m²`). */
  need: string;
  kind: string;
  ok: boolean;
  why: string;
  /** The spaces it is about (ids), lit in the drawing when the check is hovered. */
  spaces: string[];
  /** The storeys it was found on (empty: every storey). */
  storeys: string[];
  line: number;
  /** `brief` (what a `brief …` line asks a storey to hold), `need` (a need line), `target` (a target area), `stair`, `indicative` (Lapin's indicative minimum: a warning). */
  level: 'brief' | 'need' | 'target' | 'stair' | 'indicative';
}

/** A read layout with its checks (the engine answers both). */
export type LayoutReadChecked = LayoutRead & { checks?: LayoutCheck[] };

/** The checks of a read layout (none when it does not read). */
export function layoutChecks(read: LayoutReadChecked | null | undefined): LayoutCheck[] {
  return read?.ok && Array.isArray(read.checks) ? read.checks : [];
}

/** How many checks are met and how many fail; the indicative ones (only listed when missed) counted apart as warnings. */
export function checkCounts(checks: readonly LayoutCheck[]): { met: number; failed: number; warnings: number; total: number } {
  const firm = checks.filter((c) => c.level !== 'indicative');
  const met = firm.filter((c) => c.ok).length;
  return { met, failed: firm.length - met, warnings: checks.length - firm.length, total: firm.length };
}

/** The mark a check is shown with: ✓ met, ✗ failed, ⚠ an indicative minimum missed. */
export function checkMark(c: Pick<LayoutCheck, 'ok' | 'level'>): '✓' | '✗' | '⚠' {
  return c.ok ? '✓' : c.level === 'indicative' ? '⚠' : '✗';
}

/** The spaces a check lights on the storey shown: its spaces when it is about that storey (or every storey), else none. */
export function litSpaces(c: Pick<LayoutCheck, 'spaces' | 'storeys'>, storey: string | undefined): string[] {
  if (!storey || !c.storeys.length || c.storeys.includes(storey)) return c.spaces;
  return [];
}

/** Whether a check concerns the storey shown (its storeys, or none named). */
export const onStorey = (c: Pick<LayoutCheck, 'storeys'>, storey: string | undefined): boolean =>
  !storey || !c.storeys.length || c.storeys.includes(storey);

/**
 * What a prompt below the layout is told of its checks: the count, then every failing one with why (the indicative ones
 * marked so), so "fix the failing checks" has what it needs; empty when the layout has none.
 */
export function checksSummary(read: LayoutReadChecked | null | undefined): string {
  const checks = layoutChecks(read);
  if (!checks.length) return '';
  const n = checkCounts(checks);
  const failing = checks.filter((c) => !c.ok);
  const lines = [`Checks: ${n.met} of ${n.total} met${n.warnings ? `, ${n.warnings} indicative warning${n.warnings === 1 ? '' : 's'}` : ''}.`];
  if (failing.length) {
    lines.push('Failing checks (fix them by changing the cut tree, blocks or programme; keep the need lines):');
    for (const c of failing) lines.push(`- ${c.level === 'indicative' ? '(indicative) ' : ''}${c.need}: ${c.why}`);
    if (failing.some((c) => c.level === 'brief')) lines.push('The brief lines say what each storey must hold: move, add or remove rooms to match them; keep the brief lines.');
  }
  return lines.join('\n');
}

/** The brief's checks of a read layout (`brief …` lines), and how many are met. */
export function briefCounts(read: LayoutReadChecked | null | undefined): { met: number; total: number } {
  const brief = layoutChecks(read).filter((c) => c.level === 'brief');
  return { met: brief.filter((c) => c.ok).length, total: brief.length };
}

// ------------------------------------------------------------ Adjust and the checks

/** Adjust's checks before and after its proposal (`architecture.adjustLayout` → `checks`). */
export interface AdjustChecks {
  before: { passed: number; failed: number };
  after: { passed: number; failed: number };
  /** Failing as drawn, met with the proposal. */
  fixed: LayoutCheck[];
  /** Failing as drawn and with the proposal (as the proposal reads). */
  stillFailing: LayoutCheck[];
  /** Met as drawn, missed with the proposal: Adjust's score holds them, so this stays empty. */
  broken: LayoutCheck[];
}

/** What Adjust could not meet: `cut` (a different cut), `role` (another role on a side), `need` (held by the rest), or a target, width, door… */
export interface AdjustUnmet { storey?: string | null; space?: string | null; kind: string; message: string; need?: string | null }

/** The label of an unmet requirement's reason (English, translated where shown). */
export const UNMET_REASON: Record<string, string> = {
  cut: 'Needs a different cut',
  role: 'Needs another role on a side',
  need: 'Held by the other requirements',
};

/**
 * Adjust's report on the requirements: how many fail as drawn and with the proposal, what it fixes, what it would break, and
 * what it cannot meet with why (the requirements first, by reason, then the targets, widths and doors it falls short of).
 */
export function adjustReport(adjust: { checks?: AdjustChecks | null; unmet: AdjustUnmet[] }): {
  failing: { before: number; after: number } | null;
  fixed: LayoutCheck[];
  broken: LayoutCheck[];
  cannot: { reason: string | null; message: string; need: string | null }[];
} {
  const c = adjust.checks;
  const order = (k: string) => (k === 'cut' ? 0 : k === 'role' ? 1 : k === 'need' ? 2 : 3);
  const cannot = [...adjust.unmet]
    .sort((a, b) => order(a.kind) - order(b.kind))
    .map((u) => ({ reason: UNMET_REASON[u.kind] ?? null, message: u.message, need: u.need ?? null }));
  return {
    failing: c ? { before: c.before.failed, after: c.after.failed } : null,
    fixed: c?.fixed ?? [],
    broken: c?.broken ?? [],
    cannot,
  };
}
