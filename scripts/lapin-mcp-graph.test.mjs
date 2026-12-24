import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readCatalogue } from './command-catalogue.mjs';
import { buildGraph, find, closest, related, describeNode, words, signature } from './lapin-mcp-graph.mjs';

const g = buildGraph(readCatalogue());
const top = (q, n = 5, o) => find(g, q, { ...o, limit: n }).map((x) => x.name);

test('words split camelCase and strip plurals', () => {
  assert.deepEqual(words('addCurtainWalls'), ['add', 'curtain', 'wall']);
  assert.deepEqual(words('architecture.addDoor'), ['architecture', 'add', 'door']);
});

test('the index holds every command and query', () => {
  const c = readCatalogue();
  assert.equal(g.size, c.commands.length + c.queries.length);
});

// What an agent asks in words finds the command that does it, in the first few.
for (const [ask, want] of [
  ['add a wall', 'architecture.addWall'],
  ['draw a wall between two points', 'architecture.addWall'],
  ['place a door in a wall', 'architecture.addDoor'],
  ['insert a window', 'architecture.addWindow'],
  ['create a slab', 'architecture.addSlab'],
  ['add a room', 'architecture.addRoom'],
  ['create a storey', 'storey.create'],
  ['list the wall types', 'types.list'],
  ['add a storey', 'storey.create'],
  ['delete a door', 'element.delete'],
  ['rename a wall', 'element.rename'],
  ['add a column', 'structure.addColumn'],
]) test(`find "${ask}" → ${want}`, () => assert.ok(top(ask, 5).includes(want), `${top(ask, 5)}`));

// Keeping the element's own edit near the top never takes the place of a part the request names (review of #320).
test('find keeps the element part a request names, in a short list', () => {
  assert.deepEqual(top('rename a parameter', 2), ['project.setParameter', 'element.renameParam']);
  assert.deepEqual(top('rename a property set', 1), ['element.renamePset']);
  assert.ok(top('rename a wall by id', 5).includes('element.rename')); // `id` is an argument of every element command, not a part named
});

test('find can be limited to queries, or a module', () => {
  assert.ok(find(g, 'quantities', { kind: 'query', limit: 8 }).every((x) => x.kind === 'query'));
  assert.equal(find(g, 'wall', { module: 'architecture', limit: 3 })[0].module, 'architecture');
  assert.ok(top('add a storey', 3, { module: 'architecture' }).includes('storey.create')); // a wrong module guessed is not a wall
  assert.deepEqual(find(g, 'the a of'), []);
});

test('describe lists the arguments and what makes what they name', () => {
  const d = describeNode(g, 'architecture.addDoor', { 'architecture.addDoor': { wallId: '…', along: 1 } });
  assert.ok(d.args.some((a) => a.startsWith('wallId')));
  assert.ok(d.needs.some((x) => x.startsWith('wallId ← ') && x.includes('addWall')), JSON.stringify(d.needs));
  assert.deepEqual(d.example, { wallId: '…', along: 1 });
  assert.equal(describeNode(g, 'no.such'), null);
});

test('related gives siblings on the same noun', () => {
  const r = related(g, 'architecture.addWall');
  assert.ok(r.siblings.length > 0 && r.siblings.every((x) => x.noun === 'wall'));
  assert.ok(related(g, 'architecture.addDoor').generic.length > 0); // a door's move and delete are the element's
  assert.equal(related(g, 'no.such'), null);
});

test('the examples name commands that exist', async () => {
  const { readFileSync } = await import('node:fs');
  const ex = JSON.parse(readFileSync(new URL('./lapin-mcp-examples.json', import.meta.url), 'utf8'));
  for (const name of Object.keys(ex)) assert.ok(g.byName.has(name), name);
});

test('closest names a wrong command to the right ones', () => {
  assert.ok(closest(g, 'architecture.createWall').map((x) => x.name).includes('architecture.addWall'));
  assert.ok(signature(g.byName.get('architecture.addWall')).startsWith('architecture.addWall(storeyId'));
});

test('an old name kept for one release is never found, and described with its replacement and what it does', () => {
  assert.ok(!top('create family', 20).includes('studio.createFamily'));
  assert.ok(top('create part', 20).includes('studio.createPart'));
  const d = describeNode(g, 'studio.createFamily');
  assert.match(d.deprecated, /studio\.createPart/);
  assert.match(describeNode(g, 'mep.heatLoss').description, /heat loss/);
});
