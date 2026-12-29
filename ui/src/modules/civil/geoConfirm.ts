/**
 * The Site tab's imports name their file's coordinate system before it comes in (forum topic 645): the engine's
 * `civil.geoCheck` says what it would read the coordinates in, and the shared box (shell/geoConfirm) asks the user when the
 * file names none or lands far from the project.
 */

import { query } from '../../engine/session';
import { askGeo, type GeoCheck } from '../../shell/geoConfirm';

export { geoChoices, geoMessage, type GeoCheck } from '../../shell/geoConfirm';

/** The kinds of file the engine checks (its civil.geoCheck `kind`). */
export type GeoKind = 'dxfPoints' | 'geoJson' | 'cityJson' | 'orthophoto' | 'dem';

/**
 * The arguments an import adds once its file's system is settled: none when the file names a system that fits (or holds
 * local coordinates), `{crs, confirm: true}` when the user confirmed or chose one, null when the user cancelled.
 */
export async function confirmGeo(kind: GeoKind, args: Record<string, unknown>): Promise<Record<string, unknown> | null> {
  let c: GeoCheck | null = null;
  try { c = await query<GeoCheck>('civil.geoCheck', { kind, ...args }); } catch { c = null; }
  return askGeo(c);
}
