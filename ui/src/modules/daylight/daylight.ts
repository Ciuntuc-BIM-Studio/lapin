/**
 * Daylight studies (docs/plan-visualisation.md §5; GitHub #11 and #12; decisions 1430–1433): the engine's studies as the
 * interface reads them, the legend's colours (Ladybug's 10, as the engine's plans), the study shown in 3D, and the calls.
 * Everything is computed by the engine (daylight.run); this file only reads and shows it.
 */

import { create } from 'zustand';
import { execute, query, engineInBrowser, engine } from '../../engine/session';
import { begin, end } from '../../engine/ifcImport';

export type Mode = 'sunHours' | 'daylightFactor' | 'illuminance';

export interface StudySettings {
  mode: Mode; date: string; dateTo: string | null; everyDays: number; from: number; to: number; step: number;
  utcOffset: number | null; summerTime: boolean | null; grid: number; workPlane: number; glassBlocks: boolean;
  rays: number; directSun: boolean; ceiling: number; walls: number; floor: number;
  target: number | null; areaShare: number; timeShare: number; preset: string | null;
  rooms: string[]; storeyId: string | null; elements: string[]; onPlans: boolean;
}

export interface OwnerDto {
  kind: 'room' | 'element'; id: string; name: string; storeyId: string | null; cells: number; area: number;
  mean?: number; min?: number; max?: number; uniformity?: number | null; reach?: number; pass?: boolean;
  light?: { floorArea: number; totalArea: number; windowArea: number; vlt: number; average: number; lower: number; upper: number; irc: number };
}

export interface StudyDto {
  id: string; name: string; settings: StudySettings; unit: string; legendMax: number; stale?: boolean;
  result?: { date: string; seconds: number; cells: number; samples: number; grid: number; mode: Mode; unit: string; owners: OwnerDto[]; notes: string[] };
}

export interface ResultsDto {
  id: string; name: string; settings: StudySettings; unit: string; legendMax: number; notice: string; ran: boolean;
  stale?: boolean; grid?: number; date?: string; owners?: OwnerDto[]; notes?: string[]; ranWith?: StudySettings;
  positions?: number[]; normals?: number[]; values?: number[]; owner?: number[]; reach?: number[];
}

export interface PresetDto { key: string; label: string; settings: StudySettings; indicative: boolean }

export const MODE_LABEL: Record<Mode, string> = { sunHours: 'Sun hours', daylightFactor: 'Daylight factor', illuminance: 'Illuminance' };
export const UNIT_OF: Record<Mode, string> = { sunHours: 'h', daylightFactor: '%', illuminance: 'lx' };
export const NOTICE = 'Indicative design figures (geometric sky and sun, one outside bounce, BRE split-flux for the inside), not a compliance simulation.';

/** Ladybug's default legend, low to high (the engine's DaylightMath.Ladybug). */
export const LADYBUG: readonly [number, number, number][] = [
  [75, 107, 169], [115, 147, 202], [170, 200, 247], [193, 213, 208], [245, 239, 103],
  [252, 230, 74], [239, 156, 21], [234, 123, 0], [234, 74, 0], [234, 38, 0],
];
export const PASS: [number, number, number] = [0x33, 0xb8, 0x5c];
export const FAIL: [number, number, number] = [0xdb, 0x38, 0x33];

/** A value's step of the legend (0–9), as the engine's plans fill cells. */
export function step(value: number, max: number): number {
  if (!Number.isFinite(value) || max <= 0) return 0;
  return Math.min(LADYBUG.length - 1, Math.max(0, Math.floor((value / max) * LADYBUG.length)));
}

/** A cell's colour (RGB 0–255): pass or fail with a target, else its legend step. */
export function cellColour(r: ResultsDto, i: number): [number, number, number] {
  if (r.reach) return r.reach[i] ? PASS : FAIL;
  return LADYBUG[step(r.values?.[i] ?? 0, r.legendMax)]!;
}

/** The legend's rows, top (high) first: a colour and its range, or pass and fail. */
export function legendRows(r: Pick<ResultsDto, 'legendMax' | 'unit' | 'reach'>): { colour: [number, number, number]; label: string }[] {
  if (r.reach) return [{ colour: PASS, label: 'Reaches the target' }, { colour: FAIL, label: 'Below the target' }];
  const d = r.legendMax / LADYBUG.length;
  const f = (x: number) => String(Math.round(x * 100) / 100);
  return LADYBUG.map((c, k) => ({ colour: c, label: k === LADYBUG.length - 1 ? `≥ ${f(k * d)} ${r.unit}` : `${f(k * d)}–${f((k + 1) * d)} ${r.unit}` })).reverse();
}

/** A figure with its unit, rounded as the mode reads (lux whole, the rest to a hundredth). */
export function figure(x: number | undefined | null, unit: string): string {
  if (x == null || !Number.isFinite(x)) return '–';
  return `${unit === 'lx' ? Math.round(x) : Math.round(x * 100) / 100} ${unit}`;
}

/** The hours of a day as hh:mm. */
export function clock(hours: number): string {
  const m = Math.round(hours * 60);
  return `${String(Math.floor(m / 60)).padStart(2, '0')}:${String(m % 60).padStart(2, '0')}`;
}

/** hh:mm (or a number of hours) as hours; null when it is neither. */
export function parseClock(text: string): number | null {
  const t = text.trim();
  const hm = /^(\d{1,2})[:.h](\d{2})$/.exec(t);
  if (hm) return Number(hm[1]) + Number(hm[2]) / 60;
  const n = Number(t.replace(',', '.'));
  return Number.isFinite(n) ? n : null;
}

/** The study shown in 3D (one at a time) and its cells, loaded from the engine. */
export const useDaylight = create<{ shown: string | null; data: ResultsDto | null; revision: number }>(() => ({ shown: null, data: null, revision: 0 }));

export async function loadShown(): Promise<void> {
  const { shown } = useDaylight.getState();
  if (!shown) { useDaylight.setState({ data: null }); return; }
  const data = await query<ResultsDto>('daylight.results', { id: shown });
  if (useDaylight.getState().shown === shown) useDaylight.setState({ data: data && data.ran ? data : null });
}

export const studies = () => query<{ studies: StudyDto[]; notice: string }>('daylight.studies');
export const presets = () => query<PresetDto[]>('daylight.presets');
export const addStudy = (args: Record<string, unknown>) => execute('daylight.addStudy', args) as Promise<{ id: string } | null>;
export const setStudy = (id: string, args: Record<string, unknown>) => execute('daylight.setStudy', { id, ...args });
export const deleteStudy = (id: string) => execute('daylight.deleteStudy', { id });

/** Runs a study, its progress shown and stoppable (Cancel stops the engine's long call; nothing is written then). */
export async function runStudy(id: string): Promise<unknown> {
  begin('Daylight study', 'Reading the model', !engineInBrowser ? () => { void engine.call('cancel.long', {}).catch(() => undefined); } : undefined);
  try { return await execute('daylight.run', { id }); } finally { end(); }
}
