/**
 * The merged drawing's instances (forum topic 391, decision 2407; docs/plan-instancing.md, "Furniture drawn as copies").
 *
 * The merged drawing (merged3d.ts) copies each element's drawn objects, in world coordinates, into a merged mesh per material
 * and chunk of the model. A piece of furniture drawn as a copy of its type's mesh (copies3d.ts) shares its geometries with every
 * other piece of the type; copied into the chunks, a tower's 2,554 pieces were 400 merged meshes and 85 MB of positions. Here,
 * an object whose geometry enough elements share (INSTANCE_FROM) is drawn instead by one batch per material over the whole
 * view (three's BatchedMesh: the geometry once, a matrix per element, one multi-draw call for them all), whatever its chunk.
 *
 * - Each element keeps its objects in the scene as before; only the frame changes, as for the merged meshes: while it is in
 *   its batches it is hidden for the drawing and its instances are shown; when it leaves (lit, changed, hidden) its instances
 *   are hidden (no upload but the batch's list) and it draws as itself.
 * - An element merged again (moved, rebuilt) has its instances taken out and put back, the batch kept: nothing else is rebuilt.
 * - Lines (edges and silhouettes) are batches too: a BatchedMesh drawn as line segments (three draws any object its flags say is
 *   one), the silhouettes' shader placing each segment and both faces' normals by the instance's matrix.
 * - Far away, an instance's lines are left out as a merged batch's are (mergedLod.ts's limits), per instance by its own size
 *   and distance (its faces are not: a flip of faces draws the sun's shadows again).
 * - The batches are never picked (the elements are) and draw their instances in the order they were added: opaque faces and
 *   lines only (see-through parts go to the merged drawing's through batches).
 *
 * localStorage `lapin.instance3d` = '0' turns it off: every copy is merged per chunk as an element built in place is.
 */

import * as THREE from 'three';
import { batchShown, sizeClassOf, type CameraPose, type LodOptions, poseMoved } from './mergedLod';
import { pixelsPerMetre, type LodCamera } from './lod';

/**
 * How many elements must share a geometry for it to be drawn as instances. A batch is one multi-draw whatever its instances, so
 * the number of copies does not change the draws: what a batch costs is its own draw per material and pass, and a shape placed a
 * few times already rides in its chunk's batch for that material. So a type placed once to three times merges per chunk as any
 * element does (no batch of its own for it), from four it is instanced. On the user's tower every furniture type is placed 28
 * times or more (each storey's copy), so 2, 4 or 8 instance the same pieces there (docs/plan-instancing.md, decision 2407).
 */
export const INSTANCE_FROM = 4;

let wanted: boolean | null = null;
/** On, unless turned off for this browser (localStorage `lapin.instance3d` = '0'). */
export function instanceWanted(): boolean {
  if (wanted === null) { try { wanted = globalThis.localStorage?.getItem('lapin.instance3d') !== '0'; } catch { wanted = true; } }
  return wanted;
}
/** The switch set from here (the render guard's and the scale guard's; null reads localStorage again). */
export function setInstanceWanted(on: boolean | null): void { wanted = on; }

type Leaf = THREE.Mesh | THREE.LineSegments;
const NO_RAYCAST = () => undefined;

/** Whether an object's geometry is a copy's, shared by every copy of its mesh (copies3d.ts). */
export const sharedLeaf = (l: Leaf): boolean => !!l.geometry?.userData.shared;

/** One instance of a batch: its element's object and where it is. */
export interface InstPlaced { batch: InstBatch; id: number; leaf: Leaf }

/** A batch of instances: one material, one kind (faces, lines, silhouettes), over the whole view. */
export interface InstBatch {
  key: string;
  object: THREE.BatchedMesh;
  lines: boolean;
  /** Its geometries, each added once. */
  geometries: Map<THREE.BufferGeometry, number>;
  ownMaterial: boolean;
  /** Its elements are left out of the light's captures (merged3d's `captureSkip`). */
  skip: boolean;
  /** Per instance: its element is in (drawn from here), and its size on screen lets it be drawn. */
  in: boolean[];
  lodShown: boolean[];
  /** Per instance: its element's largest dimension (m), its sphere in the world. */
  size: number[];
  sphere: number[];
  bounds: boolean;
}

const MIN_VERTICES = 4096;

