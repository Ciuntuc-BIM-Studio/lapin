/**
 * A drafted polyline's sides hidden one by one (in-app report #226, decision 1124): `hiddenEdges` holds the indices of the sides
 * not drawn (side i from vertex i to the next; a closed one's last back to the first). The fill stays whole. They are hidden or
 * shown again by a right-click on a side's middle grip (Hide edge / Show edge) or in Properties (Edges), each one
 * `drafting.updateDraft`, one undo step. The engine keeps them where they were when a vertex goes in or out.
 */

import type { NodeDto } from '../../engine/protocol';
import type { Grip, GripStep } from '../../platform/module';
import { fromJson, sideCount } from '../../viewport/cad/shapes';

export const HIDDEN_EDGES = 'hiddenEdges';

/** The sides a drafted polyline hides (indices within its sides, sorted); [] for any other shape. */
export function hiddenEdgesOf(props: Record<string, unknown>): number[] {
  const s = props.shape && typeof props.shape === 'object' ? fromJson(props.shape as Record<string, unknown>) : null;
  if (!s || s.type !== 'polyline' || !Array.isArray(props[HIDDEN_EDGES])) return [];
  const n = sideCount(s);
  return [...new Set((props[HIDDEN_EDGES] as unknown[]).filter((x): x is number => typeof x === 'number' && Number.isInteger(x) && x >= 0 && x < n))].sort((a, b) => a - b);
}

/** The hidden sides with side `i` hidden if it showed, shown if it was hidden. */
export function toggledEdges(hidden: readonly number[], i: number): number[] {
  return hidden.includes(i) ? hidden.filter((x) => x !== i) : [...hidden, i].sort((a, b) => a - b);
}

/** `drafting.updateDraft` for these hidden sides (none: null, every side shown). */
export function edgeStep(id: string, hidden: readonly number[]): GripStep {
  return { command: 'drafting.updateDraft', args: { ids: [id], [HIDDEN_EDGES]: hidden.length ? [...hidden] : null } };
}

/** A polyline's side-middle grips (`e<i>`) with Hide edge / Show edge on their right-click menu. */
export function withEdgeVisibility(grips: Grip[], node: NodeDto): Grip[] {
  const hidden = hiddenEdgesOf(node.props);
  return grips.map((g) => {
    const m = /^e(\d+)$/.exec(g.key);
    if (!m) return g;
    const i = Number(m[1]);
    const label = hidden.includes(i) ? 'Show edge' : 'Hide edge';
    return { ...g, menu: [...(g.menu ?? []), { label, run: () => edgeStep(node.id, toggledEdges(hidden, i)) }] };
  });
}
