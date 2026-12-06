/**
 * The 3D view's elements drawn merged (forum topic 391, decision 1206; docs/plan-instancing.md, "Merged drawing").
 *
 * Every element stays in the scene as it was built (meshOf): its own meshes and edges, picked, highlighted, hidden, given
 * looks and carried by the tools exactly as before, and drawn whenever it is not merged. What changes is only what the
 * frame draws: the elements whose drawn objects are plain (one material each, no level of detail, nothing lit, no hook of
 * their own) are copied, in world coordinates, into a few merged meshes and line sets, one per material and part of the
 * model (a chunk: a band of 6 m in height by 48 m cells in plan, so an edit or a storey's change merges a chunk again, not
 * the model). While the scene is drawn (`scene.onBeforeRender` to `onAfterRender`) the merged elements are hidden and the
 * merged meshes shown; outside it, the scene is as it was, so every reader of the scene (picking, snaps, the tools, the
 * path tracer's scene, region selection, fit) sees the elements themselves.
 *
 * How it keeps up: each merged element's state (what is visible in it, its materials, their colours, glow and opacity, its
 * place) is recorded when it is merged. After any change but the camera's (`stale`), the next frame compares: an element
 * that changed leaves its merged meshes at once (its index ranges made degenerate, a small upload) and draws as itself; if
 * it comes back as it was (a highlight undone) it returns the same way. One that stays changed and could be merged again,
 * or an element added or rebuilt, merges its chunk again a moment later, a chunk at a time between frames.
 */

import * as THREE from 'three';

/** A chunk's size: a band of height and a cell in plan (m). */
export const CHUNK_Z = 6;
export const CHUNK_XY = 48;
/** How long an element must stay changed before its chunk is merged again with it (ms). */
export const SETTLE_MS = 800;
/** How long after the last change the chunks are merged again (ms), and the work done between two frames (ms). */
export const DEBOUNCE_MS = 150;
const SLICE_MS = 24;

let wanted: boolean | null = null;
/** Merging on, unless turned off for this browser (localStorage `lapin.merge3d` = '0': every element drawn as itself, as before). */
export function mergeWanted(): boolean {
  if (wanted === null) { try { wanted = globalThis.localStorage?.getItem('lapin.merge3d') !== '0'; } catch { wanted = true; } }
  return wanted;
}

/** An element's object as the view keeps it. */
export interface MergeEntry { object: THREE.Object3D }

type Leaf = THREE.Mesh | THREE.LineSegments;
interface Placed { leaf: Leaf; batch: Batch; start: number; count: number }

interface Rec {
  id: string;
  object: THREE.Object3D;
  chunk: string;
  /** Where its objects lie in the merged meshes while it is merged. */
  placed: Placed[];
  /** Its state when merged (null: not merged), and when last looked at. */
  baked: number[] | null;
  seen: number[] | null;
  /** In the merged meshes and drawn from them (true), or drawn as itself. */
  in: boolean;
  /** Since when its state has stayed as `seen` while different from `baked` (null: not waiting). */
  since: number | null;
}

export interface Batch {
  key: string;
  chunk: string;
  object: THREE.Mesh | THREE.LineSegments;
  /** The merged index as built, to give a returning element its triangles or segments back. */
  pristine: Uint32Array;
  /** Whether the material is the batch's own (a copy) or a shared one (the edges'). */
  ownMaterial: boolean;
}

const NO_RAYCAST = () => undefined;
const BASE_BEFORE = THREE.Object3D.prototype.onBeforeRender;

/** Small numbers for objects (materials, textures, functions) in keys and states. */
const ids = new WeakMap<object, number>();
let nextId = 1;
const idOf = (o: object): number => { let n = ids.get(o); if (n === undefined) { n = nextId++; ids.set(o, n); } return n; };

const SKIP = new Set(['uuid', 'id', 'name', 'version', 'userData', '_listeners', 'isMaterial', 'type']);
const KEEP_OUT = new Set(['own', 'look', 'lampGlowKey']);

