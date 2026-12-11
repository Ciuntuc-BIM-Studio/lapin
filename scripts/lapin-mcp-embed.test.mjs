import { test } from 'node:test';
import assert from 'node:assert/strict';
import { mkdtempSync, readdirSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { readCatalogue } from './command-catalogue.mjs';
import { buildGraph, words } from './lapin-mcp-graph.mjs';
import { isLoopback, embedSettings, ollamaEmbedder, buildIndex, fuse, hybridFind, textOf } from './lapin-mcp-embed.mjs';

const g = buildGraph(readCatalogue());

// A stand-in for the embedding model: words hashed into 64 buckets, plus "floor" ~ "slab" (what a model knows and the names do not).
const SAME = { floor: 'slab', ground: 'slab' };
const fake = async (texts) => texts.map((t) => { const v = new Array(64).fill(0); for (const w of words(t)) { const x = SAME[w] ?? w; let h = 0; for (const c of x) h = (h * 31 + c.charCodeAt(0)) % 64; v[h] += 1; } return v; });

test('only this computer\'s addresses are accepted', () => {
  assert.ok(isLoopback('http://127.0.0.1:11434') && isLoopback('http://localhost:11434') && isLoopback('http://[::1]:11434'));
  assert.ok(!isLoopback('http://192.168.1.5:11434') && !isLoopback('https://example.com') && !isLoopback('nonsense'));
});

test('settings: off by default, a flag or the environment turns it on, a far address is refused', () => {
  assert.equal(embedSettings(['node', 'x'], {}), null);
  assert.deepEqual(embedSettings(['node', 'x', '--embed'], {}), { model: 'nomic-embed-text', url: 'http://127.0.0.1:11434' });
  assert.deepEqual(embedSettings(['node', 'x', '--embed', 'mxbai-embed-large'], {}).model, 'mxbai-embed-large');
  assert.equal(embedSettings(['node', 'x'], { LAPIN_MCP_EMBED: 'off' }), null);
  assert.match(embedSettings(['node', 'x', '--embed'], { LAPIN_MCP_EMBED_URL: 'http://10.0.0.2:11434' }).error, /this computer/);
});

test('the embedder asks Ollama in batches and returns the vectors', async () => {
  const calls = [];
  const fakeFetch = async (url, init) => { const b = JSON.parse(init.body); calls.push([url, b.model, b.input.length]); return { ok: true, json: async () => ({ embeddings: b.input.map(() => [1, 0]) }) }; };
  const out = await ollamaEmbedder({ url: 'http://127.0.0.1:11434', model: 'm' }, fakeFetch)(new Array(300).fill('x'));
  assert.equal(out.length, 300);
  assert.deepEqual(calls.map((c) => c[2]), [128, 128, 44]);
  assert.equal(calls[0][0], 'http://127.0.0.1:11434/api/embed');
  await assert.rejects(ollamaEmbedder({ url: 'u', model: 'm' }, async () => ({ ok: false, status: 404 }))(['x']), /404/);
});

test('a command is embedded as its name, label and argument words, never project data', () => {
  assert.match(textOf(g.byName.get('architecture.addSlab')), /architecture add slab .*Floor command; .*storeyId/);
});

test('the index is cached by the texts and used for a meaning the names do not carry', async () => {
  const dir = mkdtempSync(join(tmpdir(), 'embed-test-'));
  let embedded = 0;
  const counting = async (t) => { embedded += t.length; return fake(t); };
  const ix = await buildIndex(g, counting, { cacheDir: dir });
  assert.equal(ix.size, g.size);
  assert.equal(readdirSync(dir).length, 1);
  const before = embedded;
  await buildIndex(g, counting, { cacheDir: dir });
  assert.equal(embedded, before, 'the second index reads the file');
  const near = await ix.nearest('a floor', { limit: 40 });
  assert.ok(near.some((n) => n.name === 'architecture.addSlab'));
});

test('fusion lifts what both rankings like, and a missing index leaves the lexical result', async () => {
  const [a, b, c] = ['architecture.addWall', 'architecture.addDoor', 'architecture.addSlab'].map((n) => g.byName.get(n));
  assert.equal(fuse([[a, b], [c, b]], 3)[0], b);
  const plain = await hybridFind(g, null, 'add a wall', { limit: 3 });
  assert.equal(plain[0].name, 'architecture.addWall');
  const broken = await hybridFind(g, { nearest: async () => { throw new Error('down'); } }, 'add a wall', { limit: 3 });
  assert.equal(broken[0].name, 'architecture.addWall');
});
