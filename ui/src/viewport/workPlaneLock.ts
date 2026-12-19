/**
 * Vertical work-plane axis lock via Left/Right arrows (forum topic 362):
 * cycles or toggles the active vertical work-plane lock between free, X-plane (YZ normal),
 * and Y-plane (XZ normal) so 3D modelling can snap vertically without rotating the camera.
 */

export type WorkPlaneAxisLock = 'free' | 'x' | 'y';

export function nextWorkPlaneLock(current: WorkPlaneAxisLock, key: 'ArrowLeft' | 'ArrowRight'): WorkPlaneAxisLock {
  if (key === 'ArrowRight') {
    return current === 'free' ? 'x' : current === 'x' ? 'y' : 'free';
  }
  return current === 'free' ? 'y' : current === 'y' ? 'x' : 'free';
}

export function workPlaneNormalForLock(lock: WorkPlaneAxisLock): [number, number, number] | null {
  if (lock === 'x') return [1, 0, 0];
  if (lock === 'y') return [0, 1, 0];
  return null;
}