/** What a material draws, as a key: every own value (colours, numbers, textures by identity), not its name or version. */
export function materialKey(m: THREE.Material): string {
  if (m.userData.shared) return `S${idOf(m)}`;
  const out: (string | number)[] = [m.type];
  const rec = m as unknown as Record<string, unknown>;
  for (const k of Object.keys(rec).sort()) {
    if (SKIP.has(k)) continue;
    const v = rec[k];
    if (v === null || v === undefined) out.push(k, 'n');
    else if (typeof v === 'number' || typeof v === 'boolean' || typeof v === 'string') out.push(k, typeof v === 'number' ? Math.round(v * 1e5) / 1e5 : String(v));
    else if ((v as THREE.Color).isColor) out.push(k, (v as THREE.Color).getHex());
    else if ((v as THREE.Vector2).isVector2) out.push(k, (v as THREE.Vector2).x, (v as THREE.Vector2).y);
    else if ((v as THREE.Euler).isEuler) out.push(k, (v as THREE.Euler).x, (v as THREE.Euler).y, (v as THREE.Euler).z, (v as THREE.Euler).order);
    else if (typeof v === 'function' || (v as THREE.Texture).isTexture || Array.isArray(v)) out.push(k, typeof v === 'object' && Array.isArray(v) && v.length === 0 ? 'e' : idOf(v as object));
    else { try { out.push(k, JSON.stringify(v)); } catch { out.push(k, idOf(v as object)); } }
  }
  const ud = Object.entries(m.userData).filter(([k]) => !KEEP_OUT.has(k));
  if (ud.length) out.push('ud', JSON.stringify(ud));
  return out.join('|');
}

/** A material's copy for a batch: the same values, its shader hooks too. */
function copyMaterial(m: THREE.Material): THREE.Material {
  const c = m.clone();
  if (Object.prototype.hasOwnProperty.call(m, 'onBeforeCompile')) c.onBeforeCompile = m.onBeforeCompile;
  if (Object.prototype.hasOwnProperty.call(m, 'customProgramCacheKey')) c.customProgramCacheKey = m.customProgramCacheKey;
  c.userData.merged = true;
  return c;
}

/** An element with levels of detail (lod.ts) merges its finest level if it has no more triangles than this; above, it draws as itself. */
export const LOD_MERGE_TRIANGLES = 60_000;

/**
 * A level of detail's group (meshOf): the finest (the first of its parent's levels) is what a merged element draws, whichever
 * level the camera shows now; the coarser ones are left out. `undefined`: not a level.
 */
function level(o: THREE.Object3D): 'finest' | 'coarser' | undefined {
  if (!o.userData.lodLevel) return undefined;
  return o.parent?.children.find((c) => c.userData.lodLevel) === o ? 'finest' : 'coarser';
}

/** The objects an element draws, when they can all be merged; null when one of them cannot (the element draws as itself). */
export function mergeable(object: THREE.Object3D): Leaf[] | null {
  if (!object.visible) return null;
  const leaves: Leaf[] = [];
  const stack: THREE.Object3D[] = [object];
  let triangles = 0;
  while (stack.length) {
    const c = stack.pop()!;
    const lv = level(c);
    if (lv === 'coarser' || (!c.visible && lv !== 'finest')) continue;
    if (c.userData.lit || c.onBeforeRender !== BASE_BEFORE) return null;
    const x = c as THREE.Object3D & { isMesh?: boolean; isLine?: boolean; isLineSegments?: boolean; isPoints?: boolean; isSprite?: boolean; isInstancedMesh?: boolean; isLineSegments2?: boolean; isSkinnedMesh?: boolean; isBatchedMesh?: boolean };
    if (x.isPoints || x.isSprite || x.isInstancedMesh || x.isLineSegments2 || x.isSkinnedMesh || x.isBatchedMesh || (x.isLine && !x.isLineSegments)) return null;
    if (x.isMesh || x.isLineSegments) {
      const leaf = c as Leaf;
      const mat = leaf.material;
      if (Array.isArray(mat) || !mat) return null;
      if (mat.visible) {
        const g = leaf.geometry;
        const pos = g?.getAttribute('position') as THREE.BufferAttribute | undefined;
        if (!pos || (pos as unknown as THREE.InterleavedBufferAttribute).isInterleavedBufferAttribute || pos.itemSize !== 3 || g.drawRange.start !== 0 || Number.isFinite(g.drawRange.count) || Object.keys(g.morphAttributes).length) return null;
        if (mat.clippingPlanes?.length || (mat as THREE.LineBasicMaterial & { isLineMaterial?: boolean }).isLineMaterial) return null;
        if (x.isMesh) {
          const n = g.getAttribute('normal') as THREE.BufferAttribute | undefined;
          if (!n || (n as unknown as THREE.InterleavedBufferAttribute).isInterleavedBufferAttribute || n.count !== pos.count) return null;
          const uv = g.getAttribute('uv') as THREE.BufferAttribute | undefined;
          if (uv && ((uv as unknown as THREE.InterleavedBufferAttribute).isInterleavedBufferAttribute || uv.itemSize !== 2)) return null;
        }
        if (pos.count) { leaves.push(leaf); if (x.isMesh) triangles += (g.index ? g.index.count : pos.count) / 3; }
      }
    }
    for (const k of c.children) stack.push(k);
  }
  if (object.userData.lods && triangles > LOD_MERGE_TRIANGLES) return null;
  return leaves;
}

