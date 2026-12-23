/**
 * The 3D view's elements drawn merged (forum topic 391, decision 1206; docs/plan-instancing.md, "Merged drawing").
 *
 * Every element stays in the scene as it was built (meshOf): its own meshes and edges, picked, highlighted, hidden, given
 * looks and carried by the tools exactly as before, and drawn whenever it is not merged. What changes is only what the
 * frame draws: the elements whose drawn objects are plain (one material each, no level of detail, nothing lit, no hook of
 * their own) are copied, in world coordinates, into a few merged meshes and line sets, one per material and part of the
 * model (a chunk: a band of 6 m in height by 48 m cells in plan, so an edit or a storey's change merges a chunk again, not
 * the model). A chunk's batches are drawn as parts of pools, one mesh per material and kind over several chunks (mergedPools.ts,
 * decision 3593: a draw per pool, not per chunk). While the scene is drawn (`scene.onBeforeRender` to `onAfterRender`) the
 * merged elements are hidden and the merged meshes shown; outside it, the scene is as it was, so every reader of the scene
 * (picking, snaps, the tools, the path tracer's scene, region selection, fit) sees the elements themselves.
 *
 * How it keeps up: each merged element's state (what is visible in it, its materials, their colours, glow and opacity, its
 * place) is recorded when it is merged. After any change but the camera's (`stale`), the next frame compares: an element
 * that changed leaves its merged meshes at once (its index ranges made degenerate, a small upload) and draws as itself; if
 * it comes back as it was (a highlight undone) it returns the same way. One that stays changed and could be merged again,
 * or an element added or rebuilt, merges its chunk again a moment later, a chunk at a time between frames.
 */

import * as THREE from 'three';
import { MergeRunner, mergeParts, type MergeBatchRequest, type MergedArrays, type PartArrays } from './mergeArrays';
import { glows, MergedLod, sizeClassOf, type CameraPose, type LodBatch, type LodOptions, type SizeClass } from './mergedLod';
import type { LodCamera } from './lod';
import { centreOf, ThroughBatch, type ThroughMember } from './mergedThrough';
import { INSTANCE_FROM, instanceWanted, MergedInstances, sharedLeaf, type InstPlaced } from './mergedInstances';
import { MergedPool, poolCell, type PartMember, type PoolPart } from './mergedPools';

/** A chunk's size: a band of height and a cell in plan (m). */
export const CHUNK_Z = 6;
export const CHUNK_XY = 48;
/** How long an element must stay changed before its chunk is merged again with it (ms). */
export const SETTLE_MS = 800;
/** How long after the last change the chunks are merged again (ms), and the work done between two frames (ms). */
export const DEBOUNCE_MS = 150;
const SLICE_MS = 24;
/** The time in which the sweep looks at every record (ms of frames: `MergedLayer.sweep`), and the most of a frame's time it counts. */
export const SWEEP_MS = 1000;
export const SWEEP_SLICE_MS = 33;
/** What looking at a record did: took it out, back or marked its chunk (the counts change), or it waits to settle. */
const TOUCHED = 1, WAIT = 2;

let wanted: boolean | null = null;
/** Merging on, unless turned off for this browser (localStorage `lapin.merge3d` = '0': every element drawn as itself, as before). */
export function mergeWanted(): boolean {
  if (wanted === null) { try { wanted = globalThis.localStorage?.getItem('lapin.merge3d') !== '0'; } catch { wanted = true; } }
  return wanted;
}
/** The switch set from here (the render guard's, scripts/render-guard.mjs: null reads localStorage again). */
export function setMergeWanted(on: boolean | null): void { wanted = on; }

/**
 * How see-through faces and lines (blended: glass, X-ray, faded phases) are drawn. three sorts blended objects back to front
 * one by one, and a batch of many merged per chunk is sorted as one, so where see-through faces overlap the picture changes
 * (the render guard measured it in X-ray, decision 1208).
 *   'sorted' (the default): merged per material over the whole view, the batch's triangles written in the order three would
 *            draw the objects one by one (mergedThrough.ts, decision 1210), drawn so only in a frame where nothing else
 *            blended of their render order is drawn; otherwise, and for see-through lines, each draws as itself.
 *   'one':   each draws as itself (localStorage `lapin.merge3dTransparent` = '0'; decision 1208's way).
 *   'chunk': merged with the opaque parts per chunk, whatever the order (`lapin.merge3dTransparent` = '1': speed over the
 *            sorting).
 * Opaque parts of the same element stay merged in every case.
 */
export type SeeThroughMode = 'sorted' | 'one' | 'chunk';
let seeThrough: SeeThroughMode | null = null;
export function seeThroughMode(): SeeThroughMode {
  if (seeThrough === null) {
    try {
      const v = globalThis.localStorage?.getItem('lapin.merge3dTransparent');
      seeThrough = v === '1' ? 'chunk' : v === '0' ? 'one' : 'sorted';
    } catch { seeThrough = 'sorted'; }
  }
  return seeThrough;
}
/** Whether see-through parts merge per chunk regardless of order (`lapin.merge3dTransparent` = '1'). */
export function mergeSeeThrough(): boolean { return seeThroughMode() === 'chunk'; }
/** The mode set from here (true: 'chunk', false: 'one'; null reads localStorage again). */
export function setMergeSeeThrough(on: boolean | SeeThroughMode | null): void { seeThrough = on === true ? 'chunk' : on === false ? 'one' : on; }

/**
 * The leaves mergeable() found (merged per chunk), its see-through meshes merged in drawing order (`through`, mode 'sorted'),
 * and whether the element also has parts always drawn as themselves (`partial`: see-through ones in mode 'one', see-through
 * lines, a mirrored or reordered see-through mesh).
 */
export type Mergeable = Leaf[] & { partial?: boolean; through?: THREE.Mesh[] };

/** Whether mergeable() found anything to merge. */
export const anyMerged = (m: Mergeable | null | undefined): boolean => !!m && (m.length > 0 || !!m.through?.length);

/** An element's object as the view keeps it. */
export interface MergeEntry { object: THREE.Object3D }

/** A chunk's elements as gathered for a merge: each with its state and drawn objects, and the objects by batch key. */
interface Gathered {
  members: { rec: Rec; state: number[]; leaves: Mergeable | null; inst: { key: string; leaf: Leaf; skip: boolean }[] }[];
  byKey: Map<string, { leaf: THREE.Mesh | THREE.LineSegments; rec: Rec }[]>;
  /** Per batch key, its biggest element's largest dimension (m). */
  size: Map<string, number>;
}

type Leaf = THREE.Mesh | THREE.LineSegments;
interface Placed { leaf: Leaf; batch: ChunkBatch; start: number; count: number }

/** A through batch's member and its element's record. */
type Owned = ThroughMember & { owner: Rec };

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
  /** Its see-through meshes merged in drawing order (mode 'sorted'), and where they are while a through batch holds them. */
  through: THREE.Mesh[];
  thrPlaced: { leaf: THREE.Mesh; batch: ThroughBatch }[];
  /** Its objects drawn as instances of a geometry many elements share (mergedInstances.ts, decision 2407), and where. */
  inst: InstPlaced[];
  /** The shared geometries its objects draw (a copy's, copies3d.ts), counted once each in `MergedLayer.uses`. */
  shares: THREE.BufferGeometry[];
  /** Its state when merged (null: not merged), and when last looked at. */
  baked: number[] | null;
  seen: number[] | null;
  /** In the merged meshes and drawn from them (true), or drawn as itself. */
  in: boolean;
  /** Since when its state has stayed as `seen` while different from `baked` (null: not waiting). */
  since: number | null;
  /** Why it was not merged at its chunk's last merge (null: merged, or not looked at yet). */
  why: MergeWhy | null;
}

