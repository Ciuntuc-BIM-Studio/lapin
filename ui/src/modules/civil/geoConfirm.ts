/**
 * The coordinate system of a georeferenced file, made explicit before it is imported (forum topic 645): the engine says
 * what it would read the file's coordinates in (`civil.geoCheck`: the system the file names, else the project's own, else
 * what the numbers or the project's place suggest) and whether they land near the project; when the file names none, or
 * read so they land far from the project's survey point, the user confirms or chooses the system. The project's system,
 * its base point, true north and heights are never changed here: only the file's system is named.
 */

import { ask, choiceField } from '../../shell/AskBox';
import { query, useSession } from '../../engine/session';
import { t } from '../../i18n';

export interface GeoCheck {
  status: 'local' | 'ok' | 'unknown' | 'inconsistent';
  fileCrs?: string | null; from?: string | null; fromName?: string | null; project?: string | null; projectName?: string | null;
  tied: boolean; distanceKm?: number | null; points?: number;
}

/** The kinds of file the engine checks (its civil.geoCheck `kind`). */
export type GeoKind = 'dxfPoints' | 'geoJson' | 'cityJson' | 'orthophoto' | 'dem';

/** A translated phrase with the system's name as {0} and the distance as {1}. */
const fill = (s: string, name: string, km: string) => s.replace('{0}', () => name).replace('{1}', () => km);

/**
 * What the user is told about a check that needs a word, in the interface's language (the phrase translated, then its
 * values put in); null when it needs none.
 */
export function geoMessage(c: GeoCheck): string | null {
  const name = c.fromName ?? c.from ?? t('the project\'s system');
  const km = c.distanceKm != null ? String(Math.round(c.distanceKm * 10) / 10) : '?';
  if (c.status === 'inconsistent') return fill(t('Read in {0}, the file\'s coordinates land {1} km from the project\'s survey point: a wrong zone or system? Choose the system the file is in, or confirm it to place the file there anyway.'), name, km);
  if (c.status !== 'unknown') return null;
  if (!c.tied) return t('The file names no coordinate system and the project is not tied to the map yet: this import ties it, its survey point at the plan\'s origin (the base point, true north and heights stay as they are). Choose the system the file\'s coordinates are in.');
  return fill(t('The file names no coordinate system. Read in {0} its coordinates land {1} km from the project\'s survey point. Confirm the system the file is in.'), name, km);
}

/** The systems offered: the project's and the check's first, then Lapin's (Manage → Location's list). */
export function geoChoices(c: GeoCheck, offered: { id: string; name: string }[]): { value: string; label: string }[] {
  const out: { value: string; label: string }[] = [];
  const add = (id: string | null | undefined, name?: string | null) => {
    if (!id || out.some((o) => o.value === id)) return;
    out.push({ value: id, label: `${id} · ${name ?? offered.find((o) => o.id === id)?.name ?? id}` });
  };
  add(c.from, c.fromName);
  add(c.project, c.projectName);
  for (const o of offered) add(o.id, o.name);
  return out;
}

/**
 * The arguments an import adds once its file's system is settled: none when the file names a system that fits (or holds
 * local coordinates), `{crs, confirm: true}` when the user confirmed or chose one, null when the user cancelled.
 */
export async function confirmGeo(kind: GeoKind, args: Record<string, unknown>): Promise<Record<string, unknown> | null> {
  let c: GeoCheck | null = null;
  try { c = await query<GeoCheck>('civil.geoCheck', { kind, ...args }); } catch { c = null; }
  // The check could not read the file: the import itself says what is wrong.
  if (!c) return {};
  const message = geoMessage(c);
  if (!message) return {};
  const offered = (useSession.getState().info?.catalogs['core.crs'] as unknown as { id: string; name: string }[] | undefined) ?? [];
  const choices = geoChoices(c, offered);
  if (choices.length === 0) return {};
  const r = await ask('Coordinate system of the file', [choiceField('crs', 'The file is in', choices[0].value, choices)], { message });
  if (!r) return null;
  return { crs: String(r.crs), confirm: true };
}
