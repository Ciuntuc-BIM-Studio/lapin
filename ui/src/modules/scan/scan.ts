/**
 * Check against scan (docs/plan-scan-to-bim.md, S0): how far the selected elements lie from the linked point clouds, asked of
 * the engine's `scan` module, and one element's colour map. The figures are derived on every ask and kept only here, keyed by
 * element, for the dialog, the colour map and the properties panel; nothing is stored in the model.
 */

import { create } from 'zustand';
import { execute, query, useSession } from '../../engine/session';
import { notify, useUi } from '../../app/store';
import { isCloudLink } from '../../viewport/pointClouds';
import { refreshPropertySections } from '../../platform/modules';

export type Verdict = 'ok' | 'check' | 'none';

/**
 * One main face of an element (decision 1695): a wall's `exterior`, `interior`, `top`, `bottom`, `ends`; any other element's
 * `top`, `bottom`, `+x`, `-x`, `+y`, `-y`. Its area, the part of it other elements touch, the share of the rest the scan
 * supports, and whether it is hidden as a whole (another element touches nearly all of it: no scanner reaches it).
 */
export interface FaceCoverage { name: string; area: number; hiddenArea: number; coverage: number; hidden: boolean }

/**
 * One element's deviation from the scan (lengths in metres, shares 0–1, area in m²). `coverage` is over the faces a scan can
 * reach (`scannableArea`), those touching other elements left out; `faces` gives it face by face.
 */
export interface ElementDeviation {
  id: string; name: string; points: number;
  mean: number | null; median: number | null; p95: number | null; max: number | null;
  within: number | null; coverage: number | null; area: number | null;
  scannableArea?: number | null; faces?: FaceCoverage[];
  verdict: Verdict; notes: string[];
}

/** The words a face is shown by (each a phrase of its own, translated). */
const FACE_LABELS: Record<string, string> = {
  exterior: 'exterior side', interior: 'interior side', top: 'top face', bottom: 'bottom face', ends: 'end faces',
  '+x': '+X side', '-x': '−X side', '+y': '+Y side', '-y': '−Y side',
};

/** A face's label: its words, or its engine name when it has none. */
export const faceLabel = (name: string): string => FACE_LABELS[name] ?? name;

/**
 * An element's faces for the compact line: those a scan can reach, and the names of those other elements hide, each in the
 * engine's order (a wall's exterior, interior, top, bottom, ends).
 */
export function faceSummary(faces: readonly FaceCoverage[] | undefined): { open: FaceCoverage[]; hidden: string[] } {
  const all = faces ?? [];
  return {
    open: all.filter((f) => !f.hidden),
    hidden: all.filter((f) => f.hidden).map((f) => f.name),
  };
}

export interface DeviationDto { tolerance: number; radius: number; links: string[]; seconds: number; elements: ElementDeviation[] }

export interface ScanOptions { tolerance: number; defaultTolerance: number; minTolerance: number; maxTolerance: number; defaultRadius: number; maxRadius: number }

export interface DeviationPointsDto {
  id: string; tolerance: number; radius: number; origin: number[]; count: number; total: number;
  positions: string; distances: string; min: number | null; max: number | null; notes: string[];
}

/** One element's colour map, decoded: positions relative to `origin`, signed distances (outside +, inside −). */
export interface DeviationMap {
  id: string; name: string; tolerance: number; origin: [number, number, number];
  positions: Float32Array; distances: Float32Array; count: number; total: number; min: number | null; max: number | null; notes: string[];
}

/** The engine answers at most this many elements at once. */
export const BATCH = 500;

interface ScanState {
  /** Every element checked in this session, by id: its last figures. */
  results: Record<string, ElementDeviation>;
  /** The elements of the last check, in its order: the dialog's rows. */
  order: string[];
  /** The tolerance and radius the last check used (m), and how long it took (s). */
  tolerance: number | null; radius: number | null; seconds: number | null;
  running: boolean;
  /** The colour map shown in 3D, or the element whose map is being fetched. */
  map: DeviationMap | null;
  loading: string | null;
}

