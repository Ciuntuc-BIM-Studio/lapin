/**
 * The merged drawing's instances (forum topic 391, decision 2407; true instancing, decision 3590; docs/plan-instancing.md,
 * "Furniture drawn as copies" and "Orbiting, step 2: one instanced draw per shape").
 *
 * The merged drawing (merged3d.ts) copies each element's drawn objects, in world coordinates, into a merged mesh per material
 * and chunk of the model. A piece of furniture drawn as a copy of its type's mesh (copies3d.ts) shares its geometries with every
 * other piece of the type; copied into the chunks, a tower's 2,554 pieces were 400 merged meshes and 85 MB of positions. Here,
 * an object whose geometry enough elements share (INSTANCE_FROM) is drawn instead by a batch per material over the whole view,
 * whatever its chunk: in it, one instanced draw per shared geometry (three's InstancedMesh: the geometry itself, not a copy, and
 * a matrix per element).
 *
 * - Each element keeps its objects in the scene as before; only the frame changes, as for the merged meshes: while it is in
 *   its batches it is hidden for the drawing and its instances are shown; when it leaves (lit, changed, hidden) its instances
 *   are left out of the instanced draw and it draws as itself.
 * - A shape's instanced draw holds only the instances shown: each keeps a slot (its matrix kept here), and before a frame the
 *   shapes whose instances changed write the shown ones' matrices one after the other (`frame`), so an instance hidden costs
 *   nothing to draw and the draw's sphere (three culls each shape by it) is that of the instances shown.
 * - An element merged again (moved, rebuilt) has its instances taken out and put back, the batch kept: nothing else is rebuilt.
 * - Lines (edges and silhouettes) are batches too: an InstancedMesh drawn as line segments (three draws any object its flags say
 *   is one, with its instance matrices), the silhouettes' shader placing each segment and both faces' normals by the instance's
 *   matrix.
 * - Far away, an instance's lines are left out as a merged batch's are (mergedLod.ts's limits), per instance by its own size
 *   and distance (its faces are not: a flip of faces draws the sun's shadows again).
 * - The batches are never picked (the elements are): opaque faces and lines only (see-through parts go to the merged drawing's
 *   through batches).
 *
 * Until decision 3590 a batch was one three.js BatchedMesh (one multi-draw for all its instances). ANGLE (Metal on the Mac,
 * Direct3D 11 on Windows) runs a multi-draw as one draw per range, so the stress tower's 42,000 copies of 157 shapes were about
 * 24,000 real draws a frame; one instanced draw per shape makes them a few hundred.
 *
 * localStorage `lapin.instance3d` = '0' turns it off: every copy is merged per chunk as an element built in place is.
 */

import * as THREE from 'three';
import { releaseMaterial } from './materialRelease';
import { batchShown, sizeClassOf, type CameraPose, type LodOptions, poseMoved, type SizeClass } from './mergedLod';
import { pixelsPerMetre, type LodCamera } from './lod';

/**
 * How many elements must share a geometry for it to be drawn as instances. A shape's instances are one draw whatever their
 * number, so what a shape costs is its own draw per pass, and a shape placed a few times already rides in its chunk's batch for
 * that material. So a type placed once to three times merges per chunk as any element does, from four it is instanced. On the
 * user's tower every furniture type is placed 28 times or more (each storey's copy), so 2, 4 or 8 instance the same pieces
 * there (docs/plan-instancing.md, decision 2407).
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

/** One instance of a batch: its element's object, its shape and its slot there. */
export interface InstPlaced { batch: InstBatch; shape: InstShape; id: number; leaf: Leaf }

/**
 * One shared geometry of a batch, drawn by one InstancedMesh. Per slot: taken, its element in (drawn from here), its size on
 * screen lets it be drawn; its element's largest dimension (m), its sphere in the world, its matrix.
 */
export interface InstShape {
  geometry: THREE.BufferGeometry;
  /** The instanced draw (made at the first frame, made again larger when the instances shown outgrow it). */
  mesh: THREE.InstancedMesh | null;
  active: boolean[];
  in: boolean[];
  lodShown: boolean[];
  size: number[];
  sphere: number[];
  matrices: Float32Array;
  /** Slots used so far (the highest + 1), those let go, those taken. */
  slots: number;
  free: number[];
  live: number;
  /** Its instances shown changed: written again before the next frame. */
  dirty: boolean;
}

