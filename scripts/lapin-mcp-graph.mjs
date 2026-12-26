/**
 * The command graph of the MCP bridge (docs/plan-mcp-small-models.md, S1): the command catalogue as a small index an
 * agent asks instead of reading it whole (1,155 commands and 475 queries are far more than a small model's context).
 * Pure functions over `{commands, queries}` as the catalogue holds them (name, module, label?, args[{name, type?, doc?}],
 * returns?); nothing here talks to the engine. Nodes are commands and queries; the edges are worked out from the
 * names, never stored by hand:
 *   - needs: an argument `wallId` / `storeyIds` names a thing some command makes (`architecture.addWall`, `storey.create`);
 *   - sibling: the same noun with another verb (`addDoor` / `updateDoor` / `removeDoor`);
 *   - family: the same prefix and module.
 */

/** Words an agent uses for the verbs the catalogue spells another way (the query word → the catalogue's). */
const SYNONYMS = {
  add: ['add', 'create', 'new'], create: ['add', 'create', 'new'], make: ['add', 'create'], draw: ['add', 'create'], place: ['add', 'create'], insert: ['add', 'create'], put: ['add'],
  new: ['add', 'create'], build: ['add', 'create'],
  delete: ['remove', 'delete'], erase: ['remove', 'delete'], destroy: ['remove', 'delete'],
  change: ['set', 'update'], edit: ['set', 'update'], modify: ['set', 'update'], resize: ['set', 'update', 'resize'],
  move: ['move', 'translate', 'transform'], rotate: ['transform', 'rotate'], mirror: ['transform', 'mirror'], shift: ['move'], copy: ['copy', 'duplicate'], clone: ['copy', 'duplicate'],
  count: ['quantities', 'count', 'list'], list: ['list', 'query'], measure: ['length', 'area', 'quantities', 'measure'],
  size: ['width', 'height', 'length'], rename: ['rename', 'set'],
  window: ['window'], opening: ['opening', 'door', 'window'], room: ['room', 'area'], floor: ['slab', 'storey'], level: ['storey'],
  dimension: ['dimension', 'dim'], text: ['text', 'note', 'label'],
};
/** The keys of SYNONYMS that are verbs (the others are nouns the catalogue spells another way). */
const VERB_WORDS = new Set(['add', 'create', 'make', 'draw', 'place', 'insert', 'put', 'new', 'build', 'delete', 'erase', 'destroy', 'change', 'edit', 'modify', 'resize', 'move', 'shift', 'copy', 'clone', 'rename', 'rotate', 'mirror']);
const STOP = new Set(['a', 'an', 'the', 'to', 'of', 'in', 'on', 'for', 'and', 'or', 'with', 'my', 'me', 'it', 'is', 'some', 'all', 'please', 'between', 'two', 'from', 'at', 'by', 'into', 'over', 'point', 'one', 'new', 'i', 'want', 'need', 'how', 'do', 'can', 'what']);

const stem = (w) => (w.length > 4 && w.endsWith('ies') ? `${w.slice(0, -3)}y` : w.length > 3 && w.endsWith('s') && !w.endsWith('ss') ? w.slice(0, -1) : w);
/** camelCase and punctuation split to lower-case words, plural stripped. */
export const words = (s) => String(s ?? '').replace(/([a-z0-9])([A-Z])/g, '$1 $2').toLowerCase().split(/[^a-z0-9]+/).filter(Boolean).map(stem);

const VERBS = new Set(['add', 'create', 'new', 'make']);

/** The index: one node per command and query with the words it is found by. */
export function buildGraph({ commands = [], queries = [] }) {
  const nodes = [];
  for (const [kind, list] of [['command', commands], ['query', queries]]) {
    for (const e of list) {
      const dot = e.name.indexOf('.');
      const prefix = dot < 0 ? '' : e.name.slice(0, dot), local = dot < 0 ? e.name : e.name.slice(dot + 1);
      const lw = words(local);
      const verb = lw[0] ?? '';
      const noun = (lw.length > 1 ? lw.slice(1) : words(prefix)).join('');
      nodes.push({
        name: e.name, kind, module: e.module ?? prefix, prefix, label: e.label ?? '', args: e.args ?? [], returns: e.returns ?? null,
        description: e.description ?? null, use: e.deprecated ? (e.use ?? null) : null,
        verb, noun,
        nameWords: new Set([...words(prefix), ...lw]), labelWords: new Set(words(e.label)), argWords: new Set((e.args ?? []).flatMap((a) => words(a.name))),
      });
    }
  }
  const byName = new Map(nodes.map((n) => [n.name, n]));
  // How many nodes carry a word, for its weight (a word in every name says nothing).
  const df = new Map();
  for (const n of nodes) for (const w of new Set([...n.nameWords, ...n.labelWords, ...n.argWords])) df.set(w, (df.get(w) ?? 0) + 1);
  const makers = new Map(); // noun → commands that make it
  for (const n of nodes) if (n.kind === 'command' && VERBS.has(n.verb) && n.noun) (makers.get(n.noun) ?? makers.set(n.noun, []).get(n.noun)).push(n);
  return { nodes, byName, df, makers, size: nodes.length };
}

