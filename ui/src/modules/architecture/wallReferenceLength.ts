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
export const REFERENCE_LENGTH_TIP = 'The wall\'s length along its reference line, between its ends as its joins leave them (to the corner where its face meets the next wall\'s); a curved wall\'s along its reference arc. Type one and its end moves along it.';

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

/** The tip of the axis's length, shown apart once Length is the reference line's (GitHub #233). */
export const AXIS_LENGTH_TIP = 'The length of the wall\'s axis, the core\'s centre: what schedules and quantities count.';

/** The tip of the arc rise, one phrase for the translations. */
export const ARC_RISE_TIP = 'How far the wall\'s arc rises off its chord (0: straight). A wall that keeps a reference line rises off that line, whose ends stay where they are.';

/** The tip of the arc radius (GitHub #387), one phrase for the translations. */
export const ARC_RADIUS_TIP = 'The arc\'s radius at the wall\'s reference line (else its axis). Type one and the wall keeps its centre and its angle: its ends move toward or away from the centre.';

/** The tip of the arc angle (GitHub #387), one phrase for the translations. */
export const ARC_ANGLE_TIP = 'The angle the wall\'s arc turns through, in degrees. Type one and the wall keeps its centre and its radius: its end (its start when only that is free) moves along the circle.';

/**
 * A curved wall's radius and angle as the engine derives them (GitHub #387; `arcRadius` at the reference line it keeps, else
 * at its axis, and `arcAngle` in degrees); null for a straight wall. Typed, `architecture.setWallArcRadius` and
 * `architecture.setWallArcAngle` keep the arc's centre.
 */
export function shownArcRadius(node: NodeDto): number | null {
  return typeof node.props.arcRadius === 'number' ? node.props.arcRadius : null;
}
export function shownArcAngle(node: NodeDto): number | null {
  return typeof node.props.arcAngle === 'number' ? node.props.arcAngle : null;
}

/**
 * Which length Properties calls Length (GitHub #233: one length, along the reference line): a wall that keeps a reference
 * line, once the engine has measured it, shows the line's as Length and its axis's apart, read only; any other wall its axis's.
 */
export function lengthRows(node: NodeDto, along: ReferenceLength | null): { length: 'axis' | 'reference'; axisRow: boolean } {
  return referenceLengthField(node, along) === 'none' ? { length: 'axis', axisRow: false } : { length: 'reference', axisRow: true };
}

/**
 * The arc rise Properties shows (GitHub #233): a wall that keeps a reference line, its reference arc's, off that line's own
 * chord (the engine's `referenceAxis.arc`); any other wall its axis's (`arc`). Typed, `architecture.setWallArcRise` keeps the
 * reference line's ends where they are.
 */
export function shownArcRise(node: NodeDto): number {
  const ref = keepsReference(node) ? node.props.referenceAxis as { arc?: unknown } | undefined : undefined;
  const v = ref ? ref.arc : node.props.arc;
  return typeof v === 'number' ? v : 0;
}
