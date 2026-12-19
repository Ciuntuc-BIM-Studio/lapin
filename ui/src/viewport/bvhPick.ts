/**
 * Fast 3D AABB BVH for O(log N) element picking on large models up to 1M elements
 * (docs/plan-instancing.md, GitHub #202, Amânate #42).
 * Flat typed-array node layout: zero GC pressure during ray traversal.
 */

export interface BvhItem {
  id: string;
  minX: number; minY: number; minZ: number;
  maxX: number; maxY: number; maxZ: number;
}

export interface ElementBvh {
  readonly count: number;
  readonly ids: readonly string[];
  /** Node bounds: 6 floats per node [minX, minY, minZ, maxX, maxY, maxZ]. */
  readonly bounds: Float32Array;
  /** Left child index (>= 0) or negative encoded leaf start (-start - 1). */
  readonly left: Int32Array;
  /** Right child index (for internal nodes) or leaf count (for leaf nodes). */
  readonly right: Int32Array;
  /** Item indices reordered into leaf buckets. */
  readonly order: Int32Array;
}

const LEAF_SIZE = 8;

/** Build a median-split 3D AABB BVH over `items` (handles 1M elements in ~150 ms). */
export function buildElementBvh(items: readonly BvhItem[]): ElementBvh {
  const n = items.length;
  const ids = items.map((x) => x.id);
  const order = new Int32Array(n);
  const cx = new Float32Array(n);
  const cy = new Float32Array(n);
  const cz = new Float32Array(n);
  for (let i = 0; i < n; i++) {
    order[i] = i;
    const it = items[i];
    cx[i] = 0.5 * (it.minX + it.maxX);
    cy[i] = 0.5 * (it.minY + it.maxY);
    cz[i] = 0.5 * (it.minZ + it.maxZ);
  }

  const maxNodes = Math.max(1, n * 2);
  const bounds = new Float32Array(maxNodes * 6);
  const left = new Int32Array(maxNodes);
  const right = new Int32Array(maxNodes);
  let nodeCount = 0;

  function build(start: number, end: number): number {
    const idx = nodeCount++;
    let minX = Infinity, minY = Infinity, minZ = Infinity;
    let maxX = -Infinity, maxY = -Infinity, maxZ = -Infinity;
    let cMinX = Infinity, cMinY = Infinity, cMinZ = Infinity;
    let cMaxX = -Infinity, cMaxY = -Infinity, cMaxZ = -Infinity;

    for (let i = start; i < end; i++) {
      const it = items[order[i]];
      if (it.minX < minX) minX = it.minX;
      if (it.minY < minY) minY = it.minY;
      if (it.minZ < minZ) minZ = it.minZ;
      if (it.maxX > maxX) maxX = it.maxX;
      if (it.maxY > maxY) maxY = it.maxY;
      if (it.maxZ > maxZ) maxZ = it.maxZ;
      const x = cx[order[i]], y = cy[order[i]], z = cz[order[i]];
      if (x < cMinX) cMinX = x; if (x > cMaxX) cMaxX = x;
      if (y < cMinY) cMinY = y; if (y > cMaxY) cMaxY = y;
      if (z < cMinZ) cMinZ = z; if (z > cMaxZ) cMaxZ = z;
    }

    const b = idx * 6;
    bounds[b] = minX; bounds[b + 1] = minY; bounds[b + 2] = minZ;
    bounds[b + 3] = maxX; bounds[b + 4] = maxY; bounds[b + 5] = maxZ;

    const count = end - start;
    if (count <= LEAF_SIZE) {
      left[idx] = -start - 1;
      right[idx] = count;
      return idx;
    }

    const dx = cMaxX - cMinX, dy = cMaxY - cMinY, dz = cMaxZ - cMinZ;
    const axis = dx >= dy && dx >= dz ? 0 : dy >= dz ? 1 : 2;
    const centroids = axis === 0 ? cx : axis === 1 ? cy : cz;
    const midVal = axis === 0 ? 0.5 * (cMinX + cMaxX) : axis === 1 ? 0.5 * (cMinY + cMaxY) : 0.5 * (cMinZ + cMaxZ);

    // In-place partition around centroid midpoint
    let lo = start, hi = end - 1;
    while (lo <= hi) {
      if (centroids[order[lo]] < midVal) lo++;
      else {
        const tmp = order[lo];
        order[lo] = order[hi];
        order[hi] = tmp;
        hi--;
      }
    }
    const mid = lo === start || lo === end ? (start + end) >> 1 : lo;
    left[idx] = build(start, mid);
    right[idx] = build(mid, end);
    return idx;
  }

  if (n > 0) build(0, n);
  return {
    count: n,
    ids,
    bounds: bounds.subarray(0, nodeCount * 6),
    left: left.subarray(0, nodeCount),
    right: right.subarray(0, nodeCount),
    order,
  };
}

