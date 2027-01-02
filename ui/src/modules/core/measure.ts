/**
 * Measure (ME, the second quick tool; a tester's report, 03.11.2026: the button was there and did nothing): click points in a
 * plan, a section, an elevation or the 3D view, Enter to finish. Two modes (G2 of docs/plan-gaussian-splats.md): **Distance**,
 * a chain of legs, its running total shown while it is drawn and each leg, the total (and, from three points on, the plan area)
 * said at the end; **Area**, a closed outline, its area and perimeter in the plane that best fits its points (a facade's
 * patch on a scan, a roof's slope), said live and at the end. In the 3D view its points stay where they were snapped (a
 * point cloud's points, a splat's centre). It draws nothing that stays.
 *
 * Forum topic 360 (decision 1084): in a plan as in 3D each placed leg's length is written at its middle and the running total
 * beside the cursor; the chain's start is a snap, and a click back on it closes the chain, which then says its area too.
 *
 * Forum topic 360, post 3 (decision 1166): the angle at every corner where two legs meet stays written while the chain is
 * drawn, not only the last one; a closed loop stays drawn (its legs, its angles, its area and perimeter at its centre) until
 * the next click or Esc, so it can be read in the view rather than in the status line.
 *
 * In-app report #261 (decision 2191): each point picked is written on the command line with its coordinates, as BricsCAD's ID,
 * click after click: X and Y in a plan, X, Y and Z in the 3D view and in a section or an elevation, in the project's length unit
 * and in the system the status line's coordinates use (Preferences → Coordinates: the internal origin, the project base point,
 * the survey point's eastings and northings, or the UCS), which the line names; Z is from ±0.00.
 */

import { createElement, Fragment } from 'react';
import { create } from 'zustand';
import { Ruler } from 'lucide-react';
import type { Gesture, ToolDef, Vec2 } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { formatLength, lengthText, plainAreaText, unit, unitLabel } from '../../engine/unitsStore';
import { useToolTick } from '../../platform/modules';
import { basePoint, surveyPoint, toFrame, toMap, ucsOf, useLocation, type LocationDto } from '../../app/location';
import { usePrefs, type CoordSystem } from '../../app/prefs';
import { cadLog } from '../../viewport/cad/session';
import { t } from '../../i18n';
import { useSession } from '../../engine/session';
import { num, storeys } from '../../engine/model';
import { datumNow } from '../../viewport/elevationReadout';
import { pointReadout, shownReadout, type Readout } from './pointReadout';

type V3 = { x: number; y: number; z: number };

/** The legs' lengths, their total, and the area the points enclose (from three on; m²). */
export function measured(points: Vec2[]): { legs: number[]; total: number; area: number | null } {
  const legs = points.slice(1).map((p, i) => Math.hypot(p.x - points[i].x, p.y - points[i].y));
  let a = 0;
  for (let i = 0; i < points.length; i++) {
    const p = points[i], q = points[(i + 1) % points.length];
    a += p.x * q.y - q.x * p.y;
  }
  return { legs, total: legs.reduce((s, l) => s + l, 0), area: points.length >= 3 ? Math.abs(a) / 2 : null };
}

/**
 * The same in space, for points clicked in the 3D view with their heights: each leg's true length (a ridge to an eave is
 * longer than its plan), the total, and the plan area they enclose.
 */
export function measured3d(points: Vec2[], heights: number[]): { legs: number[]; total: number; area: number | null; rise: number } {
  const flat = measured(points);
  const legs = points.slice(1).map((p, i) => Math.hypot(p.x - points[i].x, p.y - points[i].y, (heights[i + 1] ?? 0) - (heights[i] ?? 0)));
  return { legs, total: legs.reduce((s, l) => s + l, 0), area: flat.area, rise: (heights[heights.length - 1] ?? 0) - (heights[0] ?? 0) };
}

/**
 * A closed outline in space: its area in the plane that best fits it (Newell's normal: exact for a flat outline, the area
 * seen square to that plane for one that is not quite), its perimeter (the closing leg counted), and that plane's tilt
 * from level (0° a floor, 90° a wall).
 */
