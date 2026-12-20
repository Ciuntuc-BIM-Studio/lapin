import { test } from 'node:test';
import assert from 'node:assert/strict';
import { modelOf, previewSummary, overview, elements, aggregate, neighbors, path, pick, measure, AskError } from './lapin-mcp-model.mjs';

// A small model: two storeys, three walls (one with a door), a brick wall type, quantities by id.
const node = (id, type, name, extra = {}) => ({ id, type, name, props: {}, ...extra });
const snapshot = {
  nodes: [
    node('P', 'IfcProject', 'Demo'), node('S0', 'IfcBuildingStorey', 'Ground floor', { props: { elevation: 0 } }), node('S1', 'IfcBuildingStorey', 'First floor', { props: { elevation: 3 } }),
    node('W1', 'IfcWall', 'Wall A', { storeyId: 'S0' }), node('W2', 'IfcWall', 'Wall B', { storeyId: 'S0' }), node('W3', 'IfcWall', 'Wall C', { storeyId: 'S1' }),
    node('D1', 'IfcDoor', 'D1', { storeyId: 'S0' }), node('T1', 'IfcWallType', 'Brick wall 285'), node('M1', 'IfcMaterial', 'Brick'),
  ],
  relations: [
    { id: 'r1', class: 'IfcRelDefinesByType', relating: 'T1', related: ['W1', 'W2'] },
    { id: 'r2', class: 'IfcRelFillsElement', relating: 'W1', related: ['D1'] },
    { id: 'r3', class: 'IfcRelContainedInSpatialStructure', relating: 'S0', related: ['W1', 'W2', 'D1'] },
  ],
};
const sets = (len, width) => [{ name: 'Qto_WallBaseQuantities', quantities: [{ name: 'Length', value: len }, { name: 'Width', value: width }] }, { name: 'Qto_BeamBaseQuantities', part: 'lintel:x', quantities: [{ name: 'Length', value: 99 }] }];
const Q = { W1: sets(5, 0.285), W2: sets(3, 0.1), W3: sets(4, 0.285) };
const quantitiesOf = async (ids) => Object.fromEntries(ids.filter((i) => Q[i]).map((i) => [i, Q[i]]));
const m = modelOf(snapshot);

test('overview counts by storey and class, and lists the types in use', () => {
  const o = overview(m);
  assert.deepEqual(o.storeys.map((s) => [s.name, s.elements]), [['Ground floor', 3], ['First floor', 1]]);
  assert.deepEqual(o.elements_by_class, { IfcWall: 3, IfcDoor: 1 });
  assert.deepEqual(o.types, [{ id: 'T1', class: 'IfcWallType', name: 'Brick wall 285', elements: 2 }]);
});

test('aggregate: the total length is the base set\'s, not a lintel part\'s', async () => {
  const r = await aggregate(m, { class: 'walls', metrics: [{ op: 'sum', field: 'Length' }] }, quantitiesOf);
  assert.equal(r.total['sum(Length)'], 12);
  assert.equal(r.elements, 3);
});

test('aggregate: groups by storey in elevation order; plural and bare class names resolve', async () => {
  const r = await aggregate(m, { class: 'Walls', group_by: ['storey'], metrics: [{ op: 'count' }, { op: 'sum', field: 'Length' }] }, quantitiesOf);
  assert.deepEqual(r.groups, [{ storey: 'Ground floor', count: 2, 'sum(Length)': 8 }, { storey: 'First floor', count: 1, 'sum(Length)': 4 }]);
});

test('elements: a filter on a measure written as a model writes it', async () => {
  const r = await elements(m, { class: 'wall', where: [{ field: 'Width', op: 'gt', value: '200 mm' }], fields: ['Width'] }, quantitiesOf);
  assert.deepEqual(r.rows.map((x) => x.id).sort(), ['W1', 'W3']);
  assert.equal(r.total, 2);
});

test('elements: with no field asked, the base quantities of a single class; paging', async () => {
  const r = await elements(m, { class: 'IfcWall', limit: 2 }, quantitiesOf);
  assert.equal(r.rows.length, 2);
  assert.equal(r.next_offset, 2);
  assert.ok('Length' in r.rows[0]);
});

test('a class or storey that is not there says what is', async () => {
  await assert.rejects(() => aggregate(m, { class: 'IfcBeam' }, quantitiesOf), (e) => e instanceof AskError && /Classes present: IfcDoor, IfcWall/.test(e.message));
  await assert.rejects(() => elements(m, { storey: 'Roof' }, quantitiesOf), /Storeys: Ground floor, First floor/);
});

