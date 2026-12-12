/**
 * Two-point perspective (forum topic 488, decision 3132): a perspective whose verticals stay vertical, as an architect's
 * camera with a shift lens takes a building. The camera looks level (its direction's azimuth, no pitch) from where it
 * stands, and its lens is shifted up or down so the orbit's target stays where it was on the screen. The orbit, the
 * target and the camera's place are the ordinary perspective's: only the picture is taken level and shifted. Orthographic
 * views have no vanishing points and are left as they are. A saved 3D view keeps it (`camera.twoPoint`), so the engine's
 * drawing of it on a sheet is the same picture (View3dDrawings.cs).
 */

import * as THREE from 'three';

/** The steepest pitch the lens shifts for (60°): looking steeper, the target leaves the middle rather than the picture stretch without end. */
export const TWO_POINT_MAX_PITCH = Math.PI / 3;

/**
 * The lens shift (in normalised device units, the screen's half-height 1) that brings a target seen `pitch` above (positive)
 * or below the level back to the middle; `scale` is the projection's vertical scale, 1/tan(fov/2) (times the camera's zoom).
 */
export function twoPointShift(pitch: number, scale: number): number {
  const p = Math.max(-TWO_POINT_MAX_PITCH, Math.min(TWO_POINT_MAX_PITCH, pitch));
  return Math.tan(p) * scale;
}

/**
 * The perspective camera made two-point toward `target`: turned level, its projection shifted. Called after anything that
 * aims the camera or rebuilds its projection (the orbit, a resize, the walk's field of view), before it draws or picks.
 * A camera right above or below its target (no level direction) is left as it is.
 */
export function applyTwoPoint(cam: THREE.PerspectiveCamera, target: THREE.Vector3): void {
  const dx = target.x - cam.position.x, dy = target.y - cam.position.y, dz = target.z - cam.position.z;
  const h = Math.hypot(dx, dy);
  if (!(h > 1e-9)) return;
  const pitch = Math.atan2(dz, h);
  // Level: the camera's up is +Z, so looking at a point at its own height keeps the picture's verticals vertical.
  cam.lookAt(cam.position.x + dx, cam.position.y + dy, cam.position.z);
  cam.updateMatrixWorld();
  cam.updateProjectionMatrix();
  // The lens shift: row 1, column 2 of the projection (three's elements[9]) moves the picture up by the shift, so the target,
  // seen at tan(pitch)/tan(fov/2) from the middle of a level picture, comes back to the middle.
  cam.projectionMatrix.elements[9] += twoPointShift(pitch, cam.projectionMatrix.elements[5]);
  cam.projectionMatrixInverse.copy(cam.projectionMatrix).invert();
}

/** The perspective camera back to an ordinary one toward `target` (two-point turned off). */
export function clearTwoPoint(cam: THREE.PerspectiveCamera, target: THREE.Vector3): void {
  cam.lookAt(target);
  cam.updateMatrixWorld();
  cam.updateProjectionMatrix();
}
