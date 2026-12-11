/**
 * A wall's length along the reference line it keeps (GitHub #207), beside its Length (the axis's, the core's centre): the
 * engine's `architecture.wallReferenceLength` measures it between the wall's ends as its joins leave them (to the corner
 * where its face meets the next wall's), a curved wall's along its reference arc. Typed, `architecture.setWallReferenceLength`
 * moves a straight wall's end along its axis (its joined neighbours' ends with it) until the line is that long. Pure.
 */

import type { NodeDto } from '../../engine/protocol';
import { keptReference } from '../../viewport/wallReference';

/** What the engine answers: the length along the line, the axis's (Length), the line's kind, whether the wall is curved. */
export interface ReferenceLength { length: number; axis: number; kind: string; arc: boolean }

/** The tip of the field, one phrase for the translations. */
export const REFERENCE_LENGTH_TIP = 'The wall\'s length along its reference line, between its ends as its joins leave them (to the corner where its face meets the next wall\'s); a curved wall\'s along its reference arc. Type one and its end moves along it. Length is its axis\'s, the core\'s centre.';

/** Whether to ask the engine: only a wall that keeps a reference line other than its core's centre has one apart from Length. */
export const keepsReference = (node: NodeDto): boolean => keptReference(node.props) != null;

/**
 * How the field shows: none (no reference line kept, or no answer yet), typed into (a straight wall one may edit), or
 * read only (a curved wall, changed by its grips; one that cannot be edited).
 */
export function referenceLengthField(node: NodeDto, along: ReferenceLength | null): 'none' | 'edit' | 'read' {
  if (!keepsReference(node) || !along) return 'none';
  const straight = !node.props.arc && !along.arc && Array.isArray(node.props.start) && Array.isArray(node.props.end);
  return straight && node.editable ? 'edit' : 'read';
}
