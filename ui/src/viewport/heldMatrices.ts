/**
 * An element's matrices worked out again only when it moved (forum topic 391, decision 2272). three updates every object's
 * matrices before each frame: the scene composes its own and forces every child to multiply its world matrix again, so a tower
 * of 16,000 elements and 60,000 meshes and line sets spent about 8 ms of every frame on matrices that never change (an
 * element's parts are built where they stand; only Move3D carries an element, by its outer group's position). An element's
 * outer group now looks at its own place (position, rotation, scale) and its parent's world matrix: when neither changed, and
 * nothing asked for it (`matrixWorldNeedsUpdate`), its whole subtree is passed by; otherwise it is updated as three would.
 * A part's own place inside an element is never changed after it is built; one that were would show after its element moved.
 */

import * as THREE from 'three';

const BASE = THREE.Object3D.prototype.updateMatrixWorld;

/** Numbers compared: position (3), quaternion (4), scale (3), the parent's world matrix (16). */
const N = 26;

/** The element's outer group made to skip its subtree's matrices while it and its parent stay where they are. */
export function holdMatrices(root: THREE.Object3D): void {
  const last = new Float64Array(N).fill(Number.NaN);
  root.updateMatrixWorld = function held(this: THREE.Object3D, _force?: boolean): void {
    const p = this.position, q = this.quaternion, s = this.scale;
    const w = this.parent ? this.parent.matrixWorld.elements : null;
    let same = !this.matrixWorldNeedsUpdate
      && last[0] === p.x && last[1] === p.y && last[2] === p.z
      && last[3] === q.x && last[4] === q.y && last[5] === q.z && last[6] === q.w
      && last[7] === s.x && last[8] === s.y && last[9] === s.z;
    if (same && w) for (let i = 0; i < 16; i++) if (last[10 + i] !== w[i]) { same = false; break; }
    if (same) return;
    last[0] = p.x; last[1] = p.y; last[2] = p.z;
    last[3] = q.x; last[4] = q.y; last[5] = q.z; last[6] = q.w;
    last[7] = s.x; last[8] = s.y; last[9] = s.z;
    if (w) for (let i = 0; i < 16; i++) last[10 + i] = w[i];
    BASE.call(this, true);
  };
}
