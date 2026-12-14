/**
 * Parts sent as another part's render placed (decision 3472): a free bar set's copies, and bars of one shape in other sets, travel
 * as a reference to a shared mesh's part (`RenderPart.of`) and 12 numbers, the mesh once in the diff that first needs it. A bridge's
 * 14,069 bars were 3 GB of render sent whole, now about 30 MB.
 *
 * The 3D view draws such a part from the mesh's geometry placed (Viewport3D's meshOf: one geometry for every copy, instanced by the
 * merged drawing). Anything else that reads a part's arrays (picking by edges, the walker, exports, a section's box) still finds
 * them: they are the mesh part's placed, worked out when first read and held only while something holds them (a WeakRef), so a
 * model of thousands of copies never keeps them all.
 */

import type { PartRef, RenderItem, RenderLod, RenderPart, SharedMesh } from './protocol';

type M = ArrayLike<number>;

/** Whether the placement is a move alone (its normals the mesh's own). */
const moveOnly = (m: M): boolean => m[0] === 1 && m[1] === 0 && m[2] === 0 && m[3] === 0 && m[4] === 1 && m[5] === 0 && m[6] === 0 && m[7] === 0 && m[8] === 1;

/** Points (x y z …, every `stride` numbers the first `count` placed, the next `dirs` turned) as a new array. */
function placed(src: Float32Array, m: M, stride = 3, count = 3, dirs = 0): Float32Array {
  const out = new Float32Array(src.length);
  for (let i = 0; i + stride <= src.length; i += stride)
    for (let j = 0; j < count + dirs; j += 3) {
      const x = src[i + j], y = src[i + j + 1], z = src[i + j + 2];
      const at = j < count;
      out[i + j] = (at ? m[9] : 0) + m[0] * x + m[3] * y + m[6] * z;
      out[i + j + 1] = (at ? m[10] : 0) + m[1] * x + m[4] * y + m[7] * z;
      out[i + j + 2] = (at ? m[11] : 0) + m[2] * x + m[5] * y + m[8] * z;
    }
  return out;
}

/** A value made when first read and kept only while something holds it (a WeakRef holds it at least to the end of the current task). */
function weak<T extends object>(make: () => T): () => T {
  let ref: WeakRef<T> | null = null;
  return () => {
    const known = ref?.deref();
    if (known) return known;
    const made = make();
    ref = new WeakRef(made);
    return made;
  };
}

const EMPTY_F = new Float32Array(0);
const EMPTY_I = new Int32Array(0);

/** The mesh part a reference draws, or null when its mesh is not there. */
export function refSource(of: PartRef, meshes: ReadonlyMap<string, SharedMesh>): RenderPart | null {
  return meshes.get(of.mesh)?.parts[of.part] ?? null;
}

/**
 * A part sent as a reference, with its arrays as getters (the mesh part's placed, made when read); `src` null (no mesh): empty.
 * Its own name, colour, material, layers modes, key, grain and reference stay as they came.
 */
export function lazyPart(p: RenderPart, src: RenderPart | null): RenderPart {
  const of = p.of!;
  const m = of.matrix;
  const move = moveOnly(m);
  const out: RenderPart = { ...p };
  const define = <K extends keyof RenderPart>(key: K, get: () => RenderPart[K]) => Object.defineProperty(out, key, { get, enumerable: true, configurable: true });
  if (!src) {
    define('positions', () => EMPTY_F); define('normals', () => EMPTY_F); define('indices', () => EMPTY_I); define('edges', () => EMPTY_F);
    define('lods', () => null); define('soft', () => null);
    return out;
  }
  define('positions', weak(() => placed(src.positions, m)));
  define('normals', move ? () => src.normals : weak(() => placed(src.normals, m, 3, 0, 3)));
  define('indices', () => src.indices);
  define('edges', weak(() => placed(src.edges, m)));
  const lods = src.lods?.length ? weak((): RenderLod[] => src.lods!.map((l) => ({
    error: l.error, positions: placed(l.positions, m), normals: move ? l.normals : placed(l.normals, m, 3, 0, 3), indices: l.indices, edges: placed(l.edges, m),
  }))) : () => null;
  define('lods', lods);
  // A soft edge is 12 numbers: its two ends, then its two faces' normals.
  const soft = src.soft;
  define('soft', soft ? weak(() => placed(soft, m, 12, 6, 6)) : () => null);
  return out;
}

/**
 * An item whose parts sent as references (decision 3472) read as parts with arrays of their own (lazyPart), the meshes those
 * name taken from `meshes`; an item without any, as it is.
 */
export function withPartRefs(item: RenderItem, meshes: ReadonlyMap<string, SharedMesh>): RenderItem {
  const parts = item.parts;
  if (!parts?.some((p) => p.of)) return item;
  return { ...item, parts: parts.map((p) => (p.of ? lazyPart(p, refSource(p.of, meshes)) : p)) };
}

/** The eight corners (x y z each) of a reference's mesh part's box placed, without placing every point; null when it is no reference or its mesh is not there. */
export function refCorners(p: RenderPart, meshes: ReadonlyMap<string, SharedMesh>): Float32Array | null {
  if (!p.of) return null;
  const src = refSource(p.of, meshes);
  const b = src ? ownBox(src.positions) : null;
  if (!b) return null;
  const m = p.of.matrix;
  const o = new Float32Array(24);
  for (let k = 0; k < 8; k++) {
    const x = b[k & 1 ? 3 : 0], y = b[k & 2 ? 4 : 1], z = b[k & 4 ? 5 : 2];
    o[3 * k] = m[9] + m[0] * x + m[3] * y + m[6] * z;
    o[3 * k + 1] = m[10] + m[1] * x + m[4] * y + m[7] * z;
    o[3 * k + 2] = m[11] + m[2] * x + m[5] * y + m[8] * z;
  }
  return o;
}

/** A reference's box in the world (min x y z, max x y z): its corners' (refCorners); null otherwise. */
export function refBox(p: RenderPart, meshes: ReadonlyMap<string, SharedMesh>): number[] | null {
  const c = refCorners(p, meshes);
  if (!c) return null;
  const o = [Infinity, Infinity, Infinity, -Infinity, -Infinity, -Infinity];
  for (let i = 0; i < 24; i += 3) for (let a = 0; a < 3; a++) { o[a] = Math.min(o[a], c[i + a]); o[3 + a] = Math.max(o[3 + a], c[i + a]); }
  return o;
}

const boxes = new WeakMap<Float32Array, number[] | null>();
/** A mesh part's own box, once per array. */
function ownBox(xyz: Float32Array): number[] | null {
  if (boxes.has(xyz)) return boxes.get(xyz)!;
  let b: number[] | null = null;
  for (let i = 0; i + 2 < xyz.length; i += 3) {
    if (!b) { b = [xyz[i], xyz[i + 1], xyz[i + 2], xyz[i], xyz[i + 1], xyz[i + 2]]; continue; }
    for (let a = 0; a < 3; a++) { b[a] = Math.min(b[a], xyz[i + a]); b[3 + a] = Math.max(b[3 + a], xyz[i + a]); }
  }
  boxes.set(xyz, b);
  return b;
}