export function outlineArea(points: readonly V3[]): { area: number; perimeter: number; tilt: number } {
  let nx = 0, ny = 0, nz = 0, perimeter = 0;
  for (let i = 0; i < points.length; i++) {
    const p = points[i], q = points[(i + 1) % points.length];
    nx += (p.y - q.y) * (p.z + q.z);
    ny += (p.z - q.z) * (p.x + q.x);
    nz += (p.x - q.x) * (p.y + q.y);
    if (points.length > 1) perimeter += Math.hypot(q.x - p.x, q.y - p.y, q.z - p.z);
  }
  const n = Math.hypot(nx, ny, nz);
  const tilt = n > 0 ? (Math.acos(Math.min(1, Math.abs(nz) / n)) * 180) / Math.PI : 0;
  return { area: points.length >= 3 ? n / 2 : 0, perimeter: points.length === 2 ? perimeter / 2 : perimeter, tilt };
}

/** Whether a chain came back to its first point (a loop closed), from three legs on. */
export function closedChain(points: readonly { x: number; y: number; z?: number }[], tol = 1e-6): boolean {
  if (points.length < 4) return false;
  const a = points[0], b = points[points.length - 1];
  return Math.hypot(b.x - a.x, b.y - a.y, (b.z ?? 0) - (a.z ?? 0)) <= tol;
}

/** Each leg's length and its middle, for the labels a view writes along a measured chain. */
export function legLabels(points: readonly V3[]): { at: V3; length: number }[] {
  return points.slice(1).map((q, i) => {
    const p = points[i];
    return { at: { x: (p.x + q.x) / 2, y: (p.y + q.y) / 2, z: (p.z + q.z) / 2 }, length: Math.hypot(q.x - p.x, q.y - p.y, q.z - p.z) };
  });
}

/**
 * The angle between the two legs at each corner where they meet (degrees), and the corner. An open chain's corners are its inner
 * points, each angle the one the two legs make there (0°–180°); a closed one (its last point its first again) has every point
 * a corner, and a loop on a level (all at one height) says its inside angles, a re-entrant corner's over 180°.
 */
export function cornerAngles(points: readonly V3[]): { index: number; at: V3; degrees: number }[] {
  const closed = closedChain(points);
  const ps = closed ? points.slice(0, -1) : points;
  const n = ps.length;
  if (n < 3) return [];
  const flat = closed && ps.every((p) => Math.abs(p.z - ps[0].z) < 1e-6);
  // The loop's turn on a level: counter-clockwise when its signed area is positive.
  let signed = 0;
  if (flat) for (let i = 0; i < n; i++) { const p = ps[i], q = ps[(i + 1) % n]; signed += p.x * q.y - q.x * p.y; }
  const out: { index: number; at: V3; degrees: number }[] = [];
  for (let i = closed ? 0 : 1; i < (closed ? n : n - 1); i++) {
    const v = ps[i], a = ps[(i - 1 + n) % n], b = ps[(i + 1) % n];
    const ux = a.x - v.x, uy = a.y - v.y, uz = a.z - v.z, wx = b.x - v.x, wy = b.y - v.y, wz = b.z - v.z;
    const lu = Math.hypot(ux, uy, uz), lw = Math.hypot(wx, wy, wz);
    if (lu < 1e-9 || lw < 1e-9) continue;
    let deg = (Math.acos(Math.max(-1, Math.min(1, (ux * wx + uy * wy + uz * wz) / (lu * lw)))) * 180) / Math.PI;
    if (flat && Math.abs(signed) > 1e-12) {
      // The turn at the corner, along the loop: a convex corner turns the loop's way, a re-entrant one the other.
      const turn = (v.x - a.x) * (b.y - v.y) - (v.y - a.y) * (b.x - v.x);
      if (turn * signed < -1e-12) deg = 360 - deg;
    }
    out.push({ index: i, at: v, degrees: deg });
  }
  return out;
}

/** Where a closed loop's area is written: its centroid on a level (the mean of its points in space, or when it encloses nothing). */
export function loopCentre(points: readonly V3[]): V3 {
  const ps = closedChain(points) ? points.slice(0, -1) : points;
  const n = ps.length;
  const mean = { x: ps.reduce((s, p) => s + p.x, 0) / n, y: ps.reduce((s, p) => s + p.y, 0) / n, z: ps.reduce((s, p) => s + p.z, 0) / n };
  if (n < 3 || ps.some((p) => Math.abs(p.z - ps[0].z) > 1e-6)) return mean;
  let a = 0, cx = 0, cy = 0;
  for (let i = 0; i < n; i++) {
    const p = ps[i], q = ps[(i + 1) % n], k = p.x * q.y - q.x * p.y;
    a += k; cx += (p.x + q.x) * k; cy += (p.y + q.y) * k;
  }
  return Math.abs(a) < 1e-12 ? mean : { x: cx / (3 * a), y: cy / (3 * a), z: ps[0].z };
}

