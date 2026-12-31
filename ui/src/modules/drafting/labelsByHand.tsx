/**
 * Texts and tags placed by hand (moved or dragged): a levelled plan never nudges them (decision 4830). Let it move with the
 * others (forum topic 641, decision 4913) takes the mark off the selected ones, in one undo step: their points stay, and a
 * levelled plan nudges them clear of the others again as any label. On the right-click menu and in Properties by Position.
 */

import type { NodeDto } from '../../engine/protocol';
import { execute, useSession } from '../../engine/session';
import { useUi } from '../../app/store';

const isLabel = (n: NodeDto | undefined): n is NodeDto =>
  !!n && n.type === 'IfcAnnotation' && (n.props.predefinedType === 'TEXT' || n.props.predefinedType === 'TAG');

/** Those of <ids> that are texts or tags placed by hand. */
export function placedByHand(ids: readonly string[], nodes: Map<string, NodeDto>): string[] {
  return ids.filter((id) => { const n = nodes.get(id); return isLabel(n) && n.props.placedByHand === true; });
}

/** Their placed-by-hand mark taken off, one undo step. */
export async function letLabelsMove(ids: readonly string[]): Promise<void> {
  if (ids.length) await execute('drafting.letLabelsMove', { ids: [...ids] });
}

/** In Properties, under a text's or a tag's Position: placed by hand, and the button that lets it (and the others selected so) move. */
export function PlacedByHandRow({ node }: { node: NodeDto }) {
  const selected = useUi((s) => s.selected);
  const nodes = useSession((s) => s.nodes);
  if (node.props.placedByHand !== true) return null;
  const ids = placedByHand(selected.includes(node.id) ? selected : [node.id], nodes);
  return (
    <>
      <dt title="Moved or dragged by hand: a levelled plan leaves it where it was put and nudges the other labels clear of it">Placed by hand</dt>
      <dd><button type="button" className="btn small" data-testid="label-let-move" title="A levelled plan nudges it clear of overlapping labels again, as the others; it stays at its point"
        onClick={() => void letLabelsMove(ids.length ? ids : [node.id])}>Let it move with the others</button></dd>
    </>
  );
}
