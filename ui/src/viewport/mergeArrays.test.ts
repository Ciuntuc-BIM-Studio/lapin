import { describe, expect, it } from 'vitest';
import * as THREE from 'three';
import { handleMerge, MAX_16, mergeParts, MergeRunner, normalMatrix, type MergeReply, type MergeRequest, type PartArrays } from './mergeArrays';

const box = (): THREE.BufferGeometry => new THREE.BoxGeometry(1, 2, 3).translate(0.5, 0, 0);
const partOf = (g: THREE.BufferGeometry, m: THREE.Matrix4 | null): PartArrays => ({
  position: g.getAttribute('position').array as Float32Array,
  normal: g.getAttribute('normal').array as Float32Array,
  uv: g.getAttribute('uv')?.array as Float32Array,
  index: g.index?.array as Uint16Array,
  matrix: m ? m.elements : null,
});

describe('mergeParts', () => {
  it('moves positions and turns normals as three does, offsets indices, gives each part its range', () => {
    const g = box();
    const m = new THREE.Matrix4().compose(new THREE.Vector3(10, -4, 3), new THREE.Quaternion().setFromEuler(new THREE.Euler(0.3, 1.1, -0.4)), new THREE.Vector3(2, 1, 0.5));
    const out = mergeParts([partOf(g, null), partOf(g, m)], false, true);
    const n = g.getAttribute('position').count;
    expect(out.position.length).toBe(2 * n * 3);
    expect(out.index).toBeInstanceOf(Uint16Array);
    expect(Array.from(out.ranges)).toEqual([0, g.index!.count, g.index!.count, g.index!.count]);
    const v = new THREE.Vector3(), nv = new THREE.Vector3(), nm = new THREE.Matrix3().getNormalMatrix(m);
    for (let i = 0; i < n; i++) {
      v.fromBufferAttribute(g.getAttribute('position') as THREE.BufferAttribute, i).applyMatrix4(m);
      expect(out.position[(n + i) * 3]).toBeCloseTo(v.x, 4);
      expect(out.position[(n + i) * 3 + 1]).toBeCloseTo(v.y, 4);
      expect(out.position[(n + i) * 3 + 2]).toBeCloseTo(v.z, 4);
      nv.fromBufferAttribute(g.getAttribute('normal') as THREE.BufferAttribute, i).applyMatrix3(nm).normalize();
      expect(out.normal![(n + i) * 3]).toBeCloseTo(nv.x, 4);
      expect(out.normal![(n + i) * 3 + 1]).toBeCloseTo(nv.y, 4);
      expect(out.normal![(n + i) * 3 + 2]).toBeCloseTo(nv.z, 4);
    }
    expect(out.index[g.index!.count]).toBe(g.index!.array[0] + n);
    expect(out.uv!.length).toBe(2 * n * 2);
  });

  it('gives the box and the sphere three would', () => {
    const g = box();
    const m = new THREE.Matrix4().makeTranslation(5, 6, 7);
    const out = mergeParts([partOf(g, null), partOf(g, m)], false, false);
    const geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.BufferAttribute(out.position, 3));
    geo.computeBoundingBox(); geo.computeBoundingSphere();
    expect(Array.from(out.box)).toEqual([...geo.boundingBox!.min.toArray(), ...geo.boundingBox!.max.toArray()]);
    expect(out.sphere[3]).toBeCloseTo(geo.boundingSphere!.radius, 5);
    expect(out.uv).toBeNull();
  });

  it('numbers parts without an index in order; lines keep no normals', () => {
    const part: PartArrays = { position: new Float32Array([0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0]) };
    const out = mergeParts([part, part], true, false);
    expect(Array.from(out.index)).toEqual([0, 1, 2, 3, 4, 5, 6, 7]);
    expect(out.normal).toBeNull();
  });

  it('takes 32-bit indices past 65,536 corners', () => {
    const big: PartArrays = { position: new Float32Array((MAX_16 + 1) * 3) };
    expect(mergeParts([big], true, false).index).toBeInstanceOf(Uint32Array);
    const fits: PartArrays = { position: new Float32Array(MAX_16 * 3) };
    expect(mergeParts([fits], true, false).index).toBeInstanceOf(Uint16Array);
  });

  it('inverts and transposes as three’s getNormalMatrix', () => {
    const m = new THREE.Matrix4().compose(new THREE.Vector3(1, 2, 3), new THREE.Quaternion().setFromEuler(new THREE.Euler(0.7, -0.2, 2)), new THREE.Vector3(3, 0.5, 2));
    const ours = normalMatrix(m.elements);
    const theirs = new THREE.Matrix3().getNormalMatrix(m).elements;
    for (let i = 0; i < 9; i++) expect(ours[i]).toBeCloseTo(theirs[i], 6);
  });
});

describe('the worker protocol', () => {
  const req = (job: number): MergeRequest => ({ job, chunk: '0:0:0', batches: [{ key: 'a', lines: false, uv: false, parts: [partOf(box(), null)] }, { key: 'b', lines: true, uv: false, parts: [{ position: new Float32Array(6) }] }] });

  it('answers a job with its number, chunk and batches, and every buffer to transfer', () => {
    const { reply, transfer } = handleMerge(req(7));
    expect(reply.job).toBe(7);
    expect(reply.chunk).toBe('0:0:0');
    expect(reply.batches.map((b) => b.key)).toEqual(['a', 'b']);
    expect(transfer).toContain(reply.batches[0].arrays.position.buffer);
    expect(transfer).toContain(reply.batches[0].arrays.normal!.buffer);
    expect(transfer).toContain(reply.batches[1].arrays.index.buffer);
    expect(new Set(transfer).size).toBe(transfer.length);
  });

  it('answers an error, not a throw, for a broken job', () => {
    const bad = { job: 1, chunk: 'x', batches: [{ key: 'a', lines: false, uv: false, parts: [null as unknown as PartArrays] }] };
    const { reply, transfer } = handleMerge(bad);
    expect(reply.error).toBeTruthy();
    expect(transfer).toEqual([]);
  });

  /** A worker in the same thread: what the real one does (merged3d.worker.ts), answered on a later turn. */
  class FakeWorker {
    onmessage: ((e: MessageEvent<MergeReply>) => void) | null = null;
    onerror: (() => void) | null = null;
    posted = 0;
    broken = false;
    postMessage(m: MergeRequest): void {
      this.posted++;
      const r = handleMerge(m).reply;
      queueMicrotask(() => { if (this.broken) this.onerror?.(); else this.onmessage?.({ data: r } as MessageEvent<MergeReply>); });
    }
    terminate(): void { /* gone */ }
  }

  it('runs jobs in the worker when there is one', async () => {
    const w = new FakeWorker();
    const runner = new MergeRunner(() => w as unknown as Worker);
    expect(runner.threaded).toBe(true);
    const [a, b] = await Promise.all([runner.run('c1', req(0).batches), runner.run('c2', req(0).batches)]);
    expect(w.posted).toBe(2);
    expect([a.chunk, b.chunk]).toEqual(['c1', 'c2']);
    expect(a.job).not.toBe(b.job);
  });

  it('merges on the page when there is no worker, or when it fails', async () => {
    const none = new MergeRunner(() => null);
    expect(none.threaded).toBe(false);
    expect((await none.run('c', req(0).batches)).batches).toHaveLength(2);
    const w = new FakeWorker();
    w.broken = true;
    const failing = new MergeRunner(() => w as unknown as Worker);
    const r = await failing.run('c', req(0).batches);
    expect(r.batches).toHaveLength(2);
    expect(failing.threaded).toBe(false);
  });
});