/** An angle as Measure writes it: one decimal, a degree sign. */
export const angleText = (deg: number): string => `${deg.toFixed(1)}°`;

/**
 * A closed loop measured, held in the view it was drawn in (decision 1166) until the next click or Esc: its points (the first
 * again last) in that view's coordinates, `where` the kind of view (a plan, a section or elevation, the 3D view).
 */
export interface HeldMeasure { points: V3[]; where: 'plan' | 'drawing' | '3d'; /** Point mode (forum topic 664): the point's coordinates, written beside it until the next click. */ readout?: Readout }
export const useMeasureHeld = create<{ held: HeldMeasure | null }>(() => ({ held: null }));
export function holdMeasure(held: HeldMeasure | null): void { useMeasureHeld.setState({ held }); }
/**
 * The loop held let go (a click or Esc in the view): true when there was one, so the click or the key is spent on it.
 * A point's readout (Point mode) is let go by a click too, but the click goes on to read the next point (`forClick`).
 */
export function dismissHeldMeasure(forClick = false): boolean {
  const held = useMeasureHeld.getState().held;
  if (!held) return false;
  useMeasureHeld.setState({ held: null });
  return !(forClick && held.readout);
}
// Another tool, or none: the loop goes with Measure.
useUi.subscribe((s, p) => { if (s.tool !== p.tool && useMeasureHeld.getState().held) holdMeasure(null); });

export type MeasureMode = 'distance' | 'area' | 'point';
const useMeasureMode = create<{ mode: MeasureMode }>(() => ({ mode: 'distance' }));
export const measureMode = (): MeasureMode => useMeasureMode.getState().mode;
export function setMeasureMode(mode: MeasureMode): void {
  useMeasureMode.setState({ mode });
  holdMeasure(null);
  // The views read the gesture as they draw: a gesture half made starts over (`mode`).
  useToolTick.setState((s) => ({ n: s.n + 1 }));
}

/** Point coordinates: show only Z (forum topic 664); remembered on this computer. */
const Z_ONLY_KEY = 'lapin.measure.zOnly';
const useZOnly = create<{ zOnly: boolean }>(() => {
  let v = false;
  try { v = localStorage.getItem(Z_ONLY_KEY) === '1'; } catch { /* no storage here */ }
  return { zOnly: v };
});
export const pointZOnly = (): boolean => useZOnly.getState().zOnly;
export function setPointZOnly(zOnly: boolean): void {
  useZOnly.setState({ zOnly });
  try { localStorage.setItem(Z_ONLY_KEY, zOnly ? '1' : '0'); } catch { /* no storage here */ }
}
export const usePointZOnly = (): boolean => useZOnly((s) => s.zOnly);

/**
 * The point's coordinates under the cursor, worked out from the snap the view already has (no engine call): the readout
 * Point mode writes on a click, shown as the cursor moves (forum topic 664). Null outside Point mode.
 */
export function hoverReadout(p: V3 | null | undefined): Readout | null {
  if (!p || measureMode() !== 'point') return null;
  const state = useSession.getState();
  const stories = storeys(state).map((s) => ({ name: s.name, elevation: num(s, 'elevation') }));
  return pointReadout(p, useLocation.getState().loc, coordSystemOf(useLocation.getState().loc, usePrefs.getState().coords), datumNow(), stories);
}

function ModeOption() {
  const mode = useMeasureMode((s) => s.mode);
  const zOnly = usePointZOnly();
  const select = createElement('select', {
    className: `cad-layer${mode === 'area' ? ' on' : ''}`, value: mode, 'data-testid': 'measure-mode',
    title: 'A chain of distances with their running total, a closed outline (its area and perimeter in the plane that best fits it), or one point: its X, Y and Z',
    onChange: (e: { target: { value: string } }) => setMeasureMode(e.target.value as MeasureMode),
  }, createElement('option', { value: 'distance' }, 'Distance'), createElement('option', { value: 'area' }, 'Area'), createElement('option', { value: 'point' }, 'Point coordinates'));
  if (mode !== 'point') return select;
  return createElement(Fragment, null, select, createElement('label', { className: 'cad-layer', title: 'Show only the height (Z) beside the point' },
    createElement('input', { type: 'checkbox', checked: zOnly, 'data-testid': 'measure-z-only', onChange: (e: { target: { checked: boolean } }) => setPointZOnly(e.target.checked) }), 'Z only'));
}

