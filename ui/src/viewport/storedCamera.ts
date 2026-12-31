/**
 * A 3D view's camera as the project keeps it (view.setCamera; forum topic 660, decision 5040): a saved view's whole camera,
 * {3D}'s lens alone. Pure helpers shared by the 3D view (which applies only what changed) and the Camera section of Properties.
 */

import type { CameraPose } from './camera';

/** A view's camera as the project keeps it: a saved view's whole, {3D}'s lens alone. */
export interface StoredCamera { azimuth?: number; pitch?: number; distance?: number; target?: number[]; fov?: number; ortho?: boolean; twoPoint?: boolean; aspect?: number }

export const DEFAULT_FOV = 45;

/** The camera's pose, when it keeps one (a saved 3D view's; {3D} keeps none). */
export function poseOfStored(c: StoredCamera | null | undefined): CameraPose | null {
  if (!c || typeof c.azimuth !== 'number' || typeof c.pitch !== 'number' || typeof c.distance !== 'number' || !Array.isArray(c.target) || c.target.length < 3) return null;
  return { azimuth: c.azimuth, pitch: c.pitch, distance: c.distance, target: { x: c.target[0], y: c.target[1], z: c.target[2] } };
}

/** Its projection: perspective, two-point perspective or orthographic. */
export type Projection = 'perspective' | 'twoPoint' | 'ortho';
export const projectionOf = (c: StoredCamera | null | undefined): Projection => (c?.ortho ? 'ortho' : c?.twoPoint ? 'twoPoint' : 'perspective');
/** The lens a projection sets. */
export const projectionLens = (p: Projection): { ortho: boolean; twoPoint: boolean } => ({ ortho: p === 'ortho', twoPoint: p === 'twoPoint' });

/** The keys of a camera that make its pose, and of its lens: the 3D view applies only what changed (a lens edit keeps the orbit). */
export const poseKey = (c: StoredCamera | null | undefined): string => JSON.stringify(poseOfStored(c));
export const lensKey = (c: StoredCamera | null | undefined): string => JSON.stringify([c?.fov ?? DEFAULT_FOV, Boolean(c?.ortho), Boolean(c?.twoPoint)]);

