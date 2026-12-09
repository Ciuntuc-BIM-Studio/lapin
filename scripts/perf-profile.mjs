#!/usr/bin/env node
// A CPU profile summed (perf-3d-view.mjs --profile-out f.cpuprofile; any Chrome .cpuprofile): the functions by their own time
// and by their time with what they call, and for the functions named, who called them (their callers' chains, summed).
//
//   node scripts/perf-profile.mjs f.cpuprofile [--top 30] [--callers name[,name…]] [--depth 4] [--per n]
//     --per n   the times divided by n (the frames turned: a frame's share)
import { readFileSync } from 'node:fs';

const args = process.argv.slice(2);
const arg = (n, d) => (args.includes(n) ? args[args.indexOf(n) + 1] : d);
const profile = JSON.parse(readFileSync(args[0], 'utf8'));
const top = Number(arg('--top', 30));
const depth = Number(arg('--depth', 4));
const per = Number(arg('--per', 1));
const wanted = (arg('--callers', '') || '').split(',').filter(Boolean);

const byId = new Map(profile.nodes.map((n) => [n.id, n]));
const parent = new Map();
for (const n of profile.nodes) for (const c of n.children ?? []) parent.set(c, n.id);
const name = (n) => {
  const f = n.callFrame;
  return `${f.functionName || '(anon)'} ${f.url.replace(/^.*\/(src|deps)\//, '$1/').replace(/\?.*$/, '')}:${f.lineNumber + 1}`;
};
const self = new Map(), total = new Map(), chains = new Map();
for (let k = 0; k < profile.samples.length; k++) {
  const ms = (profile.timeDeltas[k] ?? 0) / 1000 / per;
  let id = profile.samples[k];
  const leaf = name(byId.get(id));
  self.set(leaf, (self.get(leaf) ?? 0) + ms);
  const seen = new Set();
  const stack = [];
  while (id !== undefined) {
    const nm = name(byId.get(id));
    stack.push(nm);
    if (!seen.has(nm)) { seen.add(nm); total.set(nm, (total.get(nm) ?? 0) + ms); }
    id = parent.get(id);
  }
  for (const w of wanted) {
    const i = stack.findIndex((s) => s.startsWith(w + ' '));
    if (i < 0) continue;
    const key = `${w} ← ${stack.slice(i + 1, i + 1 + depth).join(' ← ')}`;
    chains.set(key, (chains.get(key) ?? 0) + ms);
  }
}
const list = (m, n) => [...m].sort((a, b) => b[1] - a[1]).slice(0, n).map(([k, v]) => `  ${v.toFixed(1).padStart(8)}  ${k}`).join('\n');
console.log(`self (ms${per > 1 ? ` per ${per}` : ''}):\n${list(self, top)}\n\ntotal, with what it calls:\n${list(total, top)}`);
if (wanted.length) console.log(`\ncallers:\n${list(chains, top)}`);
