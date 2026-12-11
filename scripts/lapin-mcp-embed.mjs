/**
 * Optional semantic search for `lapin_find` (docs/plan-mcp-small-models.md, S6). The lexical index (lapin-mcp-graph.mjs) finds
 * a command from the words of its name, label and arguments; an embedding finds one from what it means ("make the floor
 * thicker" → a slab command). The two rankings are fused (reciprocal rank), so a word the lexical index knows is not lost.
 *
 * Off by default. On with `--embed` or LAPIN_MCP_EMBED=<model> (default `nomic-embed-text`), asked of a local Ollama
 * (127.0.0.1:11434, `/api/embed`): the address must be loopback, as the in-app assistant's (docs/plan-assistant.md), so
 * nothing about the project or the catalogue leaves the computer. A command's text is its name, label and argument names,
 * never project data. The vectors are cached in a file by the texts' hash; Ollama missing or slow: the lexical result stands.
 */

import { createHash } from 'node:crypto';
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { find, words } from './lapin-mcp-graph.mjs';

export const DEFAULT_MODEL = 'nomic-embed-text';
export const DEFAULT_URL = 'http://127.0.0.1:11434';

/** Whether an address is this computer's (127.0.0.0/8, localhost, ::1). */
export function isLoopback(url) {
  try { const h = new URL(url).hostname.replace(/^\[|\]$/g, ''); return h === 'localhost' || h === '::1' || /^127\./.test(h); } catch { return false; }
}

/** The settings from the flag or the environment: null when semantic search is off. */
export function embedSettings(argv = process.argv, env = process.env) {
  const i = argv.indexOf('--embed');
  const named = i >= 0 ? (argv[i + 1] && !argv[i + 1].startsWith('--') ? argv[i + 1] : DEFAULT_MODEL) : env.LAPIN_MCP_EMBED;
  if (!named || named === '0' || named === 'off') return null;
  const url = env.LAPIN_MCP_EMBED_URL ?? DEFAULT_URL;
  if (!isLoopback(url)) return { error: `LAPIN_MCP_EMBED_URL must be this computer's (127.0.0.1, localhost): ${url}` };
  return { model: named === '1' || named === 'on' ? DEFAULT_MODEL : named, url };
}

/** An embedder over Ollama's /api/embed: texts in, vectors out. `fetchImpl` is for tests. */
export function ollamaEmbedder({ url, model }, fetchImpl = fetch) {
  return async (texts) => {
    const out = [];
    for (let i = 0; i < texts.length; i += 128) {
      const r = await fetchImpl(`${url}/api/embed`, { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ model, input: texts.slice(i, i + 128) }), signal: AbortSignal.timeout(60000) });
      if (!r.ok) throw new Error(`embedding model ${model}: ${r.status}`);
      out.push(...(await r.json()).embeddings);
    }
    return out;
  };
}

/** What a node is embedded as: its name and label and the words of its arguments (never project data). */
export const textOf = (n) => `${n.name.replace(/\./g, ' ')} ${words(n.name).join(' ')} ${n.label} ${n.kind}; ${n.args.map((a) => a.name).join(' ')}`.trim();

const norm = (v) => { const l = Math.hypot(...v) || 1; return v.map((x) => x / l); };
const dot = (a, b) => { let s = 0; for (let i = 0; i < a.length; i++) s += a[i] * b[i]; return s; };

/** The vectors of every node of the graph (cached in a file by the texts and the model), and the search over them. */
export async function buildIndex(g, embed, { model = DEFAULT_MODEL, cacheDir = tmpdir() } = {}) {
  const texts = g.nodes.map(textOf);
  const key = createHash('sha256').update(model).update('\0').update(texts.join('\n')).digest('hex').slice(0, 24);
  const file = join(cacheDir, `lapin-mcp-embed-${key}.json`);
  let vectors = null;
  try { if (existsSync(file)) vectors = JSON.parse(readFileSync(file, 'utf8')); } catch { /* made again */ }
  if (!vectors || vectors.length !== texts.length) {
    vectors = (await embed(texts)).map(norm);
    try { writeFileSync(file, JSON.stringify(vectors.map((v) => v.map((x) => Math.round(x * 1e5) / 1e5)))); } catch { /* a read-only folder: no cache */ }
  }
  return {
    size: vectors.length,
    /** The nodes nearest a text by meaning, best first. */
    async nearest(query, { kind, limit = 30 } = {}) {
      const [q] = (await embed([query])).map(norm);
      return g.nodes.map((n, i) => [dot(q, vectors[i]), n]).filter(([, n]) => !kind || n.kind === kind).sort((a, b) => b[0] - a[0]).slice(0, limit).map(([, n]) => n);
    },
  };
}

/** Reciprocal-rank fusion of rankings (lists of nodes): a node high in either rises. */
export function fuse(rankings, limit, k = 60, weights = []) {
  const score = new Map();
  rankings.forEach((list, r) => list.forEach((n, i) => score.set(n, (score.get(n) ?? 0) + (weights[r] ?? 1) / (k + i + 1))));
  return [...score].sort((a, b) => b[1] - a[1]).slice(0, limit).map(([n]) => n);
}

/** How much the words' ranking counts against the meaning's (the evaluation, scripts/mcp-eval/find-eval.mjs, chose it). */
export const LEXICAL_WEIGHT = 1;

/** `find`, with the meaning of the words as a second opinion; the lexical result alone when the index is not there. */
export async function hybridFind(g, index, query, opts = {}) {
  const limit = Math.min(Math.max(opts.limit ?? 8, 1), 20);
  const lexical = find(g, query, { ...opts, limit: 30 });
  if (!index) return lexical.slice(0, limit);
  try {
    const semantic = await index.nearest(query, { kind: opts.kind, limit: 30 });
    return fuse([lexical, semantic], limit, 60, [opts.lexicalWeight ?? LEXICAL_WEIGHT, 1]);
  } catch { return lexical.slice(0, limit); }
}
