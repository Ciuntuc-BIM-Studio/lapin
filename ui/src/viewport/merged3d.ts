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
import { MergeRunner, mergeParts, type MergeBatchRequest, type MergedArrays, type PartArrays } from './mergeArrays';
import { MergedLod, sizeClassOf, type CameraPose, type LodBatch, type LodOptions, type SizeClass } from './mergedLod';
import type { LodCamera } from './lod';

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
/** The switch set from here (the render guard's, scripts/render-guard.mjs: null reads localStorage again). */
export function setMergeWanted(on: boolean | null): void { wanted = on; }

let seeThrough: boolean | null = null;
/**
 * See-through faces and lines (blended: X-ray, glass, faded phases) merged too, only when asked for on this browser
 * (localStorage `lapin.merge3dTransparent` = '1'). By default each draws as itself: three sorts blended objects back to front
 * one by one, and a batch of many is sorted as one, so where see-through faces of different colours overlap the picture
 * changes (the render guard measured it in X-ray, decision 1208). Opaque parts of the same element stay merged.
 */
export function mergeSeeThrough(): boolean {
  if (seeThrough === null) { try { seeThrough = globalThis.localStorage?.getItem('lapin.merge3dTransparent') === '1'; } catch { seeThrough = false; } }
  return seeThrough;
}
export function setMergeSeeThrough(on: boolean | null): void { seeThrough = on; }

/** The leaves mergeable() found, and whether the element also has parts drawn as themselves (see-through ones). */
export type Mergeable = Leaf[] & { partial?: boolean };

/** An element's object as the view keeps it. */
export interface MergeEntry { object: THREE.Object3D }

/** A chunk's elements as gathered for a merge: each with its state and drawn objects, and the objects by batch key. */
interface Gathered {
  members: { rec: Rec; state: number[]; leaves: Mergeable | null }[];
  byKey: Map<string, { leaf: THREE.Mesh | THREE.LineSegments; rec: Rec }[]>;
  /** Per batch key, its biggest element's largest dimension (m). */
  size: Map<string, number>;
}

type Leaf = THREE.Mesh | THREE.LineSegments;
interface Placed { leaf: Leaf; batch: Batch; start: number; count: number }

interface Rec {
  id: string;
  object: THREE.Object3D;
  chunk: string;
  /** Its largest dimension (m), for its size class (mergedLod.ts, decision 1207). */
  size: number;
  /** Left out of the light's captures (rooms, openings, annotations: `captureSkip`), merged into batches of its own. */
  skip: boolean;
  /** Where its objects lie in the merged meshes while it is merged. */
  placed: Placed[];
  /** Some of its parts draw as themselves (see-through ones): its merged parts are hidden one by one, not the element. */
  partial: boolean;
  /** Its state when merged (null: not merged), and when last looked at. */
  baked: number[] | null;
  seen: number[] | null;
  /** In the merged meshes and drawn from them (true), or drawn as itself. */
  in: boolean;
  /** Since when its state has stayed as `seen` while different from `baked` (null: not waiting). */
  since: number | null;
}

export interface Batch extends LodBatch {
  key: string;
  chunk: string;
  object: THREE.Mesh | THREE.LineSegments;
  /** The merged index as built, to give a returning element its triangles or segments back (16-bit when it fits). */
  pristine: Uint16Array | Uint32Array;
  /** Whether the material is the batch's own (a copy) or a shared one (the edges'). */
  ownMaterial: boolean;
  /** Its elements are left out of the light's captures (`MergedLayer.captureSkip`). */
  skip: boolean;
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
  if (ud.length) out.push('ud', keyOf(ud, 0));
  return out.join('|');
}

/**
 * A value of a material's userData as a key: plain values as they are, textures and other three objects by identity. Not
 * JSON.stringify: a texture's toJSON draws its whole picture into a data URL (a roughness map's surface, a diagram's own map).
 */
