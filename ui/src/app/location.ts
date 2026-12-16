/**
 * The project's location as the interface reads it (Manage → Location; engine Location.cs): the internal origin
 * (the plan's 0,0, which never moves), the project base point, the survey point with its map coordinates, the
 * angle to true north, whether views show them, and the user coordinate system (UCS) the plans draft in. Read
 * again from the engine whenever the model changes; the UCS is kept in the project, each change one undo step.
 */

import { create } from 'zustand';
import type { Vec2 } from '../platform/module';
import { execute, query, useSession } from '../engine/session';
import type { Frame } from './frame';
export * from './frame';

type P = Record<string, number>;
export interface LocationDto { base?: P; survey?: P; tie?: P; show?: boolean; crs?: string; ucs?: { x: number; y: number; angle: number } }

export const useLocation = create<{ loc: LocationDto }>(() => ({ loc: {} }));

let pending: ReturnType<typeof setTimeout> | null = null;
let lastNodes: unknown = null;
function refresh(): void {
  if (pending) clearTimeout(pending);
  pending = setTimeout(() => {
    pending = null;
    if (!useSession.getState().connected) return;
    void query<LocationDto>('project.location').then((r) => {
      // No answer keeps the last location (the UCS must not vanish on a failed read); an equal one changes nothing.
      if (!r || JSON.stringify(r) === JSON.stringify(useLocation.getState().loc)) return;
      useLocation.setState({ loc: r });
    }).catch(() => { /* no project yet */ });
  }, 30);
}
let watching = false;
/** Read the location again whenever the model changes (called once by the app; tests that mock the session never start it). */
export function watchLocation(): void {
  if (watching) return;
  watching = true;
  useSession.subscribe((s) => {
    if (s.nodes === lastNodes) return;
    lastNodes = s.nodes;
    refresh();
  });
  refresh();
}

/** The UCS, or null when the plans draft in their own axes. */
export const ucsOf = (loc: LocationDto): Frame | null => {
  const u = loc.ucs;
  if (!u) return null;
  return { origin: { x: u.x ?? 0, y: u.y ?? 0 }, angle: u.angle ?? 0 };
};

/** The base point in the plan, with its angle to true north (degrees). */
export const basePoint = (loc: LocationDto) => ({ x: loc.base?.x ?? 0, y: loc.base?.y ?? 0, elevation: loc.base?.elevation ?? 0, northAngle: loc.base?.northAngle ?? 0 });

/** The survey point, or null when the project is not tied to the map: the one set, or the tie the base point's latitude and longitude make in the project's system (the engine's `tie`). */
export const surveyPoint = (loc: LocationDto) => {
  const s = loc.survey ?? loc.tie;
  return s ? { x: s.x ?? 0, y: s.y ?? 0, easting: s.easting ?? 0, northing: s.northing ?? 0, elevation: s.elevation ?? 0 } : null;
};

/**
 * The points the Origin snap takes in a plan (GitHub #230): the internal origin, always (the plan's 0,0), and the project base
 * point and the survey point where they lie elsewhere, whether the views show them or not.
 */
export function projectPoints(loc: LocationDto): Vec2[] {
  const out: Vec2[] = [{ x: 0, y: 0 }];
  const b = basePoint(loc), s = surveyPoint(loc);
  for (const q of [{ x: b.x, y: b.y }, ...(s ? [{ x: s.x, y: s.y }] : [])])
    if (!out.some((o) => Math.hypot(o.x - q.x, o.y - q.y) < 1e-9)) out.push(q);
  return out;
}

/** What the Origin snap's marker calls the point it took: the internal origin first, then the base point, then the survey point. */
export function projectPointName(p: Vec2, loc: LocationDto): 'origin' | 'base point' | 'survey point' {
  const at = (q: { x: number; y: number }) => Math.hypot(q.x - p.x, q.y - p.y) < 1e-9;
  if (at({ x: 0, y: 0 })) return 'origin';
  const s = surveyPoint(loc);
  return s && at(s) && !at(basePoint(loc)) ? 'survey point' : 'base point';
}

/** A plan point in map coordinates, as the engine's GeoRef.ToMap: through the survey point, turned by the angle to true north. */
export function toMap(loc: LocationDto, p: Vec2): { e: number; n: number } {
  const s = surveyPoint(loc) ?? { x: 0, y: 0, easting: 0, northing: 0, elevation: 0 };
  const th = (basePoint(loc).northAngle * Math.PI) / 180;
  const c = Math.cos(th), sn = -Math.sin(th);
  const dx = p.x - s.x, dy = p.y - s.y;
  return { e: s.easting + c * dx - sn * dy, n: s.northing + sn * dx + c * dy };
}

/** The frame whose axes are the map's east and north, at the survey point (or the plan's origin). */
export function mapFrame(loc: LocationDto): Frame {
  const s = surveyPoint(loc);
  return { origin: { x: s?.x ?? 0, y: s?.y ?? 0 }, angle: basePoint(loc).northAngle };
}

/** Set the UCS (null: the plan's own axes): one undo step. */
export const setUcs = (f: Frame | null) => execute('project.location', { ucs: f ? { x: f.origin.x, y: f.origin.y, angle: f.angle } : null });

/** Show or hide the internal origin, the base point and the survey point in plans and in 3D: one undo step. */
export const setLocationShown = (show: boolean) => execute('project.location', { show });

// ─── A plan turned to true north (decision 447) ───
// Each plan's choice (project north up, as drawn; or true north up, the plan turned by the angle to true north), kept with
// the plan's view in the project since decision 2591 (`trueNorth`); on screen only: sheets and the PDF print project north up.
// Builds before kept it on the computer by the plan's key: read as the plan's fallback until it is changed, never written.
export const LEGACY_NORTH_KEY = 'lapin.trueNorth';
function readNorth(): Record<string, boolean> {
  try { const v = JSON.parse(localStorage.getItem(LEGACY_NORTH_KEY) ?? '{}'); return v && typeof v === 'object' ? v as Record<string, boolean> : {}; } catch { return {}; }
}
/** What this browser remembered per plan before decision 2591. */
export const useTrueNorth = create<{ on: Record<string, boolean> }>(() => ({ on: readNorth() }));

/** Whether a plan is shown true north up: its view's `trueNorth` when it says, else what this browser remembered for it before. */
export const viewTrueNorth = (viewValue: unknown, legacy: boolean | undefined): boolean =>
  typeof viewValue === 'boolean' ? viewValue : legacy === true;

/**
 * Turns a plan to true north or back, one undo step, kept with its view. A level's default plan (`plan:<storey>`) is saved
 * as its plan view with it, `underlay` (the reference level this browser chose for it) going along. The view's id.
 */
export async function setTrueNorth(viewId: string, on: boolean, underlay?: string | null): Promise<string | null> {
  const r = (await execute('view.setTrueNorth', { id: viewId, on, ...(underlay ? { underlay } : {}) })) as { id?: string } | null;
  return r?.id ?? null;
}

/** The screen turn (radians, anticlockwise) that puts true north up: the plan's north (−sin θ, cos θ) turned by −θ. */
export const trueNorthTurn = (northAngle: number) => (-northAngle * Math.PI) / 180;

/** Points turned by an angle about the origin. */
export const turn = (p: Vec2, a: number): Vec2 => (a ? { x: p.x * Math.cos(a) - p.y * Math.sin(a), y: p.x * Math.sin(a) + p.y * Math.cos(a) } : p);
