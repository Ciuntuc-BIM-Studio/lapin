import * as THREE from 'three';
import { describe, expect, it, vi } from 'vitest';
import { holdMatrices, holdScene, isHeld } from './heldMatrices';

/** An element: its outer group, a part group, a mesh in it. */
function element(): { root: THREE.Group; mesh: THREE.Mesh } {
  const root = new THREE.Group();
  const part = new THREE.Group();
  const mesh = new THREE.Mesh(new THREE.BoxGeometry(1, 1, 1), new THREE.MeshBasicMaterial());
  part.add(mesh);
  root.add(part);
  holdMatrices(root);
  return { root, mesh };
}

/** The view's scene: its held elements passed by while they stay. */
const heldScene = () => { const s = new THREE.Scene(); holdScene(s); return s; };

describe('an element\'s matrices held while it stays (forum topic 391, decisions 2272 and 3593)', () => {
  it('passes its subtree by on a frame where nothing moved, though the scene forces its children', () => {
    const scene = heldScene();
    const { root, mesh } = element();
    scene.add(root);
    scene.updateMatrixWorld();
    const spy = vi.spyOn(mesh, 'updateMatrixWorld');
    for (let i = 0; i < 5; i++) scene.updateMatrixWorld();
    expect(spy).not.toHaveBeenCalled();
    expect(mesh.matrixWorld.equals(new THREE.Matrix4())).toBe(true);
  });

  it('follows a move of its outer group (Move3D carries it by its position) and its way back', () => {
    const scene = heldScene();
    const { root, mesh } = element();
    scene.add(root);
    scene.updateMatrixWorld();
    root.position.set(2, 3, 4);
    scene.updateMatrixWorld();
    expect(new THREE.Vector3().setFromMatrixPosition(mesh.matrixWorld).toArray()).toEqual([2, 3, 4]);
    root.position.set(0, 0, 0);
    scene.updateMatrixWorld();
    expect(new THREE.Vector3().setFromMatrixPosition(mesh.matrixWorld).toArray()).toEqual([0, 0, 0]);
  });

  it('follows its parent\'s move, a turn, and a request (matrixWorldNeedsUpdate)', () => {
    const scene = new THREE.Scene();
    const holder = new THREE.Group();
    const { root, mesh } = element();
    holder.add(root);
    scene.add(holder);
    scene.updateMatrixWorld();
    holder.position.x = 5;
    scene.updateMatrixWorld();
    expect(mesh.matrixWorld.elements[12]).toBe(5);
    root.rotation.z = Math.PI / 2;
    scene.updateMatrixWorld();
    expect(mesh.matrixWorld.elements[0]).toBeCloseTo(0);
    // A part moved inside it shows once it is asked for.
    mesh.position.z = 1;
    root.matrixWorldNeedsUpdate = true;
    scene.updateMatrixWorld();
    expect(mesh.matrixWorld.elements[14]).toBe(1);
  });

  it('is passed by without a call: the root\'s own method is never asked while it stays', () => {
    const scene = heldScene();
    const { root } = element();
    scene.add(root);
    scene.updateMatrixWorld();
    const spy = vi.spyOn(root, 'updateMatrixWorld');
    for (let i = 0; i < 3; i++) scene.updateMatrixWorld();
    expect(spy).not.toHaveBeenCalled();
    expect(isHeld(root)).toBe(true);
  });

  it('follows every way its place is written: copy, x =, scale, rotation, quaternion, a decompose', () => {
    const scene = heldScene();
    const { root, mesh } = element();
    scene.add(root);
    scene.updateMatrixWorld();
    const at = () => new THREE.Vector3().setFromMatrixPosition(mesh.matrixWorld).toArray();
    root.position.copy(new THREE.Vector3(1, 0, 0));
    scene.updateMatrixWorld();
    expect(at()).toEqual([1, 0, 0]);
    root.position.y = 2;
    scene.updateMatrixWorld();
    expect(at()).toEqual([1, 2, 0]);
    mesh.position.set(1, 0, 0); // a part's place: shows with its element's next move
    root.scale.setScalar(2);
    scene.updateMatrixWorld();
    expect(at()).toEqual([3, 2, 0]);
    root.rotation.set(0, 0, Math.PI);
    scene.updateMatrixWorld();
    expect(at()[0]).toBeCloseTo(-1);
    root.quaternion.identity();
    scene.updateMatrixWorld();
    expect(at()[0]).toBeCloseTo(3);
    new THREE.Matrix4().makeTranslation(0, 0, 5).decompose(root.position, root.quaternion, root.scale);
    scene.updateMatrixWorld();
    expect(at()).toEqual([1, 0, 5]);
    expect(root.position.toArray()).toEqual([0, 0, 5]);
  });

  it('a request (matrixWorldNeedsUpdate) shows a part moved inside it; three\'s own update of the root alone does not lose its move', () => {
    const scene = heldScene();
    const { root, mesh } = element();
    scene.add(root);
    scene.updateMatrixWorld();
    mesh.position.z = 1;
    root.matrixWorldNeedsUpdate = true;
    scene.updateMatrixWorld();
    expect(mesh.matrixWorld.elements[14]).toBe(1);
    // A box asked of the root updates its own world matrix only (updateWorldMatrix): its children still follow on the frame.
    root.position.x = 4;
    root.updateWorldMatrix(false, false);
    scene.updateMatrixWorld();
    expect(mesh.matrixWorld.elements[12]).toBe(4);
  });

  it('every other child of the scene (a grip, a preview) is updated on every frame as three does', () => {
    const scene = heldScene();
    const grip = new THREE.Mesh();
    scene.add(grip);
    scene.updateMatrixWorld();
    grip.position.set(7, 0, 0);
    scene.updateMatrixWorld();
    expect(grip.matrixWorld.elements[12]).toBe(7);
    // One placed by its matrix alone, forced by the scene as before.
    const fixed = new THREE.Object3D();
    fixed.matrixAutoUpdate = false;
    scene.add(fixed);
    fixed.matrix.makeTranslation(0, 3, 0);
    scene.updateMatrixWorld();
    expect(fixed.matrixWorld.elements[13]).toBe(3);
  });
});
