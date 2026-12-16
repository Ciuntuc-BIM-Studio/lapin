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
