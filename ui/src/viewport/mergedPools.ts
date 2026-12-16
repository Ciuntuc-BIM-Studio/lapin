/**
 * The merged drawing's chunk batches drawn together (decision 3593; docs/plan-instancing.md, "Orbiting, step 3").
 *
 * The merged drawing (merged3d.ts) merges the elements per chunk of the model (6 m of height by 48 m cells in plan), so an edit
 * merges its chunk again, not the model. Each chunk had a merged mesh per material and kind of its own, and each was a draw:
 * the stress tower's 46 chunks made 383 of them, most of a moving frame's draws once the copies were instanced (decision 3590).
 *
 * Here a chunk's batch is a part of a pool: one mesh (one draw) for its material and kind over a pool cell of several chunks
 * (POOL_BANDS bands high by POOL_CELLS cells a side in plan). The chunk stays what is merged again: an edit's chunk writes its
 * new arrays in its own slot of the pool when they fit there (each slot keeps a little more room than it needs) and uploads
 * that range alone; a part that no longer fits goes after the others, and a pool that is full (or a quarter holes) is copied once into
 * buffers half again as large (its holes closed). What depended on the chunk's own mesh is kept per part:
 *
 * - **An element out of its batch** (lit, hidden, changed): its index range drawn as nothing in the pool, as it was in its
 *   chunk's mesh, and given back from the part's own index (`pristine`, from 0 at the part's first corner).
 * - **Levels** (mergedLod.ts): each part is still decided by its own sphere and its biggest element; a part left out has its whole
 *   range drawn as nothing, and comes back with its elements that are out still out. A pool none of whose parts is drawn is not drawn.
 * - **Culling**: three culls a pool by the sphere round its parts, so the pool cell bounds what a close view draws for nothing
 *   (a cell of four bands, 24 m: a close view of a tower's storey draws its pool's eight storeys, not the tower).
 * - **Slots start on a whole triangle and segment** (index entries in sixes): a draw reads its index three (two) at a time from
 *   its start, so a slot starting elsewhere would join its neighbours' corners into fans (the render guard's first catch).
 * - **Picking, sections, shadows, captures**: unchanged; the pool is drawn as a chunk's mesh was (never picked, the view's
 *   clipping planes, its material's shadows, a capture leaving out its lines and skipped elements by the pool's flags).
 *
 * localStorage `lapin.mergePool3d` = '0' draws each chunk's batch on its own again (a pool per chunk).
 */

import * as THREE from 'three';
import { releaseMaterial } from './materialRelease';
import { MAX_16, type MergedArrays } from './mergeArrays';

/** A pool's cell: chunk bands of height (CHUNK_Z each) and chunk cells a side in plan (CHUNK_XY each). */
export const POOL_BANDS = 4;
export const POOL_CELLS = 2;

let wanted: boolean | null = null;
/** Pools on, unless turned off for this browser (localStorage `lapin.mergePool3d` = '0': a pool per chunk). */
export function poolWanted(): boolean {
  if (wanted === null) { try { wanted = globalThis.localStorage?.getItem('lapin.mergePool3d') !== '0'; } catch { wanted = true; } }
  return wanted;
}
/** The switch set from here (the tests', the guards'; null reads localStorage again). */
export function setPoolWanted(on: boolean | null): void { wanted = on; }

/** The pool cell a chunk (`z:x:y`, merged3d's chunkOf) falls in: the chunk itself when pools are off. */
export function poolCell(chunk: string): string {
  if (!poolWanted()) return chunk;
  const m = /^(-?\d+):(-?\d+):(-?\d+)$/.exec(chunk);
  if (!m) return chunk;
  return `p${Math.floor(Number(m[1]) / POOL_BANDS)}:${Math.floor(Number(m[2]) / POOL_CELLS)}:${Math.floor(Number(m[3]) / POOL_CELLS)}`;
}

/** An element's range in a part, and whether its element is drawn from the batches now (merged3d's record). */
export interface PartMember { start: number; count: number; owner: { in: boolean } }