/** A batch of instances: one material, one kind (faces, lines, silhouettes), over the whole view; a draw per shape. */
export interface InstBatch {
  key: string;
  /** Its shapes' draws (shown or put out together: a capture leaves out the lines). */
  object: THREE.Group;
  material: THREE.Material;
  lines: boolean;
  silhouette: boolean;
  castShadow: boolean;
  receiveShadow: boolean;
  renderOrder: number;
  /** Its shapes, by geometry. */
  shapes: Map<THREE.BufferGeometry, InstShape>;
  /** Its elements are left out of the light's captures (merged3d's `captureSkip`). */
  skip: boolean;
}

/** A material's copy for a batch: the same values, its shader hooks and userData (shared) too; a shared one's own colour or uniforms kept by reference. */
function batchMaterial(m: THREE.Material): THREE.Material {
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
  return c;
}

const MIN_SLOTS = 16;
const box = new THREE.Box3();
const v = new THREE.Vector3();

/** The batches of instances, by key (merged3d.ts's leaf key without its chunk). */
export class MergedInstances {
  readonly batches = new Map<string, InstBatch>();
  /**
   * Every batch's draws under one group: the instanced draws follow one another when a pass walks the scene (the shadows'),
   * so the shared depth material changes its program to instancing and back once a pass, not at each batch.
   */
  readonly root = new THREE.Group();
  private pose: CameraPose | null = null;
  private optionsKey = '';
  private stale = true;
  readonly stats = { instances: 0, linesHidden: 0 };
  private readonly sph = new THREE.Sphere();

  constructor(group: THREE.Group) {
    this.root.name = 'merged-instances';
    this.root.matrixAutoUpdate = false;
    group.add(this.root);
  }

  /** A batch for a key, made from its first leaf (its material, kind, shadows and render order). */
  private batchFor(key: string, leaf: Leaf, skip: boolean): InstBatch {
    let b = this.batches.get(key);
    if (b) return b;
    const lines = (leaf as THREE.LineSegments).isLineSegments === true;
    const object = new THREE.Group();
    object.matrixAutoUpdate = false;
    object.userData.merged = key;
    object.userData.instances = true;
    b = {
      key, object, material: batchMaterial(leaf.material as THREE.Material), lines, silhouette: !!leaf.userData.silhouette,
      castShadow: lines ? false : leaf.castShadow, receiveShadow: leaf.receiveShadow, renderOrder: leaf.renderOrder,
      shapes: new Map(), skip,
    };
    this.batches.set(key, b);
    this.root.add(object);
    return b;
  }

  /** A geometry's shape in a batch, made the first time. */
  private shapeFor(b: InstBatch, g: THREE.BufferGeometry): InstShape {
    let s = b.shapes.get(g);
    if (s) return s;
    s = { geometry: g, mesh: null, active: [], in: [], lodShown: [], size: [], sphere: [], matrices: new Float32Array(MIN_SLOTS * 16), slots: 0, free: [], live: 0, dirty: true };
    b.shapes.set(g, s);
    return s;
  }

  /** An element's leaves added as instances (`size`: its largest dimension, m): where each is. */
  add(entries: { key: string; leaf: Leaf; skip: boolean }[], size: number): InstPlaced[] {
    const out: InstPlaced[] = [];
    for (const { key, leaf, skip } of entries) {
      const b = this.batchFor(key, leaf, skip);
      const s = this.shapeFor(b, leaf.geometry);
      const id = s.free.length ? s.free.pop()! : s.slots++;
      if (s.matrices.length < s.slots * 16) {
        const grown = new Float32Array(Math.max(s.slots, s.matrices.length / 16 * 2) * 16);
        grown.set(s.matrices);
        s.matrices = grown;
      }
      leaf.updateWorldMatrix(true, false);
      s.matrices.set(leaf.matrixWorld.elements, id * 16);
      // Its sphere in the world, for its size on screen and the draw's bounds.
      const sp = this.sph.copy(leaf.geometry.boundingSphere ?? (leaf.geometry.computeBoundingSphere(), leaf.geometry.boundingSphere!)).applyMatrix4(leaf.matrixWorld);
      s.active[id] = true;
      s.in[id] = true;
      s.lodShown[id] = true;
      s.size[id] = size;
      s.sphere[id * 4] = sp.center.x; s.sphere[id * 4 + 1] = sp.center.y; s.sphere[id * 4 + 2] = sp.center.z; s.sphere[id * 4 + 3] = sp.radius;
      s.live++;
      s.dirty = true;
      out.push({ batch: b, shape: s, id, leaf });
    }
    this.stale = true;
    return out;
  }