function keyOf(v: unknown, depth: number): string {
  if (v === null || v === undefined) return 'n';
  if (typeof v === 'number') return String(Math.round(v * 1e5) / 1e5);
  if (typeof v === 'string' || typeof v === 'boolean') return JSON.stringify(v);
  if (typeof v === 'function') return `f${idOf(v)}`;
  if (typeof v !== 'object') return String(v);
  const o = v as Record<string, unknown> & { isTexture?: boolean; isColor?: boolean; getHex?: () => number };
  if (o.isColor && o.getHex) return `c${o.getHex()}`;
  if (o.isTexture || depth > 4 || ArrayBuffer.isView(o)) return `o${idOf(o)}`;
  if (Array.isArray(o)) return `[${o.map((x) => keyOf(x, depth + 1)).join(',')}]`;
  const proto = Object.getPrototypeOf(o);
  if (proto !== Object.prototype && proto !== null) return `o${idOf(o)}`;
  return `{${Object.keys(o).sort().map((k) => `${k}:${keyOf(o[k], depth + 1)}`).join(',')}}`;
}

/** A material's copy for a batch: the same values, its shader hooks too. */
function copyMaterial(m: THREE.Material): THREE.Material {
  // Its userData shared by reference, not copied through JSON as three's copy does: the textures kept there (the diagram's
  // own map, diagram.ts; a roughness map's surface, textures.ts) stay textures. Copied through JSON they became plain
  // objects, which flatTextures put back as the batch's map on leaving the Diagram display, and three threw on drawing it
  // (found by the render guard, decision 1208); and each texture was drawn into a data URL on the way.
  const ud = m.userData;
  m.userData = {};
  let c: THREE.Material;
  try { c = m.clone(); } finally { m.userData = ud; }
  c.userData = { ...ud, merged: true };
  if (Object.prototype.hasOwnProperty.call(m, 'onBeforeCompile')) c.onBeforeCompile = m.onBeforeCompile;
  if (Object.prototype.hasOwnProperty.call(m, 'customProgramCacheKey')) c.customProgramCacheKey = m.customProgramCacheKey;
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
export function mergeable(object: THREE.Object3D): Mergeable | null {
  if (!object.visible) return null;
  const leaves: Mergeable = [];
  const blended = mergeSeeThrough();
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
        if (pos.count) {
          // See-through: drawn as itself, sorted with the others (mergeSeeThrough).
          if (mat.transparent && !blended) leaves.partial = true;
          else { leaves.push(leaf); if (x.isMesh) triangles += (g.index ? g.index.count : pos.count) / 3; }
        }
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

/** The chunk an element falls in, by the middle of its box, and its largest dimension (m). */
export function placeOf(object: THREE.Object3D): { chunk: string; size: number } {
  const box = new THREE.Box3().setFromObject(object);
  if (box.isEmpty()) return { chunk: 'none', size: 0 };
  const c = box.getCenter(new THREE.Vector3());
  const d = box.getSize(new THREE.Vector3());
  return { chunk: `${Math.floor(c.z / CHUNK_Z)}:${Math.floor(c.x / CHUNK_XY)}:${Math.floor(c.y / CHUNK_XY)}`, size: Math.max(d.x, d.y, d.z) };
}

/** The chunk an element falls in, by the middle of its box. */
export function chunkOf(object: THREE.Object3D): string { return placeOf(object).chunk; }

/** An attribute's values as a plain float array (the attribute's own when it is one, else a copy). */
function floats(a: THREE.BufferAttribute): Float32Array {
  const arr = a.array;
  if (arr instanceof Float32Array && !a.normalized && arr.length === a.count * a.itemSize) return arr;
  const out = new Float32Array(a.count * a.itemSize);
  for (let i = 0; i < a.count; i++) for (let k = 0; k < a.itemSize; k++) out[i * a.itemSize + k] = a.getComponent(i, k);
  return out;
}

/** A view into a bigger buffer copied, so the structured clone sends only its own bytes to the worker. */
const own = <T extends Float32Array | Uint16Array | Uint32Array>(a: T): T => (a.byteOffset !== 0 || a.byteLength !== a.buffer.byteLength ? a.slice() as T : a);

/** A leaf's arrays and its world matrix, for mergeParts (`send`: copied out of shared buffers, for the worker). */
function partOf(l: Leaf, lines: boolean, uv: boolean, send = false): PartArrays {
  l.updateWorldMatrix(true, false);
  const g = l.geometry;
  const pick = <T extends Float32Array | Uint16Array | Uint32Array>(a: T): T => (send ? own(a) : a);
  const position = pick(floats(g.getAttribute('position') as THREE.BufferAttribute));
  const normal = lines ? null : pick(floats(g.getAttribute('normal') as THREE.BufferAttribute));
  const tex = uv ? pick(floats(g.getAttribute('uv') as THREE.BufferAttribute)) : null;
  let index: Uint16Array | Uint32Array | null = null;
  if (g.index) {
    const a = g.index.array;
    index = pick(a instanceof Uint16Array || a instanceof Uint32Array ? a : Uint32Array.from(a as ArrayLike<number>));
  }
  return { position, normal, uv: tex, index, matrix: l.matrixWorld.equals(IDENTITY) ? null : l.matrixWorld.elements.slice() };
}

/** Whether a batch of these leaves is lines, and whether it keeps texture coordinates. */
function kindOf(leaves: readonly Leaf[]): { lines: boolean; uv: boolean } {
  const lines = !(leaves[0] as THREE.Mesh).isMesh || (leaves[0] as THREE.LineSegments).isLineSegments === true;
  return { lines, uv: !lines && leaves.every((l) => !!l.geometry.getAttribute('uv')) };
}

/** One batch made from its leaves' merged arrays (mergeArrays.ts, here or in the worker). */
export function batchFrom(key: string, chunk: string, leaves: readonly Leaf[], a: MergedArrays, size = Infinity): { batch: Batch; ranges: { start: number; count: number }[] } {
  const { lines } = kindOf(leaves);
  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.BufferAttribute(a.position, 3));
  if (a.normal) geo.setAttribute('normal', new THREE.BufferAttribute(a.normal, 3));
  if (a.uv) geo.setAttribute('uv', new THREE.BufferAttribute(a.uv, 2));
  geo.setIndex(new THREE.BufferAttribute(a.index, 1));
  geo.boundingBox = new THREE.Box3(new THREE.Vector3(a.box[0], a.box[1], a.box[2]), new THREE.Vector3(a.box[3], a.box[4], a.box[5]));
  geo.boundingSphere = new THREE.Sphere(new THREE.Vector3(a.sphere[0], a.sphere[1], a.sphere[2]), a.sphere[3]);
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
  const ranges: { start: number; count: number }[] = [];
  for (let i = 0; i < a.ranges.length; i += 2) ranges.push({ start: a.ranges[i], count: a.ranges[i + 1] });
  const sizeClass = Number(/#z(\d)#/.exec(key)?.[1] ?? 2) as SizeClass;
  return {
    batch: { key, chunk, object, pristine: a.index.slice(), ownMaterial: !shared, skip: key.includes('#k#'), lines, sizeClass, size: Number.isFinite(size) ? size : a.sphere[3] * 2, centre: [a.sphere[0], a.sphere[1], a.sphere[2]], radius: a.sphere[3] },
    ranges,
  };
}

/** One batch built from its leaves, here: positions (and normals, coordinates) in world space, the index offset per leaf. */
export function buildBatch(key: string, chunk: string, leaves: Leaf[], size = Infinity): { batch: Batch; ranges: { start: number; count: number }[] } {
  const { lines, uv } = kindOf(leaves);
  return batchFrom(key, chunk, leaves, mergeParts(leaves.map((l) => partOf(l, lines, uv)), lines, uv), size);
}
const IDENTITY = new THREE.Matrix4();

/** A leaf's key: its chunk, its element's size class (mergedLod.ts), kind, material and how it casts and takes shadows. */
function leafKey(chunk: string, size: number, l: Leaf, skip = false): string {
  const lines = (l as THREE.LineSegments).isLineSegments === true;
  const uv = !lines && !!l.geometry.getAttribute('uv');
  return `${chunk}#z${sizeClassOf(size)}#${skip ? 'k#' : ''}${lines ? 'L' : uv ? 'MU' : 'M'}#${l.castShadow ? 1 : 0}${l.receiveShadow ? 1 : 0}${l.renderOrder}#${materialKey(l.material as THREE.Material)}`;
}

/** The merged drawing of the view's elements. */
export class MergedLayer {
  readonly group = new THREE.Group();
  readonly records = new Map<string, Rec>();
  readonly batches = new Map<string, Batch>();
  private readonly chunks = new Map<string, Set<string>>();
  private readonly dirty = new Set<string>();
  private timer: ReturnType<typeof setTimeout> | null = null;
  private due = 0;
  private stale_ = true;
  private hidden: THREE.Object3D[] = [];
  private enabled_ = true;
  private scratch: number[] = [];
  private lastFull = 0;
  /** The merge's worker (decision 1207), or the page itself where there is none. */
  private readonly runner: MergeRunner;
  /** Each chunk's latest merge sent to the worker: an answer to an older one is let go. */
  private readonly sent = new Map<string, number>();
  private sends = 0;
  private disposed = false;
  /** What is left out when small on screen (mergedLod.ts, decision 1207). */
  readonly lod = new MergedLod();
  /**
   * The elements the light's captures leave out (Medium, Realistic: a reflection probe's or the bounced light's picture
   * leaves out rooms, openings, annotations and grids, Viewport3D's PROBE_SKIP); asked once per element when it comes.
   */
  captureSkip: ((id: string) => boolean) | null = null;
  private holding = false;
  private held: THREE.Object3D[] = [];
  /** What the last rebuild and the last frame did, for the run's measures and the tests. */
  readonly stats = { merged: 0, alone: 0, batches: 0, rebuildMs: 0, left: 0, workerMs: 0, linesHidden: 0, facesHidden: 0, mainMs: 0, sends: 0, applied: 0, sendMs: 0 };

  /**
   * `changed`: drawn again (a chunk merged anew); `now`: the clock (the tests' own); `worker`: makes the merge's worker
   * (none: merged on the page, in slices between frames, as the tests do).
   */
  constructor(private readonly changed: () => void, private readonly now: () => number = () => performance.now(), worker: (() => Worker | null) | null = null) {
    this.group.name = 'merged-elements';
    this.group.visible = false;
    this.group.matrixAutoUpdate = false;
    this.runner = new MergeRunner(worker);
  }

  /** Whether a merge is still to come: chunks waiting or away, or an element's change not settled yet (the render guard waits). */
  get busy(): boolean {
    if (!this.enabled_) return false;
    if (this.dirty.size || this.timer !== null || this.sent.size) return true;
    for (const r of this.records.values()) if (r.since !== null) return true;
    return false;
  }

  /** Whether chunks are merged in a worker. */
  get threaded(): boolean { return this.runner.threaded; }

  /**
   * The batches left out or drawn again by their size on screen (mergedLod.ts); looked at only when the camera moved enough or
   * the batches changed. True when something changed (the view's shadows drawn again).
   */
  relevel(cam: LodCamera, pose: CameraPose, o: LodOptions): boolean {
    if (!this.batches.size) return false;
    if (!this.lod.update(cam, pose, this.batches.values(), o)) return false;
    for (const b of this.batches.values()) b.object.visible = this.lod.isShown(b.key);
    this.stats.linesHidden = this.lod.stats.lines;
    this.stats.facesHidden = this.lod.stats.faces;
    return true;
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
      const { chunk, size } = placeOf(e.object);
      const r: Rec = { id, object: e.object, chunk, size, skip: this.captureSkip?.(id) ?? false, placed: [], partial: false, baked: null, seen: null, in: false, since: null };
      this.records.set(id, r);
      let set = this.chunks.get(chunk);
      if (!set) this.chunks.set(chunk, (set = new Set()));
      set.add(id);
      this.dirty.add(chunk);
    }
    this.stale_ = true;
    this.schedule(DEBOUNCE_MS, true);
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

  /**
   * The next slice in `ms`. `debounce` (the elements changed): pushed back by every change, so an edit's burst merges once.
   * Otherwise a slice already due sooner is kept: a view drawn again on every frame (the probes baking, a tool's preview, the
   * render guard) compares states on every frame and would otherwise push the merge back for ever (decision 1208).
   */
  private schedule(ms = DEBOUNCE_MS, debounce = false): void {
    const due = this.now() + ms;
    if (this.timer !== null) {
      if (!debounce && this.due <= due) return;
      clearTimeout(this.timer);
    }
    this.due = due;
    this.timer = setTimeout(() => { this.timer = null; this.tick(); }, ms);
  }

  /**
   * Dirty chunks merged again, a slice of time at a time; the view drawn after each slice. With a worker, the page only
   * gathers each chunk's arrays and sends them (the merge's copying and transforming is the worker's), and makes the
   * batches from what comes back.
   */
  tick(budget = SLICE_MS): void {
    if (!this.enabled_ || this.disposed) return;
    // A state that waited may have settled: looked at again first.
    if (!this.dirty.size) { this.check(); if (!this.dirty.size) return; }
    const t0 = this.now();
    const threaded = this.runner.threaded;
    for (const chunk of [...this.dirty]) {
      this.dirty.delete(chunk);
      if (threaded) this.send(chunk); else this.rebuild(chunk);
      if (this.now() - t0 > budget) break;
    }
    this.stats.rebuildMs = this.now() - t0;
    this.stats.mainMs += this.stats.rebuildMs;
    this.count();
    if (this.dirty.size) this.schedule(0);
    if (!threaded) this.changed();
  }

  /** A chunk's mergeable elements as they are now, by batch key (nothing in the records changed yet). */
  private gather(chunk: string): Gathered {
    const members: { rec: Rec; state: number[]; leaves: Mergeable | null }[] = [];
    const byKey = new Map<string, { leaf: Leaf; rec: Rec }[]>();
    const size = new Map<string, number>();
    for (const id of this.chunks.get(chunk) ?? []) {
      const r = this.records.get(id)!;
      r.object.updateWorldMatrix(true, true);
      const leaves = mergeable(r.object);
      members.push({ rec: r, state: stateOf(r.object), leaves: leaves?.length ? leaves : null });
      if (!leaves?.length) continue;
      for (const l of leaves) {
        const k = leafKey(chunk, r.size, l, r.skip);
        const list = byKey.get(k);
        if (list) list.push({ leaf: l, rec: r }); else byKey.set(k, [{ leaf: l, rec: r }]);
        size.set(k, Math.max(size.get(k) ?? 0, r.size));
      }
    }
    return { members, byKey, size };
  }

  /** A chunk's batches made again from what was gathered and merged: the old ones let go, the members placed. */
  private apply(chunk: string, g: Gathered, merged: ReadonlyMap<string, MergedArrays>): void {
    for (const [k, b] of this.batches) if (b.chunk === chunk) { this.disposeBatch(b); this.batches.delete(k); }
    for (const m of g.members) {
      const r = m.rec;
      r.placed = []; r.in = false; r.baked = null; r.since = null;
      r.partial = !!m.leaves?.partial;
      r.seen = m.state;
      if (m.leaves) { r.baked = m.state; r.in = true; }
    }
    for (const [k, list] of g.byKey) {
      const a = merged.get(k);
      if (!a) continue;
      const { batch, ranges } = batchFrom(k, chunk, list.map((x) => x.leaf), a, g.size.get(k));
      batch.object.visible = this.lod.isShown(k);
      this.batches.set(k, batch);
      this.group.add(batch.object);
      list.forEach((x, i) => x.rec.placed.push({ leaf: x.leaf, batch, start: ranges[i].start, count: ranges[i].count }));
    }
    // The merged elements' own buffers let go on the graphics chip (kept in memory for picking; sent again if one draws alone).
    for (const m of g.members) if (m.rec.in) for (const p of m.rec.placed) p.leaf.geometry.dispose();
    if (!this.chunks.get(chunk)?.size) this.chunks.delete(chunk);
    this.lod.invalidate();
  }

  /** A chunk's batches made again from its mergeable elements as they are now, here and now. */
  rebuild(chunk: string): void {
    const g = this.gather(chunk);
    const merged = new Map<string, MergedArrays>();
    for (const [k, list] of g.byKey) {
      const leaves = list.map((x) => x.leaf);
      const { lines, uv } = kindOf(leaves);
      merged.set(k, mergeParts(leaves.map((l) => partOf(l, lines, uv)), lines, uv));
    }
    this.apply(chunk, g, merged);
  }

  /** A chunk gathered and sent to the worker; its batches made when the answer comes, unless the chunk changed since. */
  private send(chunk: string): void {
    const ts = this.now();
    const g = this.gather(chunk);
    const n = ++this.sends;
    this.stats.sends++;
    this.sent.set(chunk, n);
    const req: MergeBatchRequest[] = [];
    for (const [k, list] of g.byKey) {
      const leaves = list.map((x) => x.leaf);
      const { lines, uv } = kindOf(leaves);
      req.push({ key: k, lines, uv, parts: leaves.map((l) => partOf(l, lines, uv, true)) });
    }
    const p = this.runner.run(chunk, req);
    this.stats.sendMs += this.now() - ts;
    void p.then((reply) => {
      if (this.disposed || this.sent.get(chunk) !== n) return;
      this.sent.delete(chunk);
      // Changed while it was away (an element added, gone or rebuilt): merged again with the next slice.
      if (this.dirty.has(chunk)) return;
      for (const m of g.members) if (this.records.get(m.rec.id) !== m.rec) { this.dirty.add(chunk); this.schedule(); return; }
      this.stats.workerMs += reply.ms;
      const t0 = this.now();
      this.apply(chunk, g, new Map(reply.batches.map((b) => [b.key, b.arrays])));
      this.stats.mainMs += this.now() - t0;
      this.stats.applied++;
      // Compared on the next frame: what changed while it was away leaves its batch then.
      this.stale_ = true;
      this.count();
      this.changed();
    });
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

  /**
   * A capture of the light (a reflection probe's faces, the bounced light's cube: Viewport3D's prepareCapture) is drawn
   * until the returned function is called. The capture hides every line and the elements it skips by hand, which is no
   * change of the elements' state: the merged drawing leaves out its line batches and the skipped elements' batches the
   * same way, and does not compare states meanwhile (the whole model would leave its batches for one capture).
   */
  hold(): () => void {
    this.holding = true;
    return () => { this.holding = false; };
  }

  /** Before the scene is drawn: the merged elements hidden, the merged meshes shown (states compared first when stale). */
  before(): void {
    if (!this.enabled_ || !this.batches.size) return;
    if (this.holding) {
      for (const b of this.batches.values()) if ((b.lines || b.skip) && b.object.visible) { b.object.visible = false; this.held.push(b.object); }
    } else if (this.stale_ || this.now() - this.lastFull > 1000) this.check();
    for (const r of this.records.values()) {
      if (!r.in) continue;
      // Skipped by the capture: its batches are not drawn.
      if (this.holding && r.skip && !r.object.visible) continue;
      // Hidden just for this drawing (a capture's): out of the merged meshes too, back when it shows again.
      if (!r.object.visible) { this.leave(r); r.seen = null; r.since = null; continue; }
      if (r.partial) {
        for (const p of r.placed) if (p.leaf.visible) { p.leaf.visible = false; this.hidden.push(p.leaf); }
        continue;
      }
      r.object.visible = false;
      this.hidden.push(r.object);
    }
    this.group.visible = true;
  }

  /** After it is drawn: the scene as it was. */
  after(): void {
    for (const o of this.hidden) o.visible = true;
    this.hidden.length = 0;
    for (const o of this.held) o.visible = true;
    this.held.length = 0;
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
    this.disposed = true;
    this.runner.dispose();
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