/** A chunk's batch as a part of its pool: its slot (corners and index entries: used, room) and its own index. */
export interface PoolPart {
  pool: MergedPool;
  /** Its own index, from 0 at its first corner: what an element's range gets back. */
  pristine: Uint16Array | Uint32Array;
  vStart: number; vCount: number; vCap: number;
  iStart: number; iCount: number; iCap: number;
  /** Drawn (its levels: mergedLod.ts); left out, its whole range draws nothing. */
  shown: boolean;
  /** Its elements' ranges (an element out of the batches stays out when the part is written again). */
  members: PartMember[];
  /** Its box (min x y z, max x y z) and sphere (centre, radius). */
  box: ArrayLike<number>;
  sphere: ArrayLike<number>;
  /** Still in its pool (a part let go is never written again). */
  alive: boolean;
}

/** The kind of a pool: its draw's attributes. */
export interface PoolKind { lines: boolean; uv: boolean; sil: boolean }

/**
 * Room a slot keeps beyond what it needs (a 32nd, at least a few corners), so a chunk merged again after an edit (a wall moved:
 * the same corners; a join changed: a few more) writes in place. The room draws as nothing (counted in the triangles drawn).
 */
const slack = (n: number, min: number): number => n + Math.max(min, n >> 5);
/**
 * A slot's index entries: with its room, a whole number of triangles and of segments (a multiple of 6). The draw reads its index
 * three (two) at a time from the start: a slot starting elsewhere would join the corners of its neighbours into fans.
 */
const slackIndex = (n: number): number => Math.ceil(slack(n, 48) / 6) * 6;
const NO_RAYCAST = () => undefined;
const ATTRS = ['position', 'normal', 'uv', 'other', 'nA', 'nB'] as const;
type AttrName = (typeof ATTRS)[number];
const SIZE: Record<AttrName, number> = { position: 3, normal: 3, uv: 2, other: 3, nA: 3, nB: 3 };

/** One material and kind over a pool cell: one mesh (one draw), its parts the chunks' batches. */
export class MergedPool {
  object: THREE.Mesh | THREE.LineSegments;
  readonly parts = new Set<PoolPart>();
  private vCap = 0;
  private iCap = 0;
  /** The end of the slots used, corners and index entries. */
  private vEnd = 0;
  private iEnd = 0;
  /** Times the pool was copied into larger buffers (the tests', the measures'). */
  grown = 0;

  constructor(readonly key: string, material: THREE.Material, readonly kind: PoolKind, from: { castShadow: boolean; receiveShadow: boolean; renderOrder: number },
    readonly ownMaterial: boolean, readonly skip: boolean) {
    const geo = new THREE.BufferGeometry();
    this.object = kind.lines ? new THREE.LineSegments(geo, material) : new THREE.Mesh(geo, material);
    const o = this.object;
    o.castShadow = from.castShadow;
    o.receiveShadow = from.receiveShadow;
    o.renderOrder = from.renderOrder;
    o.raycast = NO_RAYCAST;
    o.matrixAutoUpdate = false;
    o.userData.merged = key;
    o.userData.pool = true;
    if (kind.sil) o.userData.silhouette = true;
    o.visible = false;
  }

  get lines(): boolean { return this.kind.lines; }

  private attrs(): AttrName[] {
    const k = this.kind;
    return ATTRS.filter((n) => n === 'position' || (n === 'normal' && !k.lines) || (n === 'uv' && k.uv) || ((n === 'other' || n === 'nA' || n === 'nB') && k.sil));
  }

