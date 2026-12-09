import * as THREE from 'three';
import { describe, expect, it, vi } from 'vitest';
import { holdMatrices } from './heldMatrices';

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

describe('an element\'s matrices held while it stays (forum topic 391, decision 2272)', () => {
  it('passes its subtree by on a frame where nothing moved, though the scene forces its children', () => {
    const scene = new THREE.Scene();
    const { root, mesh } = element();
    scene.add(root);
    scene.updateMatrixWorld();
    const spy = vi.spyOn(mesh, 'updateMatrixWorld');
    for (let i = 0; i < 5; i++) scene.updateMatrixWorld();
    expect(spy).not.toHaveBeenCalled();
    expect(mesh.matrixWorld.equals(new THREE.Matrix4())).toBe(true);
  });

  it('follows a move of its outer group (Move3D carries it by its position) and its way back', () => {
    const scene = new THREE.Scene();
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
});