const idf = (g, w) => Math.log(1 + g.size / (1 + (g.df.get(w) ?? 0)));

/** What a query's words mean in the catalogue: each word and its synonyms, the word itself weighing most. */
function expand(q) {
  const out = new Map();
  for (const w of words(q).filter((x) => !STOP.has(x))) {
    // A verb the catalogue spells another way weighs less as typed than as its synonyms (draw → add; drawRun is not it).
    out.set(w, Math.max(out.get(w) ?? 0, VERB_WORDS.has(w) ? 0.5 : 1));
    for (const s of SYNONYMS[w] ?? []) out.set(stem(s), Math.max(out.get(stem(s)) ?? 0, 0.6));
  }
  return out;
}

/** The commands and queries that fit a request in words, best first. */
export function find(g, query, { kind, module, limit = 8 } = {}) {
  const q = expand(query);
  if (!q.size) return [];
  const asked = [...q].filter(([, wt]) => wt === 1).map(([w]) => w);
  const nouns = new Set(asked);
  // The verbs the agent used (as typed or by synonym): a command whose verb is one of them does what was asked.
  const verbs = new Set([...q].filter(([w]) => VERB_WORDS.has(w)).flatMap(([w]) => [w, ...SYNONYMS[w].map(stem)]));
  const scored = [];
  for (const n of g.nodes) {
    if (kind && n.kind !== kind) continue;
    if (n.use) continue; // an old name kept for one release: its replacement is found instead
    let s = 0, hit = 0;
    const byArg = []; // the words of the request that only an argument of this command carries
    for (const [w, wt] of q) {
      const k = idf(g, w) * wt;
      let m = 0;
      if (n.nameWords.has(w)) m = 3; else if (n.labelWords.has(w)) m = 2; else if (n.argWords.has(w)) m = 0.7;
      if (m) { s += k * m; if (wt === 1) { hit++; if (m === 0.7) byArg.push(w); } }
    }
    if (!s) continue;
    // A module asked for is a lean, not a wall: storey.create is in core, and a model that guessed architecture still finds it.
    if (module && (n.module === module || n.prefix === module)) s *= 1.5;
    if (asked.length && hit === asked.length) s *= 1.5; // every word the agent used is there
    if (verbs.size && n.kind === 'command') {
      if (verbs.has(n.verb)) s *= 1.6; else if (!['set', 'update'].includes(n.verb) || !verbs.has('set')) s *= 0.7;
      if (n.prefix === 'element' && verbs.has(n.verb)) s *= 1.4; // what every element can do: move, copy, delete, rename
    }
    if (n.noun && nouns.has(n.noun)) s *= 1.8; // the thing asked for is exactly what it makes or reads (addWall, not addWallSweep)
    if (n.kind === 'command' && VERBS.has(n.verb)) s *= 1.05; // a request is more often to make than to restyle
    scored.push([s, n, hit, byArg]);
  }
  scored.sort((a, b) => b[0] - a[0] || a[1].name.length - b[1].name.length || (a[1].name < b[1].name ? -1 : 1));
  const out = scored.slice(0, Math.min(Math.max(limit, 1), 20)).map(([, n]) => n);
  // "delete a door" is element.delete, which names no door: the element's own edit that does what the verb says is kept near the top.
  if (!kind || kind === 'command') {
    // The element's own edit is the bare verb (element.rename), or a verb on the part the agent named (element.renameParam for "rename a
    // parameter"). A verb on a part it did not name (element.renamePset, whose label's "set" matches rename's synonym and so scores
    // higher) is the fallback only, or "rename a wall" would crowd element.rename out. A word that only an argument carries names a part
    // unless the element's own edit takes it as an argument too: `id` in "rename a wall by id" is every element command's.
    const ofElement = scored.filter(([, n]) => n.prefix === 'element' && n.kind === 'command' && verbs.has(n.verb));
    const own = ofElement.find(([, n]) => n.noun === 'element')?.[1];
    const names = ([, , hit, byArg]) => hit > byArg.length || byArg.some((w) => !own?.argWords.has(w));
    const generic = (ofElement.find((e) => e[1].noun === 'element' || names(e)) ?? ofElement[0])?.[1];
    if (generic && !out.slice(0, 3).includes(generic)) { const at = out.indexOf(generic); if (at >= 0) out.splice(at, 1); else out.pop(); out.splice(Math.min(1, out.length), 0, generic); }
  }
  return out;
}

