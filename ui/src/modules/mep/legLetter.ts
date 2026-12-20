/**
 * A switch leg's letter on plans (in-app report #267, `mep.legLetterStyle`): its size and its offset from each point it
 * stands by, in paper millimetres. Empty fields mean the defaults (2.5 mm, [2, 2]); what the Properties rows read and send is here.
 */

import type { NodeDto } from '../../engine/protocol';

export const LETTER_SIZE_DEFAULT = 2.5;
export const LETTER_OFFSET_DEFAULT: [number, number] = [2, 2];

/** The size the switch gives (null: the default). */
export function ownLetterSize(node: NodeDto): number | null {
  const v = node.props.legLetterSize;
  return typeof v === 'number' && v >= 0.5 && v <= 20 ? v : null;
}

/** The offset the switch gives (null: the default). */
export function ownLetterOffset(node: NodeDto): [number, number] | null {
  const v = node.props.legLetterOffset;
  return Array.isArray(v) && v.length >= 2 && typeof v[0] === 'number' && typeof v[1] === 'number' ? [v[0], v[1]] : null;
}

/** Whether the switch has a letter style of its own to reset. */
export const hasOwnLetterStyle = (node: NodeDto): boolean => ownLetterSize(node) != null || ownLetterOffset(node) != null;

/** The arguments for one change: the size alone (null: default), or one axis of the offset (the other keeps what shows now; null: both default). */
export function letterStyleArgs(node: NodeDto, change: { size: number | null } | { axis: 0 | 1; value: number | null } | { reset: true }): Record<string, unknown> {
  const args: Record<string, unknown> = { switchId: node.id };
  if ('reset' in change) { args.size = null; args.offset = null; return args; }
  if ('size' in change) { args.size = change.size; return args; }
  const cur = ownLetterOffset(node) ?? LETTER_OFFSET_DEFAULT;
  if (change.value == null) {
    const other = cur[change.axis === 0 ? 1 : 0];
    const otherDefault = LETTER_OFFSET_DEFAULT[change.axis === 0 ? 1 : 0];
    // Clearing one axis puts it back to the default; with the other also default, the whole offset goes back.
    args.offset = other === otherDefault ? null : (change.axis === 0 ? [LETTER_OFFSET_DEFAULT[0], other] : [other, LETTER_OFFSET_DEFAULT[1]]);
    return args;
  }
  args.offset = change.axis === 0 ? [change.value, cur[1]] : [cur[0], change.value];
  return args;
}