/** A material's copy for a batch: the same values, its shader hooks and userData (shared) too; a shared one's own colour or uniforms kept by reference. */
function batchMaterial(m: THREE.Material): { material: THREE.Material; own: boolean } {
  const ud = m.userData;
  m.userData = {};
  let c: THREE.Material;
  try { c = m.clone(); } finally { m.userData = ud; }
  c.userData = { ...ud, merged: true, instances: true };
  if (Object.prototype.hasOwnProperty.call(m, 'onBeforeCompile')) c.onBeforeCompile = m.onBeforeCompile;
  if (Object.prototype.hasOwnProperty.call(m, 'customProgramCacheKey')) c.customProgramCacheKey = m.customProgramCacheKey;
  // A material all elements share (the edges', the silhouettes'): its copy follows it (a display's edge colour).
  if (ud.shared) {
    if ((m as THREE.LineBasicMaterial).color) (c as THREE.LineBasicMaterial).color = (m as THREE.LineBasicMaterial).color;
    if ((m as THREE.ShaderMaterial).uniforms) (c as THREE.ShaderMaterial).uniforms = (m as THREE.ShaderMaterial).uniforms;
  }
  return { material: c, own: true };
}

/** The batches of instances, by key (merged3d.ts's leaf key without its chunk). */
export class MergedInstances {
  readonly batches = new Map<string, InstBatch>();
  private pose: CameraPose | null = null;
  private optionsKey = '';
  private stale = true;
  readonly stats = { instances: 0, linesHidden: 0 };
  private readonly sph = new THREE.Sphere();

  constructor(private readonly group: THREE.Group) {}

  /** A batch for a key, made from its first leaf (its material, kind, shadows and render order). */
  private batchFor(key: string, leaf: Leaf, skip: boolean): InstBatch {
    let b = this.batches.get(key);
    if (b) return b;
    const lines = (leaf as THREE.LineSegments).isLineSegments === true;
    const { material, own } = batchMaterial(leaf.material as THREE.Material);
    const n = leaf.geometry.getAttribute('position').count;
    const object = new THREE.BatchedMesh(64, Math.max(MIN_VERTICES, n * 4), leaf.geometry.index ? Math.max(MIN_VERTICES * 2, leaf.geometry.index.count * 4) : undefined, material);
    // Drawn in the order the instances were added, as a merged mesh is: no culling or sorting per instance, so a frame does no
    // work per instance (three's list is made again only when an instance is shown or hidden). Culling each instance by the
    // cameras that see part of a batch (a probe's cube faces, the cascades) was tried: 4 ms of main thread a frame more in
    // Realistic on the stress tower, no triangle fewer in the frames measured; the batch as a whole is culled by its sphere.
    object.perObjectFrustumCulled = false;
    object.sortObjects = false;
    object.castShadow = leaf.castShadow;
    object.receiveShadow = leaf.receiveShadow;
    object.renderOrder = leaf.renderOrder;
    object.raycast = NO_RAYCAST;
    object.matrixAutoUpdate = false;
    object.frustumCulled = true;
    object.userData.merged = key;
    object.userData.instances = true;
    if (lines) {
      // three draws an object as line segments by its flags; the batch's multi-draw follows.
      Object.assign(object, { isMesh: false, isLine: true, isLineSegments: true });
      object.castShadow = false;
      if (leaf.userData.silhouette) object.userData.silhouette = true;
    }
    b = { key, object, lines, geometries: new Map(), ownMaterial: own, skip, in: [], lodShown: [], size: [], sphere: [], bounds: true };
    this.batches.set(key, b);
    this.group.add(object);
    return b;
  }

  /** A geometry's id in a batch, added (the batch's buffers grown) the first time. */
  private geometryId(b: InstBatch, g: THREE.BufferGeometry): number {
    const known = b.geometries.get(g);
    if (known !== undefined) return known;
    const o = b.object;
    const nv = g.getAttribute('position').count, ni = g.index ? g.index.count : 0;
    if (o.unusedVertexCount < nv || (g.index && o.unusedIndexCount < ni)) {
      const used = (o as unknown as { _nextVertexStart: number })._nextVertexStart, usedI = (o as unknown as { _nextIndexStart: number })._nextIndexStart;
      const mv = Math.max(used + nv, (used + nv) * 2), mi = Math.max(usedI + ni, (usedI + ni) * 2);
      o.setGeometrySize(mv, g.index ? mi : mv * 2);
    }
    const id = o.addGeometry(g);
    b.geometries.set(g, id);
    return id;
  }

  /** An element's leaves added as instances (`size`: its largest dimension, m): where each is. */
  add(entries: { key: string; leaf: Leaf; skip: boolean }[], size: number): InstPlaced[] {
    const out: InstPlaced[] = [];
    for (const { key, leaf, skip } of entries) {
      const b = this.batchFor(key, leaf, skip);
      const gid = this.geometryId(b, leaf.geometry);
      const o = b.object;
      if (o.instanceCount >= o.maxInstanceCount && !(o as unknown as { _availableInstanceIds: number[] })._availableInstanceIds.length) o.setInstanceCount(o.maxInstanceCount * 2);
      const id = o.addInstance(gid);
      leaf.updateWorldMatrix(true, false);
      o.setMatrixAt(id, leaf.matrixWorld);
      // Its sphere in the world, for its size on screen.
      const s = this.sph.copy(leaf.geometry.boundingSphere ?? (leaf.geometry.computeBoundingSphere(), leaf.geometry.boundingSphere!)).applyMatrix4(leaf.matrixWorld);
      b.in[id] = true;
      b.lodShown[id] = true;
      b.size[id] = size;
      b.sphere[id * 4] = s.center.x; b.sphere[id * 4 + 1] = s.center.y; b.sphere[id * 4 + 2] = s.center.z; b.sphere[id * 4 + 3] = s.radius;
      b.bounds = true;
      out.push({ batch: b, id, leaf });
    }
    this.stale = true;
    return out;
  }

