/**
 * See-through parts merged in the order three would draw them one by one (decision 1210; docs/plan-instancing.md, "See-through
 * parts merged in drawing order").
 *
 * three draws blended objects after the opaque ones, sorted back to front (`reversePainterSortStable`: render order, then the
 * depth of each object's bounding sphere's centre, then its id), and an object whose material is two-sided in two passes,
 * its back faces then its front faces. Blending is not commutative, so a batch of many objects drawn as one in index order
 * shows a different picture where they overlap (decision 1208 measured it). A batch here draws the same fragments in the same
 * order as the objects one by one: its index is written again for each drawing (`onBeforeRender`, so for each camera: the
 * view, a capture's faces), the members sorted as three sorts them, each member's back-facing triangles then its front-facing
 * ones in their own order, the batch drawn in a single two-sided pass (`forceSinglePass`; the back faces' normals turned as
 * the back pass turns them). The GPU blends a draw's triangles in their order, so the result is the same.
 *
 * That holds while the batch's members are the only blended things of their render order in the frame: anything else blended
 * at the same render order (another see-through material, an element drawn as itself, an overlay) would be sorted among them
 * one by one, which a single draw cannot do. MergedLayer.before decides it per frame and draws the members one by one then.
 */

import * as THREE from 'three';
import { releaseMaterial } from './materialRelease';
import { resortWhileMoving, type SortedFor } from './orbitFrame';

/** A member: one see-through object's triangles in the batch. */
export interface ThroughMember {
  /** Its element's id (MergedLayer's record). */
  rec: string;
  /** Its triangles in the batch's index as built (first index, number of indices). */
  start: number;
  count: number;
  /** Its bounding sphere's centre in world space, as three computes it (a Vector4, w kept). */
  centre: THREE.Vector4;
  /** Its object's id: three's last tie-break. */
  id: number;
}

const _ps = new THREE.Matrix4();
const _v = new THREE.Vector4();
const _eye = new THREE.Vector3();

/** A member's centre in world space, by three's own steps (projectObject: the geometry's sphere centre, the object's matrix). */
export function centreOf(object: THREE.Mesh): THREE.Vector4 {
  const g = object.geometry;
  if (g.boundingSphere === null) g.computeBoundingSphere();
  return new THREE.Vector4().copy(g.boundingSphere!.center as unknown as THREE.Vector4).applyMatrix4(object.matrixWorld);
}

/**
 * The members' drawing order as three's sort of the objects one by one would give it: depth (`z` after the camera's projection,
 * not divided by w, as projectObject) farthest first, then id. Only those `active` are listed.
 */
export function sortMembers(members: readonly ThroughMember[], projScreen: THREE.Matrix4, active: (m: ThroughMember) => boolean): number[] {
  const order: number[] = [];
  const z = new Float64Array(members.length);
  for (let i = 0; i < members.length; i++) {
    const m = members[i];
    if (!active(m)) continue;
    z[i] = _v.copy(m.centre).applyMatrix4(projScreen).z;
    order.push(i);
  }
  order.sort((a, b) => (z[a] !== z[b] ? z[b] - z[a] : members[a].id - members[b].id));
  return order;
}

/**
 * Per triangle of the batch as built, its plane: the (unnormalised) normal of its winding and its first corner, from the merged
 * positions (world space). Front-facing (counter-clockwise on screen, three's front) when the eye is on the normal's side.
 */
export function trianglePlanes(position: ArrayLike<number>, index: ArrayLike<number>): Float64Array {
  const n = Math.floor(index.length / 3);
  const out = new Float64Array(n * 6);
  for (let t = 0; t < n; t++) {
    const a = index[3 * t] * 3, b = index[3 * t + 1] * 3, c = index[3 * t + 2] * 3;
    const ax = position[a], ay = position[a + 1], az = position[a + 2];
    const ux = position[b] - ax, uy = position[b + 1] - ay, uz = position[b + 2] - az;
    const vx = position[c] - ax, vy = position[c + 1] - ay, vz = position[c + 2] - az;
    out[6 * t] = uy * vz - uz * vy;
    out[6 * t + 1] = uz * vx - ux * vz;
    out[6 * t + 2] = ux * vy - uy * vx;
    out[6 * t + 3] = ax; out[6 * t + 4] = ay; out[6 * t + 5] = az;
  }
  return out;
}

