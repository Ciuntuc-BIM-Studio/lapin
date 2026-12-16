/**
 * An element's matrices worked out again only when it moved (forum topic 391, decisions 2272 and 3593). three updates every
 * object's matrices before each frame: the scene composes its own and forces every child to multiply its world matrix again, so
 * a tower of 16,000 elements and 60,000 meshes and line sets spent about 8 ms of every frame on matrices that never change (an
 * element's parts are built where they stand; only Move3D carries an element, by its outer group's position).
 *
 * Until decision 3593 each element's outer group compared its place (position, rotation, scale) and its parent's world matrix
 * with what they were, on every frame: a call and 26 numbers an element, still about 2 ms a frame on the 6,247 elements of the
 * stress tower (each element's numbers in objects of their own, read from all over the memory). Now an element's outer group
 * says when it moves (`holdMatrices`): its position and scale tell it when they are written (any way: set, copy, x =, a
 * decompose), its rotation and quaternion through their own change callbacks, as three's do. The view's scene (`holdScene`)
 * walks its children as three does, but passes by an element that has not moved and was not asked for (`matrixWorldNeedsUpdate`)
 * without a call: one flag read an element. An element moved is updated whole, as three would, on the next frame.
 *
 * Every other child of the scene (the camera's rig, gizmos, grips, previews, the merged drawing, lights) is updated as three
 * does, forced as before. An element held under another group than the scene is updated by its parent, as three does. A part's
 * own place inside an element is never changed after it is built; one that were would show once its element moved or was asked
 * for.
 */

import * as THREE from 'three';

const BASE = THREE.Object3D.prototype.updateMatrixWorld;

/** An element's outer group held: moved since its matrices were last worked out. */
type Held = THREE.Object3D & { heldMoved?: boolean };

/** A Vector3 that marks its owner moved when written (position, scale): x, y, z as accessors over _x, _y, _z. */
interface Watched { _x: number; _y: number; _z: number; owner: Held | null }
const axis = (k: '_x' | '_y' | '_z'): PropertyDescriptor => ({
  get(this: Watched) { return this[k]; },
  set(this: Watched, v: number) { this[k] = v; if (this.owner) this.owner.heldMoved = true; },
  enumerable: true,
  configurable: true,
});
const WATCHED: THREE.Vector3 = Object.create(THREE.Vector3.prototype, { x: axis('_x'), y: axis('_y'), z: axis('_z') });

function watched(from: THREE.Vector3, owner: Held): THREE.Vector3 {
  const w = Object.create(WATCHED) as THREE.Vector3 & Watched;
  w._x = from.x; w._y = from.y; w._z = from.z;
  w.owner = owner;
  return w;
}

/** Whether an object is an element's outer group held here. */
export const isHeld = (o: THREE.Object3D): boolean => (o as Held).heldMoved !== undefined;

/** The element's outer group made to say when it moves; worked out on the next frame of a held scene. */
export function holdMatrices(root: THREE.Object3D): void {
  const r = root as Held;
  if (r.heldMoved !== undefined) return;
  r.heldMoved = true;
  Object.defineProperty(r, 'position', { configurable: true, enumerable: true, value: watched(r.position, r) });
  Object.defineProperty(r, 'scale', { configurable: true, enumerable: true, value: watched(r.scale, r) });
  // three's own callbacks keep the rotation and the quaternion in step; each now also marks the element moved.
  type Cb = { _onChangeCallback: () => void; _onChange: (f: () => void) => unknown };
  for (const o of [r.rotation as unknown as Cb, r.quaternion as unknown as Cb]) {
    const before = o._onChangeCallback;
    o._onChange(() => { before(); r.heldMoved = true; });
  }
}

/**
 * The scene's matrices worked out as three does, but its children that are held elements passed by while they have not moved
 * (nor the scene, nor were asked for): one flag read each, no call.
 */
export function holdScene(scene: THREE.Scene): void {
  const last = new Float64Array(16).fill(Number.NaN);
  scene.updateMatrixWorld = function held(this: THREE.Scene, force?: boolean): void {
    if (this.matrixAutoUpdate) this.updateMatrix();
    if (this.matrixWorldNeedsUpdate || force) {
      if (this.matrixWorldAutoUpdate) {
        if (this.parent === null) this.matrixWorld.copy(this.matrix);
        else this.matrixWorld.multiplyMatrices(this.parent.matrixWorld, this.matrix);
      }
      this.matrixWorldNeedsUpdate = false;
      force = true;
    }
    // The scene itself moved (it never does in the view): every element follows.
    const w = this.matrixWorld.elements;
    let moved = false;
    for (let i = 0; i < 16; i++) if (last[i] !== w[i]) { last[i] = w[i]; moved = true; }
    const children = this.children;
    for (let i = 0, n = children.length; i < n; i++) {
      const c = children[i] as Held;
      const m = c.heldMoved;
      if (m === undefined) { c.updateMatrixWorld(force); continue; }
      if (!m && !moved && !c.matrixWorldNeedsUpdate) continue;
      c.heldMoved = false;
      BASE.call(c, true);
    }
  };
}
