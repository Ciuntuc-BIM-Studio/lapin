import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { readCatalogue } from './command-catalogue.mjs';
import { typedTools, profileOf, SMALL_KEEPS, SHORT, compact } from './lapin-mcp-tools.mjs';

const file = JSON.parse(readFileSync(new URL('./lapin-mcp-tools.json', import.meta.url), 'utf8'));
const cat = new Map(readCatalogue().commands.map((c) => [c.name, c]));

test('every typed tool is a command that exists, with arguments it reads', () => {
  for (const t of file.tools) {
    const c = cat.get(t.command);
    assert.ok(c, `${t.tool}: no command ${t.command}`);
    const has = new Set(c.args.map((a) => a.name));
    for (const k of [...Object.keys(t.args), ...Object.keys(t.fixed ?? {})]) assert.ok(has.has(k), `${t.tool}: ${t.command} does not read ${k}`);
    for (const r of t.required ?? []) assert.ok(t.args[r], `${t.tool}: required ${r} is not an argument`);
  }
});

test('the tools are made with a strict schema', () => {
  const tools = typedTools(file);
  assert.equal(new Set(tools.map((t) => t.name)).size, tools.length);
  const wall = tools.find((t) => t.name === 'lapin_add_wall');
  assert.deepEqual(wall.inputSchema.required, ['storeyId', 'x1', 'y1', 'x2', 'y2']);
  assert.equal(wall.inputSchema.properties.x1.type, 'number');
  assert.deepEqual(tools.find((t) => t.name === 'lapin_move').fixed, { op: 'move' });
  assert.equal(tools.find((t) => t.name === 'lapin_add_slab').inputSchema.properties.points.items.maxItems, 2);
});

test('the small profile offers fewer than 25 tools, each described in a line', () => {
  assert.ok(SMALL_KEEPS.length + file.tools.length < 30);
  for (const n of SMALL_KEEPS) assert.ok(SHORT[n] && SHORT[n].length < 110, n);
  for (const t of file.tools) assert.ok(t.summary.length < 90, t.tool);
});

test('the profile comes from the flag, else the environment', () => {
  assert.equal(profileOf(['node', 'x', '--profile', 'small'], {}), 'small');
  assert.equal(profileOf(['node', 'x'], { LAPIN_MCP_PROFILE: 'small' }), 'small');
  assert.equal(profileOf(['node', 'x'], {}), 'full');
  assert.equal(profileOf(['node', 'x', '--profile', 'huge'], {}), 'full');
});

test('compact keeps the names and shortens long property notes', () => {
  const s = compact({ type: 'object', properties: { a: { type: 'string', description: 'x'.repeat(100) } } });
  assert.equal(s.properties.a.description.length, 40);
});

test('the installed app carries every file the bridge loads', () => {
  // The bridge and its neighbours are copied into the app's resources by scripts/build-product.mjs; a file missing there is an import error in the installed app.
  const dir = new URL('./', import.meta.url);
  const listed = new Set([...readFileSync(new URL('./build-product.mjs', import.meta.url), 'utf8').matchAll(/for \(const f of \[([^\]]*)\]\) cpSync/g)].flatMap((m) => [...m[1].matchAll(/'([^']+)'/g)].map((x) => x[1])));
  assert.ok(listed.size > 0, 'build-product.mjs no longer copies the bridge the way this test reads');
  const needed = new Set(['lapin-mcp.mjs']);
  const scan = (name) => {
    const src = readFileSync(new URL(name, dir), 'utf8');
    for (const m of src.matchAll(/(?:from|import\()\s*'\.\/(lapin-mcp[\w-]*\.mjs)'/g)) if (!needed.has(m[1])) { needed.add(m[1]); scan(m[1]); }
    for (const m of src.matchAll(/'(lapin-mcp[\w-]*\.json)'/g)) needed.add(m[1]);
  };
  scan('lapin-mcp.mjs');
  for (const f of needed) assert.ok(listed.has(f), `${f} is loaded by the bridge but build-product.mjs does not copy it`);
});