/** How the camera sees faces: from a point (perspective) or along a direction (orthographic, the direction it looks). */
export type Eye = { point: [number, number, number] } | { dir: [number, number, number] };

export function eyeOf(camera: THREE.Camera): Eye {
  if ((camera as THREE.OrthographicCamera).isOrthographicCamera) {
    const e = camera.matrixWorld.elements;
    return { dir: [-e[8], -e[9], -e[10]] };
  }
  _eye.setFromMatrixPosition(camera.matrixWorld);
  return { point: [_eye.x, _eye.y, _eye.z] };
}

/** Whether triangle `t` faces the eye. */
export function facing(planes: Float64Array, t: number, eye: Eye): boolean {
  const nx = planes[6 * t], ny = planes[6 * t + 1], nz = planes[6 * t + 2];
  if ('dir' in eye) return -(nx * eye.dir[0] + ny * eye.dir[1] + nz * eye.dir[2]) > 0;
  const p = eye.point;
  return nx * (p[0] - planes[6 * t + 3]) + ny * (p[1] - planes[6 * t + 4]) + nz * (p[2] - planes[6 * t + 5]) > 0;
}

/**
 * The batch's index written in drawing order: the members in `order`, each one's back-facing triangles then its front-facing
 * ones when `twoSided` (as three's two passes), else its triangles as they are; the rest of the index made empty (degenerate
 * triangles). Returns the number of indices written before the empty rest.
 */
export function writeOrder(out: Uint16Array | Uint32Array, pristine: Uint16Array | Uint32Array, members: readonly ThroughMember[], order: readonly number[], planes: Float64Array, eye: Eye, twoSided: boolean): number {
  let o = 0;
  for (const i of order) {
    const m = members[i];
    const t0 = m.start / 3, t1 = (m.start + m.count) / 3;
    if (!twoSided) { out.set(pristine.subarray(m.start, m.start + m.count), o); o += m.count; continue; }
    for (let pass = 0; pass < 2; pass++) {
      for (let t = t0; t < t1; t++) {
        if (facing(planes, t, eye) !== (pass === 1)) continue;
        out[o++] = pristine[3 * t]; out[o++] = pristine[3 * t + 1]; out[o++] = pristine[3 * t + 2];
      }
    }
  }
  const written = o;
  if (o < out.length) out.fill(pristine.length ? pristine[0] : 0, o);
  return written;
}

/**
 * three's back pass (FLIP_SIDED) turns the normal in the vertex stage, where the shadow's lookup is offset along it (the sun's
 * normalBias); a two-sided single pass turns it only for the shading, in the fragment stage. So the batch's copy turns the
 * shadow's normal of a corner whose face looks away, as the back pass would: the same side for every corner of a flat face
 * (its normal is its plane's, and the eye is on one side of the plane), which is how glass panes are made.
 */
export const BACK_SHADOW_NORMAL = `#if defined( DOUBLE_SIDED ) && defined( USE_SHADOWMAP ) && defined( HAS_NORMAL )
	if ( dot( transformedNormal, isOrthographic ? vec3( 0.0, 0.0, 1.0 ) : - mvPosition.xyz ) < 0.0 ) transformedNormal = - transformedNormal;
#endif
#include <shadowmap_vertex>`;

function backShadowNormal(mat: THREE.Material): void {
  const prev = mat.onBeforeCompile;
  const prevKey = mat.customProgramCacheKey;
  mat.onBeforeCompile = function (shader, renderer) {
    prev.call(this, shader, renderer);
    shader.vertexShader = shader.vertexShader.replace('#include <shadowmap_vertex>', BACK_SHADOW_NORMAL);
  };
  mat.customProgramCacheKey = function () { return `${prevKey.call(this)}|lapin-through`; };
  mat.needsUpdate = true;
}

