/**
 * Add, Subtract, Intersect and Merge for drafted shapes (in-app report #234, decision 1194): closed polylines, rectangles, circles,
 * ellipses and splines (an open one closed by the line its fill closes with), whether they have a fill or not; Merge takes lines
 * and arcs too and makes the outline round every area they close. The engine does the geometry (`drafting.union`, `.subtract`,
 * `.intersect`, `.merge`; Lapin.Geometry's RegionBooleans), one undo step each; the result is a polyline to edit, its arcs kept,
 * with the first shape's layer, pen and fill. As Vectorworks's: Subtract cuts the first shape picked by the others and keeps them,
 * Intersect adds the common part and keeps the shapes.
 */
import { execute, useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { cadLog, registerCommand, withSelection, type Step } from '../../viewport/cad/session';
import { isDrafted } from '../../viewport/drawOrder';
import { tp } from '../../viewport/cad/prompts';
import { solidBoolean } from '../../viewport/cad/vocabulary';
import { t } from '../../i18n';
import type { NodeDto } from '../../engine/protocol';

export type ShapeOp = 'union' | 'subtract' | 'intersect' | 'merge';

/** The drafted shapes among `ids`, in the order picked (hatches, texts and dimensions left out). */
export function draftedShapes(ids: readonly string[], nodes: ReadonlyMap<string, NodeDto>): string[] {
  return ids.filter((id) => {
    const n = nodes.get(id);
    return isDrafted(n) && n!.props.predefinedType === 'DRAFT' && !!n!.props.shape;
  });
}

/** What is wrong with running `op` on these shapes before asking the engine (null: nothing). */
export function shapesProblem(op: ShapeOp, ids: readonly string[]): string | null {
  if (op === 'merge') return ids.length ? null : 'Select the shapes to merge.';
  return ids.length >= 2 ? null : 'Select two shapes or more.';
}

const DONE: Record<ShapeOp, string> = {
  union: 'Added into one shape.',
  subtract: 'Subtracted.',
  intersect: 'The common part drawn.',
  merge: 'Merged into one shape.',
};

/** Runs one of the four on drafted shapes (the selection's, in the order picked). */
export async function runShapeOp(op: ShapeOp, ids: readonly string[]): Promise<boolean> {
  const shapes = draftedShapes(ids, useSession.getState().nodes);
  const problem = shapesProblem(op, shapes);
  if (problem) { cadLog(t(problem)); return false; }
  const r = await execute(`drafting.${op}`, { ids: shapes }) as { ids?: string[] } | null;
  if (!r?.ids?.length) return false;
  useUi.setState({ selected: r.ids, selection: r.ids[r.ids.length - 1] ?? null });
  cadLog(r.ids.length > 1 ? `${t(DONE[op])} ${tp('{0} shapes made.', String(r.ids.length))}` : t(DONE[op]));
  return true;
}

/**
 * SUBTRACT without a selection: the shape to cut first, then the shapes to cut it with. An element picked first (a wall, a Studio
 * solid; in-app report #376: a cylinder picked in 3D said "Nothing drafted there") makes it the live boolean of 3D: the elements
 * picked next cut it (studio.boolean, as Modify → Solid operations → Subtract).
 */
export function subtractSteps(): Step {
  const take = (id: string): Step => {
    if (!useUi.getState().selected.includes(id)) useUi.setState((s) => ({ selected: [...s.selected, id], selection: id }));
    return more();
  };
  const more = (): Step => ({
    prompt: tp('Select the shapes or elements to cut it with ({0} selected), Enter to subtract', String(useUi.getState().selected.length - 1)), want: 'pick', elementsIn3d: true,
    pick: (h) => take(h.id),
    pickElement: (id) => take(id),
    element: (id) => take(id),
    enter: async () => {
      const ids = useUi.getState().selected;
      if (draftedShapes(ids.slice(0, 1), useSession.getState().nodes).length) { await runShapeOp('subtract', ids); return null; }
      if (solidBoolean.run?.('subtract')) return null;
      // Elements that are no Studio solids (a wall cut by a column): Modify → Solid operations' Subtract.
      const [target, ...tools] = ids.filter((id) => !id.includes('#'));
      if (target && tools.length) await execute('studio.boolean', { target, tools, op: 'subtract' });
      else cadLog(t('Select the target first, then Shift-click the operators (the elements that cut it, or join it).'));
      return null;
    },
  });
  const first = (id: string): Step => { useUi.setState({ selected: [id], selection: id }); return more(); };
  return {
    prompt: t('Pick the shape or element to cut'), want: 'pick', elementsIn3d: true,
    pick: (hit) => first(hit.id),
    pickElement: (id) => first(id),
    element: (id) => first(id),
  };
}

const start = (op: ShapeOp) => () => {
  // Studio's solids selected: the live boolean of 3D answers (Rhino's BooleanUnion fits the selection, decision 3803).
  if (op !== 'merge' && solidBoolean.run?.(op)) return null;
  if (op === 'subtract' && useUi.getState().selected.length < 2) { useUi.setState({ selected: [], selection: null }); return subtractSteps(); }
  return withSelection(async (ids) => { await runShapeOp(op, ids); return null; });
};

registerCommand({ names: ['UNION', 'UNI', 'ADDSHAPES'], label: 'Add shapes', start: start('union') });
registerCommand({ names: ['SUBTRACT', 'SUB'], label: 'Subtract shapes', start: start('subtract') });
registerCommand({ names: ['INTERSECT', 'IN'], label: 'Intersect shapes', start: start('intersect') });
registerCommand({ names: ['MERGESHAPES', 'MERGE'], label: 'Merge shapes', start: start('merge') });

/** The right-click menu's Add, Subtract, Intersect and Merge, with two drafted shapes or more selected (in the order picked). */
export function shapeOpItems(): { label: string; onSelect: () => void }[] {
  const ids = draftedShapes(useUi.getState().selected, useSession.getState().nodes);
  if (ids.length < 2) return [];
  const run = (op: ShapeOp) => () => { void runShapeOp(op, ids); };
  return [
    { label: 'Add shapes', onSelect: run('union') },
    { label: 'Subtract shapes', onSelect: run('subtract') },
    { label: 'Intersect shapes', onSelect: run('intersect') },
    { label: 'Merge shapes', onSelect: run('merge') },
  ];
}
