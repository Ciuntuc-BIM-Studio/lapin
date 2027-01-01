/**
 * The 3D camera as the key plan sees it: where it stands, where it looks
 * (its azimuth in plan, its pitch), how far its target is, and what can be
 * asked of it. The 3D view publishes the state on every move and lends the
 * api while it is mounted. Angles in radians; azimuth 0 looks along +X
 * (east), π/2 along +Y (north); pitch below 0 looks down.
 */

import { createContext, useContext } from 'react';
import { create, useStore, type StoreApi } from 'zustand';

export interface Vec3 { x: number; y: number; z: number }

export interface CameraPose { azimuth: number; pitch: number; distance: number; target: Vec3 }

export interface CameraState extends CameraPose {
  position: Vec3;
  /** Vertical field of view, radians. */
  fov: number;
  ortho: boolean;
  /** The orthogonal camera's zoom (1 in perspective): its view is 2·distance·tan(fov/2)/zoom high. */
  zoom: number;
  /** Width over height of the view. */
  aspect: number;
  /** Two-point perspective (decision 3132, twoPoint.ts): the picture taken level with a shifted lens, so verticals stay vertical. Perspective only. */
  twoPoint?: boolean;
}

export interface CameraApi {
  /** Part of the pose changed, the rest kept; animated unless told not to. */
  orbitTo(pose: Partial<CameraPose>, animate?: boolean): void;
  /** Look at a point from where the camera stands (the target moves there, the distance follows). */
  lookAt(p: Vec3): void;
  /** Stand at a place in plan, keeping the look (camera and target move together). */
  moveTo(p: { x: number; y: number }): void;
  /** The camera's height (its target's follows). */
  setHeight(z: number): void;
  /** Frame everything. */
  fit(animate?: boolean): void;
  /** Frame a box (the selection's), its middle the target. */
  fitBox?(box: { min: Vec3; max: Vec3 }, animate?: boolean): void;
  setOrtho(on: boolean): void;
  /** The perspective's vertical field of view, degrees (5–120; decision 5040): the view's own, which a walk's wider look gives back. */
  setFov?(deg: number): void;
  /** Two-point perspective on or off (decision 3132); it shows in perspective, an orthographic view keeps the choice for when it is one again. */
  setTwoPoint?(on: boolean): void;
  /** The view as drawn now, a PNG data URL at most `maxWidth` wide (a remark's snapshot); null when it cannot be read. */
  snapshot(maxWidth?: number): string | null;
  /** The view drawn now, on its canvas, to be copied at once (the 4D simulation's video frames); null while there is none. */
  canvas?(): HTMLCanvasElement | null;
  /** The box round the elements given as they are drawn now (what a move's handles stand on); null when none is shown. */
  boxOf?(ids: string[]): { min: Vec3; max: Vec3 } | null;
  /** Where a model point is on the screen (client px), as drawn now; null behind the camera (the guide's scenes aim by it). */
  screenOf?(p: Vec3): { x: number; y: number } | null;
  /**
   * What a click at a point of the screen (client px) would meet, as the view picks (what is shown, cut and hidden taken
   * into account): the element, the point hit and the triangle's normal, or null over empty space; and the click's ray
   * (the selection filter's faces, edges and boundaries, decision 3222).
   */
  /** `skipAnnotations`: what lies under a line drawn on a face (a solid's face, picked by the selection filter through its lines). */
  probe?(x: number, y: number, o?: { skipAnnotations?: boolean }): { hit: { nodeId: string; point: number[]; normal?: number[] } | null; ray: { origin: number[]; dir: number[] } };
}

type CameraStoreState = CameraState & { api: CameraApi | null };

const initialCamera = (): CameraStoreState => ({
  azimuth: Math.PI / 4, pitch: -0.5, distance: 30, target: { x: 0, y: 0, z: 0 }, position: { x: -20, y: -20, z: 15 }, fov: (45 * Math.PI) / 180, ortho: false, zoom: 1, aspect: 16 / 9, twoPoint: false, api: null,
});

/**
 * The camera of the active 3D view: the commands, shortcuts and tools everywhere read this one. With the workspace split
 * into two 3D views each view keeps a camera store of its own (`createCameraStore`, lent to its cube and buttons through
 * `PaneCameraContext`), and the active pane's is copied here (GitHub #390).
 */
export const useCamera = create<CameraStoreState>(initialCamera);

/** A 3D view's own camera store, the same shape as `useCamera`. */
export const createCameraStore = (): StoreApi<CameraStoreState> => create<CameraStoreState>(initialCamera);

/** The camera store of the 3D view this component is in (its cube, its key plan); outside one, the active view's. */
export const PaneCameraContext = createContext<StoreApi<CameraStoreState> | null>(null);

