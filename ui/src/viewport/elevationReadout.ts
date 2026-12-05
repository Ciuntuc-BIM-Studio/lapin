/**
 * Elevations read and typed on screen (forum topic 230, decisions 1171–1172): a terrain point's, a terrain outline's corner's,
 * a hardscape corner's, written beside its grip and in the edge palette a click on it opens, relative to ±0.00, as an
 * altitude (the project's ±0.00 tied to the sea, Manage → Location: its datum and the base point's elevation; decision 867),
 * or both. Which one is the user's (Preferences → Coordinates, kept on this computer). A new one is typed in the box beside
 * the cursor, relative or absolute as chosen there; the model height it makes is what the grip's command takes.
 */

import { create } from 'zustand';
import { query, useSession } from '../engine/session';
import { formatLevel, levelUnit, parseLevel, unitName } from '../engine/unitsStore';
import { ask, choiceField, type Field } from '../shell/AskBox';
import type { LevelMode } from '../shell/levelDatum';
import { t } from '../i18n';

/** What an elevation shows: relative to ±0.00, the altitude, or both. */
export type ElevationShow = LevelMode;

export const ELEVATION_SHOWS: [ElevationShow, string][] = [
  ['relative', 'Relative to ±0.00'],
  ['absolute', 'Altitude (absolute)'],
  ['both', 'Both: +0.00 (+650.00)'],
];

/** The project's ±0.00 (its model height) and the altitude of model height 0 (the base point's elevation), as `project.levelDatum` gives them. */
export interface DatumNumbers { zero: number; altitude: number }

const KEY = 'lapin.elevationReadout';

function readShow(): ElevationShow {
  try { const v = localStorage.getItem(KEY); return v === 'absolute' || v === 'both' ? v : 'relative'; } catch { return 'relative'; }
}

export const useElevationReadout = create<{ show: ElevationShow; datum: DatumNumbers }>(() => ({ show: readShow(), datum: { zero: 0, altitude: 0 } }));

export function setElevationShow(show: ElevationShow): void {
  useElevationReadout.setState({ show });
  try { localStorage.setItem(KEY, show); } catch { /* kept for this session */ }
}

/** A model height relative to ±0.00. */
export const relativeOf = (z: number, d: DatumNumbers): number => z - d.zero;
/** A model height as an altitude. */
export const altitudeOf = (z: number, d: DatumNumbers): number => z + d.altitude;

/** A model height as the readout writes it: +1.25, +651.25, or +1.25 (+651.25). */
export function elevationText(z: number, show: ElevationShow = useElevationReadout.getState().show, d: DatumNumbers = datumNow()): string {
  const u = levelUnit();
  const rel = formatLevel(relativeOf(z, d), u, true);
  const abs = formatLevel(altitudeOf(z, d), u);
  return show === 'absolute' ? abs : show === 'both' ? `${rel} (${abs})` : rel;
}

/** The model height a typed elevation makes: relative to ±0.00, or an altitude. */
export const modelHeightOf = (typed: number, measured: 'relative' | 'absolute', d: DatumNumbers): number =>
  Math.round((measured === 'absolute' ? typed - d.altitude : typed + d.zero) * 1e6) / 1e6;

/** The box's fields: the elevation now, in the way the readout shows it (both: relative), and how it is measured. */
export function elevationFields(z: number, show: ElevationShow, d: DatumNumbers): Field[] {
  const measured = show === 'absolute' ? 'absolute' : 'relative';
  const u = levelUnit();
  const now = measured === 'absolute' ? altitudeOf(z, d) : relativeOf(z, d);
  return [
    { key: 'z', label: `${t('Elevation')} (${unitName(u)})`, value: formatLevel(now, u).replace('±', '').replace('−', '-'), text: true },
    choiceField('measured', 'Measured', measured, [{ value: 'relative', label: t('relative to ±0.00') }, { value: 'absolute', label: t('as an altitude') }]),
  ];
}

/** An elevation typed beside the cursor (its present one offered): the model height, or null when dropped or unread. */
export async function askGripElevation(z: number): Promise<number | null> {
  const s = useElevationReadout.getState();
  const d = datumNow();
  const r = await ask(t('Elevation'), elevationFields(z, s.show, d), {
    check: (a) => (parseLevel(String(a.z)) == null ? { key: 'z', message: t('That elevation does not read: type a number in the project\'s unit.') } : null),
  });
  if (!r) return null;
  const v = parseLevel(String(r.z));
  if (v == null || !Number.isFinite(v)) return null;
  return modelHeightOf(v, r.measured === 'absolute' ? 'absolute' : 'relative', d);
}

// The project's datum, read again when the model changes (a tie or a zero storey set in Manage → Location).
let watching = false;
let lastNodes: unknown = null;
let pending: ReturnType<typeof setTimeout> | null = null;
function refresh(): void {
  if (pending) clearTimeout(pending);
  pending = setTimeout(() => {
    pending = null;
    if (!useSession.getState().connected) return;
    void query<DatumNumbers>('project.levelDatum').then((r) => {
      if (!r || typeof r.zero !== 'number' || typeof r.altitude !== 'number') return;
      const was = useElevationReadout.getState().datum;
      if (was.zero !== r.zero || was.altitude !== r.altitude) useElevationReadout.setState({ datum: { zero: r.zero, altitude: r.altitude } });
    }).catch(() => { /* no project yet */ });
  }, 50);
}

/** The datum as last read; the first ask starts reading it, and again whenever the model changes. */
export function datumNow(): DatumNumbers {
  if (!watching && typeof window !== 'undefined') {
    watching = true;
    useSession.subscribe((s) => { if (s.nodes !== lastNodes) { lastNodes = s.nodes; refresh(); } });
    refresh();
  }
  return useElevationReadout.getState().datum;
}