  /**
   * A chunk's merged arrays placed: in `old`'s slot when they fit (an edit's chunk merged again), else after the other parts
   * (the pool copied into larger buffers when full). `old` is let go either way.
   */
  place(a: MergedArrays, old: PoolPart | null, shown: boolean, members: PartMember[]): PoolPart {
    const n = a.position.length / 3, ni = a.index.length;
    const part: PoolPart = { pool: this, pristine: a.index, vStart: 0, vCount: n, vCap: 0, iStart: 0, iCount: ni, iCap: 0, shown, members, box: Array.from(a.box), sphere: Array.from(a.sphere), alive: true };
    if (old && old.alive && old.pool === this && n <= old.vCap && ni <= old.iCap) {
      // In its own slot: the room kept, only its range uploaded.
      part.vStart = old.vStart; part.vCap = old.vCap; part.iStart = old.iStart; part.iCap = old.iCap;
      old.alive = false;
      this.parts.delete(old);
    } else {
      if (old) this.free(old);
      part.vCap = slack(n, 16);
      part.iCap = slackIndex(ni);
      // Full, or a quarter of it holes (slots let go further in, drawn as nothing): copied again, the holes closed.
      if (this.vEnd + part.vCap > this.vCap || this.iEnd + part.iCap > this.iCap || this.holes() > this.iEnd / 4) this.grow(part.vCap, part.iCap);
      part.vStart = this.vEnd; part.iStart = this.iEnd;
      this.vEnd += part.vCap; this.iEnd += part.iCap;
    }
    this.parts.add(part);
    const g = this.object.geometry;
    for (const name of this.attrs()) {
      const src = a[name];
      const attr = g.getAttribute(name) as THREE.BufferAttribute;
      const s = SIZE[name];
      if (src) (attr.array as Float32Array).set(src, part.vStart * s);
      attr.addUpdateRange(part.vStart * s, n * s);
      attr.needsUpdate = true;
    }
    this.writeIndex(part);
    this.changed();
    return part;
  }

  /** A part let go: its range draws nothing; the slots at the end given back. */
  free(part: PoolPart): void {
    if (!part.alive || part.pool !== this) return;
    part.alive = false;
    this.parts.delete(part);
    const index = this.object.geometry.index;
    if (index) {
      (index.array as Uint32Array).fill(0, part.iStart, part.iStart + part.iCap);
      index.addUpdateRange(part.iStart, part.iCap);
      index.needsUpdate = true;
    }
    if (part.iStart + part.iCap === this.iEnd && part.vStart + part.vCap === this.vEnd) {
      // The last slot: the end comes back to the part before it (holes further in wait for the next growth).
      let iEnd = 0, vEnd = 0;
      for (const p of this.parts) { iEnd = Math.max(iEnd, p.iStart + p.iCap); vEnd = Math.max(vEnd, p.vStart + p.vCap); }
      this.iEnd = iEnd; this.vEnd = vEnd;
    }
    this.changed();
  }

  /** The index entries of the slots let go before the end. */
  private holes(): number {
    let used = 0;
    for (const p of this.parts) used += p.iCap;
    return this.iEnd - used;
  }

  /** Whether the pool holds no part (let go by its layer). */
  get empty(): boolean { return this.parts.size === 0; }

  /** A part drawn or left out (its levels). */
  show(part: PoolPart, on: boolean): void {
    if (!part.alive || part.shown === on) return;
    part.shown = on;
    this.writeIndex(part);
    this.syncVisible();
  }

  /** An element's range in a part drawn as nothing (it left the batches). */
  leave(part: PoolPart, start: number, count: number): void {
    if (!part.alive || !part.shown) return;
    const index = this.object.geometry.index!;
    const at = part.iStart + start;
    (index.array as Uint32Array).fill(0, at, at + count);
    index.addUpdateRange(at, count);
    index.needsUpdate = true;
  }

  /** An element's range in a part drawn again, from the part's own index. */
  back(part: PoolPart, start: number, count: number): void {
    if (!part.alive || !part.shown) return;
    const index = this.object.geometry.index!;
    const arr = index.array as Uint32Array, src = part.pristine, off = part.vStart, at = part.iStart + start;
    for (let i = 0; i < count; i++) arr[at + i] = src[start + i] + off;
    index.addUpdateRange(at, count);
    index.needsUpdate = true;
  }

  /** The index entries of a part as drawn now (the tests'). */
  indexOf(part: PoolPart): ArrayLike<number> {
    const arr = this.object.geometry.index!.array;
    return arr.subarray(part.iStart, part.iStart + part.iCount);
  }