/**
 * A chunk's batch: what its elements of one material, kind and size class merge into, drawn as a part of its pool (one mesh
 * per material and kind over several chunks: mergedPools.ts, decision 3593). Its levels are still its own.
 */
export interface ChunkBatch extends LodBatch {
  key: string;
  chunk: string;
  part: PoolPart;
  /** Its elements are left out of the light's captures (`MergedLayer.captureSkip`). */
  skip: boolean;
}

/** A batch made whole (a through batch's, buildBatch's): its own mesh. */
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

/**
 * What a material draws, as a key: every own value (colours, numbers, textures by identity), not its name or version.
 * `untinted`: without its colour (a tinted batch gives it to each corner: `tintable`).
 */
export function materialKey(m: THREE.Material, untinted = false): string {
  if (m.userData.shared) return `S${idOf(m)}`;
  const out: (string | number)[] = [m.type];
  const rec = m as unknown as Record<string, unknown>;
  for (const k of Object.keys(rec).sort()) {
    if (SKIP.has(k) || (untinted && k === 'color')) continue;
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

/**
 * Whether a material's colour can go to the corners of a batch instead (three multiplies its colour by the corners' colour,
 * the same product; the opacity stays the material's, so it is in the key): the lit and basic materials that have no corner colours of their own and no
 * shader of their own. Used for see-through parts merged in drawing order, where a window's glass and a table's glass in
 * different tints would otherwise each keep their batch off (forum topic 391, decision 2271).
 */
export function tintable(m: THREE.Material): boolean {
  const x = m as THREE.MeshStandardMaterial & { isMeshBasicMaterial?: boolean; isMeshLambertMaterial?: boolean; isMeshPhongMaterial?: boolean };
  if (m.userData.shared || x.vertexColors || !x.color) return false;
  return !!(x.isMeshStandardMaterial || x.isMeshBasicMaterial || x.isMeshLambertMaterial || x.isMeshPhongMaterial);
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

/**
 * Why an element draws as itself rather than from the merged batches (forum topic 391, decision 2344): counted per frame build
 * in `MergedLayer.stats.why`, shown in Help → About's diagnostics and printed by the perf scripts, and held under a share by
 * the scale guard (scripts/perf-guard.mjs), so a new kind of element that cannot be merged shows at once.
 */
export type MergeWhy =
  /** Hidden (its category, a phase, isolation…): nothing drawn. */
  | 'hidden'
  /** Nothing to draw (a virtual element, an empty group). */
  | 'empty'
  /** Lit by its own lights' shader (userData.lit), or a hook run before its drawing (onBeforeRender). */
  | 'lit' | 'hook'
  /** A billboard (in-app idea #312, decision 3727): its picture turned to the camera as it is drawn, so never in a batch. */
  | 'billboard'
  /** Silhouette lines whose attributes the batches cannot carry. */
  | 'silhouette'
  /** Points, sprites, instanced, skinned or batched meshes, fat lines (LineSegments2), a line strip. */
  | 'points' | 'sprite' | 'instanced' | 'skinned' | 'batched' | 'fat-lines' | 'line-strip'
  /** Several materials on one mesh. */
  | 'multi-material'
  /** Its geometry as the batches cannot take it: interleaved, a draw range, morphs, no normals, other texture coordinates. */
  | 'geometry'
  /** Clipping planes of its own, or a line material (screen-space lines). */
  | 'clipping' | 'line-material'
  /** A detailed element (levels of detail) above LOD_MERGE_TRIANGLES. */
  | 'too-big'
  /** Merged but for its see-through parts, which draw one by one (several see-through materials in a render order, mirrored). */
  | 'see-through'
  /** Changed a moment ago: out of its batch until it settles (SETTLE_MS) and its chunk is merged again. */
  | 'settling'
  /** The merged drawing is off (the path tracer, the test switch). */
  | 'off';

/** The objects an element draws, when they can all be merged; null when one of them cannot (the element draws as itself, `why.reason` says why). */
export function mergeable(object: THREE.Object3D, why?: { reason?: MergeWhy }): Mergeable | null {
  const no = (r: MergeWhy): null => { if (why) why.reason = r; return null; };
  if (!object.visible) return no('hidden');
  const leaves: Mergeable = [];
  const mode = seeThroughMode();
  const stack: THREE.Object3D[] = [object];
  let triangles = 0;
  while (stack.length) {
    const c = stack.pop()!;
    const lv = level(c);
    if (lv === 'coarser' || (!c.visible && lv !== 'finest')) continue;
    if (c.userData.lit) return no('lit');
    if (c.userData.billboard) return no('billboard');
    if (c.onBeforeRender !== BASE_BEFORE) return no('hook');
    // A curved surface's silhouettes (silhouettes.ts) merge into batches of their own, which carry each corner's other end and
    // the two faces' normals (forum topic 391, decision 2270: a tower's furniture drew 30,000 line sets of its own).
    if (c.userData.silhouette && !silhouetteOk(c as THREE.LineSegments)) return no('silhouette');
    const x = c as THREE.Object3D & { isMesh?: boolean; isLine?: boolean; isLineSegments?: boolean; isPoints?: boolean; isSprite?: boolean; isInstancedMesh?: boolean; isLineSegments2?: boolean; isSkinnedMesh?: boolean; isBatchedMesh?: boolean };
    if (x.isPoints) return no('points');
    if (x.isSprite) return no('sprite');
    if (x.isInstancedMesh) return no('instanced');
    if (x.isLineSegments2) return no('fat-lines');
    if (x.isSkinnedMesh) return no('skinned');
    if (x.isBatchedMesh) return no('batched');
    if (x.isLine && !x.isLineSegments) return no('line-strip');
    if (x.isMesh || x.isLineSegments) {
      const leaf = c as Leaf;
      const mat = leaf.material;
      if (Array.isArray(mat)) return no('multi-material');
      if (!mat) return no('geometry');
      if (mat.visible) {
        const g = leaf.geometry;
        const pos = g?.getAttribute('position') as THREE.BufferAttribute | undefined;
        if (!pos || (pos as unknown as THREE.InterleavedBufferAttribute).isInterleavedBufferAttribute || pos.itemSize !== 3 || g.drawRange.start !== 0 || Number.isFinite(g.drawRange.count) || Object.keys(g.morphAttributes).length) return no('geometry');
        if (mat.clippingPlanes?.length) return no('clipping');
        if ((mat as THREE.LineBasicMaterial & { isLineMaterial?: boolean }).isLineMaterial) return no('line-material');
        if (x.isMesh) {
          const n = g.getAttribute('normal') as THREE.BufferAttribute | undefined;
          if (!n || (n as unknown as THREE.InterleavedBufferAttribute).isInterleavedBufferAttribute || n.count !== pos.count) return no('geometry');
          const uv = g.getAttribute('uv') as THREE.BufferAttribute | undefined;
          if (uv && ((uv as unknown as THREE.InterleavedBufferAttribute).isInterleavedBufferAttribute || uv.itemSize !== 2)) return no('geometry');
        }
        if (pos.count) {
          const tris = x.isMesh ? (g.index ? g.index.count : pos.count) / 3 : 0;
          // See-through (seeThroughMode): in drawing order, merged per chunk, or drawn as itself.
          if (!mat.transparent || mode === 'chunk') { leaves.push(leaf); triangles += tris; }
          else if (mode === 'sorted' && x.isMesh && throughOk(leaf as THREE.Mesh)) { (leaves.through ??= []).push(leaf as THREE.Mesh); triangles += tris; }
          else leaves.partial = true;
        }
      }
    }
    for (const k of c.children) stack.push(k);
  }
  if (object.userData.lods && triangles > LOD_MERGE_TRIANGLES) return no('too-big');
  if (why && !anyMerged(leaves)) why.reason = 'empty';
  return leaves;
}

/** Whether a silhouette line set carries its attributes as the merged batches take them (plain, three numbers a corner). */
function silhouetteOk(l: THREE.LineSegments): boolean {
  if (!(l as THREE.LineSegments).isLineSegments) return false;
  const g = l.geometry, n = g?.getAttribute('position')?.count ?? -1;
  for (const name of SIL_ATTRS) {
    const a = g.getAttribute(name) as THREE.BufferAttribute | undefined;
    if (!a || (a as unknown as THREE.InterleavedBufferAttribute).isInterleavedBufferAttribute || a.itemSize !== 3 || a.count !== n) return false;
  }
  return true;
}
const SIL_ATTRS = ['other', 'nA', 'nB'] as const;
/** Whether a leaf is a silhouette line set (its own attributes merged with it). */
const isSil = (l: Leaf): boolean => !!l.userData.silhouette;

/**
 * Whether a see-through mesh can be merged in drawing order: not mirrored (three turns a mirrored object's front faces, which
 * the batch's world coordinates would not), and sorted among the other objects of the render group 0 (no group of its own
 * with an order: three sorts a group's order first).
 */
function throughOk(leaf: THREE.Mesh): boolean {
  if (leaf.matrixWorld.determinant() <= 0) return false;
  for (let p: THREE.Object3D | null = leaf.parent; p; p = p.parent) if ((p as THREE.Group).isGroup) return p.renderOrder === 0;
  return true;
}

/** Whether every one of an element's see-through parts draws from its batch now (a loop: no closure per element per frame). */
function allOn(placed: readonly { batch: { on: boolean } }[]): boolean {
  for (let i = 0; i < placed.length; i++) if (!placed[i].batch.on) return false;
  return true;
}

/**
 * An element's drawn state, as numbers, written into buffers kept from one look to the next (forum topic 391, decision 4250):
 * the sweep reads about a hundred elements a frame while the camera moves, and a fresh array per look (grown push by push, the
 * walk's own stack too) was half of what the page allocated while panning, garbage that the collector then paused frames for.
 */
export class StateReader {
  /** The last state read: its first `length` numbers. */
  values = new Float64Array(256);
  length = 0;
  /** The walk's stack, by index (its length never changed: an array emptied and grown again is new garbage each time). */
  private readonly stack: (THREE.Object3D | undefined)[] = [];

  /** Room for `n` more numbers. */
  private room(n: number): Float64Array {
    if (this.length + n > this.values.length) { const grown = new Float64Array(Math.max(this.values.length * 2, this.length + n)); grown.set(this.values); this.values = grown; }
    return this.values;
  }

  /** What is visible in it, its materials and their colours, glow and opacity, its place. */
  read(object: THREE.Object3D): this {
    this.length = 0;
    let v = this.room(16);
    const w = object.matrixWorld.elements;
    for (let i = 0; i < 16; i++) v[i] = w[i];
    let n = 16;
    const stack = this.stack;
    let top = 0, most = 0;
    stack[top++] = object;
    while (top > 0) {
      const c = stack[--top]!;
      // The level the camera shows is not the element's state: the finest is what it merges as.
      const lv = level(c);
      if (lv === 'coarser') continue;
      // At most 17 numbers for an object.
      this.length = n;
      v = this.room(17);
      v[n++] = lv === 'finest' ? 1 : c.visible ? 1 : 0; v[n++] = c.children.length; v[n++] = c.userData.lit ? 1 : 0;
      const m = (c as THREE.Mesh).material as THREE.Material | THREE.Material[] | undefined;
      if (m && !Array.isArray(m)) {
        const s = m as THREE.MeshStandardMaterial;
        const g = (c as THREE.Mesh).geometry;
        v[n++] = idOf(m); v[n++] = m.visible ? 1 : 0; v[n++] = m.opacity; v[n++] = m.transparent ? 1 : 0; v[n++] = (c as THREE.Mesh).castShadow ? 1 : 0; v[n++] = g ? idOf(g) : 0;
        const col = s.color, em = s.emissive;
        if (col) { v[n++] = col.r; v[n++] = col.g; v[n++] = col.b; }
        if (em) { v[n++] = em.r; v[n++] = em.g; v[n++] = em.b; v[n++] = s.emissiveIntensity; }
        v[n++] = s.map ? idOf(s.map) : 0;
      } else if (m) v[n++] = -1;
      const kids = c.children;
      for (let i = 0; i < kids.length; i++) stack[top++] = kids[i];
      if (top > most) most = top;
    }
    // The walk's objects not held past it.
    for (let i = 0; i < most; i++) stack[i] = undefined;
    this.length = n;
    return this;
  }

  /** Whether the last state read is `a`'s. */
  same(a: readonly number[] | null): boolean {
    if (!a || a.length !== this.length) return false;
    const v = this.values;
    for (let i = 0; i < a.length; i++) if (a[i] !== v[i]) return false;
    return true;
  }

  /** The last state read, as an array of its own (kept by a record). */
  copy(): number[] {
    const out = new Array<number>(this.length);
    for (let i = 0; i < this.length; i++) out[i] = this.values[i];
    return out;
  }
}

/** An element's drawn state, as numbers: what is visible in it, its materials and their colours, glow and opacity, its place. */
export function stateOf(object: THREE.Object3D, out: number[] = []): number[] {
  const r = new StateReader().read(object);
  out.length = r.length;
  for (let i = 0; i < r.length; i++) out[i] = r.values[i];
  return out;
}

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

/** A leaf's arrays and its world matrix, for mergeParts (`send`: copied out of shared buffers, for the worker; `tint`: its colour). */
function partOf(l: Leaf, lines: boolean, uv: boolean, send = false, sil = false, tint = false): PartArrays {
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
  const extra = (name: string) => (sil ? pick(floats(g.getAttribute(name) as THREE.BufferAttribute)) : null);
  return { position, normal, uv: tex, index, matrix: l.matrixWorld.equals(IDENTITY) ? null : l.matrixWorld.elements.slice(), other: extra('other'), nA: extra('nA'), nB: extra('nB'), tint: tint ? tintOf(l.material as THREE.MeshStandardMaterial) : null };
}

/** A material's colour (three keeps it linear), for a tinted batch's corners. */
function tintOf(m: THREE.MeshStandardMaterial): [number, number, number] {
  return [m.color.r, m.color.g, m.color.b];
}

/** Whether a batch of these leaves is lines, whether it keeps texture coordinates, and whether it is silhouettes. */
function kindOf(leaves: readonly Leaf[]): { lines: boolean; uv: boolean; sil: boolean } {
  const lines = !(leaves[0] as THREE.Mesh).isMesh || (leaves[0] as THREE.LineSegments).isLineSegments === true;
  return { lines, uv: !lines && leaves.every((l) => !!l.geometry.getAttribute('uv')), sil: lines && isSil(leaves[0]) };
}

/** One batch made from its leaves' merged arrays (mergeArrays.ts, here or in the worker); a tinted one's colour from its corners. */
export function batchFrom(key: string, chunk: string, leaves: readonly Leaf[], a: MergedArrays, size = Infinity): { batch: Batch; ranges: { start: number; count: number }[] } {
  const { lines } = kindOf(leaves);
  const geo = new THREE.BufferGeometry();
  geo.setAttribute('position', new THREE.BufferAttribute(a.position, 3));
  if (a.normal) geo.setAttribute('normal', new THREE.BufferAttribute(a.normal, 3));
  if (a.uv) geo.setAttribute('uv', new THREE.BufferAttribute(a.uv, 2));
  if (a.other) geo.setAttribute('other', new THREE.BufferAttribute(a.other, 3));
  if (a.nA) geo.setAttribute('nA', new THREE.BufferAttribute(a.nA, 3));
  if (a.nB) geo.setAttribute('nB', new THREE.BufferAttribute(a.nB, 3));
  geo.setIndex(new THREE.BufferAttribute(a.index, 1));
  geo.boundingBox = new THREE.Box3(new THREE.Vector3(a.box[0], a.box[1], a.box[2]), new THREE.Vector3(a.box[3], a.box[4], a.box[5]));
  geo.boundingSphere = new THREE.Sphere(new THREE.Vector3(a.sphere[0], a.sphere[1], a.sphere[2]), a.sphere[3]);
  const first = leaves[0];
  const shared = !!first.material && !Array.isArray(first.material) && !!(first.material as THREE.Material).userData.shared;
  const material = shared ? first.material as THREE.Material : copyMaterial(first.material as THREE.Material);
  if (a.color && !shared) {
    geo.setAttribute('color', new THREE.BufferAttribute(a.color, 3));
    const m = material as THREE.MeshStandardMaterial;
    m.vertexColors = true;
    m.color.setRGB(1, 1, 1);
    m.userData.tinted = true;
  }
  const object = lines ? new THREE.LineSegments(geo, material) : new THREE.Mesh(geo, material);
  object.castShadow = first.castShadow;
  object.receiveShadow = first.receiveShadow;
  object.renderOrder = first.renderOrder;
  object.raycast = NO_RAYCAST;
  object.matrixAutoUpdate = false;
  object.userData.merged = key;
  if (a.other) object.userData.silhouette = true;
  const ranges: { start: number; count: number }[] = [];
  for (let i = 0; i < a.ranges.length; i += 2) ranges.push({ start: a.ranges[i], count: a.ranges[i + 1] });
  const sizeClass = Number(/#z(\d)#/.exec(key)?.[1] ?? 2) as SizeClass;
  return {
    batch: { key, chunk, object, pristine: a.index.slice(), ownMaterial: !shared, skip: key.includes('#k#'), lines, sizeClass, size: Number.isFinite(size) ? size : a.sphere[3] * 2, centre: [a.sphere[0], a.sphere[1], a.sphere[2]], radius: a.sphere[3], glows: !lines && glows(first.material) },
    ranges,
  };
}

/**
 * One batch built from its leaves, here: positions (and normals, coordinates) in world space, the index offset per leaf;
 * `tint`: each leaf's colour given to its corners (leaves whose materials differ only by it, `tintable`).
 */
export function buildBatch(key: string, chunk: string, leaves: Leaf[], size = Infinity, tint = false): { batch: Batch; ranges: { start: number; count: number }[] } {
  const { lines, uv, sil } = kindOf(leaves);
  const t = tint && !lines;
  return batchFrom(key, chunk, leaves, mergeParts(leaves.map((l) => partOf(l, lines, uv, false, sil, t)), lines, uv, sil, t), size);
}
const IDENTITY = new THREE.Matrix4();

/**
 * A see-through mesh's key for a through batch (the whole view's): kind, material, shadows, render order, captures. A material
 * that can be tinted is keyed without its colour (`#t#`), so glass of several tints shares one batch (decision 2271).
 */
function throughKey(l: THREE.Mesh, skip: boolean): string {
  const m = l.material as THREE.Material;
  const t = tintable(m) && !l.geometry.getAttribute('color');
  return `T#${skip ? 'k#' : ''}${t ? 't#' : ''}${l.geometry.getAttribute('uv') ? 'MU' : 'M'}#${l.castShadow ? 1 : 0}${l.receiveShadow ? 1 : 0}${l.renderOrder}#${materialKey(m, t)}`;
}

/** A leaf's key: its chunk, its element's size class (mergedLod.ts), kind, material and how it casts and takes shadows. */
function leafKey(chunk: string, size: number, l: Leaf, skip = false): string {
  const lines = (l as THREE.LineSegments).isLineSegments === true;
  const uv = !lines && !!l.geometry.getAttribute('uv');
  return `${chunk}#z${sizeClassOf(size)}#${skip ? 'k#' : ''}${lines ? (isSil(l) ? 'LS' : 'L') : uv ? 'MU' : 'M'}#${l.castShadow ? 1 : 0}${l.receiveShadow ? 1 : 0}${l.renderOrder}#${materialKey(l.material as THREE.Material)}`;
}

/**
 * A leaf's key among the instances (mergedInstances.ts): its leaf key without the chunk and size class (one batch per material
 * over the whole view), with its geometry's attributes (a batch's geometries must all have the same).
 */
function instanceKey(l: Leaf, skip: boolean): string {
  const lines = (l as THREE.LineSegments).isLineSegments === true;
  const g = l.geometry;
  const attrs = Object.keys(g.attributes).sort().join(',') + (g.index ? '+i' : '');
  return `I#${skip ? 'k#' : ''}${lines ? (isSil(l) ? 'LS' : 'L') : 'M'}#${attrs}#${l.castShadow ? 1 : 0}${l.receiveShadow ? 1 : 0}${l.renderOrder}#${materialKey(l.material as THREE.Material)}`;
}

/** The attributes a leaf's geometry may carry to be instanced: faces' position, normal and texture coordinates; lines' position (and a silhouette's own). */
const INSTANCE_ATTRS = new Set(['position', 'normal', 'uv', 'other', 'nA', 'nB']);

/** Why an element draws as itself now (null: wholly from the batches). */
function whyAlone(r: Rec, enabled: boolean): MergeWhy | null {
  if (!enabled) return 'off';
  if (r.in) return r.partial || r.thrPlaced.length !== r.through.length ? 'see-through' : null;
  if (r.since !== null || (r.baked && r.why === null)) return 'settling';
  return r.why ?? 'settling';
}

/** The merged drawing of the view's elements. */
export class MergedLayer {
  readonly group = new THREE.Group();
  readonly records = new Map<string, Rec>();
  readonly batches = new Map<string, ChunkBatch>();
  /** The chunks' batches drawn together, per material and kind over a pool cell (mergedPools.ts, decision 3593). */
  readonly pools = new Map<string, MergedPool>();
  /** The see-through meshes merged in drawing order, per material over the whole view (mergedThrough.ts, decision 1210). */
  readonly through = new Map<string, ThroughBatch>();
  /** The objects many elements share drawn as instances, per material over the whole view (mergedInstances.ts, decision 2407). */
  readonly inst: MergedInstances;
  /** How many elements draw each shared geometry (a copy's, copies3d.ts): instanced from INSTANCE_FROM. */
  readonly uses = new Map<THREE.BufferGeometry, number>();
  private thrDirty = false;
  /** Changes when an element joins or leaves the merged drawing (a through batch writes its order again). */
  private version = 0;
  private readonly byObject = new Map<THREE.Object3D, Rec>();
  private readonly chunks = new Map<string, Set<string>>();
  private readonly dirty = new Set<string>();
  private timer: ReturnType<typeof setTimeout> | null = null;
  private due = 0;
  private stale_ = true;
  /**
   * The objects hidden for this frame's drawing, the first `hiddenN` of them: the array is kept with its room from frame to frame
   * (emptied by its length, it was made anew on every frame, thousands of slots of garbage a frame: forum topic 391, decision 4250).
   */
  private readonly hidden: (THREE.Object3D | null)[] = [];
  private hiddenN = 0;
  private hide(o: THREE.Object3D): void { o.visible = false; this.hidden[this.hiddenN++] = o; }
  private enabled_ = true;
  /** The looks' state, read into the same buffers each time (no garbage per look while the camera moves). */
  private readonly reader = new StateReader();
  /** The sweep's place in the records (`sweep`), when it last looked and when its round began (ms). */
  private cursor: IterableIterator<Rec> | null = null;
  private lastSweep: number | null = null;
  private roundStart: number | null = null;
  private wasMoving = false;
  /** The glass's blockers found by the last walk of the scene (`throughFrame`), kept while only the camera moves. */
  private blocked = new Set<number>();
  private thrWalked = { stale: true, version: -1, children: -1 };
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
  /** The camera moving in this frame (Viewport3D sets it): the glass keeps its order until a large turn (decision 3552). */
  moving = false;
  private held: THREE.Object3D[] = [];
  /** What the last rebuild and the last frame did, for the run's measures and the tests. */
  readonly stats = { merged: 0, alone: 0, batches: 0, rebuildMs: 0, left: 0, workerMs: 0, linesHidden: 0, facesHidden: 0, mainMs: 0, sends: 0, applied: 0, sendMs: 0,
    /** Through batches built, drawn in the last frame, and what kept the others off (another blended thing of their order). */
    through: 0, throughOn: 0, throughOff: '' as string, throughMs: 0, throughBuildMs: 0,
    /** The elements drawn as themselves, by why (`MergeWhy`), and the share of those with something to draw that are (0–1). */
    why: {} as Partial<Record<MergeWhy, number>>, aloneShare: 0,
    /** The elements drawn from the instances (wholly or in part: mergedInstances.ts, decision 2407), and the instance batches. */
    instanced: 0, instBatches: 0,
    /**
     * The copies of a shared mesh merged (copies3d.ts: furniture, doors, windows; decisions 2407, 2432), and those of them merged per
     * chunk instead of instanced because fewer than INSTANCE_FROM elements draw their mesh.
     */
    copies: 0, copiesFew: 0,
    /** The chunks' batches (each a part of a pool, drawn by its pool's draw: decision 3593). */
    parts: 0 };

  /**
   * `changed`: drawn again (a chunk merged anew); `now`: the clock (the tests' own); `worker`: makes the merge's worker
   * (none: merged on the page, in slices between frames, as the tests do).
   */
  constructor(private readonly changed: () => void, private readonly now: () => number = () => performance.now(), worker: (() => Worker | null) | null = null) {
    this.group.name = 'merged-elements';
    this.group.visible = false;
    this.group.matrixAutoUpdate = false;
    this.runner = new MergeRunner(worker);
    this.inst = new MergedInstances(this.group);
  }

  /** Whether a merge is still to come: chunks waiting or away, or an element's change not settled yet (the render guard waits). */
  get busy(): boolean {
    if (!this.enabled_) return false;
    if (this.dirty.size || this.timer !== null || this.sent.size || this.thrDirty) return true;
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
    // The instances' own, per instance (mergedInstances.ts): counted with the batches' (what the levels leave out, which the
    // render guard's tolerance follows).
    const inst = this.inst.batches.size > 0 && this.inst.relevel(cam, pose, o);
    const changed = this.batches.size > 0 && this.lod.update(cam, pose, this.batches.values(), o);
    if (changed) for (const b of this.batches.values()) b.part.pool.show(b.part, this.lod.isShown(b.key));
    this.stats.linesHidden = this.lod.stats.lines + (this.inst.batches.size ? this.inst.stats.linesHidden : 0);
    this.stats.facesHidden = this.lod.stats.faces;
    return changed || inst;
  }

  get enabled(): boolean { return this.enabled_; }
  /** Off: every element draws as itself (the merged meshes kept, not drawn); on again: merged as they were, changes looked at. */
  set enabled(on: boolean) {
    if (on === this.enabled_) return;
    this.enabled_ = on;
    this.stale_ = true;
    if (on) this.schedule();
  }

  /** Something but the camera changed: the next frame compares the merged elements' states (and walks the scene for the glass's blockers). */
  stale(): void { this.stale_ = true; this.thrWalked.stale = true; }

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
      const r: Rec = { id, object: e.object, chunk, size, skip: this.captureSkip?.(id) ?? false, placed: [], partial: false, through: [], thrPlaced: [], inst: [], shares: [], baked: null, seen: null, in: false, since: null, why: null };
      // The shared geometries it draws, counted (a copy's: from INSTANCE_FROM elements, they are drawn as instances).
      const shares = new Set<THREE.BufferGeometry>();
      e.object.traverse((c) => { const g = (c as THREE.Mesh).geometry; if (g?.userData.shared) shares.add(g); });
      for (const g of shares) { r.shares.push(g); this.uses.set(g, (this.uses.get(g) ?? 0) + 1); }
      this.records.set(id, r);
      this.byObject.set(e.object, r);
      let set = this.chunks.get(chunk);
      if (!set) this.chunks.set(chunk, (set = new Set()));
      set.add(id);
      this.dirty.add(chunk);
    }
    this.stale_ = true;
    this.thrWalked.stale = true;
    this.schedule(DEBOUNCE_MS, true);
  }

  private drop(r: Rec): void {
    if (r.in) this.leave(r);
    if (r.inst.length) { this.inst.remove(r.inst); r.inst = []; }
    for (const g of r.shares) { const n = (this.uses.get(g) ?? 1) - 1; if (n > 0) this.uses.set(g, n); else this.uses.delete(g); }
    this.records.delete(r.id);
    if (this.byObject.get(r.object) === r) this.byObject.delete(r.object);
    if (r.thrPlaced.length) this.thrDirty = true;
    this.chunks.get(r.chunk)?.delete(r.id);
    this.dirty.add(r.chunk);
  }

  /** Its ranges made degenerate: the merged meshes draw nothing of it. */
  private leave(r: Rec): void {
    for (const p of r.placed) p.batch.part.pool.leave(p.batch.part, p.start, p.count);
    if (r.inst.length) this.inst.setIn(r.inst, false);
    r.in = false;
    this.version++;
    this.stats.left++;
  }

  /** Its ranges as built: drawn from the merged meshes again. */
  private back(r: Rec): void {
    r.in = true;
    for (const p of r.placed) p.batch.part.pool.back(p.batch.part, p.start, p.count);
    if (r.inst.length) this.inst.setIn(r.inst, true);
    this.version++;
  }

  /** The merged elements' states compared with what they were merged as (after a change: `stale`, a merge, a settling wait). */
  check(): void {
    const t = this.now();
    this.stale_ = false;
    // A whole look counts as the sweep's round (the next one starts afresh, now).
    this.cursor = null;
    this.lastSweep = t;
    this.roundStart = t;
    let wait = false;
    for (const r of this.records.values()) if (this.look(r, t) & WAIT) wait = true;
    this.count();
    if (this.dirty.size || wait) this.schedule(wait && !this.dirty.size ? SETTLE_MS : DEBOUNCE_MS);
  }

  /**
   * The states looked at now and then while nothing says they changed (the safety net for a change made without `stale`). The
   * whole look once a second was the p95 of a turn on the stress tower (orbiting, step 4); now each frame looks at a share of
   * the records by the time since the last frame (at most SWEEP_SLICE_MS of it, so the first frame after a pause does not take
   * a big share; the still frame after a move takes none: `before`), going round them. A round not done within SWEEP_MS (frames slower than
   * SWEEP_SLICE_MS, or a pause) ends in a whole look, as before: every record is still looked at within a second of the last
   * look, on any frame. Each record is looked at as `check` does.
   */
  private sweep(): void {
    const t = this.now();
    if (this.roundStart === null) this.roundStart = t;
    if (t - this.roundStart > SWEEP_MS) { this.check(); return; }
    const dt = this.lastSweep === null ? SWEEP_SLICE_MS : Math.min(SWEEP_SLICE_MS, Math.max(0, t - this.lastSweep));
    this.lastSweep = t;
    // Paced to go round in three quarters of SWEEP_MS, so that a round is done before the whole look would be due.
    let n = Math.min(this.records.size, Math.ceil((this.records.size * dt) / (SWEEP_MS * 0.75)));
    let flags = 0, wrapped = false;
    while (n > 0) {
      this.cursor ??= this.records.values();
      const next = this.cursor.next();
      // The end of a round: the next starts from the first record, now (once a sweep: n is never more than the records).
      if (next.done) { this.cursor = null; this.roundStart = t; if (wrapped) break; wrapped = true; continue; }
      n--;
      flags |= this.look(next.value, t);
    }
    if (flags & (TOUCHED | WAIT)) this.count();
    if (this.dirty.size || flags & WAIT) this.schedule(flags & WAIT && !this.dirty.size ? SETTLE_MS : DEBOUNCE_MS);
  }

  /** One record's state against what it was merged as: out of its batches if it changed, back if it came back as merged. */
  private look(r: Rec, t: number): number {
    const s = this.reader.read(r.object);
    if (r.in) {
      if (s.same(r.baked)) return 0;
      this.leave(r);
      r.seen = s.copy();
      r.since = t;
      return TOUCHED | WAIT;
    }
    if (r.baked && (r.placed.length || r.thrPlaced.length || r.inst.length) && s.same(r.baked)) { this.back(r); r.seen = r.baked; r.since = null; return TOUCHED; }
    if (!s.same(r.seen)) { r.seen = s.copy(); r.since = t; return TOUCHED | WAIT; }
    if (r.since === null) return 0;
    if (t - r.since < SETTLE_MS) return WAIT;
    r.since = null;
    // Settled as it is now: merged again with its chunk, when it can be (a lit or a level-of-detail element cannot).
    if (anyMerged(mergeable(r.object))) this.dirty.add(r.chunk);
    return TOUCHED;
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
    if (!this.dirty.size) {
      this.check();
      if (!this.dirty.size) {
        if (this.thrDirty && !this.sent.size) { this.rebuildThrough(); this.changed(); }
        return;
      }
    }
    const t0 = this.now();
    const threaded = this.runner.threaded;
    for (const chunk of [...this.dirty]) {
      this.dirty.delete(chunk);
      if (threaded) this.send(chunk); else this.rebuild(chunk);
      if (this.now() - t0 > budget) break;
    }
    if (!this.dirty.size && !this.sent.size && this.thrDirty) this.rebuildThrough();
    this.stats.rebuildMs = this.now() - t0;
    this.stats.mainMs += this.stats.rebuildMs;
    this.count();
    if (this.dirty.size) this.schedule(0);
    if (!threaded) this.changed();
  }

  /** A chunk's mergeable elements as they are now, by batch key (nothing in the records changed yet). */
  private gather(chunk: string): Gathered {
    const members: Gathered['members'] = [];
    const byKey = new Map<string, { leaf: Leaf; rec: Rec }[]>();
    const size = new Map<string, number>();
    const instancing = instanceWanted();
    for (const id of this.chunks.get(chunk) ?? []) {
      const r = this.records.get(id)!;
      r.object.updateWorldMatrix(true, true);
      const why: { reason?: MergeWhy } = {};
      const leaves = mergeable(r.object, why);
      r.why = why.reason ?? null;
      const inst: Gathered['members'][number]['inst'] = [];
      members.push({ rec: r, state: stateOf(r.object), leaves: anyMerged(leaves) ? leaves : null, inst });
      if (!leaves?.length) continue;
      for (const l of leaves) {
        // A geometry enough elements share: an instance of the view's batch for its material, not a copy in the chunk's.
        if (instancing && this.instanceable(l)) { inst.push({ key: instanceKey(l, r.skip), leaf: l, skip: r.skip }); continue; }
        const k = leafKey(chunk, r.size, l, r.skip);
        const list = byKey.get(k);
        if (list) list.push({ leaf: l, rec: r }); else byKey.set(k, [{ leaf: l, rec: r }]);
        size.set(k, Math.max(size.get(k) ?? 0, r.size));
      }
    }
    return { members, byKey, size };
  }

  /**
   * Whether a leaf is drawn as an instance (decision 2407): its geometry a copy's that at least INSTANCE_FROM elements draw,
   * opaque, not mirrored (a batch cannot turn one instance's faces), with only the attributes a batch takes.
   */
  private instanceable(l: Leaf): boolean {
    if (!sharedLeaf(l) || (this.uses.get(l.geometry) ?? 0) < INSTANCE_FROM) return false;
    const m = l.material as THREE.Material;
    if (m.transparent || l.matrixWorld.determinant() <= 0) return false;
    for (const a of Object.keys(l.geometry.attributes)) if (!INSTANCE_ATTRS.has(a)) return false;
    return true;
  }

  /** A chunk's batches made again from what was gathered and merged: the old ones let go, the members placed. */
  private apply(chunk: string, g: Gathered, merged: ReadonlyMap<string, MergedArrays>): void {
    // The chunk's batches before: each new one written in its slot when it fits there (mergedPools.ts), the others let go.
    const old = new Map<string, ChunkBatch>();
    for (const [k, b] of this.batches) if (b.chunk === chunk) { old.set(k, b); this.batches.delete(k); }
    for (const m of g.members) {
      const r = m.rec;
      r.placed = []; r.in = false; r.baked = null; r.since = null;
      r.partial = !!m.leaves?.partial;
      if (r.thrPlaced.length || m.leaves?.through?.length) this.thrDirty = true;
      r.through = m.leaves?.through ?? [];
      r.thrPlaced = [];
      r.seen = m.state;
      // Its instances taken out and, merged, put back where it is now: the batches stay (mergedInstances.ts).
      if (r.inst.length) { this.inst.remove(r.inst); r.inst = []; }
      if (m.leaves) { r.baked = m.state; r.in = true; if (m.inst.length) r.inst = this.inst.add(m.inst, r.size); }
    }
    for (const [k, list] of g.byKey) {
      const a = merged.get(k);
      if (!a) continue;
      const leaves = list.map((x) => x.leaf);
      const pool = this.poolFor(k, chunk, leaves);
      const members: PartMember[] = list.map((x, i) => ({ start: a.ranges[i * 2], count: a.ranges[i * 2 + 1], owner: x.rec }));
      const prev = old.get(k);
      old.delete(k);
      const part = pool.place(a, prev?.part ?? null, this.lod.isShown(k), members);
      const { lines } = kindOf(leaves);
      const size = g.size.get(k) ?? Infinity;
      const batch: ChunkBatch = { key: k, chunk, part, skip: k.includes('#k#'), lines, sizeClass: Number(/#z(\d)#/.exec(k)?.[1] ?? 2) as SizeClass, size: Number.isFinite(size) ? size : a.sphere[3] * 2, centre: [a.sphere[0], a.sphere[1], a.sphere[2]], radius: a.sphere[3], glows: !lines && glows(leaves[0]?.material) };
      this.batches.set(k, batch);
      list.forEach((x, i) => x.rec.placed.push({ leaf: x.leaf, batch, start: members[i].start, count: members[i].count }));
    }
    for (const b of old.values()) this.disposeBatch(b);
    // The merged elements' own buffers let go on the graphics chip (kept in memory for picking; sent again if one draws alone).
    for (const m of g.members) if (m.rec.in) for (const p of m.rec.placed) p.leaf.geometry.dispose();
    if (!this.chunks.get(chunk)?.size) this.chunks.delete(chunk);
    this.version++;
    this.lod.invalidate();
  }

  /**
   * The through batches made again from the merged elements' see-through meshes (once no chunk is left to merge): one per
   * material and render order over the whole view. A render order holding more than one material is not merged (they would be
   * sorted among each other one by one, decision 1210): its meshes draw as themselves, as X-ray's many colours do.
   */
  private rebuildThrough(): void {
    const t0 = this.now();
    this.thrDirty = false;
    for (const b of this.through.values()) b.dispose();
    this.through.clear();
    const byKey = new Map<string, { leaf: THREE.Mesh; rec: Rec }[]>();
    const keysAt = new Map<number, Set<string>>();
    for (const r of this.records.values()) {
      r.thrPlaced = [];
      if (!r.baked || !r.through.length) continue;
      for (const leaf of r.through) {
        const k = throughKey(leaf, r.skip);
        const list = byKey.get(k);
        if (list) list.push({ leaf, rec: r }); else byKey.set(k, [{ leaf, rec: r }]);
        let at = keysAt.get(leaf.renderOrder);
        if (!at) keysAt.set(leaf.renderOrder, (at = new Set()));
        at.add(k);
      }
    }
    // A member is drawn from its batch while its element is merged as it was when the batch was made (not merged again since,
    // nor gone): a chunk merged again leaves its see-through meshes to themselves until the batches are made again.
    const active = (m: ThroughMember): boolean => { const o = (m as Owned).owner; return o.in && o.thrPlaced.length > 0 && this.records.get(o.id) === o; };
    const version = (): number => this.version;
    for (const [k, list] of byKey) {
      if ((keysAt.get(list[0].leaf.renderOrder)?.size ?? 0) > 1) continue;
      const { batch, ranges } = buildBatch(k, 'through', list.map((x) => x.leaf), Infinity, k.includes('#t#'));
      const members: Owned[] = list.map((x, i) => ({ rec: x.rec.id, owner: x.rec, start: ranges[i].start, count: ranges[i].count, centre: centreOf(x.leaf), id: x.leaf.id }));
      batch.object.name = 'merged-through';
      const tb = new ThroughBatch(k, batch.object as THREE.Mesh, batch.pristine, members, active, version, () => this.moving);
      this.through.set(k, tb);
      this.group.add(tb.object);
      for (const x of list) x.rec.thrPlaced.push({ leaf: x.leaf, batch: tb });
    }
    // Members merged in a record that still holds see-through meshes outside any batch draw as themselves (partial).
    this.version++;
    this.stats.through = this.through.size;
    if (!this.through.size) { this.stats.throughOn = 0; this.stats.throughOff = ''; }
    this.stats.throughBuildMs = this.now() - t0;
  }

  /** A chunk's batches made again from its mergeable elements as they are now, here and now. */
  rebuild(chunk: string): void {
    const g = this.gather(chunk);
    const merged = new Map<string, MergedArrays>();
    for (const [k, list] of g.byKey) {
      const leaves = list.map((x) => x.leaf);
      const { lines, uv, sil } = kindOf(leaves);
      merged.set(k, mergeParts(leaves.map((l) => partOf(l, lines, uv, false, sil)), lines, uv, sil));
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
      const { lines, uv, sil } = kindOf(leaves);
      req.push({ key: k, lines, uv, sil, parts: leaves.map((l) => partOf(l, lines, uv, true, sil)) });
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
      if (!this.dirty.size && !this.sent.size && this.thrDirty) this.rebuildThrough();
      // Compared on the next frame: what changed while it was away leaves its batch then.
      this.stale_ = true;
      this.count();
      this.changed();
    });
  }

  private count(): void {
    let merged = 0, alone = 0, drawn = 0, aloneDrawn = 0, instanced = 0, copies = 0, copiesFew = 0;
    const why: Partial<Record<MergeWhy, number>> = {};
    for (const r of this.records.values()) {
      const reason = whyAlone(r, this.enabled_);
      if (reason === null || reason === 'see-through') {
        merged++;
        if (r.inst.length) instanced++;
        if (r.shares.length) { copies++; if (!r.inst.length) copiesFew++; }
      } else alone++;
      if (reason) why[reason] = (why[reason] ?? 0) + 1;
      if (reason === 'hidden' || reason === 'empty') continue;
      drawn++;
      if (reason !== null) aloneDrawn++;
    }
    this.stats.merged = merged; this.stats.alone = alone; this.stats.batches = this.pools.size + this.through.size + this.inst.batches.size;
    this.stats.parts = this.batches.size;
    this.stats.instanced = instanced; this.stats.instBatches = this.inst.batches.size;
    this.stats.copies = copies; this.stats.copiesFew = copiesFew;
    this.stats.why = why;
    this.stats.aloneShare = drawn ? aloneDrawn / drawn : 0;
  }

  /** A chunk's batch let go: its part's range drawn as nothing, its pool let go once empty. */
  private disposeBatch(b: ChunkBatch): void {
    const pool = b.part.pool;
    pool.free(b.part);
    if (pool.empty && this.pools.get(pool.key) === pool) { this.pools.delete(pool.key); pool.dispose(); }
  }

  /**
   * A chunk batch's pool (mergedPools.ts): its key without the chunk and size class, in the chunk's pool cell; made from the
   * batch's first leaf (its material, a copy unless shared, kind, shadows and render order) the first time.
   */
  private poolFor(key: string, chunk: string, leaves: readonly Leaf[]): MergedPool {
    const pk = `${poolCell(chunk)}#${key.slice(chunk.length + 4)}`;
    let pool = this.pools.get(pk);
    if (pool) return pool;
    const first = leaves[0];
    const m = first.material as THREE.Material;
    const shared = !!m.userData.shared;
    pool = new MergedPool(pk, shared ? m : copyMaterial(m), kindOf(leaves), first, !shared, key.includes('#k#'));
    this.pools.set(pk, pool);
    this.group.add(pool.object);
    return pool;
  }

  /** The part of a pool's index a chunk's batch holds, as drawn now (the tests'). */
  indexOf(b: ChunkBatch): ArrayLike<number> { return b.part.pool.indexOf(b.part); }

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
    if (!this.enabled_ || (!this.pools.size && !this.through.size && !this.inst.batches.size)) return;
    this.inst.frame();
    if (this.holding) {
      for (const p of this.pools.values()) if ((p.lines || p.skip) && p.object.visible) { p.object.visible = false; this.held.push(p.object); }
      for (const b of this.inst.batches.values()) if ((b.lines || b.skip) && b.object.visible) { b.object.visible = false; this.held.push(b.object); }
      for (const b of this.through.values()) if (b.skip && b.object.visible) { b.object.visible = false; this.held.push(b.object); }
    } else if (this.stale_) this.check();
    // Not on the still frame after a move (the picture that stays, drawn once): the round goes on with the next frames.
    else if (this.moving || !this.wasMoving) this.sweep();
    this.wasMoving = this.moving;
    for (const r of this.records.values()) {
      if (!r.in) continue;
      // Skipped by the capture: its batches are not drawn.
      if (this.holding && r.skip && !r.object.visible) continue;
      // Hidden just for this drawing (a capture's): out of the merged meshes too, back when it shows again.
      if (!r.object.visible) { this.leave(r); r.seen = null; r.since = null; }
    }
    if (this.through.size) this.throughFrame();
    for (const r of this.records.values()) {
      if (!r.in || !r.object.visible) continue;
      const thrOn = r.thrPlaced.length === r.through.length && allOn(r.thrPlaced);
      if (r.partial || !thrOn) {
        for (const p of r.placed) if (p.leaf.visible) this.hide(p.leaf);
        for (const p of r.inst) if (p.leaf.visible) this.hide(p.leaf);
        for (const p of r.thrPlaced) if (p.batch.on && p.leaf.visible) this.hide(p.leaf);
        continue;
      }
      this.hide(r.object);
    }
    this.group.visible = true;
  }

  /**
   * Which through batches draw in this frame: those alone among the blended things of their render order (in render group 0)
   * that the frame would draw otherwise. The scene is looked over once, the merged elements whose parts are all in batches
   * passed by (nothing of theirs is drawn as itself); anything else blended and visible, an element's see-through part drawn
   * as itself or an overlay, keeps the batches of its render order off, so their members draw one by one, as three sorts them.
   */
  private throughFrame(): void {
    const t0 = this.now();
    const root = this.group.parent;
    const byOrder = new Map<number, number>();
    for (const b of this.through.values()) byOrder.set(b.renderOrder, (byOrder.get(b.renderOrder) ?? 0) + 1);
    // While only the camera moves, what blocks the glass is what blocked it last (orbiting, step 4: the walk of the scene was
    // 0.4 ms of each moving frame on the stress tower). Walked again after any change (`stale`, an element added, gone, out of
    // or back into its batches, the batches made again), when the scene's own children change, and on every still frame.
    const w = this.thrWalked, children = root?.children.length ?? -1;
    const keep = this.moving && !w.stale && w.version === this.version && w.children === children;
    const blocked = keep ? this.blocked : new Set<number>();
    if (!keep) { this.blocked = blocked; w.stale = false; w.version = this.version; w.children = children; }
    if (root && !keep) {
      const stack: [THREE.Object3D, number][] = [];
      for (const c of root.children) stack.push([c, 0]);
      while (stack.length) {
        const [o, go] = stack.pop()!;
        if (o === this.group || !o.visible) continue;
        const r = this.byObject.get(o);
        if (r && r.in && !r.partial && r.thrPlaced.length === r.through.length) continue;
        const own = r && r.in ? r : null;
        const order = (o as THREE.Group).isGroup ? o.renderOrder : go;
        const x = o as THREE.Mesh & { isLine?: boolean; isPoints?: boolean; isSprite?: boolean };
        if (order === 0 && (x.isMesh || x.isLine || x.isPoints || x.isSprite) && !blocked.has(o.renderOrder) && byOrder.has(o.renderOrder)) {
          const mats = Array.isArray(x.material) ? x.material : x.material ? [x.material] : [];
          // A merged element's own parts: its opaque ones in batches, its see-through ones in a through batch (not blocking).
          const placed = own && (own.placed.some((p) => p.leaf === o) || own.thrPlaced.some((p) => p.leaf === o));
          if (!placed && mats.some((m) => m.visible && m.transparent)) blocked.add(o.renderOrder);
        }
        for (const c of o.children) stack.push([c, order]);
      }
    }
    let on = 0;
    const off: string[] = [];
    for (const b of this.through.values()) {
      // Off by its draw range, not its visibility: that is others' to set (the occlusion pass hides see-through meshes).
      b.on = !blocked.has(b.renderOrder) && byOrder.get(b.renderOrder) === 1;
      b.object.geometry.drawRange.count = b.on ? Infinity : 0;
      if (b.on) on++; else off.push(String(b.renderOrder));
    }
    this.stats.throughOn = on;
    this.stats.throughOff = off.join(',');
    this.stats.throughMs = this.now() - t0;
  }

  /** After it is drawn: the scene as it was. */
  after(): void {
    // Shown again, and let go (null: the slots kept, no object held past its frame).
    for (let i = 0; i < this.hiddenN; i++) { this.hidden[i]!.visible = true; this.hidden[i] = null; }
    this.hiddenN = 0;
    for (const o of this.held) o.visible = true;
    this.held.length = 0;
    this.group.visible = false;
  }

  /** How many drawings are open now (`begin` without its `end`): the outermost one hides and shows. */
  private depth = 0;

  /**
   * A drawing of the scene begins: the merged elements hidden and the merged meshes shown (`before`), unless a drawing round it
   * already did. Viewport3D opens one round a whole frame (the scene, its occlusion's normals, its glow: every pass), so the
   * states are compared once a frame, before any pass hides things of its own: the occlusion pass hides every line set while it
   * draws the normals, and a comparison made then found every element with edges changed and took 13,000 of them out of their
   * batches every second in the Realistic display (forum topic 391), each drawn and uploaded alone until merged again.
   */
  begin(): void { if (this.depth++ === 0) this.before(); }

  /** The drawing `begin` opened ends: the scene as it was once the outermost ends. */
  end(): void { if (this.depth > 0 && --this.depth === 0) this.after(); }

  /** Hooked on a scene: every drawing of it (the view, its passes, its shadows) draws the merged meshes. */
  attach(scene: THREE.Scene): void {
    const b = scene.onBeforeRender, a = scene.onAfterRender;
    scene.onBeforeRender = (...x) => { this.begin(); b.apply(scene, x); };
    scene.onAfterRender = (...x) => { a.apply(scene, x); this.end(); };
    scene.add(this.group);
  }

  /** Whether a moving frame kept a glass batch's last order: the still frame is owed (decision 3552). */
  throughDeferred(): boolean {
    for (const b of this.through.values()) if (b.on && b.deferred) return true;
    return false;
  }

  /** How many draws the merged meshes make (those with something in them). */
  draws(): number { return this.pools.size + this.through.size + this.inst.draws(); }

  /** The merged meshes' objects: the pools, the through batches, the instanced draws (a capture puts out their glow). */
  *objects(): IterableIterator<THREE.Mesh | THREE.LineSegments> {
    for (const p of this.pools.values()) yield p.object;
    for (const b of this.through.values()) yield b.object;
    yield* this.inst.objects();
  }

  dispose(): void {
    this.disposed = true;
    this.runner.dispose();
    if (this.timer !== null) clearTimeout(this.timer);
    this.timer = null;
    for (const p of this.pools.values()) p.dispose();
    this.pools.clear();
    this.batches.clear();
    for (const b of this.through.values()) b.dispose();
    this.through.clear();
    this.inst.dispose();
    this.uses.clear();
    this.byObject.clear();
    this.records.clear();
    this.chunks.clear();
    this.dirty.clear();
    this.group.removeFromParent();
  }
}