/** An element's drawn state, as numbers: what is visible in it, its materials and their colours, glow and opacity, its place. */
export function stateOf(object: THREE.Object3D, out: number[] = []): number[] {
  out.length = 0;
  const w = object.matrixWorld.elements;
  for (let i = 0; i < 16; i++) out.push(w[i]);
  const stack: THREE.Object3D[] = [object];
  while (stack.length) {
    const c = stack.pop()!;
    // The level the camera shows is not the element's state: the finest is what it merges as.
    const lv = level(c);
    if (lv === 'coarser') continue;
    out.push(lv === 'finest' ? 1 : c.visible ? 1 : 0, c.children.length, c.userData.lit ? 1 : 0);
    const m = (c as THREE.Mesh).material as THREE.Material | THREE.Material[] | undefined;
    if (m && !Array.isArray(m)) {
      const s = m as THREE.MeshStandardMaterial;
      out.push(idOf(m), m.visible ? 1 : 0, m.opacity, m.transparent ? 1 : 0, (c as THREE.Mesh).castShadow ? 1 : 0, (c as THREE.Mesh).geometry ? idOf((c as THREE.Mesh).geometry) : 0);
      if (s.color) out.push(s.color.r, s.color.g, s.color.b);
      if (s.emissive) out.push(s.emissive.r, s.emissive.g, s.emissive.b, s.emissiveIntensity);
      out.push(s.map ? idOf(s.map) : 0);
    } else if (m) out.push(-1);
    for (const k of c.children) stack.push(k);
  }
  return out;
}

const same = (a: number[] | null, b: number[]): boolean => {
  if (!a || a.length !== b.length) return false;
  for (let i = 0; i < a.length; i++) if (a[i] !== b[i]) return false;
  return true;
};

/** The chunk an element falls in, by the middle of its box. */
export function chunkOf(object: THREE.Object3D): string {
  const box = new THREE.Box3().setFromObject(object);
  if (box.isEmpty()) return 'none';
  const c = box.getCenter(new THREE.Vector3());
  return `${Math.floor(c.z / CHUNK_Z)}:${Math.floor(c.x / CHUNK_XY)}:${Math.floor(c.y / CHUNK_XY)}`;
}