/** A batch of see-through members of one material and render order, its index kept in drawing order. */
export class ThroughBatch {
  /** Drawn this frame (MergedLayer.before decides), else its members draw as themselves. */
  on = false;
  /** Its members are left out of the light's captures (`MergedLayer.captureSkip`). */
  readonly skip: boolean;
  readonly renderOrder: number;
  readonly twoSided: boolean;
  private readonly planes: Float64Array;
  private readonly last = new Float64Array(17).fill(NaN);
  private lastVersion = -1;
  /** Where the last order was written for (the eye and the way it looked), and the batch's middle: the turn while moving. */
  private sortedFor: SortedFor | null = null;
  private middle: [number, number, number] | null = null;
  /** Orders written (the tests and the readout). */
  orders = 0;
  /** A moving frame kept the last order (decision 3552): the still frame writes it for its camera. */
  deferred = false;

  constructor(
    readonly key: string,
    readonly object: THREE.Mesh,
    readonly pristine: Uint16Array | Uint32Array,
    readonly members: ThroughMember[],
    /** Whether a member is drawn from the batch now (its element merged), and a number that changes when that may have. */
    private readonly active: (m: ThroughMember) => boolean,
    private readonly version: () => number,
    /** Whether the camera is moving now: the order is then written again only after a large turn (orbitFrame.ts). */
    private readonly moving: () => boolean = () => false,
  ) {
    this.skip = key.includes('#k#');
    this.renderOrder = object.renderOrder;
    const mat = object.material as THREE.Material;
    this.twoSided = mat.side === THREE.DoubleSide;
    // One pass: the back faces come first by the index's order, not by a pass of their own.
    if (this.twoSided) { mat.forceSinglePass = true; backShadowNormal(mat); }
    const g = object.geometry;
    this.planes = trianglePlanes(g.getAttribute('position').array, pristine);
    object.onBeforeRender = (_r, _s, camera) => this.order(camera);
  }

  /** The index in drawing order for this camera (written again only when the camera or the members changed). */
  order(camera: THREE.Camera): void {
    _ps.multiplyMatrices(camera.projectionMatrix, camera.matrixWorldInverse);
    const e = _ps.elements, cw = camera.matrixWorld.elements;
    const v = this.version();
    let same = v === this.lastVersion;
    // The projection and the eye (its place, for which faces it sees).
    for (let i = 0; i < 16 && same; i++) if (this.last[i] !== e[i]) same = false;
    if (same && this.last[16] !== cw[12] + 1e3 * cw[13] + 1e6 * cw[14]) same = false;
    if (same) return;
    // Moving, the members the same: the order kept until a large turn, or until the still frame (decision 3552; the only
    // upload a moving frame made, 153 KB a frame on the stress tower).
    const now: SortedFor = { eye: [cw[12], cw[13], cw[14]], dir: [-cw[8], -cw[9], -cw[10]] };
    if (v === this.lastVersion && this.sortedFor && this.moving() && !resortWhileMoving(this.sortedFor, now, this.centre())) { this.deferred = true; return; }
    this.sortedFor = now;
    this.deferred = false;
    for (let i = 0; i < 16; i++) this.last[i] = e[i];
    this.last[16] = cw[12] + 1e3 * cw[13] + 1e6 * cw[14];
    this.lastVersion = v;
    const index = this.object.geometry.index!;
    const order = sortMembers(this.members, _ps, this.active);
    writeOrder(index.array as Uint16Array | Uint32Array, this.pristine, this.members, order, this.planes, eyeOf(camera), this.twoSided);
    index.clearUpdateRanges();
    index.needsUpdate = true;
    this.orders++;
  }

  /** The batch's middle in world space (its positions are). */
  private centre(): [number, number, number] {
    if (!this.middle) {
      const g = this.object.geometry;
      if (!g.boundingSphere) g.computeBoundingSphere();
      const c = g.boundingSphere!.center;
      this.middle = [c.x, c.y, c.z];
    }
    return this.middle;
  }

  dispose(): void {
    this.object.removeFromParent();
    this.object.geometry.dispose();
    // A moment later (in-app report #330): the batches made again at once keep its shader program compiled.
    releaseMaterial(this.object.material as THREE.Material);
  }
}