/** `name(arg, arg, …)`, with `?` kept off: the catalogue does not say which arguments are required. */
export const signature = (n, max = 12) => {
  const a = n.args.map((x) => x.name);
  return `${n.name}(${a.slice(0, max).join(', ')}${a.length > max ? `, … +${a.length - max}` : ''})`;
};

/** One line of a search result: signature and label. */
export const line = (n) => `${signature(n)}${n.label ? ` — ${n.label}` : ''}${n.kind === 'query' ? ' [query]' : ''}`;

/** The commands that make what an argument names: `wallId`, `storeyIds` → what makes a wall, a storey. */
export function needs(g, n) {
  const out = [];
  const seen = new Set();
  for (const a of n.args) {
    const m = /^(.*?)(Ids?)$/.exec(a.name);
    if (!m || !m[1]) continue;
    const noun = words(m[1]).join('');
    if (!noun || noun === 'type') continue; // a type's maker is the module's own (createJoineryType…), too many to name here
    for (const c of [...(g.makers.get(noun) ?? [])].sort((x, y) => (y.module === n.module) - (x.module === n.module))) {
      if (c.name === n.name || seen.has(c.name)) continue;
      seen.add(c.name);
      out.push({ arg: a.name, command: c });
    }
  }
  return out;
}

/** The same thing done another way (other verbs on its noun), and the family it is in. */
export function related(g, name) {
  const n = g.byName.get(name);
  if (!n) return null;
  const siblings = g.nodes.filter((x) => x !== n && x.noun && x.noun === n.noun && x.kind === 'command').slice(0, 10);
  const family = g.nodes.filter((x) => x !== n && x.module === n.module && x.noun !== n.noun && x.prefix === n.prefix && x.verb === n.verb).slice(0, 8);
  // The edits every element has, whatever it is (move, copy, delete, set a parameter).
  const generic = g.nodes.filter((x) => x.kind === 'command' && x.prefix === 'element' && x !== n).slice(0, 10);
  return { needs: needs(g, n).slice(0, 8), siblings, family, generic };
}

/** The closest names to one that is not a command (a typo, the wrong module, a guessed verb). */
export function closest(g, name, limit = 4) {
  const local = name.includes('.') ? name.slice(name.indexOf('.') + 1) : name;
  const hits = find(g, local.replace(/([a-z])([A-Z])/g, '$1 $2'), { limit: limit + 4 }).filter((x) => x.name !== name);
  return hits.slice(0, limit);
}

/** Curated calls that are known to work, for the commands an agent reaches for first: {name: example args}. */
export function describeNode(g, name, examples = {}) {
  const n = g.byName.get(name);
  if (!n) return null;
  const r = related(g, name);
  return {
    name: n.name, kind: n.kind, module: n.module, ...(n.label ? { label: n.label } : {}),
    ...(n.use ? { deprecated: `Use ${n.use} instead: this old name is kept for one release.` } : {}),
    ...(n.description ? { description: n.description } : {}),
    args: n.args.map((a) => `${a.name}${a.type ? `: ${a.type}` : ''}${a.values ? ` (values its handler names: ${a.values.map((v) => JSON.stringify(v)).join(', ')}${a.default !== undefined ? `; ${JSON.stringify(a.default)} when absent` : ''})` : ''}${a.doc ? ` — ${a.doc}` : ''}`),
    ...(n.returns ? { returns: n.returns } : {}),
    ...(examples[name] ? { example: examples[name] } : {}),
    ...(r.needs.length ? { needs: r.needs.map((x) => `${x.arg} ← ${x.command.name}`) } : {}),
    note: 'Lengths in metres. Which arguments are required is not listed: an error names what is missing.',
  };
}
