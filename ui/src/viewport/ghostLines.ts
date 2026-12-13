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

/**
 * The colour a body-less element's lines are drawn in (its linework, a ghost): lit (selected, under the cursor) the highlight's,
 * else their own; a reference ghost (a part's driving body, decision 3180: `ghostReference`) keeps its own either way, so it reads
 * as the blue reference from the first frame the part is selected. Null: not drawn (an opening's or a platform's outline at rest).
 */
export function litLineColour(own: string, lit: boolean, highlight: string, reference = false): string | null {
  if (reference && own) return own;
  return lit ? highlight : own || null;
}