test('a condition on a field nobody has is said, with the fields there are', async () => {
  const r = await elements(m, { class: 'wall', where: [{ field: 'Thickness', op: '>', value: 1 }] }, quantitiesOf);
  assert.match(r.note, /No element here has Thickness. Fields they have: .*Length/);
});

test('neighbors: the type, the opening it hosts, the storey', () => {
  const r = neighbors(m, 'W1');
  assert.equal(r.type, 'Brick wall 285');
  assert.equal(r.storey, 'Ground floor');
  assert.ok(Object.values(r.relations).flat().some((x) => x.id === 'D1'));
  assert.throws(() => neighbors(m, 'nope'), AskError);
});

test('path: the door to the wall type goes through its wall', () => {
  const r = path(m, 'D1', 'T1');
  assert.equal(r.connected, true);
  assert.deepEqual(r.steps.map((s) => s.id), ['D1', 'W1', 'T1']);
  assert.equal(path(m, 'W3', 'T1').connected, false); // W3 is tied to nothing in this model
});

test('pick: words find class, name, type and storey', () => {
  assert.equal(pick(m, 'door ground floor').matches[0].id, 'D1');
  assert.deepEqual(pick(m, 'brick wall').matches.slice(0, 2).map((x) => x.id).sort(), ['W1', 'W2']);
  assert.throws(() => pick(m, 'the'), AskError);
});

test('measure reads what a model writes', () => {
  assert.equal(measure('900 mm'), 0.9);
  assert.equal(measure('1,2'), 1.2);
  assert.equal(measure('wide'), null);
});

test('a dry run says what would change, create and go, and what the engine refused', () => {
  const moved = previewSummary({ changed: [{ id: 'W1', type: 'IfcWall', props: { start: [0, 2], end: [5, 2] } }], removed: [] }, m);
  assert.deepEqual(moved.wouldChange, [{ id: 'W1', class: 'IfcWall', name: 'Wall A', changes: { start: [null, [0, 2]], end: [null, [5, 2]] } }]);
  assert.equal(moved.dryRun, true);
  const added = previewSummary({ changed: [{ id: 'N1', type: 'IfcWall', props: {}, created: true }, { id: 'N2', type: 'IfcMaterial', props: {}, created: true }], removed: [] }, m);
  assert.deepEqual(added.wouldCreate, { total: 2, byClass: { IfcWall: 1, IfcMaterial: 1 }, first: [{ id: 'N1', class: 'IfcWall' }] });
  const gone = previewSummary({ changed: [], removed: ['W1', 'D1'] }, m);
  assert.deepEqual(gone.wouldRemove, [{ id: 'W1', class: 'IfcWall', name: 'Wall A' }, { id: 'D1', class: 'IfcDoor', name: 'D1' }]);
  assert.deepEqual(previewSummary({ problem: 'There is no IfcWall nope.' }, m), { dryRun: true, ok: false, problem: 'There is no IfcWall nope.', note: 'Nothing was changed.' });
  const same = previewSummary({ changed: [{ id: 'W1', type: 'IfcWall', props: {} }], removed: [] }, m);
  assert.match(same.wouldChange[0].changes, /no property shown differs/);
});

test('a placed part classed as a window is listed as IfcWindow, as the IFC export writes it (report #355)', async () => {
  const mm = modelOf({
    nodes: [...snapshot.nodes, node('X1', 'IfcBuildingElementProxy', 'Window part', { storeyId: 'S0', props: { operation: 'part', exportAs: 'IfcWindow' } }),
      node('X2', 'IfcBuildingElementProxy', 'Box', { storeyId: 'S0', props: { operation: 'box' } }),
      node('N1', 'LapinSkirting', 'Skirting', { storeyId: 'S0', props: { exportAs: 'IfcCovering' } })],
    relations: snapshot.relations,
  });
  const o = overview(mm);
  assert.equal(o.elements_by_class.IfcWindow, 1);
  assert.equal(o.elements_by_class.IfcBuildingElementProxy, 1);
  // A class of Lapin's own keeps it, so "skirtings" still finds it.
  assert.equal(o.elements_by_class.LapinSkirting, 1);
  const r = await elements(mm, { class: 'IfcWindow' }, quantitiesOf);
  assert.deepEqual(r.rows.map((x) => [x.id, x.class]), [['X1', 'IfcWindow']]);
  const p = await elements(mm, { class: 'IfcBuildingElementProxy' }, quantitiesOf);
  assert.deepEqual(p.rows.map((x) => x.id), ['X2']);
});