export interface BvhRayHit {
  id: string;
  index: number;
  t: number;
}

/** Ray-AABB slab intersection returning entry distance t >= 0, or -1 if missed. */
function hitBox(
  ox: number, oy: number, oz: number,
  invX: number, invY: number, invZ: number,
  minX: number, minY: number, minZ: number,
  maxX: number, maxY: number, maxZ: number,
  maxT: number,
): number {
  const t1 = (minX - ox) * invX, t2 = (maxX - ox) * invX;
  let tmin = Math.min(t1, t2), tmax = Math.max(t1, t2);
  const t3 = (minY - oy) * invY, t4 = (maxY - oy) * invY;
  tmin = Math.max(tmin, Math.min(t3, t4));
  tmax = Math.min(tmax, Math.max(t3, t4));
  const t5 = (minZ - oz) * invZ, t6 = (maxZ - oz) * invZ;
  tmin = Math.max(tmin, Math.min(t5, t6));
  tmax = Math.min(tmax, Math.max(t5, t6));
  if (tmax < 0 || tmin > tmax || tmin > maxT) return -1;
  return tmin >= 0 ? tmin : 0;
}

/**
 * Raycast against an `ElementBvh` returning candidate hits sorted nearest-first (O(log N)).
 * Pass `items` to test exact per-item AABBs inside leaf buckets.
 */
export function raycastElementBvh(
  bvh: ElementBvh,
  items: readonly BvhItem[],
  origin: readonly [number, number, number],
  dir: readonly [number, number, number],
  maxDistance = Infinity,
): BvhRayHit[] {
  if (bvh.count === 0) return [];
  const [ox, oy, oz] = origin;
  const invX = Math.abs(dir[0]) > 1e-12 ? 1 / dir[0] : (dir[0] >= 0 ? 1e12 : -1e12);
  const invY = Math.abs(dir[1]) > 1e-12 ? 1 / dir[1] : (dir[1] >= 0 ? 1e12 : -1e12);
  const invZ = Math.abs(dir[2]) > 1e-12 ? 1 / dir[2] : (dir[2] >= 0 ? 1e12 : -1e12);

  const hits: BvhRayHit[] = [];
  const stack = [0];
  const { bounds, left, right, order } = bvh;

  while (stack.length > 0) {
    const node = stack.pop()!;
    const b = node * 6;
    if (hitBox(ox, oy, oz, invX, invY, invZ, bounds[b], bounds[b + 1], bounds[b + 2], bounds[b + 3], bounds[b + 4], bounds[b + 5], maxDistance) < 0)
      continue;

    const l = left[node];
    if (l < 0) {
      const start = -l - 1;
      const end = start + right[node];
      for (let i = start; i < end; i++) {
        const idx = order[i];
        const it = items[idx];
        const t = hitBox(ox, oy, oz, invX, invY, invZ, it.minX, it.minY, it.minZ, it.maxX, it.maxY, it.maxZ, maxDistance);
        if (t >= 0) hits.push({ id: it.id, index: idx, t });
      }
    } else {
      stack.push(l, right[node]);
    }
  }

  hits.sort((a, b) => a.t - b.t);
  return hits;
}