  /** An element's instances taken out of their batches (a shape left with none is let go, and a batch left with none). */
  remove(placed: readonly InstPlaced[]): void {
    for (const p of placed) {
      const s = p.shape;
      if (!s.active[p.id]) continue;
      s.active[p.id] = false;
      s.in[p.id] = false;
      s.free.push(p.id);
      s.live--;
      s.dirty = true;
      if (s.live === 0) this.dropShape(p.batch, s);
    }
  }

  private dropShape(b: InstBatch, s: InstShape): void {
    if (b.shapes.get(s.geometry) !== s) return;
    b.shapes.delete(s.geometry);
    // The geometry is the copies' (copies3d.ts), not the batch's: only the draw and its matrices are let go.
    if (s.mesh) { b.object.remove(s.mesh); s.mesh.dispose(); s.mesh = null; }
    if (b.shapes.size === 0) this.drop(b);
  }

  private drop(b: InstBatch): void {
    if (this.batches.get(b.key) !== b) return;
    this.batches.delete(b.key);
    for (const s of b.shapes.values()) if (s.mesh) s.mesh.dispose();
    b.shapes.clear();
    this.root.remove(b.object);
    releaseMaterial(b.material);
  }

  /** An element's instances drawn (true) or not (it draws as itself). */
  setIn(placed: readonly InstPlaced[], on: boolean): void {
    for (const p of placed) {
      const s = p.shape;
      if (p.batch.shapes.get(s.geometry) !== s || !s.active[p.id] || s.in[p.id] === on) continue;
      s.in[p.id] = on;
      if (s.lodShown[p.id]) s.dirty = true;
    }
  }

  /** Before a frame: the shapes whose instances shown changed write their matrices again, and their bounds. */
  frame(): void {
    for (const b of this.batches.values()) for (const s of b.shapes.values()) if (s.dirty) this.pack(b, s);
  }

  /** A shape's instances shown, one after the other in its instanced draw (in the order of their slots), and its sphere. */
  private pack(b: InstBatch, s: InstShape): void {
    s.dirty = false;
    let n = 0;
    for (let i = 0; i < s.slots; i++) if (s.active[i] && s.in[i] && s.lodShown[i]) n++;
    let mesh = s.mesh;
    if (n === 0) { if (mesh) mesh.visible = false; return; }
    if (!mesh || mesh.instanceMatrix.count < n) {
      const capacity = Math.max(MIN_SLOTS, n, mesh ? mesh.instanceMatrix.count * 2 : 0, s.live);
      if (mesh) { b.object.remove(mesh); mesh.dispose(); }
      mesh = s.mesh = this.meshFor(b, s.geometry, capacity);
      b.object.add(mesh);
    }
    const dst = mesh.instanceMatrix.array as Float32Array, src = s.matrices, sph = s.sphere;
    box.makeEmpty();
    let k = 0, run = -1;
    // Runs of slots shown copied at once (a batch untouched since it was made is one run).
    for (let i = 0; i <= s.slots; i++) {
      const shown = i < s.slots && s.active[i] && s.in[i] && s.lodShown[i];
      if (shown) {
        if (run < 0) run = i;
        const r = sph[i * 4 + 3];
        box.expandByPoint(v.set(sph[i * 4] - r, sph[i * 4 + 1] - r, sph[i * 4 + 2] - r));
        box.expandByPoint(v.set(sph[i * 4] + r, sph[i * 4 + 1] + r, sph[i * 4 + 2] + r));
      } else if (run >= 0) {
        dst.set(src.subarray(run * 16, i * 16), k * 16);
        k += i - run;
        run = -1;
      }
    }
    mesh.count = n;
    mesh.visible = true;
    const attr = mesh.instanceMatrix;
    attr.clearUpdateRanges();
    attr.addUpdateRange(0, n * 16);
    attr.needsUpdate = true;
    // Its sphere: round the instances shown (each sphere inside it), three's culling and sorting read it.
    const sphere = mesh.boundingSphere ?? (mesh.boundingSphere = new THREE.Sphere());
    box.getCenter(sphere.center);
    let radius = 0;
    for (let i = 0; i < s.slots; i++) {
      if (!(s.active[i] && s.in[i] && s.lodShown[i])) continue;
      const d = Math.hypot(sph[i * 4] - sphere.center.x, sph[i * 4 + 1] - sphere.center.y, sph[i * 4 + 2] - sphere.center.z) + sph[i * 4 + 3];
      if (d > radius) radius = d;
    }
    sphere.radius = radius;
    mesh.boundingBox = null;
  }

