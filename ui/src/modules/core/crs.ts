/**
 * Custom coordinate systems (forum topic 427): a system given by its parameters written as the PROJ string the engine reads
 * (only the projections it computes: tmerc, utm, sterea, lcc, merc), and the `.lapincrs` file a user keeps such a system in,
 * in their library (this computer's files, the firm folders), to take it into other projects.
 */

import { checkEnvelope, withEnvelope, withoutHeader } from '../../platform/libraryFile';

export const CRS_FORMAT = 'lapin-crs';
export const CRS_EXT = 'lapincrs';

export type CrsKind = 'tmerc' | 'utm' | 'sterea' | 'lcc' | 'merc';

/** The ellipsoids the engine knows by name (PROJ's +ellps names), and what they are called. */
export const ELLIPSOIDS: [string, string][] = [
  ['GRS80', 'GRS 1980'], ['WGS84', 'WGS 84'], ['krass', 'Krassowsky 1940'], ['intl', 'International 1924'], ['bessel', 'Bessel 1841'],
  ['airy', 'Airy 1830'], ['clrk66', 'Clarke 1866'], ['clrk80ign', 'Clarke 1880 (IGN)'], ['WGS72', 'WGS 72'],
];

/** A system by its parameters: angles in degrees, lengths in metres; `towgs84` 3 or 7 values (metres, arc seconds, ppm), none: the datum is WGS 84's. */
export interface CrsParams {
  kind: CrsKind;
  ellps: string;
  lat0?: number; lon0?: number; k?: number; x0?: number; y0?: number;
  lat1?: number; lat2?: number;
  zone?: number; south?: boolean;
  towgs84?: number[];
}

const n = (v: number | undefined, fallback = 0): string => String(Number.isFinite(v) ? v : fallback);

/** The parameters as a PROJ string (the engine checks it and says what it cannot compute). */
export function projFromParams(p: CrsParams): string {
  const parts: string[] = [];
  if (p.kind === 'utm') parts.push(`+proj=utm +zone=${n(p.zone, 35)}`, ...(p.south ? ['+south'] : []));
  else if (p.kind === 'lcc') parts.push(`+proj=lcc +lat_0=${n(p.lat0 ?? p.lat1)} +lon_0=${n(p.lon0)} +lat_1=${n(p.lat1)} +lat_2=${n(p.lat2 ?? p.lat1)} +k_0=${n(p.k, 1)} +x_0=${n(p.x0)} +y_0=${n(p.y0)}`);
  else if (p.kind === 'merc') parts.push(`+proj=merc +lon_0=${n(p.lon0)} +k=${n(p.k, 1)} +x_0=${n(p.x0)} +y_0=${n(p.y0)}`);
  else parts.push(`+proj=${p.kind} +lat_0=${n(p.lat0)} +lon_0=${n(p.lon0)} +k=${n(p.k, 1)} +x_0=${n(p.x0)} +y_0=${n(p.y0)}`);
  parts.push(`+ellps=${p.ellps || 'GRS80'}`);
  const t = (p.towgs84 ?? []).map((v) => (Number.isFinite(v) ? v : 0));
  if (t.length === 3 || t.length === 7) parts.push(`+towgs84=${[...t, ...Array(7 - t.length).fill(0)].join(',')}`);
  parts.push('+units=m +no_defs');
  return parts.join(' ');
}

/** What the engine says of a system (the query geo.crs): its parameters, or why it cannot compute it. */
export interface CrsCheck {
  id?: string; name?: string; custom?: boolean; projection?: string; proj?: string; kind?: CrsKind | 'longlat';
  ellipsoid?: string | null; lat0?: number; lon0?: number; k?: number; x0?: number; y0?: number; lat1?: number; lat2?: number;
  zone?: number | null; south?: boolean; towgs84?: number[] | null; e?: number; n?: number; error?: string;
}

/** A check's parameters back as a form's (a PROJ string pasted fills the fields); null when it is not one the form takes. */
export function paramsFromCheck(c: CrsCheck): CrsParams | null {
  if (!c.kind || c.kind === 'longlat' || !c.ellipsoid) return null;
  return {
    kind: c.kind, ellps: c.ellipsoid, lat0: c.lat0, lon0: c.lon0, k: c.k, x0: c.x0, y0: c.y0, lat1: c.lat1, lat2: c.lat2,
    zone: c.zone ?? undefined, south: c.south, towgs84: c.towgs84 ?? undefined,
  };
}

/** A custom system as a library file. */
export function crsFile(name: string, proj: string): string {
  return JSON.stringify(withEnvelope(CRS_FORMAT, 1, { name: name.trim(), proj: proj.trim() }), null, 2);
}

/** A library file read; throws a sentence when the text is not a coordinate system file. */
export function readCrsFile(text: string): { name: string; proj: string } {
  let o: Record<string, unknown>;
  try { o = JSON.parse(text) as Record<string, unknown>; } catch { throw new Error('This is not a coordinate system file.'); }
  if (!o || o.format !== CRS_FORMAT) throw new Error('This is not a coordinate system file.');
  checkEnvelope(o, 'coordinate system file');
  const { name, proj } = withoutHeader(o);
  if (typeof name !== 'string' || !name.trim() || typeof proj !== 'string' || !proj.trim().startsWith('+')) throw new Error('This coordinate system file has no name or no PROJ string.');
  return { name: name.trim(), proj: proj.trim() };
}
