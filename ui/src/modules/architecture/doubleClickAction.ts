/** What a double click on an architecture element opens (forum topic 383, decision 1167): kept apart from the handler for the tests. */

import type { NodeDto } from '../../engine/protocol';

/**
 * What a double click on the element opens, or null when architecture has nothing for it (`stairSketches`: the edition draws stairs
 * by sketch). A straight wall opens its profile (forum topic 487, decision 3101): its top and bottom on their board, the points and
 * edges grips there, Finish sketch or Cancel, as a floor's outline opens on a double click; a curved wall has no profile.
 */
export function doubleClickAction(n: NodeDto | undefined, stairSketches: boolean): 'roof' | 'balcony' | 'stairSketch' | 'type' | 'curtainCells' | 'wallProfile' | null {
  if (!n || !n.editable || n.props.reference) return null;
  switch (n.type) {
    case 'IfcRoof': return 'roof';
    case 'LapinBalcony': return 'balcony';
    case 'IfcCurtainWall': return 'curtainCells';
    case 'IfcStair': return n.props.sketch != null && stairSketches ? 'stairSketch' : 'type';
    case 'IfcRamp': case 'IfcDoor': case 'IfcWindow': return 'type';
    case 'IfcWall': return n.props.arc ? null : 'wallProfile';
    default: return null;
  }
}
