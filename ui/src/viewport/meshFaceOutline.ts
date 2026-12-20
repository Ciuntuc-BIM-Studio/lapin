/**
 * The outline of a mesh's flat face (forum topic 421, item 4, A3; docs/plan-modelling-workflow-421.md §4): the triangle a pick
 * hit and its coplanar neighbours, joined across shared corners, drawn round. What a face tool lights when the engine names no
 * face (core.faceAt null: a mesh, an imported body), so Align in 3D shows the whole face the pointer is on, not one triangle.
 * Pure: the positions and the index of a geometry, in its own coordinates, and a matrix to the world.
 */

/** Two triangles lie on one face when their normals are within this (about 0.5°) and their corners within 1 mm of its plane. */
const COS_TOL = Math.cos(0.5 * Math.PI / 180);
const PLANE_TOL = 1e-3;
/** A face larger than this many triangles is cut short (a terrain, a huge mesh): the outline is of what was gathered. */
const MAX_TRIANGLES = 20000;

type V3 = [number, number, number];

const sub = (a: V3, b: V3): V3 => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
const cross = (a: V3, b: V3): V3 => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const dot = (a: V3, b: V3) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

/** A column-major 4×4 matrix (three.js's `elements`) applied to a point. */
function apply(m: ArrayLike<number> | undefined, p: V3): V3 {
  if (!m) return p;
  const [x, y, z] = p;
  return [m[0] * x + m[4] * y + m[8] * z + m[12], m[1] * x + m[5] * y + m[9] * z + m[13], m[2] * x + m[6] * y + m[10] * z + m[14]];
}

/**
 * The outer outline (world coordinates, in order round the face) of the flat face triangle `tri` lies on, or null when the
 * triangle is degenerate or the face is that one triangle's (its outline is then its three corners). Corners within a tenth of a
 * millimetre are one corner, so a mesh whose triangles do not share vertices still joins; corners along a straight side are left out.
 */
export function meshFaceOutline(positions: ArrayLike<number>, index: ArrayLike<number> | null, tri: number, matrix?: ArrayLike<number>): number[][] | null {
  const count = index ? Math.floor(index.length / 3) : Math.floor(positions.length / 9);
  if (tri < 0 || tri >= count) return null;
  const corner = (t: number, k: number): V3 => {
    const v = index ? index[t * 3 + k] : t * 3 + k;
    return apply(matrix, [positions[v * 3], positions[v * 3 + 1], positions[v * 3 + 2]]);
  };
  const normalOf = (a: V3, b: V3, c: V3): V3 | null => {
    const n = cross(sub(b, a), sub(c, a));
    const l = Math.hypot(n[0], n[1], n[2]);
    return l > 1e-12 ? [n[0] / l, n[1] / l, n[2] / l] : null;
  };
  const seed = [corner(tri, 0), corner(tri, 1), corner(tri, 2)] as const;
  const n = normalOf(seed[0], seed[1], seed[2]);
  if (!n) return null;
  const d = dot(n, seed[0]);
  // Every triangle on the seed's plane facing its way, its corners keyed so shared corners meet.
  const key = (p: V3) => `${Math.round(p[0] * 1e4)},${Math.round(p[1] * 1e4)},${Math.round(p[2] * 1e4)}`;
  const points = new Map<string, V3>();
  const tris: string[][] = [];
  const seedAt: number[] = [];
  for (let t = 0; t < count; t++) {
    const a = corner(t, 0), b = corner(t, 1), c = corner(t, 2);
    if (Math.abs(dot(n, a) - d) > PLANE_TOL || Math.abs(dot(n, b) - d) > PLANE_TOL || Math.abs(dot(n, c) - d) > PLANE_TOL) continue;
    const m = normalOf(a, b, c);
    if (!m || dot(m, n) < COS_TOL) continue;
    const ks = [a, b, c].map((p) => { const k = key(p); if (!points.has(k)) points.set(k, p); return k; });
    if (t === tri) seedAt.push(tris.length);
    tris.push(ks);
  }
  if (!seedAt.length) return null;
  // Joined to the seed across shared sides (edges keyed both ways), as far as they reach.
  const edgeKey = (a: string, b: string) => (a < b ? `${a}|${b}` : `${b}|${a}`);
  const bySide = new Map<string, number[]>();
  tris.forEach((ks, i) => { for (let k = 0; k < 3; k++) { const e = edgeKey(ks[k], ks[(k + 1) % 3]); const l = bySide.get(e); if (l) l.push(i); else bySide.set(e, [i]); } });
  const taken = new Set<number>([seedAt[0]]);
  const stack = [seedAt[0]];
  while (stack.length && taken.size < MAX_TRIANGLES) {
    const i = stack.pop()!;
    const ks = tris[i];
    for (let k = 0; k < 3; k++)
      for (const j of bySide.get(edgeKey(ks[k], ks[(k + 1) % 3])) ?? []) if (!taken.has(j)) { taken.add(j); stack.push(j); }
  }
  // The sides used once are the face's boundary, each kept in its triangle's sense (counter-clockwise seen along the normal).
  const uses = new Map<string, number>();
  for (const i of taken) { const ks = tris[i]; for (let k = 0; k < 3; k++) { const e = edgeKey(ks[k], ks[(k + 1) % 3]); uses.set(e, (uses.get(e) ?? 0) + 1); } }
  const next = new Map<string, string>();
  for (const i of taken) {
    const ks = tris[i];
    for (let k = 0; k < 3; k++) { const a = ks[k], b = ks[(k + 1) % 3]; if (uses.get(edgeKey(a, b)) === 1) next.set(a, b); }
  }
  // The loops; the outer one is the longest round.
  let best: string[] = [];
  let bestLength = -1;
  const done = new Set<string>();
  for (const start of next.keys()) {
    if (done.has(start)) continue;
    const loop: string[] = [];
    let at: string | undefined = start;
    while (at !== undefined && !done.has(at)) { done.add(at); loop.push(at); at = next.get(at); }
    if (loop.length < 3) continue;
    let length = 0;
    for (let i = 0; i < loop.length; i++) { const p = points.get(loop[i])!, q = points.get(loop[(i + 1) % loop.length])!; length += Math.hypot(...sub(q, p)); }
    if (length > bestLength) { bestLength = length; best = loop; }
  }
  if (best.length < 3) return null;
  // Corners along a straight side are not corners.
  const pts = best.map((k) => points.get(k)!);
  const out = pts.filter((p, i) => {
    const a = pts[(i + pts.length - 1) % pts.length], b = pts[(i + 1) % pts.length];
    const u = sub(p, a), v = sub(b, p);
    const c = cross(u, v);
    return Math.hypot(c[0], c[1], c[2]) > 1e-6 * Math.hypot(...u) * Math.hypot(...v);
  });
  return out.length >= 3 ? out.map((p) => [p[0], p[1], p[2]]) : null;
}
