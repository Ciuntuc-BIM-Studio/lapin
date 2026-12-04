/**
 * `Width = 1200` in a part sketch's dimension (docs/plan-parts-editor.md §4): the parameter is made when the part has none of that
 * name, and the dimension's formula is bound to it. The steps run as one edit (`edit.batch`), so one undo step.
 */

import { query, useSession } from '../../engine/session';
import { notify } from '../../app/store';
import { runSteps } from '../../viewport/grips';
import { parseLength } from '../../engine/unitsStore';
import { parseNamedDimension, type ConstraintDto } from '../../viewport/cad/constraints';
import { activePartSketch } from './partSketchStore';
import type { PartTree, TreeParam } from './partTreeModel';

export interface BindStep { command: string; args: Record<string, unknown> }

type NamedValue = { value: number } | { formula: string };

/** The step that makes a dimension's named parameter, or gives the one there its value. */
export function namedParamStep(partId: string, dimension: string, named: { name: string; value: NamedValue }, params: readonly Pick<TreeParam, 'key' | 'kind'>[]): BindStep {
  const v = named.value;
  if (params.some((p) => p.key === named.name)) return { command: 'studio.updatePartParam', args: { partId, key: named.name, changes: 'formula' in v ? { formula: v.formula } : { default: v.value, formula: null } } };
  return {
    command: 'studio.addPartParam',
    args: { partId, param: { key: named.name, label: named.name, kind: dimension === 'angle' ? 'angle' : 'length', default: 'formula' in v ? 0 : v.value, ...('formula' in v ? { formula: v.formula } : {}), instance: true, published: true } },
  };
}

/** The steps that make a dimension's named value: the parameter, then the dimension bound to it. */
export const namedDimensionSteps = (partId: string, constraint: Pick<ConstraintDto, 'id' | 'kind'>, named: { name: string; value: NamedValue }, params: readonly Pick<TreeParam, 'key' | 'kind'>[]): BindStep[] =>
  [namedParamStep(partId, constraint.kind, named, params), { command: 'studio.updateConstraint', args: { id: constraint.id, formula: named.name, driving: true } }];

/** `Width = 1200` typed as a dimension is drawn on a part's sketch: the parameter's step and its name; null when it is no such text. */
export async function namedForNew(text: string, kind: string): Promise<{ name: string; step: BindStep } | { error: string } | null> {
  const open = activePartSketch();
  const named = open ? parseNamedDimension(text, kind, parseLength) : null;
  if (!open || !named || 'error' in named) return named as { error: string } | null;
  const tree = await query<PartTree>('studio.partTree', { id: open.partId });
  return { name: named.name, step: namedParamStep(open.partId, kind, named, tree?.params ?? []) };
}

/**
 * A dimension's text read as a named value while a part's sketch is open. True when it was one (done, or refused with the
 * engine's sentence shown); false when the caller should read it as it always did.
 */
export async function bindNamedDimension(text: string, c: Pick<ConstraintDto, 'id' | 'kind'>): Promise<boolean> {
  const open = activePartSketch();
  if (!open) return false;
  const named = parseNamedDimension(text, c.kind, parseLength);
  if (!named) return false;
  if ('error' in named) { useSession.setState({ error: named.error }); return true; }
  const tree = await query<PartTree>('studio.partTree', { id: open.partId });
  const r = await runSteps(namedDimensionSteps(open.partId, c, named, tree?.params ?? []));
  if (r === null) { const e = useSession.getState().error; if (e) notify(e); }
  return true;
}
