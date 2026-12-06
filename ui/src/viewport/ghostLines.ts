/** A ghost's lines in the 3D view: a cutter body's edges (decision 1233), which the engine marks `ghostLines` on its render item. */

import * as THREE from 'three';

/**
 * A ghost's lines (a cutter's edges, decision 1233): drawn through the faces that hide them (pin holes drilled into a carcass's
 * sides read only as dark dots in the Realistic display otherwise), after the bodies, in every display quality.
 */
const GHOST_LINES = new Map<string, THREE.LineBasicMaterial>();
export function ghostLineMaterial(color: string): THREE.LineBasicMaterial {
  let m = GHOST_LINES.get(color);
  if (!m) {
    m = new THREE.LineBasicMaterial({ color: new THREE.Color(color), depthTest: false, depthWrite: false, transparent: true, opacity: 0.95, toneMapped: false, fog: false });
    m.userData.shared = true;
    GHOST_LINES.set(color, m);
  }
  return m;
}
/** Drawn after everything else, so the bodies' faces never cover it. */
export const GHOST_RENDER_ORDER = 10;