export const useScan = create<ScanState>(() => ({ results: {}, order: [], tolerance: null, radius: null, seconds: null, running: false, map: null, loading: null }));

/** Splits a list into pieces of at most `size` (the engine's limit per ask). */
export function batches<T>(items: readonly T[], size = BATCH): T[][] {
  const out: T[][] = [];
  for (let i = 0; i < items.length; i += size) out.push(items.slice(i, i + size));
  return out;
}

/** A base64 string of little-endian float32 values, as the engine sends them. */
export function decodeFloat32(b64: string): Float32Array {
  const bin = atob(b64.replace(/\s+/g, ''));
  const bytes = new Uint8Array(bin.length);
  for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
  const n = Math.floor(bytes.length / 4);
  const view = new DataView(bytes.buffer, 0, n * 4);
  const out = new Float32Array(n);
  for (let i = 0; i < n; i++) out[i] = view.getFloat32(i * 4, true);
  return out;
}

/** The colours of the map (sRGB 0–255): blue inside, green within the tolerance, orange to red outside. */
export const SCAN_COLOURS = {
  within: [46, 158, 91] as const,
  outNear: [240, 160, 48] as const,
  outFar: [192, 40, 40] as const,
  inNear: [100, 170, 230] as const,
  inFar: [30, 70, 160] as const,
};

const mix = (a: readonly number[], b: readonly number[], t: number): [number, number, number] =>
  [Math.round(a[0]! + (b[0]! - a[0]!) * t), Math.round(a[1]! + (b[1]! - a[1]!) * t), Math.round(a[2]! + (b[2]! - a[2]!) * t)];

/**
 * A signed distance's colour on the diverging scale: within the tolerance green; beyond it, outside the element (+) from orange
 * to red and inside (−) from light to dark blue, clamped at three tolerances.
 */
export function deviationColour(d: number, tolerance: number): [number, number, number] {
  const tol = tolerance > 0 ? tolerance : 0.02;
  const a = Math.abs(d);
  if (!Number.isFinite(d) || a <= tol) return [...SCAN_COLOURS.within] as [number, number, number];
  const t = Math.min(1, (a - tol) / (2 * tol));
  return d > 0 ? mix(SCAN_COLOURS.outNear, SCAN_COLOURS.outFar, t) : mix(SCAN_COLOURS.inNear, SCAN_COLOURS.inFar, t);
}

/** The legend's rows, from three tolerances outside to three inside (mm). */
export function legendRows(tolerance: number): { label: string; colour: [number, number, number] }[] {
  const mm = (k: number) => formatMm(k * tolerance);
  return [
    { label: `≥ +${mm(3)}`, colour: deviationColour(3 * tolerance, tolerance) },
    { label: `+${mm(2)}`, colour: deviationColour(2 * tolerance, tolerance) },
    { label: `+${mm(1)} … +${mm(3)}`, colour: deviationColour(1.0001 * tolerance, tolerance) },
    { label: `± ${mm(1)}`, colour: deviationColour(0, tolerance) },
    { label: `−${mm(1)} … −${mm(3)}`, colour: deviationColour(-1.0001 * tolerance, tolerance) },
    { label: `−${mm(2)}`, colour: deviationColour(-2 * tolerance, tolerance) },
    { label: `≤ −${mm(3)}`, colour: deviationColour(-3 * tolerance, tolerance) },
  ];
}

/** A length in metres as millimetres (one decimal under 10 mm), with its unit; a dash for none. */
export function formatMm(m: number | null | undefined): string {
  if (m == null || !Number.isFinite(m)) return '–';
  const v = m * 1000;
  return `${Math.abs(v) < 10 ? v.toFixed(1) : Math.round(v).toString()} mm`;
}

/** A share 0–1 as a whole percentage; a dash for none. */
export function formatShare(s: number | null | undefined): string {
  return s == null || !Number.isFinite(s) ? '–' : `${Math.round(s * 100)} %`;
}

/** How a verdict is shown: its words, its class (the colour), its mark. */
export function verdictDisplay(v: Verdict): { label: string; className: string; mark: string } {
  if (v === 'ok') return { label: 'Within tolerance', className: 'scan-verdict-ok', mark: '✓' };
  if (v === 'check') return { label: 'Check against scan', className: 'scan-verdict-check', mark: '!' };
  return { label: 'No scan points', className: 'scan-verdict-none', mark: '–' };
}