  /** A shape's instanced draw: the batch's material, kind, shadows and render order; never picked, culled by its sphere. */
  private meshFor(b: InstBatch, g: THREE.BufferGeometry, capacity: number): THREE.InstancedMesh {
    const mesh = new THREE.InstancedMesh(g, b.material, capacity);
    mesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage);
    mesh.castShadow = b.castShadow;
    mesh.receiveShadow = b.receiveShadow;
    mesh.renderOrder = b.renderOrder;
    mesh.raycast = NO_RAYCAST;
    mesh.matrixAutoUpdate = false;
    mesh.frustumCulled = true;
    mesh.userData.merged = b.key;
    mesh.userData.instances = true;
    if (b.lines) {
      // three draws an object as line segments by its flags, and any InstancedMesh by its instance matrices.
      Object.assign(mesh, { isMesh: false, isLine: true, isLineSegments: true });
      if (b.silhouette) mesh.userData.silhouette = true;
    }
    return mesh;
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
    // One probe for every instance (not an object per instance per moving frame: forum topic 391, decision 4250).
    const probe: { lines: boolean; sizeClass: SizeClass } = { lines: true, sizeClass: 2 };
    for (const b of this.batches.values()) {
      // Faces are not left out per instance: some piece's faces would flip at nearly every move, each flip drawing the sun's
      // shadows again (Realistic on the stress tower: a whole pass more of triangles a frame). A chunk's batch, whose biggest
      // element decides, left them out only when the whole chunk was specks.
      if (!b.lines) continue;
      for (const s of b.shapes.values()) {
        for (let i = 0; i < s.slots; i++) {
          if (!s.active[i]) continue;
          count++;
          c[0] = s.sphere[i * 4]; c[1] = s.sphere[i * 4 + 1]; c[2] = s.sphere[i * 4 + 2];
          const px = s.size[i] * pixelsPerMetre(cam, c, s.sphere[i * 4 + 3]);
          probe.sizeClass = sizeClassOf(s.size[i]);
          const shown = batchShown(fresh || s.lodShown[i], px, probe, o);
          if (!shown) lines++;
          if (shown === s.lodShown[i]) continue;
          s.lodShown[i] = shown;
          if (s.in[i]) s.dirty = true;
        }
      }
    }
    this.stats.instances = count;
    this.stats.linesHidden = lines;
    // Lines cast no shadow: nothing to draw again but the frame itself (drawn anyway while the camera moves).
    return false;
  }

  /** The batches or the options changed: the next relevel looks again whatever the camera did. */
  invalidate(): void { this.stale = true; }

  /** How many draws the batches make: one instanced draw per shape. */
  draws(): number {
    let n = 0;
    for (const b of this.batches.values()) n += b.shapes.size;
    return n;
  }

  /** How many instances the batches draw now (taken, in, and shown by their size on screen). */
  shown(): number {
    let n = 0;
    for (const b of this.batches.values()) for (const s of b.shapes.values()) for (let i = 0; i < s.slots; i++) if (s.active[i] && s.in[i] && s.lodShown[i]) n++;
    return n;
  }

  /** An instance's matrix (as kept: 32-bit floats, as the graphics chip reads them). */
  matrixAt(p: InstPlaced, m: THREE.Matrix4): THREE.Matrix4 { return m.fromArray(p.shape.matrices, p.id * 16); }

  /** The instanced draws made so far (a capture puts out their glow). */
  *objects(): IterableIterator<THREE.InstancedMesh> {
    for (const b of this.batches.values()) for (const s of b.shapes.values()) if (s.mesh) yield s.mesh;
  }

  dispose(): void {
    for (const b of [...this.batches.values()]) this.drop(b);
    this.root.removeFromParent();
  }
}
