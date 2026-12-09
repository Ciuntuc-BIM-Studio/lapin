/**
 * A merged batch's arrays made from its parts' (forum topic 391, decision 1207; merged3d.ts): positions moved into world
 * space, normals turned with them, texture coordinates copied, indices offset; the batch's box and sphere; 16-bit indices
 * when the batch has at most 65,536 corners (half the index memory and upload). Plain typed arrays only, no three, so the
 * same code runs in the merge worker (merged3d.worker.ts) and, where there are no workers, on the page's thread.
 *
 * The worker's protocol: the page sends a job (its number, the chunk, and per batch its key, kind and parts' arrays, copied
 * by the structured clone since the elements keep theirs for picking); the worker answers with the job's number and per
 * batch the merged arrays and each part's index range, all of them transferred (moved, not copied) back.
 */

export interface PartArrays {
  position: Float32Array;
  normal?: Float32Array | null;
  uv?: Float32Array | null;
  index?: Uint16Array | Uint32Array | null;
  /** The part's world matrix (column-major, three's), or null when it is the identity. */
  matrix?: ArrayLike<number> | null;
  /**
   * A silhouette line set's own attributes (silhouettes.ts): each corner's other end (a point, moved as the positions are) and
   * the two faces' normals (turned as the normals are). Present only in a silhouette batch.
   */
  other?: Float32Array | null;
  nA?: Float32Array | null;
  nB?: Float32Array | null;
  /** Its material's colour (linear), given to each of its corners in a tinted batch (r, g, b). */
  tint?: readonly [number, number, number] | null;
}

export interface MergedArrays {
  position: Float32Array;
  normal: Float32Array | null;
  uv: Float32Array | null;
  /** A silhouette batch's other ends and faces' normals, in world space (null otherwise). */
  other?: Float32Array | null;
  nA?: Float32Array | null;
  nB?: Float32Array | null;
  /** A tinted batch's corner colours (r, g, b: each part's material colour; null otherwise). */
  color?: Float32Array | null;
  index: Uint16Array | Uint32Array;
  /** Per part: where its indices start and how many (start, count, start, count…). */
  ranges: Uint32Array;
  /** min x y z, max x y z. */
  box: Float64Array;
  /** centre x y z, radius. */
  sphere: Float64Array;
}

/** Corners a 16-bit index can number. */
export const MAX_16 = 65536;

/** Points moved by a world matrix (column-major), from `src` into `out` at `o`. */
function movePoints(src: Float32Array, out: Float32Array, o: number, m: ArrayLike<number> | null): void {
  if (!m) { out.set(src, o); return; }
  const a0 = m[0], a1 = m[1], a2 = m[2], a4 = m[4], a5 = m[5], a6 = m[6], a8 = m[8], a9 = m[9], a10 = m[10], a12 = m[12], a13 = m[13], a14 = m[14];
  for (let i = 0; i < src.length; i += 3) {
    const x = src[i], y = src[i + 1], z = src[i + 2];
    out[o + i] = a0 * x + a4 * y + a8 * z + a12;
    out[o + i + 1] = a1 * x + a5 * y + a9 * z + a13;
    out[o + i + 2] = a2 * x + a6 * y + a10 * z + a14;
  }
}

/** Directions turned by a normal matrix (or copied when there is none), made unit, from `src` into `out` at `o`. */
function turnNormals(src: Float32Array, out: Float32Array, o: number, nm: Float64Array | null): void {
  if (!nm) { out.set(src, o); return; }
  for (let i = 0; i < src.length; i += 3) {
    const x = src[i], y = src[i + 1], z = src[i + 2];
    const nx = nm[0] * x + nm[3] * y + nm[6] * z, ny = nm[1] * x + nm[4] * y + nm[7] * z, nz = nm[2] * x + nm[5] * y + nm[8] * z;
    const l = Math.hypot(nx, ny, nz) || 1;
    out[o + i] = nx / l; out[o + i + 1] = ny / l; out[o + i + 2] = nz / l;
  }
}

/**
 * The parts merged. `lines`: positions and indices only; `uv`: texture coordinates kept (every part must have them);
 * `sil`: silhouette line sets, whose other ends and faces' normals are moved into world space with them (forum topic 391,
 * decision 2270); `tint`: each part's colour written to its corners (a see-through batch over materials that differ only by
 * it, decision 2271). A part without an index is numbered in order.
 */
