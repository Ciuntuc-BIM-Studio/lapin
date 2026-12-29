/**
 * The section of the wall the Wall tool would draw now (decisions 692 and 693): the type picked (else the project's first) laid
 * out across its axis (mirrored when Space flipped it on the core's centre), and how far left of the axis the line clicked lies, as the bar's line and Space leave it.
 */

import { useUi } from '../../app/store';
import { NO_TYPE, useNoType } from '../../app/noType';
import { useSession } from '../../engine/session';
import { ofClass, typeLayers } from '../../engine/model';
import { drawsFlipped, useWallPrefs } from './prefs';
import { bandsOf, lineLeft, mirrorBands, type Band } from './wallLine';

export function newWallSection(): { bands: Band[]; left: number } {
  const s = useSession.getState();
  const wanted = useUi.getState().wallTypeId;
  const type = wanted === NO_TYPE ? undefined : (wanted ? s.nodes.get(wanted) : undefined) ?? ofClass(s, 'IfcWallType')[0];
  const prefs = useWallPrefs.getState();
  const { line, lineOffset } = prefs;
  // No type (forum chat, Akani 18.12.2026): its one layer, the thickness chosen for it (its material no matter for the ghost).
  const own = wanted === NO_TYPE ? [{ material: '', thickness: useNoType.getState().wall.thickness, core: true }] : null;
  // Mirrored (Space on the core's centre, forum topic 238; Exterior: left on any line, topic 598): the exterior to the left.
  const laid = bandsOf(own ?? (type ? typeLayers(s, type.id) : []));
  if (!drawsFlipped(prefs)) return { bands: laid, left: lineLeft(laid, line, lineOffset, prefs.lineLayer) };
  // A mirrored wall's named line is the mirror of the plain one's (its exterior face on its left now, as the engine's
  // WallReference.LeftOf reads a flipped section); an offset stays to the left as drawn.
  return { bands: mirrorBands(laid), left: line === 'offset' ? lineOffset : -lineLeft(laid, line, lineOffset, prefs.lineLayer) };
}