/** One value of the camera of the 3D view this component is in, live. */
export function usePaneCamera<T>(selector: (s: CameraStoreState) => T): T {
  const own = useContext(PaneCameraContext);
  return useStore(own ?? useCamera, selector);
}

/**
 * Drawn again on every camera move only while `on` (decision 3552): an overlay that places itself on screen from the camera
 * follows it while it shows something, and is left alone by an orbit while it shows nothing (its scans of the model not run
 * again on each frame).
 */
export function useCameraWhile(on: boolean): void {
  usePaneCamera((s) => (on ? s : null));
}

/** The camera as it is now, as a saved 3D view keeps it (view.setCamera). */
export function cameraNow(): Record<string, unknown> {
  const c = useCamera.getState();
  // Its field of view (degrees) and the window's proportion too: what a perspective placed on a sheet takes in (forum topic 91).
  return { azimuth: c.azimuth, pitch: c.pitch, distance: c.distance, target: [c.target.x, c.target.y, c.target.z], ortho: c.ortho, fov: (c.fov * 180) / Math.PI, aspect: c.aspect, ...(c.twoPoint && !c.ortho ? { twoPoint: true } : {}) };
}

/** The look direction of a pose (unit). */
export const lookOf = (p: { azimuth: number; pitch: number }): Vec3 => ({ x: Math.cos(p.azimuth) * Math.cos(p.pitch), y: Math.sin(p.azimuth) * Math.cos(p.pitch), z: Math.sin(p.pitch) });

/** Where the camera stands for a pose. */
export const positionOf = (p: CameraPose): Vec3 => {
  const d = lookOf(p);
  return { x: p.target.x - d.x * p.distance, y: p.target.y - d.y * p.distance, z: p.target.z - d.z * p.distance };
};

/** The pose that stands at a position looking at a target. */
export function poseOf(position: Vec3, target: Vec3): CameraPose {
  const dx = target.x - position.x, dy = target.y - position.y, dz = target.z - position.z;
  const h = Math.hypot(dx, dy);
  return { azimuth: h > 1e-9 ? Math.atan2(dy, dx) : 0, pitch: Math.atan2(dz, h), distance: Math.hypot(h, dz), target };
}

/** How far the top and bottom views stand from the pole: the camera's up is +Z, so looking exactly along it would turn the view over; 0.0001 rad is a verticals-3-m-high-drawn-0.3-mm tilt, invisible even in an orthogonal view (reports 197, 198: 0.01 showed them). */
export const POLE = 1e-4;

/** The standard views: from the compass points (elevations), the four isometrics and the plan. */
export const STANDARD = {
  /** Seen from the north: looking south. */
  N: { azimuth: -Math.PI / 2, pitch: 0 }, E: { azimuth: Math.PI, pitch: 0 }, S: { azimuth: Math.PI / 2, pitch: 0 }, W: { azimuth: 0, pitch: 0 },
  NE: { azimuth: (-3 * Math.PI) / 4, pitch: -Math.PI / 6 }, SE: { azimuth: (3 * Math.PI) / 4, pitch: -Math.PI / 6 }, SW: { azimuth: Math.PI / 4, pitch: -Math.PI / 6 }, NW: { azimuth: -Math.PI / 4, pitch: -Math.PI / 6 },
  plan: { azimuth: Math.PI / 2, pitch: -Math.PI / 2 + POLE },
} as const;

/** The camera's pose as a key (millimetre, milliradian), to tell whether it moved. */
export function poseKey(s: CameraPose = useCamera.getState()): string {
  return [s.azimuth, s.pitch, s.distance, s.target.x, s.target.y, s.target.z].map((v) => v.toFixed(3)).join(',');
}

/**
 * After an import (IFC, Fragments, BIM Open Schema, a mesh): the model framed once its elements are drawn, so the camera
 * does not start very close to a part of it; never when the user moved the camera while it came in (`before`: the pose
 * when it began). Framed once the new elements are on screen (two frames), and again a moment later for those drawn after
 * (a big diff arrives in parts), unless the camera was moved in between.
 */
export function fitAfterImport(before: string, later = 900): void {
  const raf = (f: () => void) => (typeof requestAnimationFrame === 'function' ? requestAnimationFrame(() => requestAnimationFrame(f)) : setTimeout(f, 32));
  raf(() => {
    const api = useCamera.getState().api;
    if (!api || poseKey() !== before) return;
    api.fit(false);
    const framed = poseKey();
    setTimeout(() => { if (poseKey() === framed) useCamera.getState().api?.fit(false); }, later);
  });
}