export function mergeParts(parts: readonly PartArrays[], lines: boolean, uv: boolean, sil = false, tint = false): MergedArrays {
  let verts = 0, idx = 0;
  for (const p of parts) {
    const n = p.position.length / 3;
    verts += n;
    idx += p.index ? p.index.length : n;
  }
  const pos = new Float32Array(verts * 3);
  const nor = lines ? null : new Float32Array(verts * 3);
  const tex = uv && !lines ? new Float32Array(verts * 2) : null;
  const col = tint ? new Float32Array(verts * 3) : null;
  const oth = sil ? new Float32Array(verts * 3) : null, na = sil ? new Float32Array(verts * 3) : null, nb = sil ? new Float32Array(verts * 3) : null;
  const index = verts <= MAX_16 ? new Uint16Array(idx) : new Uint32Array(idx);
  const ranges = new Uint32Array(parts.length * 2);
  let minX = Infinity, minY = Infinity, minZ = Infinity, maxX = -Infinity, maxY = -Infinity, maxZ = -Infinity;
  let vo = 0, io = 0;
  for (let k = 0; k < parts.length; k++) {
    const p = parts[k];
    const src = p.position;
    const n = src.length / 3;
    const m = p.matrix && !isIdentity(p.matrix) ? p.matrix : null;
    const o = vo * 3;
    movePoints(src, pos, o, m);
    if (oth && na && nb) {
      const nm = m ? normalMatrix(m) : null;
      if (p.other?.length === n * 3) movePoints(p.other, oth, o, m); else oth.set(pos.subarray(o, o + n * 3), o);
      if (p.nA?.length === n * 3) turnNormals(p.nA, na, o, nm);
      if (p.nB?.length === n * 3) turnNormals(p.nB, nb, o, nm);
    }
    for (let i = o; i < o + n * 3; i += 3) {
      const x = pos[i], y = pos[i + 1], z = pos[i + 2];
      if (x < minX) minX = x; if (x > maxX) maxX = x;
      if (y < minY) minY = y; if (y > maxY) maxY = y;
      if (z < minZ) minZ = z; if (z > maxZ) maxZ = z;
    }
    if (nor) {
      const ns = p.normal;
      if (ns && ns.length === n * 3) turnNormals(ns, nor, o, m ? normalMatrix(m) : null);
    }
    if (tex && p.uv) tex.set(p.uv.subarray(0, n * 2), vo * 2);
    if (col) { const t = p.tint ?? [1, 1, 1]; for (let i = vo * 3; i < (vo + n) * 3; i += 3) { col[i] = t[0]; col[i + 1] = t[1]; col[i + 2] = t[2]; } }
    const start = io;
    if (p.index) { const a = p.index; for (let i = 0; i < a.length; i++) index[io++] = a[i] + vo; }
    else for (let i = 0; i < n; i++) index[io++] = vo + i;
    ranges[2 * k] = start;
    ranges[2 * k + 1] = io - start;
    vo += n;
  }
  const box = new Float64Array(verts ? [minX, minY, minZ, maxX, maxY, maxZ] : [0, 0, 0, 0, 0, 0]);
  const cx = (box[0] + box[3]) / 2, cy = (box[1] + box[4]) / 2, cz = (box[2] + box[5]) / 2;
  // As three's: the box's centre, the farthest corner from it.
  let r2 = 0;
  for (let i = 0; i < verts * 3; i += 3) {
    const dx = pos[i] - cx, dy = pos[i + 1] - cy, dz = pos[i + 2] - cz;
    const d = dx * dx + dy * dy + dz * dz;
    if (d > r2) r2 = d;
  }
  return { position: pos, normal: nor, uv: tex, other: oth, nA: na, nB: nb, color: col, index, ranges, box, sphere: new Float64Array([cx, cy, cz, Math.sqrt(r2)]) };
}

function isIdentity(m: ArrayLike<number>): boolean {
  for (let i = 0; i < 16; i++) if (m[i] !== (i % 5 === 0 ? 1 : 0)) return false;
  return true;
}

/** The inverse transpose of a matrix's upper 3 × 3, column-major (three's Matrix3.getNormalMatrix). */
export function normalMatrix(m: ArrayLike<number>): Float64Array {
  const a = m[0], b = m[1], c = m[2], d = m[4], e = m[5], f = m[6], g = m[8], h = m[9], i = m[10];
  // Inverse of [[a d g],[b e h],[c f i]] (columns), then transposed.
  const A = e * i - f * h, B = -(b * i - c * h), C = b * f - c * e;
  const det = a * A + d * B + g * C || 1e-30;
  const D = -(d * i - g * f), E = a * i - g * c, F = -(a * f - d * c);
  const G = d * h - g * e, H = -(a * h - g * b), I = a * e - d * b;
  // The cofactors over the determinant, rows [A B C], [D E F], [G H I], laid out by columns.
  return new Float64Array([A / det, D / det, G / det, B / det, E / det, H / det, C / det, F / det, I / det]);
}

