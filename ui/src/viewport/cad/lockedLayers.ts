/** Which selected items lie on a locked drafting layer (forum topic 540): the plan draws their selection dimmed, as it is not editable. */

import type { NodeDto } from '../../engine/protocol';

/** The names of the locked layers. */
export function lockedLayerNames(layers: readonly { name: string; locked: boolean }[]): ReadonlySet<string> {
  return new Set(layers.filter((l) => l.locked).map((l) => l.name));
}

/** Whether a drafted item sits on one of those layers (an item with no layer is on layer 0). */
export function onLockedLayer(node: NodeDto | undefined, locked: ReadonlySet<string>): boolean {
  if (!node || locked.size === 0 || node.module !== 'drafting') return false;
  return locked.has(typeof node.props.layer === 'string' ? node.props.layer : '0');
}