const DISTANCE: Gesture = { kind: 'polyline', closes: true };
const AREA: Gesture = { kind: 'polygon' };
const POINT: Gesture = { kind: 'point' };

/** What the chip says while the points are picked: the running total, or the outline's area and perimeter. */
export function measureInfo(points: readonly V3[], mode: MeasureMode): string | null {
  if (points.length < 2) return null;
  if (mode === 'area') {
    const o = outlineArea(points);
    return points.length >= 3 ? `Area ${plainAreaText(o.area)} · perimeter ${lengthText(o.perimeter)}` : null;
  }
  let total = 0;
  for (let i = 1; i < points.length; i++) total += Math.hypot(points[i].x - points[i - 1].x, points[i].y - points[i - 1].y, points[i].z - points[i - 1].z);
  // Back on the first point: the loop's area (in the plane that best fits it) said with the total.
  return closedChain(points) ? `Total ${lengthText(total)} · closed, area ${plainAreaText(outlineArea(points.slice(0, -1)).area)}` : `Total ${lengthText(total)}`;
}

type P = { x: number; y: number; z?: number };

/** The coordinate system a point is written in: the one chosen, or the internal origin when the project has no survey point or UCS. */
export function coordSystemOf(loc: LocationDto, chosen: CoordSystem): CoordSystem {
  if (chosen === 'survey' && !surveyPoint(loc)) return 'internal';
  if (chosen === 'ucs' && !ucsOf(loc)) return 'internal';
  return chosen;
}

/** The status line's names of the systems, which the line ends with (translated where it is written). */
const SYSTEM_NAMES: Record<CoordSystem, string> = { internal: 'Internal origin', project: 'Project base point', survey: 'Survey point (map)', ucs: 'UCS' };

/**
 * A point as Measure writes it on the command line (in-app report #261): its number in the chain, X and Y (eastings and northings
 * on the map) in `system`, Z from ±0.00 when the view knows it, the project's unit; `system` null for a drafting view's or a
 * sheet's own coordinates.
 */
export function pointLine(n: number, p: P, loc: LocationDto, system: CoordSystem | null, label = (s: string) => s): string {
  const u = unitLabel(unit());
  const z = p.z != null ? `  Z ${formatLength(p.z)}` : '';
  const head = `${label('Point')} ${n}: `;
  if (system === 'survey') {
    const m = toMap(loc, p);
    return `${head}E ${m.e.toFixed(3)}  N ${m.n.toFixed(3)} m${z ? `${z}${u ? ` ${u}` : ''}` : ''} · ${label(SYSTEM_NAMES.survey)}`;
  }
  const b = basePoint(loc);
  const ucs = ucsOf(loc);
  const q = system === 'project' ? { x: p.x - b.x, y: p.y - b.y } : system === 'ucs' && ucs ? toFrame(ucs, p) : p;
  return `${head}X ${formatLength(q.x)}  Y ${formatLength(q.y)}${z}${u ? ` ${u}` : ''}${system ? ` · ${label(SYSTEM_NAMES[system])}` : ''}`;
}

/** How many of `points` were already written: the part they share with what was (a click adds one, Backspace takes one off, a new start shares none). */
export function pointsSaid(said: readonly P[], points: readonly P[]): number {
  let k = 0;
  while (k < said.length && k < points.length && Math.hypot(said[k].x - points[k].x, said[k].y - points[k].y, (said[k].z ?? 0) - (points[k].z ?? 0)) < 1e-9 && (said[k].z == null) === (points[k].z == null)) k++;
  return k;
}

let said: P[] = [];
/** Writes each point placed since the last time on the command line, with its coordinates (in-app report #261). */
export function sayPoints(points: readonly P[], where: 'plan' | 'drawing' | '3d'): void {
  const k = pointsSaid(said, points);
  said = points.slice();
  if (k >= points.length) return;
  const loc = useLocation.getState().loc;
  // A drafting view's or a sheet's points are its own: no system to name.
  const system = where === 'drawing' && points[0]?.z == null ? null : coordSystemOf(loc, usePrefs.getState().coords);
  for (let i = k; i < points.length; i++) cadLog(pointLine(i + 1, points[i], loc, system, t));
}

/**
 * Point mode (forum topic 664, decision 5261): the point clicked, its coordinates written on the command line and beside it in the
 * 3D view (X, Y, Z from ±0.00, Z from its storey, the altitude when the project has one), the numbers copied for pasting.
 */