  /** An element's instances taken out of their batches (a batch left with none is let go). */
  remove(placed: readonly InstPlaced[]): void {
    for (const p of placed) {
      const o = p.batch.object;
      o.deleteInstance(p.id);
      p.batch.in[p.id] = false;
      p.batch.bounds = true;
      if (o.instanceCount === 0) this.drop(p.batch);
    }
  }

  private drop(b: InstBatch): void {
    if (this.batches.get(b.key) !== b) return;
    this.batches.delete(b.key);
    this.group.remove(b.object);
    b.object.dispose();
    if (b.ownMaterial) (b.object.material as THREE.Material).dispose();
  }

  /** An element's instances drawn (true) or not (it draws as itself). */
  setIn(placed: readonly InstPlaced[], on: boolean): void {
    for (const p of placed) {
      if (this.batches.get(p.batch.key) !== p.batch) continue;
      p.batch.in[p.id] = on;
      p.batch.object.setVisibleAt(p.id, on && p.batch.lodShown[p.id]);
    }
  }

  /** Before a frame: the batches' bounds worked out again where instances changed (three culls each batch by its sphere). */
  frame(): void {
    for (const b of this.batches.values()) if (b.bounds) { b.bounds = false; b.object.boundingSphere = null; b.object.boundingBox = null; b.object.computeBoundingSphere(); }
  }

  /**
   * Each instance's lines left out when small on screen, by mergedLod's limits for its element's size; looked at only when the
   * camera moved enough or the instances or options changed. Never asks for the shadows to be drawn again (it returns false):
   * lines cast none, and with thousands of pieces some instance flips at nearly every move, which redrew the sun's shadows at
   * every turn (Medium's and Realistic's triangles half again).
   */
  relevel(cam: LodCamera, pose: CameraPose, o: LodOptions): boolean {
    const ok = `${o.quality}|${o.edges}|${o.faces}|${o.protectFaces}`;
    // Options changed (the effects while moving at their last step, then still again): each instance decided afresh, not from
    // what the other limits left out, so the still frame after a move is the picture before it (the render guard's moved case).
    const fresh = ok !== this.optionsKey;
    if (fresh) { this.optionsKey = ok; this.stale = true; }
    if (!this.stale && !poseMoved(this.pose, pose)) return false;
    this.stale = false;
    this.pose = pose;
    let lines = 0, count = 0;
    const c: [number, number, number] = [0, 0, 0];
    for (const b of this.batches.values()) {
      // Faces are not left out per instance: some piece's faces would flip at nearly every move, each flip drawing the sun's
      // shadows again (Realistic on the stress tower: a whole pass more of triangles a frame). A chunk's batch, whose biggest
      // element decides, left them out only when the whole chunk was specks.
      if (!b.lines) continue;
      const info = (b.object as unknown as { _instanceInfo: { active: boolean }[] })._instanceInfo;
      for (let i = 0; i < info.length; i++) {
        if (!info[i].active) continue;
        count++;
        c[0] = b.sphere[i * 4]; c[1] = b.sphere[i * 4 + 1]; c[2] = b.sphere[i * 4 + 2];
        const px = b.size[i] * pixelsPerMetre(cam, c, b.sphere[i * 4 + 3]);
        const shown = batchShown(fresh || b.lodShown[i], px, { lines: b.lines, sizeClass: sizeClassOf(b.size[i]) }, o);
        if (!shown) lines++;
        if (shown === b.lodShown[i]) continue;
        b.lodShown[i] = shown;
        b.object.setVisibleAt(i, shown && b.in[i]);
      }
    }
    this.stats.instances = count;
    this.stats.linesHidden = lines;
    // Lines cast no shadow: nothing to draw again but the frame itself (drawn anyway while the camera moves).
    return false;
  }

  /** The batches or the options changed: the next relevel looks again whatever the camera did. */
  invalidate(): void { this.stale = true; }

  /** How many draws the batches make (each is one multi-draw). */
  draws(): number { return this.batches.size; }

  *objects(): IterableIterator<THREE.BatchedMesh> { for (const b of this.batches.values()) yield b.object; }

  dispose(): void { for (const b of [...this.batches.values()]) this.drop(b); }
}
