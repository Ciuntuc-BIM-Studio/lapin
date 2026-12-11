#!/usr/bin/env node
/**
 * How well `lapin_find` finds the command a person means (docs/plan-mcp-small-models.md, S6): requests written as people write
 * them, the command each should lead to, ranked by the lexical index alone and with the embedding model's opinion fused in.
 * Needs a local Ollama with the embedding model (default nomic-embed-text); nothing leaves the computer.
 *
 *   node scripts/mcp-eval/find-eval.mjs [--model nomic-embed-text] [--url http://127.0.0.1:11434] [--weights 1,1.5,2]
 */
import { readCatalogue } from '../command-catalogue.mjs';
import { buildGraph, find } from '../lapin-mcp-graph.mjs';
import { buildIndex, hybridFind, isLoopback, ollamaEmbedder, DEFAULT_MODEL, DEFAULT_URL } from '../lapin-mcp-embed.mjs';

const arg = (k, d) => { const i = process.argv.indexOf(`--${k}`); return i < 0 ? d : process.argv[i + 1]; };
const model = arg('model', DEFAULT_MODEL), url = arg('url', DEFAULT_URL);
if (!isLoopback(url)) { console.error('The embedding server must be on this computer.'); process.exit(1); }

/** [what a person says, the command it should lead to] */
const CASES = [
  ['draw a wall', 'architecture.addWall'], ['put a door in the wall', 'architecture.addDoor'], ['install a window', 'architecture.addWindow'],
  ['make the floor slab', 'architecture.addSlab'], ['place a column', 'structure.addColumn'], ['create a beam', 'structure.addBeam'],
  ['add a room', 'architecture.addRoom'], ['new level above', 'storey.create'], ['give the wall a new name', 'element.rename'],
  ['remove elements from the model', 'element.delete'], ['shift an element sideways', 'element.transform'], ['rotate something', 'element.transform'],
  ['copy walls to the other floors', 'element.copyToStoreys'], ['change the type of a wall', 'architecture.setWallType'], ['add a roof', 'architecture.addRoof'],
  ['build a staircase', 'architecture.addStair'], ['add a dimension to the drawing', 'drafting.addDimension'], ['which types are available', 'types.list'],
  ['make a glass facade', 'architecture.addCurtainWall'], ['add a balcony', 'architecture.addBalcony'], ['cut a hole in a floor', 'architecture.addSlabOpening'],
  ['add a handrail', 'architecture.addRailing'], ['create a ceiling', 'architecture.addCeiling'], ['add a skirting board', 'architecture.addSkirting'],
  ['lock an element in place', 'element.pin'], ['repeat an element in a row', 'element.array'], ['cut a wall in two', 'element.split'],
  ['line elements up', 'element.align'], ['trim a wall to another', 'element.trimExtend'], ['offset a wall', 'element.offset'],
];

const g = buildGraph(readCatalogue());
const cases = CASES.filter(([, n]) => g.byName.has(n));
if (cases.length < CASES.length) console.log(`(${CASES.length - cases.length} cases name commands this catalogue does not have: skipped)`);
const embed = ollamaEmbedder({ url, model });
let index;
try { index = await buildIndex(g, embed, { model }); } catch (e) { console.error(`No embedding model: ${e.message}. ollama pull ${model}`); process.exit(1); }

const rank = (list, name) => { const i = list.findIndex((n) => n.name === name); return i < 0 ? Infinity : i + 1; };
const weights = (arg('weights', '1') || '1').split(',').map(Number);
const stats = { lexical: [], ...Object.fromEntries(weights.map((w) => [`hybrid ×${w}`, []])) };
for (const [q, want] of cases) {
  const a = rank(find(g, q, { limit: 20 }), want);
  stats.lexical.push(a);
  const row = [a];
  for (const w of weights) { const b = rank(await hybridFind(g, index, q, { limit: 20, lexicalWeight: w }), want); stats[`hybrid ×${w}`].push(b); row.push(b); }
  console.log(`${row.map((x) => String(x).padStart(3)).join(' → ')}  ${q}  (${want})`);
}
const at = (xs, k) => xs.filter((r) => r <= k).length;
for (const [name, xs] of Object.entries(stats)) console.log(`${name.padEnd(8)} top 1: ${at(xs, 1)}/${xs.length}  top 3: ${at(xs, 3)}  top 5: ${at(xs, 5)}  top 8: ${at(xs, 8)}`);
process.exit(0);
