/**
 * Instances of shared meshes (docs/plan-instancing.md): an element the engine
 * sends as a mesh's id and 12 numbers, placed where it stands for what needs
 * its triangles in the world (the walker, the model's bounds).
 */

import type { RenderItem, RenderPart, SharedMesh } from './protocol';

type M = ArrayLike<number>;

/** A point placed by an instance's numbers: O + X·x + Y·y + Z·z. */
export const place = (m: M, x: number, y: number, z: number): [number, number, number] =>
  [m[9] + m[0] * x + m[3] * y + m[6] * z, m[10] + m[1] * x + m[4] * y + m[7] * z, m[11] + m[2] * x + m[5] * y + m[8] * z];

/** The 12 numbers as a three.js Matrix4's column-major elements. */
export const elements = (m: M): number[] => [m[0], m[1], m[2], 0, m[3], m[4], m[5], 0, m[6], m[7], m[8], 0, m[9], m[10], m[11], 1];

/** The box of a mesh's box placed by `m` (its eight corners), min then max. */
export function placedBox(box: M, m: M): [number, number, number, number, number, number] {
  const o: [number, number, number, number, number, number] = [Infinity, Infinity, Infinity, -Infinity, -Infinity, -Infinity];
  for (let k = 0; k < 8; k++) {
    const p = place(m, box[k & 1 ? 3 : 0], box[k & 2 ? 4 : 1], box[k & 4 ? 5 : 2]);
    for (let a = 0; a < 3; a++) { o[a] = Math.min(o[a], p[a]); o[3 + a] = Math.max(o[3 + a], p[a]); }
  }
  return o;
}

/**
 * How many references (instances not drawn as elements: an IFC file's shared shapes, a placed Studio part) must share a mesh for
 * the instance layer to draw them (forum topic 391). The layer draws each part of a mesh as an InstancedMesh and its edges as
 * instanced lines: two draws a part however many instances it holds, so a mesh used once costs as much as one used a thousand
 * times. Alex's tower had 876 meshes used by one element each (Studio railings of 16 parts, coverings, walls, roofs): 13,200 of
 * its 13,750 draws. Fewer references than this are drawn as copies, elements of their own with the mesh's geometries
 * (copies3d.ts), which the merged drawing merges per chunk by material, or instances from INSTANCE_FROM elements.
 */
export const POOL_FROM = 4;

const usesOf = new WeakMap<ReadonlyMap<string, RenderItem>, Map<string, number>>();

/** How many references (instances not drawn as elements) each mesh has in a render map: counted once per map. */
export function referenceUses(render: ReadonlyMap<string, RenderItem>): ReadonlyMap<string, number> {
  let uses = usesOf.get(render);
  if (uses) return uses;
  uses = new Map();
  for (const item of render.values()) {
    const inst = item.instance;
    if (inst && !inst.element) uses.set(inst.mesh, (uses.get(inst.mesh) ?? 0) + 1);
  }
  usesOf.set(render, uses);
  return uses;
}

/** Whether the instance layer draws an item: a reference (not an element of its own, decision 2407) whose mesh POOL_FROM references share. */
export const pooled = (item: RenderItem | undefined, render: ReadonlyMap<string, RenderItem>, from = POOL_FROM): boolean =>
  !!item?.instance && !item.instance.element && (referenceUses(render).get(item.instance.mesh) ?? 0) >= from;

/** Whether the 3D view draws an item as a copy of a shared mesh, an element of its own: a copy (decision 2407), or a reference too few share. */
export const drawnAsCopy = (item: RenderItem | undefined, render: ReadonlyMap<string, RenderItem>): boolean =>
  !!item?.instance && (!!item.instance.element || !pooled(item, render));

/** Points (x y z …) placed by an instance's numbers, as a new array. */
export const placedPoints = (src: Float32Array, m: M): Float32Array => positionsOf(src, m);

const positionsOf = (src: Float32Array, m: M) => {
  const out = new Float32Array(src.length);
  for (let i = 0; i + 2 < src.length; i += 3) { const p = place(m, src[i], src[i + 1], src[i + 2]); out[i] = p[0]; out[i + 1] = p[1]; out[i + 2] = p[2]; }
  return out;
};
const normalsOf = (src: Float32Array, m: M) => {
  const out = new Float32Array(src.length);
  for (let i = 0; i + 2 < src.length; i += 3) {
    const x = m[0] * src[i] + m[3] * src[i + 1] + m[6] * src[i + 2], y = m[1] * src[i] + m[4] * src[i + 1] + m[7] * src[i + 2], z = m[2] * src[i] + m[5] * src[i + 1] + m[8] * src[i + 2];
    const l = Math.hypot(x, y, z) || 1;
    out[i] = x / l; out[i + 1] = y / l; out[i + 2] = z / l;
  }
  return out;
};

const placed = new WeakMap<RenderItem, RenderItem>();

/** An item with its own triangles in the world: an instance's mesh placed (kept per item); any other as it is. */
export function inWorld(item: RenderItem, meshes: ReadonlyMap<string, SharedMesh>): RenderItem {
  const inst = item.instance;
  if (!inst) return item;
  const known = placed.get(item);
  if (known) return known;
  const mesh = meshes.get(inst.mesh);
  const parts: RenderPart[] = (mesh?.parts ?? []).map((p) => ({
    // The coarser copies stay with the mesh: what needs the triangles in the world needs the true ones.
    ...p, positions: positionsOf(p.positions, inst.matrix), normals: normalsOf(p.normals, inst.matrix), edges: positionsOf(p.edges, inst.matrix), lods: null,
    // A board's grain turns with the copy, as its normals do (decision 1573).
    ...(p.grain ? { grain: Array.from(normalsOf(Float32Array.from(p.grain), inst.matrix)) } : {}),
  }));
  const out = { ...item, parts, instance: null };
  placed.set(item, out);
  return out;
}
