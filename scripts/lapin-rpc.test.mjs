import { describe, it } from 'node:test';
import assert from 'node:assert/strict';
import { createRouter, joinSnapshot } from './lapin-rpc.mjs';

/** A fake engine that sends a 26,862-node model as the real one does: a reset diff of 20,000 nodes with every relation, then the tail as the reply. */
function fakeEngine({ chunked = true } = {}) {
  const nodes = Array.from({ length: 26862 }, (_, i) => ({ id: `n${i}`, type: i === 0 ? 'IfcProject' : i < 4 ? 'IfcBuildingStorey' : 'IfcWall', name: `n${i}` }));
  const relations = Array.from({ length: 323 }, (_, i) => ({ id: `r${i}`, type: 'IfcRelAggregates' }));
  let router;
  router = createRouter((id, method) => {
    queueMicrotask(() => {
      router.onMessage({ event: 'progress', data: { stage: 'Building the model' } });
      if (method !== 'doc.snapshot') return router.onMessage({ id, result: { ok: true } });
      if (!chunked) return router.onMessage({ id, result: { version: 5, reset: true, nodes, relations } });
      router.onMessage({ event: 'diff', data: { version: 458, reset: true, nodes: nodes.slice(0, 20000), relations } });
      router.onMessage({ id, result: { version: 459, reset: false, nodes: nodes.slice(20000), relations: [] } });
    });
  });
  return { router, nodes, relations };
}

describe('the bridge joins a chunked doc.snapshot (forum topic 666)', () => {
  it('returns every node and relation of a model over 20,000 nodes', async () => {
    const e = fakeEngine();
    const s = await e.router.call('doc.snapshot');
    assert.equal(s.nodes.length, 26862);
    assert.equal(s.relations.length, 323);
    assert.equal(s.nodes[0].type, 'IfcProject');
    assert.equal(s.nodes.filter((n) => n.type === 'IfcBuildingStorey').length, 3);
    assert.equal(s.version, 459);
  });
  it('leaves a small model, sent in the reply alone, as it is', async () => {
    const s = await fakeEngine({ chunked: false }).router.call('doc.snapshot');
    assert.equal(s.nodes.length, 26862);
  });
  it('does not keep a diff for a call that is not a snapshot, nor one from before the snapshot was asked', async () => {
    const e = fakeEngine();
    e.router.onMessage({ event: 'diff', data: { reset: true, nodes: [{ id: 'old' }], relations: [] } });
    const s = await e.router.call('doc.snapshot');
    assert.equal(s.nodes.some((n) => n.id === 'old'), false);
    assert.deepEqual(await e.router.call('project.x'), { ok: true });
  });
  it('starts over at the last reset and appends later parts', () => {
    const j = joinSnapshot([{ reset: true, nodes: [{ id: 'a' }] }, { reset: true, nodes: [{ id: 'b' }], relations: [{ id: 'r' }] }, { reset: false, nodes: [{ id: 'c' }] }], { reset: false, nodes: [{ id: 'd' }] });
    assert.deepEqual(j.nodes.map((n) => n.id), ['b', 'c', 'd']);
    assert.deepEqual(j.relations, [{ id: 'r' }]);
  });
  it('gives the warnings with a full call and an engine error its code', async () => {
    let r; r = createRouter((id) => queueMicrotask(() => r.onMessage({ id, result: 1, warnings: ['w'] })));
    assert.deepEqual(await r.call('x', {}, true), { result: 1, warnings: ['w'] });
    let r2; r2 = createRouter((id) => queueMicrotask(() => r2.onMessage({ id, error: 'bad', code: 'E1' })));
    await assert.rejects(r2.call('x'), { message: 'bad', code: 'E1' });
  });
});
