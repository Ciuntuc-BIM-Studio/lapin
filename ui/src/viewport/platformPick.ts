/**
 * A platform over its terrain in 3D (in-app idea #306): the terrain's body is levelled by it, so the platform has no body of its
 * own and a click on it met the terrain. It comes with its outline in space (its loops at its elevation, the outline first, then
 * its holes); its face, never drawn, is laid a hair over the ground and takes the click, so the platform is the element on top
 * and Tab goes on to the terrain under it (pickCycle.ts). Its outline is drawn only while it is selected, as a bare opening's.
 */

import * as THREE from 'three';
import type { RenderItem } from '../engine/protocol';

/** How far over the ground the platform's unseen face lies (m): enough for the ray to meet it first, too little to see or to stand on. */
export const PLATFORM_LIFT = 0.002;
/** How far over the ground its outline is drawn while selected (m), so the ground's faces do not hide it. */
export const PLATFORM_LINE_LIFT = 0.02;

/** Whether a render item is a platform's (an earthwork with its outline in space; a ditch has none). */
export const isPlatformItem = (item: Pick<RenderItem, 'type' | 'lines'>): boolean => item.type === 'IfcEarthworksCut' && !!item.lines && item.lines.length >= 18;

/** The closed loops of a run of segments (x y z x y z, six numbers each), each loop's segments one after the other. */
export function loopsOf(segments: ArrayLike<number>): THREE.Vector3[][] {
  const loops: THREE.Vector3[][] = [];
  let cur: THREE.Vector3[] = [];
  for (let k = 0; k + 5 < segments.length; k += 6) {
    const a = new THREE.Vector3(segments[k], segments[k + 1], segments[k + 2]);
    const b = new THREE.Vector3(segments[k + 3], segments[k + 4], segments[k + 5]);
    if (cur.length && cur[cur.length - 1].distanceTo(a) > 1e-6) { loops.push(cur); cur = []; }
    if (!cur.length) cur.push(a);
    cur.push(b);
  }
  if (cur.length) loops.push(cur);
  // Closed: the last point is the first again; kept once.
  return loops.map((l) => (l.length > 1 && l[0].distanceTo(l[l.length - 1]) < 1e-6 ? l.slice(0, -1) : l)).filter((l) => l.length >= 3);
}

/** The platform's face: its outline less its holes, triangulated, at its height and a hair above (null when it has no outline). */
export function platformFace(segments: ArrayLike<number> | null | undefined, lift = PLATFORM_LIFT): THREE.BufferGeometry | null {
  if (!segments) return null;
  const [outer, ...holes] = loopsOf(segments);
  if (!outer) return null;
  const z = outer[0].z + lift;
  const flat = (l: THREE.Vector3[]) => l.map((p) => new THREE.Vector2(p.x, p.y));
  const contour = flat(outer);
  const inner = holes.map(flat);
  const tris = THREE.ShapeUtils.triangulateShape(contour, inner);
  if (!tris.length) return null;
  const all = [contour, ...inner].flat();
  const positions = new Float32Array(all.length * 3);
  all.forEach((p, i) => positions.set([p.x, p.y, z], i * 3));
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(positions, 3));
  g.setIndex(tris.flat());
  return g;
}
