/**
 * Elements drawn as copies of a shared mesh (forum topic 391, decision 2407; docs/plan-instancing.md, "Furniture drawn as
 * copies"). The engine sends a piece of furniture as its type's mesh, once, and a placement per piece (`RenderInstance.element`).
 * Each piece is still an element of its own in the view (picked, lit, hidden, given looks and carried as any other: meshOf), but
 * its objects are the mesh's: the geometries are made once per mesh part and shared by every copy, each copy's group placed by
 * its matrix, its materials its own (a look or a highlight changes one copy). The merged drawing (merged3d.ts) then sees the
 * same geometry under many elements and draws them as instances (mergedInstances.ts).
 *
 * A shared geometry is in the mesh's own coordinates, so a texture laid on it goes round with the piece, as a placed Studio
 * part's and an IFC copy's do (instancing.ts), where a piece built in place had its texture laid in the world's.
 */

import * as THREE from 'three';
import type { RenderItem, RenderPart, SharedMesh } from '../engine/protocol';
import { elements, placedBox } from '../engine/instances';
import type { LayerMode } from './layers3d';

/** The geometries made for a mesh's arrays, by what they were made for (a face's split, its texture's coordinates). */
const made = new WeakMap<object, Map<string, THREE.BufferGeometry>>();

/**
 * A geometry shared by every copy: made once for `owner` (one of the mesh's arrays) and `key` (what else it was made from), marked
 * `userData.shared` so freeing one copy never frees it for the others (Viewport3D's dispose).
 */
export function sharedGeometry(owner: object, key: string, make: () => THREE.BufferGeometry): THREE.BufferGeometry {
  let byKey = made.get(owner);
  if (!byKey) made.set(owner, (byKey = new Map()));
  let g = byKey.get(key);
  if (!g) {
    g = make();
    g.userData.shared = true;
    // Picking and the instances' culling read its bounds: worked out once, in the mesh's own coordinates.
    g.computeBoundingSphere();
    g.computeBoundingBox();
    byKey.set(key, g);
  }
  return g;
}

/** A mesh gone from the session: the geometries made for its parts let go on the graphics chip. */
export function releaseMesh(mesh: SharedMesh): void {
  for (const p of mesh.parts) {
    for (const owner of [p.positions, p.edges, p.soft, ...(p.lods ?? []).map((l) => l.positions)]) {
      if (!owner) continue;
      const byKey = made.get(owner);
      if (!byKey) continue;
      for (const g of byKey.values()) g.dispose();
      made.delete(owner);
    }
  }
}

/** Whether an item is drawn as a copy of a shared mesh, as an element of its own. */
export const isCopy = (item: RenderItem | undefined): boolean => !!item?.instance?.element;

/** A copy as the view keeps it: the item, the mesh it is drawn from and the layers mode it was built for. */
interface Shown { whole: RenderItem; mesh: SharedMesh; mode: LayerMode; item: RenderItem }
const shownCopies = new WeakMap<RenderItem, Shown>();

/**
 * A copy's item as the view keeps it (the same object while its item, its mesh and the layers mode are the same, so the view
 * builds it again only when one of them changes); null when its mesh has not come. A reference too few share to be pooled
 * (engine/instances.ts `drawnAsCopy`) comes as a copy too: its item is marked one (`instance.element`), so the view treats it as any copy.
 */
export function copyShown(whole: RenderItem, meshes: ReadonlyMap<string, SharedMesh>, mode: LayerMode): RenderItem | null {
  const mesh = whole.instance ? meshes.get(whole.instance.mesh) : undefined;
  if (!mesh) return null;
  const known = shownCopies.get(whole);
  if (known && known.mesh === mesh && known.mode === mode) return known.item;
  const item = whole.instance!.element ? { ...whole } : { ...whole, instance: { ...whole.instance!, element: true } };
  const s: Shown = { whole, mesh, mode, item };
  shownCopies.set(whole, s);
  byItem.set(item, s);
  return item;
}
const byItem = new WeakMap<RenderItem, Shown>();

/**
 * The parts a copy's item (from copyShown) draws: its mesh's, without those its layers mode leaves out, with the edges the seams
 * left it where a neighbour trims them (`RenderInstance.edges`, decision 2431; those arrays in `ownEdges`: its own, not shared, so
 * its faces stay instanced and only those lines are merged as its own); and its placement.
 */
export function copyOf(item: RenderItem): { parts: RenderPart[]; matrix: ArrayLike<number>; mesh: SharedMesh; ownEdges: ReadonlySet<Float32Array>; ownUv: ReadonlySet<RenderPart> } | null {
  const s = byItem.get(item);
  if (!s || !item.instance) return null;
  const trimmed = item.instance.edges;
  const uvs = item.instance.uvs;
  const ownEdges = new Set<Float32Array>();
  const ownUv = new Set<RenderPart>();
  const all = trimmed?.length || uvs?.length
    ? s.mesh.parts.map((p, i) => {
      const e = trimmed?.[i], uv = uvs?.[i];
      if (!e && !uv) return p;
      if (e) ownEdges.add(e);
      const q = { ...p, ...(e ? { edges: e } : {}), ...(uv ? { uv } : {}) };
      // A part whose texture lies in the world (a reveal, GitHub #340): its faces its own geometry, laid with its own coordinates.
      if (uv) ownUv.add(q);
      return q;
    })
    : s.mesh.parts;
  const parts = s.mode === 'all' ? all : all.filter((p) => !p.hiddenBy?.includes(s.mode as 'noFinishes' | 'core' | 'coreLoadBearing'));
  return { parts, matrix: item.instance.matrix, mesh: s.mesh, ownEdges, ownUv };
}

/** A copy's group placed by its matrix (position, turn, scale: Move3D carries it by its position, as any element). */
export function placeCopy(group: THREE.Object3D, matrix: ArrayLike<number>): void {
  new THREE.Matrix4().fromArray(elements(matrix)).decompose(group.position, group.quaternion, group.scale);
  group.updateMatrix();
}

/** A copy's box in the world (min x y z, max x y z): its mesh's box placed; null without its mesh. */
export function copyBox(item: RenderItem, meshes: ReadonlyMap<string, SharedMesh>): number[] | null {
  const mesh = item.instance ? meshes.get(item.instance.mesh) : undefined;
  return mesh && item.instance ? placedBox(mesh.box, item.instance.matrix) : null;
}
