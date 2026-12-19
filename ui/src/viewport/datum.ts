/**
 * The temporary reference point (forum topic 226; Vectorworks' datum, AutoCAD's From): while a tool waits for a point, a key
 * (F6) drops a temporary 0,0 at the point the cursor is aimed at (a snap included). From it the next point is typed as ΔX and
 * ΔY at the cursor (or distance and angle: the live input's Space), and the point is taken relative to it. One click takes
 * the point and drops the reference. Plans and sections share it; the views draw its mark and read it for the live input.
 */

import type { Vec2 } from '../platform/module';
import { useUi } from '../app/store';
import { findTool } from '../platform/modules';
import { feedPoint, useCad } from './cad/session';
import { liveBegin } from './liveInput';
import { setDatum, useDatum } from './datumState';

export { setDatum, useDatum, type DatumMode } from './datumState';

/** The gestures that take a point a reference can be set before. */
const POINT_GESTURES = new Set(['point', 'twoPoints', 'polyline', 'polygon', 'rectangle', 'threePoints']);

/** Whether the active tool is waiting for a point a reference point may be set for. */
export function datumWanted(): boolean {
  const tool = findTool(useUi.getState().tool);
  return !!tool?.gesture && POINT_GESTURES.has(tool.gesture.kind);
}

/** The key: the reference point goes where the cursor is aimed; again on the same point (or with none under it) it is dropped. False when no tool waits for a point. */
export function datumHere(): boolean {
  if (!datumWanted()) return false;
  const at = useCad.getState().cursor;
  const cur = useDatum.getState().pt;
  if (!at || (cur && Math.hypot(cur.x - at.x, cur.y - at.y) < 1e-9)) { setDatum(null); return true; }
  setDatum({ x: at.x, y: at.y }, 'xy');
  return true;
}

/** A point `dx`, `dy` from the reference point, as typed. */
export const fromDatum = (d: Vec2, dx: number, dy: number): Vec2 => ({ x: d.x + dx, y: d.y + dy });

/**
 * From (the override menu, forum topics 154 and 538): the base picked becomes the temporary reference point, for a tool waiting for
 * a point and, the same way, for a command (L, PL, REC, C, A, MOVE, COPY…): the base is marked, ΔX and ΔY are typed at the cursor
 * (Space: distance and angle), Enter or a click takes the point, and `@dx,dy` on the command line is measured from it.
 */
export function fromBase(base: Vec2): void {
  if (datumWanted()) { setDatum(base, 'xy'); return; }
  const step = useCad.getState().step;
  if (!step || step.want !== 'point') return;
  setDatum(base, 'xy');
  liveBegin('cad', base, (p, typed, angle) => { setDatum(null); void feedPoint(p, { length: typed, angle }); }, { rect: `datum:${useCad.getState().command ?? 'point'}` });
}
