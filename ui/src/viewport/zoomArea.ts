/**
 * Zoom to area in the 3D view (forum topic 391): a box drawn over the screen, the camera moves so what is under it fills the view.
 * The ZOOM command (ZW, the View menu's Zoom region) starts it in 3D as it starts the window in a plan. The camera maths is pure here:
 * a perspective camera is re-aimed through the box's centre and moved toward the point under it; an orthographic one is shifted across
 * the view and its frustum narrowed. Picking happens once, on the confirming click; while the box is drawn only a 2D overlay moves.
 */

import { create } from 'zustand';
import type { V3 } from './navigate3d';
import { ZOOM_NEAR } from './navigate3d';

/** The state of the tool: on while the box is awaited; `a` is the first corner (client-local px) once one is set; `b` the pointer's end. */
export interface ZoomAreaState { on: boolean; a: { x: number; y: number } | null; b: { x: number; y: number } | null }
export const useZoomArea = create<ZoomAreaState>(() => ({ on: false, a: null, b: null }));
export const startZoomArea = (): void => useZoomArea.setState({ on: true, a: null, b: null });
export const stopZoomArea = (): void => useZoomArea.setState({ on: false, a: null, b: null });

/** A drag shorter than this (px) is a click: the first or second corner, not a box. */
export const ZOOM_AREA_CLICK = 4;
/** A box narrower than this (px) either way is not a box. */
export const ZOOM_AREA_MIN = 6;

export interface AreaCamera {
  position: V3;
  target: V3;
  /** Vertical field of view, radians (an orthographic camera's frustum follows it, as the view builds it). */
  fov: number;
  aspect: number;
  ortho: boolean;
  /** An orthographic camera's zoom (1 for a perspective one). */
  zoom: number;
}

/** A box on the screen in normalised device coordinates (−1…1, y up). */
export interface NdcRect { x0: number; y0: number; x1: number; y1: number }

/** A box of client-local pixels in a viewport of w × h, as device coordinates; null when it is too small to be one. */
export function ndcRect(a: { x: number; y: number }, b: { x: number; y: number }, w: number, h: number): NdcRect | null {
  if (!(w > 0) || !(h > 0) || Math.abs(b.x - a.x) < ZOOM_AREA_MIN || Math.abs(b.y - a.y) < ZOOM_AREA_MIN) return null;
  const nx = (x: number) => (x / w) * 2 - 1, ny = (y: number) => -((y / h) * 2 - 1);
  return { x0: nx(Math.min(a.x, b.x)), x1: nx(Math.max(a.x, b.x)), y0: ny(Math.max(a.y, b.y)), y1: ny(Math.min(a.y, b.y)) };
}

const sub = (a: V3, b: V3): V3 => ({ x: a.x - b.x, y: a.y - b.y, z: a.z - b.z });
const add = (a: V3, b: V3): V3 => ({ x: a.x + b.x, y: a.y + b.y, z: a.z + b.z });
const mul = (a: V3, k: number): V3 => ({ x: a.x * k, y: a.y * k, z: a.z * k });
const dot = (a: V3, b: V3) => a.x * b.x + a.y * b.y + a.z * b.z;
const cross = (a: V3, b: V3): V3 => ({ x: a.y * b.z - a.z * b.y, y: a.z * b.x - a.x * b.z, z: a.x * b.y - a.y * b.x });
const len = (a: V3) => Math.hypot(a.x, a.y, a.z);
const unit = (a: V3): V3 => mul(a, 1 / (len(a) || 1));

/** The smallest orthographic distance the zoom goes down to (the frustum is distance × tan(fov/2) high). */
const ORTHO_NEAR = 0.05;

/**
 * Where the camera goes to see what is under `rect` filling the view. `hit` is the model point under the box's centre (the ray's
 * first hit); without one, the point where that ray crosses the plane through the target across the view. Returns the camera's new
 * position and target (the target the point looked at, so the next orbit turns about it). A box as big as the view changes nothing
 * but the aim; the view never zooms out, and a perspective camera stops at ZOOM_NEAR from the point.
 */
export function zoomToArea(cam: AreaCamera, rect: NdcRect, hit: V3 | null): { position: V3; target: V3 } {
  const f = unit(sub(cam.target, cam.position));
  let r = cross(f, { x: 0, y: 0, z: 1 });
  if (len(r) < 1e-9) r = { x: 1, y: 0, z: 0 };
  r = unit(r);
  const u = cross(r, f);
  const cx = (rect.x0 + rect.x1) / 2, cy = (rect.y0 + rect.y1) / 2;
  // How much of the view's width or height the box takes (its half-extent in device units, 1 = the whole view): the view shrinks to it.
  const k = Math.max(0.0005, Math.min(1, Math.max(Math.abs(rect.x1 - rect.x0) / 2, Math.abs(rect.y1 - rect.y0) / 2)));
  const tanH = Math.tan(cam.fov / 2);
  const distance = Math.max(len(sub(cam.target, cam.position)), 1e-6);

  if (cam.ortho) {
    const halfH = (distance * tanH) / (cam.zoom > 0 ? cam.zoom : 1), halfW = halfH * cam.aspect;
    const shift = add(mul(r, cx * halfW), mul(u, cy * halfH));
    const target = add(cam.target, shift);
    const next = Math.max(ORTHO_NEAR, distance * k);
    return { position: sub(target, mul(f, next)), target };
  }

  const dirc = unit(add(add(f, mul(r, cx * tanH * cam.aspect)), mul(u, cy * tanH)));
  const point = hit ?? add(cam.position, mul(dirc, distance / (dot(dirc, f) || 1)));
  const d = Math.max(len(sub(point, cam.position)), 1e-6);
  // The centre ray is the new look direction; the point stays on it, nearer by the box's share of the view.
  const dir = unit(sub(point, cam.position));
  const nearer = Math.min(d, Math.max(d * k, ZOOM_NEAR));
  return { position: sub(point, mul(dir, nearer)), target: point };
}