/** One batch built from its leaves: positions (and normals, coordinates) in world space, the index offset per leaf. */
export function buildBatch(key: string, chunk: string, leaves: Leaf[]): { batch: Batch; ranges: { start: number; count: number }[] } {
  const lines = !(leaves[0] as THREE.Mesh).isMesh || (leaves[0] as THREE.LineSegments).isLineSegments === true;
  let verts = 0, idx = 0;
  const uvs = !lines && leaves.every((l) => !!l.geometry.getAttribute('uv'));
  for (const l of leaves) {
    const g = l.geometry;
    const n = g.getAttribute('position').count;
    verts += n;
    idx += g.index ? g.index.count : n;
  }
  const pos = new Float32Array(verts * 3);
  const nor = lines ? null : new Float32Array(verts * 3);
  const uv = uvs ? new Float32Array(verts * 2) : null;
  const index = new Uint32Array(idx);
  const ranges: { start: number; count: number }[] = [];
  const v = new THREE.Vector3();
  const nm = new THREE.Matrix3();
  let vo = 0, io = 0;
  for (const l of leaves) {
    l.updateWorldMatrix(true, false);
    const g = l.geometry;
    const p = g.getAttribute('position') as THREE.BufferAttribute;
    const n = p.count;
    const m = l.matrixWorld;
    const identity = m.equals(IDENTITY);
    for (let i = 0; i < n; i++) {
      v.fromBufferAttribute(p, i);
      if (!identity) v.applyMatrix4(m);
      pos[(vo + i) * 3] = v.x; pos[(vo + i) * 3 + 1] = v.y; pos[(vo + i) * 3 + 2] = v.z;
    }
    if (nor) {
      const na = g.getAttribute('normal') as THREE.BufferAttribute;
      if (!identity) nm.getNormalMatrix(m);
      for (let i = 0; i < n; i++) {
        v.fromBufferAttribute(na, i);
        if (!identity) v.applyMatrix3(nm).normalize();
        nor[(vo + i) * 3] = v.x; nor[(vo + i) * 3 + 1] = v.y; nor[(vo + i) * 3 + 2] = v.z;
      }
    }
    if (uv) {
      const ua = g.getAttribute('uv') as THREE.BufferAttribute;
      for (let i = 0; i < n; i++) { uv[(vo + i) * 2] = ua.getX(i); uv[(vo + i) * 2 + 1] = ua.getY(i); }
    }
    const start = io;
    if (g.index) { const a = g.index; for (let i = 0; i < a.count; i++) index[io++] = a.getX(i) + vo; }
    else for (let i = 0; i < n; i++) index[io++] = vo + i;
    ranges.push({ start, count: io - start });
    vo += n;
  }
  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.BufferAttribute(pos, 3));
  if (nor) geo.setAttribute('normal', new THREE.BufferAttribute(nor, 3));
  if (uv) geo.setAttribute('uv', new THREE.BufferAttribute(uv, 2));
  geo.setIndex(new THREE.BufferAttribute(index, 1));
  geo.computeBoundingBox();
  geo.computeBoundingSphere();
  const first = leaves[0];
  const shared = !!first.material && !Array.isArray(first.material) && !!(first.material as THREE.Material).userData.shared;
  const material = shared ? first.material as THREE.Material : copyMaterial(first.material as THREE.Material);
  const object = lines ? new THREE.LineSegments(geo, material) : new THREE.Mesh(geo, material);
  object.castShadow = first.castShadow;
  object.receiveShadow = first.receiveShadow;
  object.renderOrder = first.renderOrder;
  object.raycast = NO_RAYCAST;
  object.matrixAutoUpdate = false;
  object.userData.merged = key;
  return { batch: { key, chunk, object, pristine: index.slice(), ownMaterial: !shared }, ranges };
}
const IDENTITY = new THREE.Matrix4();

/** A leaf's key: its chunk, kind, material and how it casts and takes shadows. */
function leafKey(chunk: string, l: Leaf): string {
  const lines = (l as THREE.LineSegments).isLineSegments === true;
  const uv = !lines && !!l.geometry.getAttribute('uv');
  return `${chunk}#${lines ? 'L' : uv ? 'MU' : 'M'}#${l.castShadow ? 1 : 0}${l.receiveShadow ? 1 : 0}${l.renderOrder}#${materialKey(l.material as THREE.Material)}`;
}

/** The merged drawing of the view's elements. */
export class MergedLayer {
  readonly group = new THREE.Group();
  readonly records = new Map<string, Rec>();
  readonly batches = new Map<string, Batch>();
  private readonly chunks = new Map<string, Set<string>>();
  private readonly dirty = new Set<string>();
  private timer: ReturnType<typeof setTimeout> | null = null;
  private stale_ = true;
  private hidden: THREE.Object3D[] = [];
  private enabled_ = true;
  private scratch: number[] = [];
  private lastFull = 0;
  /** What the last rebuild and the last frame did, for the run's measures and the tests. */
  readonly stats = { merged: 0, alone: 0, batches: 0, rebuildMs: 0, left: 0 };

