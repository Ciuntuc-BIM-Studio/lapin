/**
 * STEP by property (decision 1571, docs/plan-woodworking.md §3.4): the conditions on each board, the fields that split the boards into
 * files, each board a part of its own, laid flat or as in the model; what `project.exportStep` is sent. Nothing chosen: the export as
 * it always was.
 */

import type { UOp } from '../../shell/conditionGroup';

/** A board's own fields (sizes in millimetres), then any field of its element typed by hand. */
export const BOARD_FIELDS: { value: string; label: string }[] = [
  { value: 'Material', label: 'Material' },
  { value: 'Thickness', label: 'Thickness (mm)' },
  { value: 'Length', label: 'Length (mm)' },
  { value: 'Width', label: 'Width (mm)' },
  { value: 'Part type', label: 'Part type' },
  { value: 'Grain', label: 'Grain' },
  { value: 'Part', label: 'Part' },
  { value: 'Board', label: 'Board' },
  { value: 'Assembly', label: 'Assembly' },
];

/** The fields offered as One file per. */
export const GROUP_FIELDS = ['Material', 'Thickness', 'Part type', 'Assembly'];

/** The operators offered for a board's condition. */
export const STEP_OPS: UOp[] = ['=', '≠', 'contains', '<', '≤', '>', '≥', 'between', 'one of', 'exists', 'missing'];

export interface StepCondition { field: string; op: UOp; value: string }
export interface StepChoice { boards: boolean; flat: boolean; where: StepCondition[]; groupBy: string[]; otherGroup: string }

export const blankStepChoice = (): StepChoice => ({ boards: false, flat: false, where: [], groupBy: [], otherGroup: '' });

/** A condition as the engine reads it: between and one of take their values split by commas (between: two, from..to). */
function condition(c: StepCondition): { field: string; op: string; value?: string; values?: string[] } | null {
  const field = c.field.trim();
  if (!field) return null;
  if (c.op === 'exists' || c.op === 'missing') return { field, op: c.op };
  const parts = c.value.split(/[,;]/).map((x) => x.trim()).filter((x) => x.length > 0);
  if (c.op === 'between') return parts.length ? { field, op: c.op, values: [parts[0], parts[1] ?? ''] } : null;
  if (c.op === 'one of') return parts.length ? { field, op: c.op, values: parts } : null;
  return c.value.trim() ? { field, op: c.op, value: c.value.trim() } : null;
}

/** The fields the boards are split by, the ticked ones then the one typed (once each, case aside). */
export function groupFields(c: StepChoice): string[] {
  const out: string[] = [];
  for (const f of [...c.groupBy, ...c.otherGroup.split(',').map((x) => x.trim())]) if (f && !out.some((o) => o.toLowerCase() === f.toLowerCase())) out.push(f);
  return out;
}

/** What `project.exportStep` is sent besides the kinds and storeys: nothing when nothing is chosen (the export as before). */
export function stepArgs(c: StepChoice): Record<string, unknown> {
  const where = c.where.map(condition).filter((x): x is NonNullable<typeof x> => x != null);
  const groupBy = groupFields(c);
  return {
    ...(where.length ? { where } : {}),
    ...(groupBy.length ? { groupBy } : {}),
    ...(c.boards || c.flat ? { boards: true } : {}),
    ...(c.flat ? { layout: 'flat' } : {}),
  };
}

/** Whether the export may make several files (a grouping): then a folder on the desktop, a zip in a browser. */
export const severalFiles = (c: StepChoice): boolean => groupFields(c).length > 0;
