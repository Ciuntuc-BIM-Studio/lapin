/**
 * Billboards (in-app idea #312, decision 3727; docs/plan-visualisation.md §2.1): an entourage figure of a picture kind whose
 * `face` is `upright` turns about its foot's upright to face the camera, one whose `face` is `camera` also leans to it. The
 * engine builds the card as it was placed (its rotation); the 3D view turns it just before it is drawn (`onBeforeRender`, so it
 * draws as itself: MergeWhy `billboard`). Its shadow is cast by the card as the view last turned it.
 */

import * as THREE from 'three';
import type { NodeDto } from '../engine/protocol';
import type { Vec3 } from './camera';

export type Face = 'none' | 'upright' | 'camera';

/** How a figure faces the camera: its picture kind's `face` (none for a built-in kind, or a picture kind without one). */
export function faceOf(figure: NodeDto | undefined, nodes: ReadonlyMap<string, NodeDto>): Face {
  if (!figure || figure.type !== 'LapinEntourage') return 'none';
  const kind = typeof figure.props.kind === 'string' ? nodes.get(figure.props.kind) : undefined;
  const f = kind?.type === 'LapinEntourageKind' ? kind.props.face : undefined;
  return f === 'upright' || f === 'camera' ? f : 'none';
}

/**
 * The turn (radians, counter-clockwise about +z) that brings a figure placed at `rotationDeg` to face the eye from its foot.
 * A figure faces its local −y (the engine's Entourage frame): at rotation r it faces (sin r, −cos r).
 */
export function yawToward(foot: Vec3, eye: Vec3, rotationDeg: number): number {
  const dx = eye.x - foot.x, dy = eye.y - foot.y;
  if (Math.hypot(dx, dy) < 1e-9) return 0;
  const target = Math.atan2(dx, -dy);
  let d = target - (rotationDeg * Math.PI) / 180;
  while (d > Math.PI) d -= 2 * Math.PI;
  while (d < -Math.PI) d += 2 * Math.PI;
  return d;
}

const T = new THREE.Matrix4(), R = new THREE.Matrix4(), B = new THREE.Matrix4(), K = new THREE.Vector3();

/**
 * The card's turn in the model (written into `out`): about the foot's upright so it faces the eye; with `camera`, then leaned
 * about its middle's level line across it so it faces the eye every way.
 */
export function billboardMatrix(out: THREE.Matrix4, face: Face, foot: Vec3, height: number, eye: Vec3, rotationDeg: number): THREE.Matrix4 {
  out.identity();
  if (face === 'none') return out;
  const yaw = yawToward(foot, eye, rotationDeg);
  out.makeTranslation(foot.x, foot.y, foot.z).multiply(R.makeRotationZ(yaw)).multiply(B.makeTranslation(-foot.x, -foot.y, -foot.z));
  if (face !== 'camera') return out;
  const mid = { x: foot.x, y: foot.y, z: foot.z + height / 2 };
  const flat = Math.hypot(eye.x - mid.x, eye.y - mid.y);
  const lean = Math.atan2(eye.z - mid.z, flat);
  if (Math.abs(lean) < 1e-9 || flat < 1e-9) return out;
  // The front (horizontal, toward the eye) leaned up by `lean` about front × z.
  const fx = (eye.x - mid.x) / flat, fy = (eye.y - mid.y) / flat;
  K.set(fy, -fx, 0);
  T.makeTranslation(mid.x, mid.y, mid.z).multiply(R.makeRotationAxis(K, lean)).multiply(B.makeTranslation(-mid.x, -mid.y, -mid.z));
  return out.premultiply(T);
}

/** The view's eye, as the last view render had it: what the shadow pass turns the cards to as well. */
const eye = new THREE.Vector3();
const M = new THREE.Matrix4();

/** Makes a picture card's mesh a billboard: turned to the camera each time the view draws it. */
export function makeBillboard(mesh: THREE.Mesh, face: Face, foot: Vec3, height: number, rotationDeg: number): void {
  if (face === 'none') return;
  mesh.userData.billboard = face;
  mesh.matrixAutoUpdate = false;
  mesh.onBeforeRender = (_r, _s, camera) => {
    eye.setFromMatrixPosition(camera.matrixWorld);
    billboardMatrix(M, face, foot, height, eye, rotationDeg);
    if (mesh.parent) mesh.matrixWorld.multiplyMatrices(mesh.parent.matrixWorld, M); else mesh.matrixWorld.copy(M);
  };
}
