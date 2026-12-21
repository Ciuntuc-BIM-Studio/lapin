/**
 * Modify → Solid operations (GitHub #130, decision 1371): Archicad's Solid Element Operations on any two model elements, live
 * (studio.boolean, IfcRelInterferesElements): the first selected is the target, the others its operators. Subtract, subtract
 * with the operator extruded upward or downward (a roof cutting every wall under it, a terrain cut by a slab's prism), intersect,
 * add; Remove operation gives the elements back whole. Each one undo step. Offered when the edition has Studio.
 */

import { BetweenHorizontalStart, ArrowDownToLine, ArrowUpToLine, Combine, SquareCheck, SquareDashed, SquareMinus, SquareX } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import type { ToolDef } from '../../platform/module';

export type SolidOp = 'subtract' | 'subtractUp' | 'subtractDown' | 'intersect' | 'union';

/** The studio.boolean arguments for the selection: the first its target, the rest its operators; null when that is not two. */
export function solidOpArgs(op: SolidOp, selected: readonly string[]): Record<string, unknown> | null {
  const [target, ...tools] = selected.filter((id) => !id.includes('#'));
  if (!target || !tools.length) return null;
  const base = op === 'subtractUp' || op === 'subtractDown' ? 'subtract' : op;
  return { target, tools, op: base, ...(op === 'subtractUp' ? { extrude: 'up' } : op === 'subtractDown' ? { extrude: 'down' } : {}) };
}

const DONE: Record<SolidOp, string> = {
  subtract: 'Subtracted from the first selected. The operators stay as they are: the cut follows them.',
  subtractUp: 'Subtracted from the first selected with the operators extruded upward: all of it over them is cut too.',
  subtractDown: 'Subtracted from the first selected with the operators extruded downward: all of it under them is cut too.',
  intersect: 'Only what the elements share is left, in the first selected.',
  union: 'Added into the first selected. The others stay editable through Show operands.',
};

/** Apply operation on these elements (the solids cut, united or intersected): their results kept as they are, one undo step. */
export async function applyOperation(ids: readonly string[]): Promise<void> {
  const solids = ids.filter((id) => !id.includes('#'));
  if (!solids.length) { notify('Select the solids whose operations to apply.'); return; }
  const r = await execute('studio.applyBoolean', { ids: solids });
  if (r && !useSession.getState().error) notify('Applied: the result stands on its own, and what cut it can be deleted.');
}

const run = (op: SolidOp) => () => {
  const args = solidOpArgs(op, useUi.getState().selected);
  if (!args) { notify('Select the target first, then Shift-click the operators (the elements that cut it, or join it).'); return; }
  void execute('studio.boolean', args).then((r) => { if (r && !useSession.getState().error) notify(DONE[op]); });
};

export const SOLID_OPS: ToolDef[] = [
  { id: 'modify.solidSubtract', label: 'Subtract', alsoCalled: ['Solid element operations'], icon: SquareMinus, run: run('subtract') },
  { id: 'modify.solidSubtractUp', label: 'Subtract with upward extrusion', icon: ArrowUpToLine, run: run('subtractUp') },
  { id: 'modify.solidSubtractDown', label: 'Subtract with downward extrusion', icon: ArrowDownToLine, run: run('subtractDown') },
  { id: 'modify.solidIntersect', label: 'Intersect', icon: SquareX, run: run('intersect') },
  { id: 'modify.solidUnion', label: 'Add', alsoCalled: ['Union'], icon: Combine, run: run('union') },
  {
    // Apply operation (in-app report #374, decision 4221): the result kept as it is, its operations gone; what cut it can go.
    id: 'modify.solidApply', label: 'Apply operation', alsoCalled: ['Bake'], icon: SquareCheck,
    run: () => { void applyOperation(useUi.getState().selected); },
  },
  {
    id: 'modify.solidRemove', label: 'Remove operation', icon: SquareDashed,
    run: () => {
      const ids = useUi.getState().selected;
      if (!ids.length) { notify('Select the elements whose operations to remove.'); return; }
      void execute('studio.removeBoolean', { ids });
    },
  },
];

export const SOLID_OPS_ICON = BetweenHorizontalStart;