export function readPoint(p: Vec2 | undefined, z: number | undefined): void {
  if (!p) return;
  const loc = useLocation.getState().loc;
  const system = coordSystemOf(loc, usePrefs.getState().coords);
  if (z == null) {
    // A plan, a section or a drafting view: the point's own X and Y.
    cadLog(pointLine(1, p, loc, system, t));
    copyText(`${formatLength(p.x)}\t${formatLength(p.y)}`);
    return;
  }
  const state = useSession.getState();
  const stories = storeys(state).map((s) => ({ name: s.name, elevation: num(s, 'elevation') }));
  const ro = pointReadout({ x: p.x, y: p.y, z }, loc, system, datumNow(), stories);
  holdMeasure({ points: [{ x: p.x, y: p.y, z }], where: '3d', readout: ro });
  cadLog(pointLine(1, { x: p.x, y: p.y, z }, loc, system, t));
  copyText(shownReadout(ro, pointZOnly()).copy);
}

/** Text on the clipboard where the shell allows it; a refusal is not an error (the readout stays on screen). */
function copyText(text: string): void {
  try { void navigator.clipboard?.writeText(text).catch(() => undefined); } catch { /* no clipboard here */ }
}

export const measure: ToolDef = {
  id: 'measure', label: 'Measure', icon: Ruler, shortcut: 'ME',
  get gesture(): Gesture { const m = measureMode(); return m === 'area' ? AREA : m === 'point' ? POINT : DISTANCE; },
  mode: () => measureMode(),
  options: ModeOption,
  inSpace: true,
  legLabels: true,
  pointsPlaced: sayPoints,
  liveInfo: (points) => measureInfo(points, measureMode()),
  complete: ({ points, heights }) => {
    const inSpace = !!heights && heights.length === points.length;
    if (measureMode() === 'point') { readPoint(points[0], inSpace ? heights![0] : undefined); return; }
    if (measureMode() === 'area') {
      if (points.length < 3) return;
      const o = outlineArea(points.map((p, i) => ({ x: p.x, y: p.y, z: inSpace ? heights![i] : 0 })));
      const parts = [`Area ${plainAreaText(o.area)}`, `perimeter ${lengthText(o.perimeter)}`];
      if (inSpace && o.tilt > 0.5) parts.push(`its plane ${o.tilt.toFixed(1)}° from level`);
      notify(parts.join(' · '));
      return;
    }
    if (points.length < 2) return;
    const loop = points.map((p, i) => ({ x: p.x, y: p.y, z: inSpace ? heights![i] : 0 }));
    const closed = closedChain(loop);
    // A loop closed stays drawn with its legs, angles and area until the next click or Esc (decision 1166).
    holdMeasure(closed ? { points: loop, where: inSpace ? '3d' : useUi.getState().view === 'drawing' ? 'drawing' : 'plan' } : null);
    // Clicked in the 3D view on points at different heights: the distance in space.
    if (inSpace && heights!.some((h) => Math.abs(h - heights![0]) > 1e-3)) {
      const m = measured3d(points, heights!);
      const parts = [`Length ${lengthText(m.total)}`];
      if (m.legs.length > 1) parts.push(`legs ${m.legs.map((l) => lengthText(l)).join(' + ')}`);
      else {
        const [a, b] = points;
        parts.push(`Δx ${lengthText(Math.abs(b.x - a.x))}`, `Δy ${lengthText(Math.abs(b.y - a.y))}`, `Δz ${lengthText(Math.abs(m.rise))}`);
      }
      if (closed) parts.push(`closed, area ${plainAreaText(outlineArea(points.slice(0, -1).map((p, i) => ({ x: p.x, y: p.y, z: heights![i] }))).area)}`);
      notify(parts.join(' · '));
      return;
    }
    const { legs, total, area } = measured(points);
    const parts = [`Length ${lengthText(total)}`];
    if (legs.length > 1) parts.push(`legs ${legs.map((l) => lengthText(l)).join(' + ')}`);
    else {
      const [a, b] = points;
      parts.push(`Δx ${lengthText(Math.abs(b.x - a.x))}`, `Δy ${lengthText(Math.abs(b.y - a.y))}`, `angle ${(Math.atan2(b.y - a.y, b.x - a.x) * 180 / Math.PI).toFixed(1)}°`);
    }
    if (area != null && area > 1e-9) parts.push(closed ? `closed, area ${plainAreaText(area)}` : `area ${plainAreaText(area)}`);
    notify(parts.join(' · '));
  },
};