  /** `changed`: drawn again (a chunk merged anew); `now`: the clock (the tests' own). */
  constructor(private readonly changed: () => void, private readonly now: () => number = () => performance.now()) {
    this.group.name = 'merged-elements';
    this.group.visible = false;
    this.group.matrixAutoUpdate = false;
  }

  get enabled(): boolean { return this.enabled_; }
  /** Off: every element draws as itself (the merged meshes kept, not drawn); on again: merged as they were, changes looked at. */
  set enabled(on: boolean) {
    if (on === this.enabled_) return;
    this.enabled_ = on;
    this.stale_ = true;
    if (on) this.schedule();
  }

  /** Something but the camera changed: the next frame compares the merged elements' states. */
  stale(): void { this.stale_ = true; }

  /** The view's elements now: those added or rebuilt (a new object) merged a moment later, those gone taken out. */
  sync(live: ReadonlyMap<string, MergeEntry>): void {
    for (const [id, r] of this.records) {
      const e = live.get(id);
      if (e && e.object === r.object) continue;
      this.drop(r);
    }
    for (const [id, e] of live) {
      if (this.records.has(id)) continue;
      const chunk = chunkOf(e.object);
      const r: Rec = { id, object: e.object, chunk, placed: [], baked: null, seen: null, in: false, since: null };
      this.records.set(id, r);
      let set = this.chunks.get(chunk);
      if (!set) this.chunks.set(chunk, (set = new Set()));
      set.add(id);
      this.dirty.add(chunk);
    }
    this.stale_ = true;
    this.schedule();
  }

  private drop(r: Rec): void {
    if (r.in) this.leave(r);
    this.records.delete(r.id);
    this.chunks.get(r.chunk)?.delete(r.id);
    this.dirty.add(r.chunk);
  }

  /** Its ranges made degenerate: the merged meshes draw nothing of it. */
  private leave(r: Rec): void {
    for (const p of r.placed) {
      const a = p.batch.object.geometry.index!;
      const arr = a.array as Uint32Array;
      arr.fill(arr[p.start], p.start, p.start + p.count);
      a.addUpdateRange(p.start, p.count);
      a.needsUpdate = true;
    }
    r.in = false;
    this.stats.left++;
  }

  /** Its ranges as built: drawn from the merged meshes again. */
  private back(r: Rec): void {
    for (const p of r.placed) {
      const a = p.batch.object.geometry.index!;
      (a.array as Uint32Array).set(p.batch.pristine.subarray(p.start, p.start + p.count), p.start);
      a.addUpdateRange(p.start, p.count);
      a.needsUpdate = true;
    }
    r.in = true;
  }

  /** The merged elements' states compared with what they were merged as (after a change, or now and then while turning). */
  check(): void {
    const t = this.now();
    this.stale_ = false;
    this.lastFull = t;
    let wait = false;
    for (const r of this.records.values()) {
      const s = stateOf(r.object, this.scratch);
      if (r.in) {
        if (same(r.baked, s)) continue;
        this.leave(r);
        r.seen = s.slice();
        r.since = t;
        wait = true;
        continue;
      }
      if (r.baked && r.placed.length && same(r.baked, s)) { this.back(r); r.seen = r.baked; r.since = null; continue; }
      if (!same(r.seen, s)) { r.seen = s.slice(); r.since = t; wait = true; continue; }
      if (r.since === null) continue;
      if (t - r.since < SETTLE_MS) { wait = true; continue; }
      r.since = null;
      // Settled as it is now: merged again with its chunk, when it can be (a lit or a level-of-detail element cannot).
      if (mergeable(r.object)?.length) this.dirty.add(r.chunk);
    }
    this.count();
    if (this.dirty.size || wait) this.schedule(wait && !this.dirty.size ? SETTLE_MS : DEBOUNCE_MS);
  }

  private schedule(ms = DEBOUNCE_MS): void {
    if (this.timer !== null) clearTimeout(this.timer);
    this.timer = setTimeout(() => { this.timer = null; this.tick(); }, ms);
  }

