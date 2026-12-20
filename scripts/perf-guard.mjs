#!/usr/bin/env node
// The scale guard (forum topic 391, decision 2348; docs/plan-instancing.md, "Large models: the scale guard"): a generated tower
// as heavy as a user's (stress-tower.mjs --stress: 28 storeys, curved furniture with silhouette lines, glass in three tints,
// separation lines, gates) opened by the engine and turned in the 3D view, its measures held to the budgets in perf-budgets.json.
// It fails (exit 1) when one is over:
//
//   - per display (Drawing, Diagram, Medium, Realistic; Edges): the draws (a multi-draw's ranges each one, as ANGLE runs them:
//     decision 3590) and the main thread's time of a turning frame, the
//     triangles drawn, and the share of the elements with something to draw that draw alone instead of from the merged batches
//     (MergedLayer.stats.why: a new kind of element that cannot be merged shows here at once, with its reason), and the elements
//     drawn as instances of a shared mesh (decision 2408: the tower's furniture), at least `instancedMin` of them, and of each class
//     in `instancedByClass` at least so many (decision 2433: its doors and windows);
//   - the bytes the engine sends the page to open the project (`wireMB`: a body sent per piece instead of once per type shows);
//   - the engine: the time to open the project, its heap after opening, the most a build reads of its own (a search over every
//     element per element shows as a build reading thousands of keys, and as an open that grows with the square of the model).
//
//   pnpm perf:guard [--no-build] [--software] [--only drawing,medium] [--keep] [--out file.json]
//     --no-build   the engine as it is built (Release), not built first
//     --software   Chrome's software renderer (SwiftShader) instead of the graphics chip: the times are then not held
//     --only d,…   only these displays
//     --again      the stress project built again even when the cached one matches stress-tower.mjs
//     --break-merge  the guard's own check: merging turned off (localStorage lapin.merge3d = '0'), so it must fail
//     --break-instancing  the guard's own check for the instances (decision 2408): copies of a shared mesh merged per chunk
//                    (localStorage lapin.instance3d = '0'), so the draws and the instanced share must fail
//   PERF_GUARD_TIME_SCALE=k: the time budgets multiplied by k (a slower machine than the M1 Max they were measured on).
//
// The project is built once and kept in build/perf-guard/ (named after a hash of stress-tower.mjs); each run then takes a few
// minutes: one engine, one page, the displays one after the other.
import { spawnSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { engineEnv } from './engine-env.mjs';
import { resolveProduct } from './product.mjs';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const args = process.argv.slice(2);
const arg = (n, d) => (args.includes(n) ? args[args.indexOf(n) + 1] : d);
const budgets = JSON.parse(readFileSync(join(root, 'scripts/perf-budgets.json'), 'utf8'));
const software = args.includes('--software');
const breakMerge = args.includes('--break-merge');
const breakInstancing = args.includes('--break-instancing');
const timeScale = Number(process.env.PERF_GUARD_TIME_SCALE ?? 1);
const displays = (arg('--only', '') || Object.keys(budgets.displays).join(',')).split(',').filter((d) => budgets.displays[d]);
const dir = join(root, 'build/perf-guard');
mkdirSync(dir, { recursive: true });
const node = process.execPath;
const env = { ...process.env, LAPIN_ENGINE_CONFIG: 'Release' };

// 1. The engine, built as a release (the times of a build users run).
if (!args.includes('--no-build')) {
  console.log('▸ building the engine (Release)…');
  const b = spawnSync('dotnet', ['build', join(root, 'engine/Lapin.slnx'), '-c', 'Release', '-v', 'q', '-nologo'], { stdio: 'inherit' });
  if (b.status !== 0) process.exit(b.status ?? 1);
}

// 2. The stress project: made once per version of its generator.
const generator = readFileSync(join(root, 'scripts/stress-tower.mjs'), 'utf8');
const key = createHash('sha256').update(generator).update(String(budgets.storeys)).digest('hex').slice(0, 12);
const project = join(dir, `stress-${key}.lapin`);
if (!existsSync(project) || args.includes('--again')) {
  console.log(`▸ building the stress tower (${budgets.storeys} storeys) → ${project}`);
  const g = spawnSync(node, [join(root, 'scripts/perf-3d-view.mjs'), '--stress', '--storeys', String(budgets.storeys), '--save', project, '--frames', '2', ...(software ? [] : ['--gpu'])], { stdio: 'inherit', env });
  if (g.status !== 0 || !existsSync(project)) { console.error('✗ the stress tower could not be built'); process.exit(1); }
}

// 3. The engine alone: the project opened without a window, its time and what it holds (session.memory); its garbage collector
//    as the desktop app sets it (engine-env.mjs), as in perf-3d-view.mjs's engine.
const manifest = join(dir, 'product.json');
writeFileSync(manifest, JSON.stringify(resolveProduct(root, 'lapin'), null, 2));
const job = join(dir, 'open-job.json');
writeFileSync(job, JSON.stringify({ open: project, steps: [{ method: 'session.memory' }] }));
const answer = join(dir, 'open-answer.json');
const h = spawnSync('dotnet', [join(root, 'engine/src/Host/Lapin.Host/bin/Release/net10.0/Lapin.Host.dll'), '--product', manifest, '--modules-dir', join(root, 'engine/artifacts/modules'), '--run', job, '--out', answer], { stdio: ['ignore', 'ignore', 'inherit'], env: engineEnv() });
const opened = h.status === 0 && existsSync(answer) ? JSON.parse(readFileSync(answer, 'utf8')) : null;
const memory = opened?.steps?.[0]?.result ?? null;

// 4. The 3D view: one page, the displays one after the other (perf-3d-view.mjs --displays).
const out = join(dir, 'view.json');
const [firstDisplay, ...rest] = displays;
const v = spawnSync(node, [join(root, 'scripts/perf-3d-view.mjs'), '--project', project, '--display', firstDisplay, ...(rest.length ? ['--displays', rest.join(',')] : []), '--frames', '30', '--out', out, ...(software ? [] : ['--gpu'])],
  { stdio: 'inherit', env: { ...env, ...(breakMerge ? { LAPIN_MERGE: '0' } : {}), ...(breakInstancing ? { LAPIN_INSTANCE: '0' } : {}), LAPIN_MOVINGFX: '0' } });
const view = v.status === 0 && existsSync(out) ? JSON.parse(readFileSync(out, 'utf8')) : null;

// 5. The budgets.
const rows = [];
let failed = !opened || !memory || !view;
const check = (what, value, limit, unit = '') => {
  const ok = value !== null && value !== undefined && value <= limit;
  if (!ok) failed = true;
  rows.push({ what, value, limit, ok, unit });
};
if (memory) {
  check('engine: open (ms)', opened.milliseconds, budgets.engine.openMs * timeScale);
  check('engine: heap after open (MB)', Math.round(memory.heapBytes / 2 ** 20), budgets.engine.heapMB);
  check('engine: most reads of one build', memory.maxReads, budgets.engine.maxOwnReads, memory.maxReadsClass ? ` (${memory.maxReadsClass})` : '');
  // What the builds read in all, their own sets (a value many read is shared, ReadGroup): grows with the square of the model
  // when each element reads every other one.
  check('engine: reads of all builds', memory.reads, budgets.engine.ownReads);
}
if (view && budgets.engine.wireMB) check('engine: sent to open (MB)', view.wsMB, budgets.engine.wireMB);
// At least so many elements drawn as instances (a higher number is better: the check is a floor, so its value is negated).
const atLeast = (what, value, floor) => { const ok = value !== null && value !== undefined && value >= floor; if (!ok) failed = true; rows.push({ what, value, limit: floor, ok, unit: '', floor: true }); };
for (const r of view?.displays ?? []) {
  const b = budgets.displays[r.display];
  if (!b) continue;
  // The draws the graphics chip makes (decision 3590): a multi-draw's ranges each one, as ANGLE runs them on Metal and Direct3D 11.
  check(`${r.display}: draws`, r.turning.real ?? r.turning.draws, b.draws);
  check(`${r.display}: triangles`, r.turning.triangles, b.triangles);
  if (!software) check(`${r.display}: frame (ms, main thread)`, r.turning.frameMs, b.frameMs * timeScale);
  const share = r.unmerged?.aloneShare ?? null;
  const why = r.unmerged ? Object.entries(r.unmerged.why).filter(([k]) => k !== 'empty' && k !== 'hidden').map(([k, n]) => `${k} ${n}`).join(', ') : '';
  check(`${r.display}: drawn alone (share)`, share, b.aloneShare, why ? ` (${why})` : '');
  if (b.instancedMin) atLeast(`${r.display}: drawn as instances`, r.unmerged?.instanced ?? 0, b.instancedMin);
  // Per class (decision 2433): the doors and windows drawn as copies of their bodies, so a kind falling back shows by its name.
  for (const [cls, floor] of Object.entries(b.instancedByClass ?? {})) atLeast(`${r.display}: ${cls} as instances`, r.unmerged?.instancedBy?.[cls] ?? 0, floor);
}
console.log('\nscale guard (scripts/perf-budgets.json)');
for (const r of rows) console.log(`${r.ok ? '✓' : '✗'} ${r.what.padEnd(36)} ${String(r.value).padStart(10)} ${r.floor ? '≥' : '≤'} ${String(Math.round(r.limit * 1000) / 1000).padEnd(10)}${r.unit}`);
if (!opened || !memory) console.log('✗ the engine did not open the stress project');
if (!view) console.log('✗ the 3D view was not measured');
writeFileSync(arg('--out', join(dir, 'last.json')), JSON.stringify({ when: new Date().toISOString(), project, opened: opened && { ms: opened.milliseconds }, memory, view, rows, failed }, null, 2));
console.log(failed ? '\n✗ over budget (or not measured): see above' : '\n✓ within every budget');
process.exit(failed ? 1 : 0);
