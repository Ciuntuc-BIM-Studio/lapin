/**
 * The Site tab's imports name their file's coordinate system before it comes in (forum topic 645): the engine's
 * `civil.geoCheck` says what it would read the coordinates in, and the shared box (shell/geoConfirm) asks the user when the
 * file names none or lands far from the project.
 */

import { query } from '../../engine/session';
import { askGeo, type GeoCheck } from '../../shell/geoConfirm';
import { confirmAction } from '../../shell/prompts';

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

/** What is asked about a job that lands far from the project's survey point ({km}: how far). */
export const RW5_FAR = "The job lands {km} km from the project's survey point. Import it there anyway?";

/**
 * The same for a GNSS job (RW5), whose system is never chosen again when the job itself says it: far from the project, the
 * user only confirms the place. Map-sized numbers in no system, in a project on the map, get the box of the other imports.
 * A project on a grid of its own (tied, no system) far from a georeferenced job asks nothing: the import says why it cannot.
 */
export async function confirmRw5(args: Record<string, unknown>): Promise<Record<string, unknown> | null> {
  let c: GeoCheck | null = null;
  try { c = await query<GeoCheck>('civil.geoCheck', { kind: 'rw5', ...args }); } catch { c = null; }
  if (c?.status === 'inconsistent') {
    if (c.fileCrs && !c.project) return {};
    return (await confirmAction(RW5_FAR, { km: Math.round(c.distanceKm ?? 0) })) ? { confirm: true } : null;
  }
  return askGeo(c);
}