  /** Dirty chunks merged again, a slice of time at a time; the view drawn after each slice. */
  tick(budget = SLICE_MS): void {
    if (!this.enabled_) return;
    // A state that waited may have settled: looked at again first.
    if (!this.dirty.size) { this.check(); if (!this.dirty.size) return; }
    const t0 = this.now();
    for (const chunk of [...this.dirty]) {
      this.dirty.delete(chunk);
      this.rebuild(chunk);
      if (this.now() - t0 > budget) break;
    }
    this.stats.rebuildMs = this.now() - t0;
    this.count();
    if (this.dirty.size) this.schedule(0);
    this.changed();
  }

  /** A chunk's batches made again from its mergeable elements as they are now. */
  rebuild(chunk: string): void {
    for (const [k, b] of this.batches) if (b.chunk === chunk) { this.disposeBatch(b); this.batches.delete(k); }
    const members = this.chunks.get(chunk);
    const byKey = new Map<string, { leaf: Leaf; rec: Rec }[]>();
    for (const id of members ?? []) {
      const r = this.records.get(id)!;
      r.placed = []; r.in = false; r.baked = null; r.since = null;
      r.object.updateWorldMatrix(true, true);
      const leaves = mergeable(r.object);
      r.seen = stateOf(r.object);
      if (!leaves?.length) continue;
      for (const l of leaves) {
        const k = leafKey(chunk, l);
        const list = byKey.get(k);
        if (list) list.push({ leaf: l, rec: r }); else byKey.set(k, [{ leaf: l, rec: r }]);
      }
      r.baked = r.seen;
      r.in = true;
    }
    for (const [k, list] of byKey) {
      const { batch, ranges } = buildBatch(k, chunk, list.map((x) => x.leaf));
      this.batches.set(k, batch);
      this.group.add(batch.object);
      list.forEach((x, i) => x.rec.placed.push({ leaf: x.leaf, batch, start: ranges[i].start, count: ranges[i].count }));
    }
    // The merged elements' own buffers let go on the graphics chip (kept in memory for picking; sent again if one draws alone).
    for (const id of members ?? []) {
      const r = this.records.get(id)!;
      if (r.in) for (const p of r.placed) p.leaf.geometry.dispose();
    }
    if (!members?.size) this.chunks.delete(chunk);
  }

  private count(): void {
    let merged = 0, alone = 0;
    for (const r of this.records.values()) if (r.in) merged++; else alone++;
    this.stats.merged = merged; this.stats.alone = alone; this.stats.batches = this.batches.size;
  }

  private disposeBatch(b: Batch): void {
    this.group.remove(b.object);
    b.object.geometry.dispose();
    if (b.ownMaterial) (b.object.material as THREE.Material).dispose();
  }

  /** Before the scene is drawn: the merged elements hidden, the merged meshes shown (states compared first when stale). */
  before(): void {
    if (!this.enabled_ || !this.batches.size) return;
    if (this.stale_ || this.now() - this.lastFull > 1000) this.check();
    for (const r of this.records.values()) {
      if (!r.in) continue;
      // Hidden just for this drawing (a capture's): out of the merged meshes too, back when it shows again.
      if (!r.object.visible) { this.leave(r); r.seen = null; r.since = null; continue; }
      r.object.visible = false;
      this.hidden.push(r.object);
    }
    this.group.visible = true;
  }

  /** After it is drawn: the scene as it was. */
  after(): void {
    for (const o of this.hidden) o.visible = true;
    this.hidden.length = 0;
    this.group.visible = false;
  }

  /** Hooked on a scene: every drawing of it (the view, its passes, its shadows) draws the merged meshes. */
  attach(scene: THREE.Scene): void {
    const b = scene.onBeforeRender, a = scene.onAfterRender;
    scene.onBeforeRender = (...x) => { this.before(); b.apply(scene, x); };
    scene.onAfterRender = (...x) => { a.apply(scene, x); this.after(); };
    scene.add(this.group);
  }

  /** How many draws the merged meshes make (those with something in them). */
  draws(): number { return this.batches.size; }

  dispose(): void {
    if (this.timer !== null) clearTimeout(this.timer);
    this.timer = null;
    for (const b of this.batches.values()) this.disposeBatch(b);
    this.batches.clear();
    this.records.clear();
    this.chunks.clear();
    this.dirty.clear();
    this.group.removeFromParent();
  }
}
