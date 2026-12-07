#!/usr/bin/env node
// The 3D view of a tall building, measured (forum topic 391, decision 1206): a residential tower of repeated storeys built
// through the engine's commands (or a project opened), shown whole in the 3D view's Edges style, then turned frame by frame
// while the run records each frame's draw calls (every WebGL draw counted where it is made), the time the frame's callbacks
// took on the main thread, and, over `--minutes`, the engine's memory (its resident size) while the view keeps turning.
//
//   node scripts/perf-3d-view.mjs [--project file.lapin] [--storeys 28] [--save tower.lapin] [--minutes 0] [--frames 60]
//     --gpu          Chrome on the machine's graphics chip (ANGLE on Metal) instead of SwiftShader
//     --style edges  the visual style (shaded, edges, xray, wireframe)
//     --display d    the display (drawing, diagram, medium, realistic; default drawing)
//     --profile f    a CPU profile of the turning frames (the main thread's work, by function), printed
//     --out f.json   the samples written
//     --drag         the camera moved on every frame (a drag), not every other one; fps is then 1000 / the frame's time
//     --size WxH     the page's size (default 1600x900); --dpr 2 a Retina screen's density (default 1)
//     --shot f.png   a picture of the view after the run (--back k: the camera k times as far first), and the sun's cascades
//     --zoom         the camera moved in and out on every turn instead of round (the sun's shadows fitted again each frame)
//   LAPIN_SHADOWS=auto|single|cascades|sharp: the sun's shadows in the medium and realistic displays (localStorage
//   lapin.render3d.live, decision 1450); unset: the setting (Automatic). A shader that does not compile is reported.
//   PERF_EVAL='js': evaluated in the page before the picture (--shot); PERF_CONSOLE=1: the page's warnings and errors printed.
//   LAPIN_MERGE=0 in the page (localStorage lapin.merge3d = '0') draws every element on its own, as before decision 1206.
//   LAPIN_DYNRES=0|1: the resolution while moving off or on (localStorage lapin.dynRes, decision 1229); unset: the setting
//   (Automatic). The turning frames' scale is printed (the canvas's width over the full one: median and lowest).
//
// The engine is built first (pnpm build:engine). CHROME: the browser to drive (default: the installed Google Chrome).
import { spawn, execFileSync } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:net';
import { tmpdir } from 'node:os';
import { basename, dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright-core';
import { resolveProduct } from './product.mjs';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const args = process.argv.slice(2);
const arg = (n, d) => (args.includes(n) ? args[args.indexOf(n) + 1] : d);
const project = arg('--project', null);
const storeys = Number(arg('--storeys', 28));
const saveTo = arg('--save', null);
const minutes = Number(arg('--minutes', 0));
const frames = Number(arg('--frames', 60));
const style = arg('--style', 'edges');
const display = arg('--display', 'drawing');
const gpu = args.includes('--gpu');
const profileFrames = args.includes('--profile');
const merge = process.env.LAPIN_MERGE !== '0';
// LAPIN_LOD=0: no distance levels for the merged drawing; LAPIN_MERGE_WORKER=1: merged in a worker, not on the page (decision 1207).
const lod = process.env.LAPIN_LOD !== '0';
const mergeWorker = process.env.LAPIN_MERGE_WORKER === '1';
// LAPIN_MERGE_TRANSPARENT=0|1: see-through parts one by one, or merged per chunk regardless of order (localStorage
// lapin.merge3dTransparent); unset: the default (merged in drawing order where that is exact, decision 1210).
const mergeTransparent = process.env.LAPIN_MERGE_TRANSPARENT ?? null;
const outFile = arg('--out', null);
const dynRes = process.env.LAPIN_DYNRES ?? null;
const [pageW, pageH] = arg('--size', '1600x900').split('x').map(Number);
const dpr = Number(arg('--dpr', 1));
const drag = args.includes('--drag');
const zoom = args.includes('--zoom');
const shadows = process.env.LAPIN_SHADOWS ?? null;

const free = () => new Promise((r) => { const s = createServer(); s.listen(0, '127.0.0.1', () => { const p = s.address().port; s.close(() => r(p)); }); });
const temp = mkdtempSync(join(tmpdir(), 'lapin-perf3d-'));
const manifest = join(temp, 'product.json');
writeFileSync(manifest, JSON.stringify(resolveProduct(root, 'lapin'), null, 2));
const children = [];
const stop = () => { for (const c of children) { try { if (c.group) process.kill(-c.pid, 'SIGTERM'); else c.kill('SIGTERM'); } catch { /* gone */ } } };
process.on('exit', stop);
for (const sig of ['SIGINT', 'SIGTERM']) process.on(sig, () => { stop(); process.exit(130); });
const ready = (child, text, name) => new Promise((res, rej) => {
  let seen = '';
  const look = (d) => { seen += d; if (seen.includes(text)) res(); };
  child.stdout.on('data', look); child.stderr.on('data', look);
  child.on('exit', (code) => rej(new Error(`${name} stopped (${code}): ${seen.slice(-800)}`)));
  setTimeout(() => rej(new Error(`${name} did not start: ${seen.slice(-800)}`)), 180_000);
});

const [enginePort, uiPort] = [await free(), await free()];
const config = process.env.LAPIN_ENGINE_CONFIG ?? 'Debug';
const engine = spawn('dotnet', [join(root, `engine/src/Host/Lapin.Host/bin/${config}/net10.0/Lapin.Host.dll`), '--product', manifest, '--modules-dir', join(root, 'engine/artifacts/modules'),
  '--user-dir', join(temp, 'user'), '--port', String(enginePort), '--parent-pid', String(process.pid)]);
children.push(engine);
engine.stderr.on('data', (d) => { if (process.env.PERF_ENGINE_LOG) process.stderr.write(d); });
const ui = spawn('pnpm', ['--filter', 'ui', 'exec', 'vite', '--port', String(uiPort), '--strictPort'], {
  cwd: root, detached: true,
  env: { ...process.env, VITE_ENGINE_URL: `ws://127.0.0.1:${enginePort}/ws`, LAPIN_PRODUCT_FILE: manifest, LAPIN_VITE_CACHE_DIR: join(root, 'ui', 'node_modules', '.vite-perf3d') },
});
ui.group = true;
children.push(ui);
await Promise.all([ready(engine, 'LAPIN_HOST_READY', 'the engine'), ready(ui, 'Local:', 'the UI')]);
const engineMB = () => { try { return Math.round(Number(execFileSync('ps', ['-o', 'rss=', '-p', String(engine.pid)]).toString().trim()) / 1024); } catch { return null; } };

const chromeArgs = gpu
  ? ['--use-angle=metal', '--enable-gpu', '--ignore-gpu-blocklist', '--enable-unsafe-webgpu']
  : ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'];
const browser = await chromium.launch({ ...(process.env.CHROME ? { executablePath: process.env.CHROME } : { channel: 'chrome' }), args: ['--enable-precise-memory-info', '--js-flags=--expose-gc', '--disable-renderer-backgrounding', '--disable-background-timer-throttling', ...chromeArgs] });
const page = await browser.newPage({ viewport: { width: pageW, height: pageH }, deviceScaleFactor: dpr });
const errors = [];
page.on('pageerror', (e) => errors.push(e.message));
page.on('dialog', (d) => void d.accept());
page.on('console', (m) => { if (m.text().startsWith('▸')) console.log(m.text()); if (process.env.PERF_CONSOLE && (m.type() === 'warning' || m.type() === 'error')) console.log('console ' + m.type() + ': ' + m.text().slice(0, 300)); if (/Shader Error|Program Info Log|VALIDATE_STATUS/.test(m.text())) errors.push(m.text().slice(0, 400)); });
await page.addInitScript(([merge, lod, mergeWorker, display, mergeTransparent, dynRes, shadows]) => {
  try { if (dynRes !== null) localStorage.setItem('lapin.dynRes', dynRes); } catch { /* kept */ }
  try { if (shadows !== null) localStorage.setItem('lapin.render3d.live', JSON.stringify({ shadows })); } catch { /* kept */ }
  try { localStorage.setItem('lapin.render3d', display); localStorage.setItem('lapin.prefs', JSON.stringify({ flowChosen: true })); localStorage.setItem('lapin.merge3d', merge ? '1' : '0'); localStorage.setItem('lapin.lod3d', lod ? '1' : '0'); localStorage.setItem('lapin.merge3dWorker', mergeWorker ? '1' : '0'); if (mergeTransparent !== null) localStorage.setItem('lapin.merge3dTransparent', mergeTransparent); } catch { /* kept */ }
  // Every draw counted (instanced ones apart, with their instances), and the time each animation frame's callbacks take.
  const stats = { draws: 0, instanced: 0, triangles: 0, lines: 0, frameMs: 0 };
  window.__draw = stats;
  window.__debugMerge = true;
  const wrap = (proto) => {
    if (!proto) return;
    for (const name of ['drawElements', 'drawArrays']) {
      const f = proto[name];
      proto[name] = function (mode, a, b, c) { stats.draws++; if (mode === 4) stats.triangles += (name === 'drawArrays' ? b : a) / 3; else if (mode === 1) stats.lines += (name === 'drawArrays' ? b : a) / 2; return f.call(this, mode, a, b, c); };
    }
    for (const name of ['drawElementsInstanced', 'drawArraysInstanced']) {
      const f = proto[name];
      if (f) proto[name] = function (...x) { stats.draws++; stats.instanced++; return f.apply(this, x); };
    }
  };
  wrap(window.WebGL2RenderingContext?.prototype);
  wrap(window.WebGLRenderingContext?.prototype);
  const raf = window.requestAnimationFrame.bind(window);
  window.requestAnimationFrame = (cb) => raf((t) => { const t0 = performance.now(); try { cb(t); } finally { stats.frameMs += performance.now() - t0; } });
}, [merge, lod, mergeWorker, display, mergeTransparent, dynRes, shadows]);
await page.goto(`http://localhost:${uiPort}/`);
await page.waitForFunction(() => { const b = [...document.querySelectorAll('button')].find((x) => /new project/i.test(x.textContent ?? '')); return b && !b.disabled; }, null, { timeout: 120_000 });
const ev = (fn, a) => page.evaluate(fn, a);

if (project) {
  const bytes = readFileSync(resolve(project)).toString('base64');
  const t0 = Date.now();
  const ok = await ev(async ([name, b64]) => {
    const bin = Uint8Array.from(atob(b64), (c) => c.charCodeAt(0));
    return (await import('/src/engine/files.ts')).openProjectBytes(name, bin);
  }, [basename(project), bytes]);
  if (!ok) throw new Error('the project did not open');
  console.log(`▸ opened ${basename(project)} in ${Date.now() - t0} ms`);
} else {
  await page.getByRole('button', { name: /new project/i }).first().click();
}
await page.waitForSelector('[data-testid=pane-0]', { timeout: 60_000 });
await page.waitForTimeout(2000);

// Without a project: a residential tower, one storey of flats built and copied to the storeys above (3.00 m each).
if (!project) {
  const t0 = Date.now();
  const built = await ev(async (storeys) => {
    const { execute, useSession } = await import('/src/engine/session.ts');
    const nodes = () => [...useSession.getState().nodes.values()];
    const first = nodes().filter((n) => n.type === 'IfcBuildingStorey').sort((a, b) => Number(a.props.elevation ?? 0) - Number(b.props.elevation ?? 0))[0];
    const storeyId = first.id;
    const failed = [];
    const run = async (c, a) => { const r = await execute(c, a); if (!r) failed.push(`${c}: ${useSession.getState().error}`); return r; };
    const idOf = (r) => (r && typeof r === 'object' ? r.id ?? r.ids?.[0] : null);
    const W = 42, D = 18, flat = 7;
    // The facades and the corridor walls, a flat's party walls, a partition in each flat.
    const facade = [];
    for (const [x1, y1, x2, y2] of [[0, 0, W, 0], [W, 0, W, D], [W, D, 0, D], [0, D, 0, 0]]) facade.push({ id: idOf(await run('architecture.addWall', { storeyId, x1, y1, x2, y2, height: 3 })), len: Math.hypot(x2 - x1, y2 - y1) });
    const corridor = [];
    for (const y of [8, 10]) for (let x = 0; x < W; x += flat) corridor.push(idOf(await run('architecture.addWall', { storeyId, x1: x, y1: y, x2: x + flat, y2: y, height: 3 })));
    for (let x = flat; x < W; x += flat) { await run('architecture.addWall', { storeyId, x1: x, y1: 0, x2: x, y2: 8, height: 3 }); await run('architecture.addWall', { storeyId, x1: x, y1: 10, x2: x, y2: D, height: 3 }); }
    const parts = [];
    for (let x = 0; x < W; x += flat) for (const y of [4, 14]) parts.push(idOf(await run('architecture.addWall', { storeyId, x1: x, y1: y, x2: x + flat * 0.6, y2: y, height: 3 })));
    // Windows on the long facades (three a flat), one on each gable; a door into each flat and into its inner room.
    for (const f of [facade[0], facade[2]]) for (let a = 0.6; a + 2 < f.len; a += flat / 3) await run('architecture.addWindow', { wallId: f.id, along: a + 0.6, width: 1.2, height: 1.5, sill: 0.9 });
    for (const f of [facade[1], facade[3]]) for (const a of [3, 15]) await run('architecture.addWindow', { wallId: f.id, along: a, width: 1.2, height: 1.5, sill: 0.9 });
    for (const w of corridor) await run('architecture.addDoor', { wallId: w, along: 1.2, width: 0.9, height: 2.1 });
    for (const w of parts) await run('architecture.addDoor', { wallId: w, along: 2.5, width: 0.8, height: 2.1 });
    // The floor slab, the rooms, a stair in the core, a few pieces of furniture per flat.
    await run('architecture.addSlab', { storeyId, points: [[0, 0], [W, 0], [W, D], [0, D]] });
    for (let x = 0; x < W; x += flat) for (const [y0, y1] of [[0, 4], [4, 8], [10, 14], [14, D]]) await run('architecture.addRoom', { storeyId, points: [[x, y0], [x + flat, y0], [x + flat, y1], [x, y1]], name: 'Room' });
    await run('architecture.addRoom', { storeyId, points: [[0, 8], [W, 8], [W, 10], [0, 10]], name: 'Corridor' });
    await run('architecture.addStair', { storeyId, x: 19, y: 8.2, x2: 23, y2: 8.2, width: 1.2 });
    for (let x = 0; x < W; x += flat) for (const y of [2, 16]) await run('furniture.place', { storeyId, kind: 'table', x: x + 3.5, y });
    // The storeys above, and everything of the first copied to them (hosted doors and windows with their walls).
    console.log(`▸ first storey: ${nodes().length} nodes, ${failed.length} failed`);
    const before = new Set(nodes().filter((n) => n.type === 'IfcBuildingStorey').map((n) => n.id));
    await run('storey.createMany', { heights: Array(storeys - 1).fill(3), start: 3, name: 'Level {n}' });
    const above = nodes().filter((n) => n.type === 'IfcBuildingStorey' && !before.has(n.id)).map((n) => n.id);
    const own = nodes().filter((n) => n.storeyId === storeyId || n.parentId === storeyId).filter((n) => !/^Ifc(Door|Window|OpeningElement)$/.test(n.type)).map((n) => n.id);
    console.log(`▸ ${above.length} storeys made, copying ${own.length} elements`);
    if (above.length) await run('element.copyToStoreys', { ids: own, storeyIds: above, hosted: true });
    const count = {};
    for (const n of nodes()) count[n.type] = (count[n.type] ?? 0) + 1;
    return { failed: [...new Set(failed)].slice(0, 8), storeys: above.length + 1, own: own.length, nodes: useSession.getState().nodes.size, render: useSession.getState().render.size, count: Object.fromEntries(Object.entries(count).filter(([, v]) => v >= storeys)) };
  }, storeys);
  console.log(`▸ tower built in ${Math.round((Date.now() - t0) / 1000)} s: ${JSON.stringify(built)}`);
  if (saveTo) {
    const ok = await ev(async (path) => { try { return await (await import('/src/engine/session.ts')).engine.call('project.save', { path }, { timeoutMs: 600_000 }) ?? 'ok'; } catch (e) { return String(e); } }, resolve(saveTo));
    console.log(`▸ saved ${resolve(saveTo)}: ${JSON.stringify(ok)?.slice(0, 200)}`);
  }
}

// The 3D view, in front, the style chosen, the whole model fitted.
await ev(async (style) => {
  const s = await import('/src/app/store.ts');
  s.openTab(s.useUi.getState().pane, { ...s.emptyPane('3d'), storeyId: null });
  s.useUi.setState({ visualStyle: style, selection: null, selected: [] });
}, style);
await page.waitForFunction(() => !!document.querySelector('[data-testid=pane-0] canvas'), null, { timeout: 60_000 });
await page.waitForTimeout(1500);
await ev(async () => { const { useCamera } = await import('/src/viewport/camera.ts'); useCamera.getState().api?.fit(false); });
// The merged batches are built a moment after the elements arrive: waited for until the readout holds still for 2 s.
{
  let last = '', since = Date.now();
  const end = Date.now() + 120_000;
  while (Date.now() < end) {
    const now = await ev(() => document.querySelector('[data-merged]')?.getAttribute('data-merged') ?? '');
    if (now !== last) { last = now; since = Date.now(); } else if (Date.now() - since > 2000 && (!merge || /^[1-9]/.test(now))) break;
    await page.waitForTimeout(250);
  }
}
const gl = await ev(() => {
  const c = document.querySelector('[data-testid=pane-0] canvas');
  const g = c?.getContext('webgl2');
  const d = g?.getExtension('WEBGL_debug_renderer_info');
  const host = c?.parentElement?.closest('[data-merged]') ?? document.querySelector('[data-merged]');
  return { renderer: g ? String(g.getParameter(d ? d.UNMASKED_RENDERER_WEBGL : g.RENDERER)) : null, size: c ? [c.width, c.height] : null, merged: host?.getAttribute('data-merged') ?? null };
});
// What draws alone (not merged), by class and why: the scene's own readout.
const alone = await ev(async () => {
  const { useSession } = await import('/src/engine/session.ts');
  const nodes = useSession.getState().nodes;
  const c = document.querySelector('[data-testid=pane-0] canvas');
  void c;
  const m = window.__lapinScene?.userData?.merged;
  if (!m) return null;
  const out = {};
  if (window.__debugMerge) {
    const { stateOf } = await import('/src/viewport/merged3d.ts');
    const r = [...m.records.values()].find((x) => !x.in && x.baked);
    if (r) { const now = stateOf(r.object); const d = []; for (let i = 0; i < Math.max(now.length, r.baked.length); i++) if (now[i] !== r.baked[i]) d.push([i, r.baked[i], now[i]]); out.diff = { id: r.id, len: [r.baked.length, now.length], d: d.slice(0, 12) }; }
    out.left = m.stats.left;
  }
  // See-through meshes (decision 1210): in a through batch, or drawn one by one (and why: partial, not merged).
  const st = { inBatch: 0, partialRecords: 0, transparentLeaves: 0 };
  for (const r of m.records.values()) {
    st.inBatch += r.thrPlaced?.length ?? 0;
    if (r.partial) st.partialRecords++;
    if (r.object.visible) r.object.traverse((o) => { if (o.visible && o.isMesh && o.material?.transparent) st.transparentLeaves++; });
  }
  out.seeThrough = st;
  for (const r of m.records.values()) {
    if (r.in) continue;
    let leaves = 0, why = '';
    r.object.traverse((o) => { if (o.isMesh || o.isLine) leaves++; if (o.userData.lit) why = 'lit'; if (o.userData.lods) why = 'lod'; if (o.isLineSegments2) why = 'fat'; if (o.material && Array.isArray(o.material)) why = 'multi'; });
    if (!r.object.visible) why = 'hidden';
    const k = `${nodes.get(r.id)?.type}:${why}`;
    const e = (out[k] ??= { n: 0, leaves: 0 }); e.n++; e.leaves += leaves;
  }
  return out;
});
if (alone) console.log(`▸ alone: ${JSON.stringify(alone)}`);
console.log(`▸ ${gl.renderer}, canvas ${gl.size?.join(' × ')}, merge ${merge ? 'on' : 'off'}, lod ${lod ? 'on' : 'off'}, display ${display}, style ${style}, merged/alone/draws/linesHidden/facesHidden/worker ${gl.merged}`);
// The merge's time on the page's thread (gathering, sending, making the batches) and in the worker, since the view opened.
const mergeTime = await ev(() => { const s = window.__lapinScene?.userData?.merged?.stats; return s ? { mainMs: Math.round(s.mainMs), workerMs: Math.round(s.workerMs), sends: s.sends, applied: s.applied, sendMs: Math.round(s.sendMs), through: `${s.throughOn}/${s.through} on, off at [${s.throughOff}], built in ${Math.round(s.throughBuildMs)} ms, frame check ${s.throughMs.toFixed(2)} ms` } : null; });
if (mergeTime) console.log(`▸ merge time: ${JSON.stringify(mergeTime)}`);

/** One frame turned (the camera moved, the view drawn): its draw calls and the main thread's time in the frame's callbacks. */
const turn = (n) => ev(async ([n, drag, zoom]) => {
  const { useCamera } = await import('/src/viewport/camera.ts');
  const api = useCamera.getState().api;
  const out = [];
  const next = () => new Promise((r) => requestAnimationFrame(() => r()));
  await next();
  for (let i = 0; i < n; i++) {
    const s = window.__draw;
    s.draws = 0; s.instanced = 0; s.triangles = 0; s.lines = 0; s.frameMs = 0;
    const c = useCamera.getState();
    if (zoom) api?.orbitTo({ distance: c.distance * (i % 2 ? 1 / 0.97 : 0.97) }, false);
    else api?.orbitTo({ azimuth: c.azimuth + 0.03 }, false);
    const t0 = performance.now();
    await next();
    if (!drag) await next();
    const cv = document.querySelector('[data-testid=pane-0] canvas');
    out.push({ draws: s.draws, instanced: s.instanced, triangles: Math.round(s.triangles), lines: Math.round(s.lines), frameMs: s.frameMs, wallMs: performance.now() - t0, scale: cv ? cv.width / Math.max(1, cv.clientWidth * devicePixelRatio) : 1 });
  }
  return out;
}, [n, drag, zoom]);
const median = (xs) => { const s = [...xs].sort((a, b) => a - b); return s.length ? s[Math.floor(s.length / 2)] : null; };
const summary = (rows) => ({
  draws: median(rows.map((r) => r.draws)), instanced: median(rows.map((r) => r.instanced)), triangles: median(rows.map((r) => r.triangles)), lines: median(rows.map((r) => r.lines)),
  frameMs: +median(rows.map((r) => r.frameMs)).toFixed(1), fps: +(1000 / median(rows.map((r) => r.wallMs / (drag ? 1 : 2)))).toFixed(1),
  // The last half's frames (after the resolution while moving has found its step): their wall time and scale.
  wallMsLate: +median(rows.slice(Math.floor(rows.length / 2)).map((r) => r.wallMs)).toFixed(1),
  scale: +median(rows.slice(Math.floor(rows.length / 2)).map((r) => r.scale)).toFixed(2), lowestScale: +Math.min(...rows.map((r) => r.scale)).toFixed(2),
});
const cdp = await page.context().newCDPSession(page);
if (profileFrames) { await cdp.send('Profiler.enable'); await cdp.send('Profiler.setSamplingInterval', { interval: 200 }); await cdp.send('Profiler.start'); }
const first = await turn(frames);
const result = { gpu: gl.renderer, merge, lod, mergeWorker, display, style, dynRes, shadows, zoom, size: [pageW, pageH, dpr], mergeTime, turning: summary(first), memory: [] };
console.log(`▸ turning: ${JSON.stringify(result.turning)}`);
// The page's heap after a collection, and the engine's resident size, once the view has turned.
result.pageHeapMB = await ev(() => { try { window.gc?.(); } catch { /* none */ } return Math.round((performance.memory?.usedJSHeapSize ?? 0) / 2 ** 20); });
result.engineMB = engineMB();
console.log(`▸ memory: page heap ${result.pageHeapMB} MB, engine ${result.engineMB} MB`);
if (profileFrames) {
  const { profile } = await cdp.send('Profiler.stop');
  const self = new Map(); const byId = new Map(profile.nodes.map((n) => [n.id, n]));
  for (let k = 0; k < profile.samples.length; k++) {
    const f = byId.get(profile.samples[k]).callFrame;
    const key = `${f.functionName || '(anon)'} ${f.url.replace(/^.*\/(src|deps)\//, '$1/').replace(/\?.*$/, '')}:${f.lineNumber + 1}`;
    self.set(key, (self.get(key) ?? 0) + (profile.timeDeltas[k] ?? 0) / 1000);
  }
  console.log(`profile (ms self):\n${[...self].sort((a, b) => b[1] - a[1]).slice(0, 25).map(([k, v]) => `  ${v.toFixed(0).padStart(6)}  ${k}`).join('\n')}`);
}
// The engine's memory while the view keeps turning (and the page's heap), a sample every 30 s.
if (minutes > 0) {
  const end = Date.now() + minutes * 60_000;
  let next = Date.now();
  while (Date.now() < end) {
    if (Date.now() >= next) {
      const heap = await ev(() => Math.round((performance.memory?.usedJSHeapSize ?? 0) / 2 ** 20));
      const row = { s: Math.round((Date.now() - (end - minutes * 60_000)) / 1000), engineMB: engineMB(), pageHeapMB: heap };
      result.memory.push(row);
      console.log(`  ${JSON.stringify(row)}`);
      next += 30_000;
    }
    await turn(10);
    await page.waitForTimeout(200);
  }
  result.memory.push({ s: minutes * 60, engineMB: engineMB() });
  console.log(`  end: engine ${engineMB()} MB`);
}
// A picture of the view after turning (--shot f.png), the camera taken back first (--back k: k times as far); whether the sun's cascades drew it.
const shot = arg('--shot', null);
if (shot) {
  const back = Number(arg('--back', 1));
  await ev(async (k) => { const { useCamera } = await import('/src/viewport/camera.ts'); const c = useCamera.getState(); c.api?.orbitTo({ distance: c.distance * k, pitch: -0.45 }, false); }, back);
  if (process.env.PERF_EVAL) console.log('▸ eval', await ev(process.env.PERF_EVAL));
  await page.waitForTimeout(2500);
  await page.locator('[data-testid=pane-0] canvas').first().screenshot({ path: shot });
  const sun = await ev(() => { const o = window.__lapinScene?.getObjectByName('sun-cascades'); return o ? { on: o.visible && o.castShadow, radii: o.shadow?.cascades?.map((c) => Math.round(c.radius)), towards: o.position.toArray().map((x) => +x.toFixed(2)) } : null; });
  console.log(`▸ shot ${shot}: sun cascades ${JSON.stringify(sun)}`);
}
if (errors.length) console.log(`page errors: ${[...new Set(errors)].slice(0, 5).join(' | ')}`);
if (outFile) writeFileSync(outFile, JSON.stringify(result, null, 2));
// Chrome on the graphics chip may not close by itself: not waited for long.
await Promise.race([browser.close(), new Promise((r) => setTimeout(r, 5000))]);
stop();
process.exit(0);