  /** A part's index written whole: its own offset to its slot, its elements that are out drawn as nothing, nothing when left out. */
  private writeIndex(part: PoolPart): void {
    const index = this.object.geometry.index!;
    const arr = index.array as Uint32Array;
    if (!part.shown) arr.fill(0, part.iStart, part.iStart + part.iCap);
    else {
      const src = part.pristine, off = part.vStart, at = part.iStart;
      for (let i = 0; i < part.iCount; i++) arr[at + i] = src[i] + off;
      arr.fill(0, at + part.iCount, at + part.iCap);
      for (const m of part.members) if (!m.owner.in) arr.fill(0, at + m.start, at + m.start + m.count);
    }
    index.addUpdateRange(part.iStart, part.iCap);
    index.needsUpdate = true;
  }

  /**
   * Room for a slot more: every part copied, one after the other (holes closed), into buffers half again as large as what
   * the parts and the new one need; a new geometry (the old one let go on the graphics chip).
   */
  private grow(needV: number, needI: number): void {
    let liveV = 0, liveI = 0;
    for (const p of this.parts) { liveV += p.vCap; liveI += p.iCap; }
    const vCap = Math.ceil((liveV + needV) * 1.5), iCap = Math.ceil((liveI + needI) * 1.5);
    const old = this.object.geometry;
    const geo = new THREE.BufferGeometry();
    for (const name of this.attrs()) {
      const s = SIZE[name];
      const arr = new Float32Array(vCap * s);
      const from = old.getAttribute(name)?.array as Float32Array | undefined;
      if (from) {
        let v = 0;
        for (const p of this.parts) { arr.set(from.subarray(p.vStart * s, (p.vStart + p.vCount) * s), v * s); v += p.vCap; }
      }
      geo.setAttribute(name, new THREE.BufferAttribute(arr, s));
    }
    geo.setIndex(new THREE.BufferAttribute(vCap <= MAX_16 ? new Uint16Array(iCap) : new Uint32Array(iCap), 1));
    let v = 0, i = 0;
    for (const p of this.parts) { p.vStart = v; p.iStart = i; v += p.vCap; i += p.iCap; }
    this.vEnd = v; this.iEnd = i; this.vCap = vCap; this.iCap = iCap;
    this.object.geometry = geo;
    for (const p of this.parts) this.writeIndex(p);
    // Written whole at its first upload: no ranges.
    for (const name of [...this.attrs(), 'index'] as const) {
      const a = name === 'index' ? geo.index! : geo.getAttribute(name) as THREE.BufferAttribute;
      a.clearUpdateRanges();
    }
    old.dispose();
    this.grown++;
  }

  /** After a part came or went: the draw's length, its bounds (round its parts), drawn or not. */
  private changed(): void {
    const g = this.object.geometry;
    g.setDrawRange(0, this.iEnd);
    const box = g.boundingBox ?? (g.boundingBox = new THREE.Box3());
    box.makeEmpty();
    for (const p of this.parts) {
      box.expandByPoint(new THREE.Vector3(p.box[0], p.box[1], p.box[2]));
      box.expandByPoint(new THREE.Vector3(p.box[3], p.box[4], p.box[5]));
    }
    const sphere = g.boundingSphere ?? (g.boundingSphere = new THREE.Sphere());
    if (box.isEmpty()) { sphere.center.set(0, 0, 0); sphere.radius = -1; }
    else {
      box.getCenter(sphere.center);
      let r = 0;
      const c = sphere.center;
      for (const p of this.parts) r = Math.max(r, Math.hypot(p.sphere[0] - c.x, p.sphere[1] - c.y, p.sphere[2] - c.z) + p.sphere[3]);
      sphere.radius = r;
    }
    this.syncVisible();
  }

  /** Drawn while a part of it is. */
  syncVisible(): void {
    let on = false;
    for (const p of this.parts) if (p.shown && p.iCount > 0) { on = true; break; }
    this.object.visible = on;
  }

  dispose(): void {
    for (const p of this.parts) p.alive = false;
    this.parts.clear();
    this.object.removeFromParent();
    this.object.geometry.dispose();
    // A moment later (in-app report #330): a batch made again keeps its shader program compiled.
    if (this.ownMaterial) releaseMaterial(this.object.material as THREE.Material);
  }
}
