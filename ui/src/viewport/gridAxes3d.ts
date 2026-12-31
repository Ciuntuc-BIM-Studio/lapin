/**
 * How the grid's axes stand in the 3D view (forum topic 663, decision 5262). By default they lie on the lowest storey, as they
 * always did; **Grid at the working storey** puts them (lines and bubbles) on the level of the storey being worked on, so a
 * first-floor plan's axes are seen at the first floor. A bubble is the axis's letter or number in a circle that always faces the
 * camera (a sprite, never a circle in perspective); **Sphere** shades it as a ball, the flat circle stays the default. Kept
 * per computer; the grids in the project and its plans are not touched.
 */

import { create } from 'zustand';

export type BubbleStyle = 'flat' | 'sphere';
export interface GridAxes3d { atStorey: boolean; bubble: BubbleStyle }

const KEY = 'lapin.gridAxes3d';

/** What was kept, anything unreadable left at its default (the lowest storey, the flat circle). */
export function readGridAxes3d(stored: unknown): GridAxes3d {
  const o = stored as Partial<GridAxes3d> | null;
  const obj = !!o && typeof o === 'object';
  return { atStorey: !!(obj && o.atStorey === true), bubble: obj && o.bubble === 'sphere' ? 'sphere' : 'flat' };
}

export const useGridAxes3d = create<GridAxes3d>(() => {
  try { return readGridAxes3d(JSON.parse(localStorage.getItem(KEY) ?? 'null')); } catch { return readGridAxes3d(null); }
});

export function setGridAxes3d(patch: Partial<GridAxes3d>): void {
  useGridAxes3d.setState(patch);
  try { localStorage.setItem(KEY, JSON.stringify(useGridAxes3d.getState())); } catch { /* kept for this session */ }
}

/** The height the axes lie at: the working storey's level when asked (and there is one), else the lowest storey's. */
export const axesLevel = (atStorey: boolean, lowest: number, working: number | null): number => (atStorey && working != null ? working : lowest);

/** The bubble's picture: the tag in a circle, flat, or on a ball shaded from a light at the upper left. */
export function drawBubble(c: CanvasRenderingContext2D, tag: string, style: BubbleStyle, colour = '#8a5a44'): void {
  c.clearRect(0, 0, 64, 64);
  if (style === 'sphere') {
    const g = c.createRadialGradient(24, 22, 4, 32, 32, 30);
    g.addColorStop(0, '#ffffff'); g.addColorStop(0.55, '#ead8cf'); g.addColorStop(1, colour);
    c.fillStyle = g; c.beginPath(); c.arc(32, 32, 29, 0, Math.PI * 2); c.fill();
    c.fillStyle = '#3a2418';
  } else {
    c.strokeStyle = colour; c.lineWidth = 4; c.beginPath(); c.arc(32, 32, 28, 0, Math.PI * 2); c.stroke();
    c.fillStyle = colour;
  }
  c.font = 'bold 30px sans-serif'; c.textAlign = 'center'; c.textBaseline = 'middle'; c.fillText(tag, 32, 34);
}