/** The arrays a merged batch hands over (to transfer them). */
export function buffersOf(a: MergedArrays): ArrayBuffer[] {
  const out = [a.position.buffer, a.index.buffer, a.ranges.buffer, a.box.buffer, a.sphere.buffer] as ArrayBuffer[];
  if (a.normal) out.push(a.normal.buffer as ArrayBuffer);
  if (a.uv) out.push(a.uv.buffer as ArrayBuffer);
  for (const x of [a.other, a.nA, a.nB, a.color]) if (x) out.push(x.buffer as ArrayBuffer);
  return out;
}

/** The worker's protocol. */
export interface MergeBatchRequest { key: string; lines: boolean; uv: boolean; sil?: boolean; parts: PartArrays[] }
export interface MergeRequest { job: number; chunk: string; batches: MergeBatchRequest[] }
export interface MergeReply { job: number; chunk: string; batches: { key: string; arrays: MergedArrays }[]; ms: number; error?: string }

/** A job done: what the worker posts back, and the buffers it moves with it. */
export function handleMerge(req: MergeRequest, now: () => number = () => performance.now()): { reply: MergeReply; transfer: ArrayBuffer[] } {
  const t0 = now();
  const transfer: ArrayBuffer[] = [];
  try {
    const batches = req.batches.map((b) => {
      const arrays = mergeParts(b.parts, b.lines, b.uv, b.sil ?? false);
      transfer.push(...buffersOf(arrays));
      return { key: b.key, arrays };
    });
    return { reply: { job: req.job, chunk: req.chunk, batches, ms: now() - t0 }, transfer };
  } catch (e) {
    return { reply: { job: req.job, chunk: req.chunk, batches: [], ms: now() - t0, error: String(e) }, transfer: [] };
  }
}

/**
 * The merge, in a worker when the page can make one (`make`), else here. Jobs answer in the order sent; a worker that fails
 * (or answers an error) is let go and the job, and every one after it, is done here.
 */
export class MergeRunner {
  private worker: Worker | null = null;
  private tried = false;
  private nextJob = 1;
  private readonly waiting = new Map<number, { req: MergeRequest; resolve: (r: MergeReply) => void }>();

  constructor(private readonly make: (() => Worker | null) | null) {}

  /** Whether jobs go to a worker. */
  get threaded(): boolean { return this.port() !== null; }

  private port(): Worker | null {
    if (this.tried) return this.worker;
    this.tried = true;
    try { this.worker = this.make?.() ?? null; } catch { this.worker = null; }
    if (this.worker) {
      this.worker.onmessage = (e: MessageEvent<MergeReply>) => this.answered(e.data);
      this.worker.onerror = () => this.fail();
    }
    return this.worker;
  }

  private answered(r: MergeReply): void {
    const w = this.waiting.get(r.job);
    if (!w) return;
    this.waiting.delete(r.job);
    if (r.error) { w.resolve(handleMerge(w.req).reply); return; }
    w.resolve(r);
  }

  private fail(): void {
    this.worker?.terminate();
    this.worker = null;
    for (const [job, w] of [...this.waiting]) { this.waiting.delete(job); w.resolve(handleMerge(w.req).reply); }
  }

  /** A chunk's batches merged. */
  run(chunk: string, batches: MergeBatchRequest[]): Promise<MergeReply> {
    const req: MergeRequest = { job: this.nextJob++, chunk, batches };
    const w = this.port();
    if (!w) return Promise.resolve(handleMerge(req).reply);
    return new Promise((resolve) => {
      this.waiting.set(req.job, { req, resolve });
      try { w.postMessage(req); } catch { this.fail(); }
    });
  }

  /** A chunk's batches merged here, now (the tests', and a page without workers). */
  runHere(chunk: string, batches: MergeBatchRequest[]): MergeReply {
    return handleMerge({ job: this.nextJob++, chunk, batches }).reply;
  }

  dispose(): void {
    this.worker?.terminate();
    this.worker = null;
    this.waiting.clear();
  }
}