/** Whether the project has a point cloud linked. */
export function hasCloud(): boolean {
  for (const n of useSession.getState().nodes.values()) if (isCloudLink(n)) return true;
  return false;
}

/** The elements selected (whole elements, not their parts). */
export function selectedElements(): string[] {
  return useUi.getState().selected.filter((id) => !id.includes('#'));
}

type Ask = (name: string, args: Record<string, unknown>) => Promise<DeviationDto | null>;

/** The deviation of every element given, asked in batches of at most 500: their rows together, the last batch's settings. */
export async function deviationOf(ids: readonly string[], ask: Ask = (n, a) => query<DeviationDto>(n, a)): Promise<DeviationDto | null> {
  let last: DeviationDto | null = null;
  const elements: ElementDeviation[] = [];
  let seconds = 0;
  for (const part of batches(ids)) {
    const r = await ask('scan.deviation', { ids: part });
    if (!r) return null;
    last = r;
    seconds += r.seconds ?? 0;
    elements.push(...r.elements);
  }
  return last ? { ...last, seconds, elements } : null;
}

/** Measures the elements against the scan, keeps their figures and makes them the dialog's rows (`asRows`). */
export async function checkElements(ids: readonly string[], asRows = true): Promise<DeviationDto | null> {
  if (ids.length === 0) return null;
  useScan.setState({ running: true });
  try {
    const r = await deviationOf(ids);
    if (!r) { notify('The scan could not be measured.'); return null; }
    useScan.setState((s) => {
      const results = { ...s.results };
      for (const e of r.elements) results[e.id] = e;
      return { results, ...(asRows ? { order: r.elements.map((e) => e.id) } : {}), tolerance: r.tolerance, radius: r.radius, seconds: r.seconds };
    });
    refreshPropertySections();
    // A map shown of an element measured again is fetched again (the tolerance may have changed).
    const shown = useScan.getState().map;
    if (shown && ids.includes(shown.id)) void showMap(shown.id);
    return r;
  } finally {
    useScan.setState({ running: false });
  }
}

/** Check against scan, from the ribbon: the selection measured, the dialog opened. */
export async function checkSelection(): Promise<void> {
  const ids = selectedElements();
  if (ids.length === 0) { notify('Select the elements to check first.'); return; }
  if (!hasCloud()) { notify('Link a point cloud first (File → Link point cloud…).'); return; }
  useUi.setState({ dialog: 'scanDeviation' });
  await checkElements(ids);
}

/** The project's tolerance and its bounds. */
export const scanOptions = () => query<ScanOptions>('scan.options', {});

/** The project's tolerance set (m; null: the default), one undo step; the last check run again with it. */
export async function setTolerance(tolerance: number | null): Promise<void> {
  const r = await execute('scan.setOptions', { tolerance });
  if (r == null) return;
  const rows = useScan.getState().order;
  if (rows.length) await checkElements(rows);
}

/** One element's colour map fetched and shown in 3D. */
export async function showMap(id: string): Promise<void> {
  useScan.setState({ loading: id });
  try {
    const r = await query<DeviationPointsDto>('scan.deviationPoints', { id });
    if (!r) { notify('The scan could not be measured.'); return; }
    if (!r.count) { notify(r.notes[0] ?? 'No scanned point lies near the element.'); return; }
    const name = useScan.getState().results[id]?.name ?? useSession.getState().nodes.get(id)?.name ?? id;
    const o = r.origin;
    useScan.setState({
      map: {
        id, name, tolerance: r.tolerance, origin: [o[0] ?? 0, o[1] ?? 0, o[2] ?? 0],
        positions: decodeFloat32(r.positions), distances: decodeFloat32(r.distances), count: r.count, total: r.total, min: r.min, max: r.max, notes: r.notes,
      },
    });
  } finally {
    useScan.setState({ loading: null });
  }
}

export const stopMap = () => useScan.setState({ map: null });
