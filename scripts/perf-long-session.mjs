#!/usr/bin/env node
// A long working session, measured (in-app report #230, "slowly, slowly when you work on it"): the engine and the
// UI started as the guide's runner starts them, a project opened in headless Chrome, then hundreds of ordinary
// edits (a wall drawn, moved, a parameter set, undone, redone, deleted; the view tabs switched) while the run
// records, every `--every` rounds, each edit's round trip, the main thread's busy time, the page's JS heap, DOM nodes, event
// listeners, live WebGL objects, the session's maps and the engine's memory. Something that grows with the
// work shows as a column that climbs.
//
//   node scripts/perf-long-session.mjs [--project file.lapin] [--rounds 200] [--every 20] [--out file.json]
//     --stay 3d|plan|section   one view in front all along (else the tabs are switched every 5 rounds)
//     --hover                  each round also selects an element and moves the mouse over the view
//     --mouse                  the rounds made with the mouse and keys in the plan (Wall tool, click, drag, Ctrl+Z, Ctrl+Y, Delete)
//     --profile 5,150          the main thread's work in those rounds, by function
//     --heap 2,12              what was made from round 2 to round 12 and is still alive, by where it was made
//     --snapshot file          a heap snapshot at the end (DevTools → Memory → Load)
//   PERF_EACH=1 prints every round. Without --project, an office floor of some 300 elements is built first. The engine prints
//   each call's time inside it (LAPIN_CALL_TIMES=1), summed per sample.
//
// In-app report #230 (decision 1130): --mouse grew the heap from 32 to 209 MB in 30 rounds before app/leanCallback.ts.
//
// The engine is built first (pnpm build:engine). CHROME: the browser to drive (default: the installed Google Chrome).
import { spawn, execFileSync } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:net';
import { tmpdir } from 'node:os';
import { basename, dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright-core';
import { newWindowToken, windowUrl } from './engine-env.mjs';
import { resolveProduct } from './product.mjs';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const args = process.argv.slice(2);
const arg = (n, d) => (args.includes(n) ? args[args.indexOf(n) + 1] : d);
const project = arg('--project', null);
const rounds = Number(arg('--rounds', 200));
const every = Number(arg('--every', 20));
const outFile = arg('--out', null);
// Rounds whose page work is profiled (--profile 5,150): the functions that took the most of the main thread, printed.
// --stay 3d|plan|section: one view in front all along (no tab switching), sampled while it shows.
const stay = arg('--stay', null);
// --hover: each round also selects elements and moves the mouse over the view, as working does (highlights, the properties panel).
const hover = args.includes('--hover');
// --mouse: the edits made as a user makes them, in the plan: the Wall tool clicked, the wall clicked and dragged, Delete, Ctrl+Z, Ctrl+Y.
const mouse = args.includes('--mouse');
// --heap 3,15: what was allocated from round 3 to round 15 and is still alive then, by where it was made (the sampling heap profiler).
const heapAt = String(arg('--heap', '')).split(',').filter(Boolean).map(Number);
const profiled = new Set(String(arg('--profile', '')).split(',').filter(Boolean).map(Number));

const free = () => new Promise((r) => { const s = createServer(); s.listen(0, '127.0.0.1', () => { const p = s.address().port; s.close(() => r(p)); }); });
const temp = mkdtempSync(join(tmpdir(), 'lapin-perf-'));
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
const windowToken = newWindowToken();
const engine = spawn('dotnet', [join(root, 'engine/src/Host/Lapin.Host/bin/Debug/net10.0/Lapin.Host.dll'), '--product', manifest, '--modules-dir', join(root, 'engine/artifacts/modules'),
  '--user-dir', join(temp, 'user'), '--port', String(enginePort), '--parent-pid', String(process.pid)], { env: { ...process.env, LAPIN_CALL_TIMES: '1', LAPIN_WINDOW_TOKEN: windowToken } });
children.push(engine);
// Each call's time inside the engine (LAPIN_CALL_TIMES): summed per sample.
let engineCalls = {};
let partial = '';
engine.stderr.on('data', (d) => {
  const lines = (partial + d).split('\n'); partial = lines.pop();
  for (const l of lines) { const m = /^\[timing\] (\S+) ([\d.]+)/.exec(l); if (m) { const e = (engineCalls[m[1]] ??= { n: 0, ms: 0 }); e.n++; e.ms += Number(m[2]); } }
});
const ui = spawn('pnpm', ['--filter', 'ui', 'exec', 'vite', '--port', String(uiPort), '--strictPort'], {
  cwd: root, detached: true,
  env: { ...process.env, VITE_ENGINE_URL: windowUrl(enginePort, windowToken), LAPIN_PRODUCT_FILE: manifest, LAPIN_VITE_CACHE_DIR: join(root, 'ui', 'node_modules', '.vite-perf') },
});
ui.group = true;
children.push(ui);
await Promise.all([ready(engine, 'LAPIN_HOST_READY', 'the engine'), ready(ui, 'Local:', 'the UI')]);
const engineRss = () => { try { return Math.round(Number(execFileSync('ps', ['-o', 'rss=', '-p', String(engine.pid)]).toString().trim()) / 1024); } catch { return null; } };

const browser = await chromium.launch({ ...(process.env.CHROME ? { executablePath: process.env.CHROME } : { channel: 'chrome' }), args: ['--enable-precise-memory-info', '--js-flags=--expose-gc', '--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] });
const page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
const errors = [];
page.on('pageerror', (e) => errors.push(e.message));
page.on('dialog', (d) => void d.accept());
await page.addInitScript(() => {
  try { localStorage.setItem('lapin.prefs', JSON.stringify({ flowChosen: true })); } catch { /* kept */ }
  // Live WebGL objects, counted where they are made and deleted: what three.js keeps on the GPU, whatever holds it.
  const live = { contexts: 0, buffers: 0, textures: 0, programs: 0, framebuffers: 0 };
  window.__glLive = live;
  const wrap = (proto) => {
    if (!proto) return;
    const pairs = [['createBuffer', 'deleteBuffer', 'buffers'], ['createTexture', 'deleteTexture', 'textures'], ['createProgram', 'deleteProgram', 'programs'], ['createFramebuffer', 'deleteFramebuffer', 'framebuffers']];
    for (const [mk, del, k] of pairs) {
      const m = proto[mk], d = proto[del];
      proto[mk] = function (...a) { const o = m.apply(this, a); if (o) live[k]++; return o; };
      proto[del] = function (o) { if (o) live[k]--; return d.call(this, o); };
    }
  };
  wrap(window.WebGLRenderingContext?.prototype); wrap(window.WebGL2RenderingContext?.prototype);
  const gc = HTMLCanvasElement.prototype.getContext;
  HTMLCanvasElement.prototype.getContext = function (type, ...a) {
    const had = this.__glMade;
    const c = gc.call(this, type, ...a);
    if (c && /webgl/.test(type) && !had) { this.__glMade = true; live.contexts++; c.canvas.addEventListener('webglcontextlost', () => live.contexts--); }
    return c;
  };
});
const cdp = await page.context().newCDPSession(page);
await cdp.send('Performance.enable');
await page.goto(`http://localhost:${uiPort}/`);
await page.waitForFunction(() => { const b = [...document.querySelectorAll('button')].find((x) => /new project/i.test(x.textContent ?? '')); return b && !b.disabled; }, null, { timeout: 120_000 });

const ev = (fn, a) => page.evaluate(fn, a);
if (project) {
  const bytes = readFileSync(resolve(project)).toString('base64');
  const ok = await ev(async ([name, b64]) => {
    const bin = Uint8Array.from(atob(b64), (c) => c.charCodeAt(0));
    return (await import('/src/engine/files.ts')).openProjectBytes(name, bin);
  }, [basename(project), bytes]);
  if (!ok) throw new Error('the project did not open');
} else {
  await page.getByRole('button', { name: /new project/i }).first().click();
}
await page.waitForSelector('[data-testid=pane-0]', { timeout: 60_000 });
await page.waitForTimeout(3000);

// Without a project: an office floor of some 300 elements, as the report's (walls, curtain walls, doors, rooms, furniture, two sections).
if (!project) {
  const built = await ev(async () => {
    const { execute, useSession } = await import('/src/engine/session.ts');
    const storeyId = [...useSession.getState().nodes.values()].find((n) => n.type === 'IfcBuildingStorey')?.id;
    const made = { walls: 0, doors: 0, curtain: 0, rooms: 0, furniture: 0, sections: 0, failed: [] };
    const run = async (k, c, a) => { const r = await execute(c, a); if (r) made[k]++; else made.failed.push(`${c}: ${useSession.getState().error}`); return r; };
    const W = 36, D = 16;
    for (const [x1, y1, x2, y2] of [[0, 0, W, 0], [W, 0, W, D], [W, D, 0, D], [0, D, 0, 0]]) await run('walls', 'architecture.addWall', { storeyId, x1, y1, x2, y2, height: 3 });
    // A corridor along the middle, offices of 3 m each side.
    const walls = [];
    for (const y of [7, 9]) for (let x = 0; x < W; x += 3) { const r = await run('walls', 'architecture.addWall', { storeyId, x1: x, y1: y, x2: x + 3, y2: y, height: 3 }); if (r?.id) walls.push({ id: r.id, y }); }
    for (let x = 3; x < W; x += 3) { await run('walls', 'architecture.addWall', { storeyId, x1: x, y1: 0, x2: x, y2: 7, height: 3 }); await run('walls', 'architecture.addWall', { storeyId, x1: x, y1: 9, x2: x, y2: D, height: 3 }); }
    for (const w of walls) await run('doors', 'architecture.addDoor', { wallId: w.id, along: 1.5, width: 0.9, height: 2.1 });
    for (let x = 0; x < W; x += 6) await run('curtain', 'architecture.addCurtainWall', { storeyId, x1: x + 0.5, y1: -1, x2: x + 5.5, y2: -1, height: 3 });
    for (let x = 0; x < W; x += 3) for (const [y0, y1] of [[0, 7], [9, D]]) await run('rooms', 'architecture.addRoom', { storeyId, points: [[x, y0], [x + 3, y0], [x + 3, y1], [x, y1]], name: 'Office' });
    for (let x = 0; x < W; x += 3) for (const y of [2, 4, 11, 13]) for (const dx of [0.8, 2.0]) await run('furniture', 'furniture.place', { storeyId, kind: 'desk', x: x + dx, y });
    await run('sections', 'view.create', { kind: 'section', name: 'X01', start: [10.5, -2], end: [10.5, D + 2] });
    await run('sections', 'view.create', { kind: 'section', name: 'X02', start: [-2, 3.5], end: [W + 2, 3.5] });
    return { ...made, failed: [...new Set(made.failed)].slice(0, 5), nodes: useSession.getState().nodes.size };
  });
  console.log(`▸ office built: ${JSON.stringify(built)}`);
  await page.waitForTimeout(2000);
}

// The view tabs the report had: the plan, 3D, sections and elevations (those the project has; a new project gets its own elevations).
const tabs = await ev(async () => {
  const { useSession } = await import('/src/engine/session.ts');
  const nodes = [...useSession.getState().nodes.values()];
  const views = nodes.filter((n) => n.type === 'LapinView' || n.type === 'LapinDrawingView' || /View$/.test(n.type ?? '')).map((n) => ({ id: n.id, type: n.type, name: n.name, kind: n.props?.kind ?? n.props?.Kind }));
  const storeys = nodes.filter((n) => n.type === 'IfcBuildingStorey').map((n) => ({ id: n.id, name: n.name }));
  return { views, storeys, count: nodes.length };
});
console.log(`▸ ${tabs.count} nodes, ${tabs.storeys.length} storeys, views: ${tabs.views.map((v) => `${v.name}(${v.type}/${v.kind ?? ''})`).join(', ')}`);
const storeyId = tabs.storeys[0]?.id;
const drawings = [...tabs.views.filter((v) => /section/i.test(`${v.kind} ${v.name}`)), ...tabs.views.filter((v) => /elevation/i.test(`${v.kind} ${v.name}`))].slice(0, 4);
const tabList = [{ view: 'plan', storeyId }, { view: '3d' }, ...drawings.map((d) => ({ view: 'drawing', drawingViewId: d.id }))];
const openTabAt = (t) => ev(async (t) => {
  const s = await import('/src/app/store.ts');
  s.openTab(s.useUi.getState().pane, { ...s.emptyPane(t.view), ...t, storeyId: t.storeyId ?? null });
  // rawSet does not add tabs: the visible tab list as the user had it.
  const st = s.useUi.getState();
  if (!st.viewTabs.some((x) => s.tabKey(x) === s.tabKey({ ...s.emptyPane(t.view), ...t }))) s.useUi.setState({ viewTabs: [...st.viewTabs, { ...s.emptyPane(t.view), ...t, storeyId: t.storeyId ?? null }] });
}, t);
for (const t of tabList) { await openTabAt(t); await page.waitForTimeout(1500); }
const home = stay === '3d' ? tabList[1] : stay === 'section' ? tabList[2] : tabList[0];
await openTabAt(home);
await page.waitForTimeout(1000);

/**
 * One command, timed from its call to its reply: the engine's work, the diff's frame decoded and folded into the session (the
 * diff comes before the reply) and what React renders at once. The rest of the page's work after it (the debounced drawings,
 * effects, the frames) is counted per round by the main thread's busy time (Performance.getMetrics' TaskDuration).
 */
const timed = (command, a) => ev(async ([c, a]) => {
  const { execute, useSession } = await import('/src/engine/session.ts');
  const t0 = performance.now();
  const r = await execute(c, a);
  return { ms: performance.now() - t0, r, err: useSession.getState().error };
}, [command, a]);
const timedStep = (which) => ev(async (which) => {
  const s = await import('/src/engine/session.ts');
  const t0 = performance.now();
  await (which === 'undo' ? s.undo() : s.redo());
  return { ms: performance.now() - t0 };
}, which);
// Every engine call timed by its method (and a query by its name): what the views ask after each edit.
await ev(async () => {
  const { engine } = await import('/src/engine/session.ts');
  const call = engine.call.bind(engine);
  window.__calls = {};
  engine.call = async (m, p, o) => {
    const k = m === 'doc.query' ? `q:${p?.name}` : m === 'doc.execute' ? `x:${p?.command}` : m;
    const t0 = performance.now();
    try { return await call(m, p, o); } finally { const e = (window.__calls[k] ??= { n: 0, ms: 0 }); e.n++; e.ms += performance.now() - t0; }
  };
});
const takeCalls = () => ev(() => { const c = window.__calls; window.__calls = {}; return c; });
const busy = async () => Object.fromEntries((await cdp.send('Performance.getMetrics')).metrics.filter((x) => /Duration$/.test(x.name)).map((x) => [x.name, x.value * 1000]));
const newIds = (r) => (r && typeof r === 'object' ? (r.ids ?? (r.id ? [r.id] : [])) : []);

let prevCensus = null;
async function sample(round, times) {
  await ev(() => window.gc?.());
  const m = Object.fromEntries((await cdp.send('Performance.getMetrics')).metrics.map((x) => [x.name, x.value]));
  const page_ = await ev(async () => {
    const { useSession } = await import('/src/engine/session.ts');
    const { useUi } = await import('/src/app/store.ts');
    const s = useSession.getState();
    // The page's elements by tag and first class: what grows shows in the census.
    const census = {};
    for (const el of document.querySelectorAll('*')) { const k = `${el.tagName.toLowerCase()}.${(typeof el.className === 'string' ? el.className : el.className?.baseVal ?? '').split(' ')[0]}`; census[k] = (census[k] ?? 0) + 1; }
    window.__census = census;
    return { nodes: s.nodes.size, render: s.render.size, meshes: s.meshes.size, gl: { ...window.__glLive }, tabs: useUi.getState().viewTabs.length, census };
  });
  const avg = (k) => { const xs = times.filter((t) => t.k === k).map((t) => t.ms); return xs.length ? Math.round(xs.reduce((a, b) => a + b, 0) / xs.length) : null; };
  const row = {
    round, heapMB: Math.round(m.JSHeapUsedSize / 2 ** 20), dom: m.Nodes, listeners: m.JSEventListeners, docs: m.Documents, frames: m.Frames,
    ...page_.gl, sessionNodes: page_.nodes, render: page_.render, meshes: page_.meshes, engineMB: engineRss(),
    addMs: avg('add'), moveMs: avg('move'), paramMs: avg('param'), undoMs: avg('undo'), redoMs: avg('redo'), delMs: avg('del'), tabMs: avg('tab'), mainMsPerRound: avg('main'), scriptMsPerRound: avg('script'), layoutMsPerRound: avg('layout'),
  };
  console.log(JSON.stringify(row));
  const calls = await takeCalls();
  const n = Math.max(1, times.filter((t) => t.k === 'add').length);
  row.calls = Object.fromEntries(Object.entries(calls).map(([k, v]) => [k, { perRound: +(v.n / n).toFixed(1), avgMs: Math.round(v.ms / v.n) }]));
  const ec = engineCalls; engineCalls = {};
  row.engineMsPerRound = Math.round(Object.values(ec).reduce((a, v) => a + v.ms, 0) / n);
  if (round) console.log(`  engine per round ${row.engineMsPerRound} ms: ${Object.entries(ec).sort((a, b) => b[1].ms - a[1].ms).slice(0, 14).map(([k, v]) => `${k} ×${(v.n / n).toFixed(1)} ${(v.ms / v.n).toFixed(0)}ms`).join(', ')}`);
  if (round) console.log(`  calls per round: ${Object.entries(row.calls).sort((a, b) => b[1].perRound * b[1].avgMs - a[1].perRound * a[1].avgMs).slice(0, 12).map(([k, v]) => `${k} ×${v.perRound} ${v.avgMs}ms`).join(', ')}`);
  if (prevCensus) {
    const grew = Object.entries(page_.census).map(([k, v]) => [k, v - (prevCensus[k] ?? 0)]).filter(([, d]) => Math.abs(d) >= 20).sort((a, b) => b[1] - a[1]).slice(0, 10);
    if (grew.length) console.log(`  DOM change since the last sample: ${grew.map(([k, d]) => `${k} ${d > 0 ? '+' : ''}${d}`).join(', ')}`);
  }
  prevCensus = page_.census;
  return row;
}

const planPoint = async (x, y) => {
  const p = await ev(async ([x, y]) => {
    const svg = document.querySelector('[data-testid=plan]');
    const storey = (await import('/src/engine/session.ts')).activeStorey();
    const view = (await import('/src/viewport/zoom.ts')).recall(`plan:${storey?.id}`);
    if (!svg || !view) return null;
    const r = svg.getBoundingClientRect();
    return [r.left + (x - view.cx) * view.scale + r.width / 2, r.top + r.height / 2 - (y - view.cy) * view.scale];
  }, [x, y]);
  if (!p) throw new Error('no plan on the screen');
  return p;
};
const walls = () => ev(async () => [...(await import('/src/engine/session.ts')).useSession.getState().nodes.values()].filter((n) => n.type === 'IfcWall').length);
const until = async (ok, ms = 10000) => { const end = Date.now() + ms; while (!(await ok())) { if (Date.now() > end) return false; await page.waitForTimeout(20); } return true; };
/** One round made with the mouse and keys: its steps timed until the model shows them. */
async function mouseRound(i) {
  const x = 2 + (i % 8) * 4, y = -4;
  const n0 = await walls();
  const t0 = Date.now();
  await ev(async () => { const m = await import('/src/platform/modules.ts'); const tool = m.findTool('architecture.wall'); if (tool) m.activate(tool); });
  await page.waitForTimeout(150);
  for (const [px, py] of [await planPoint(x, y), await planPoint(x + 2, y)]) { await page.mouse.move(px, py, { steps: 4 }); await page.mouse.click(px, py); await page.waitForTimeout(120); }
  await page.keyboard.press('Escape'); await page.keyboard.press('Escape');
  const drawn = await until(async () => (await walls()) === n0 + 1);
  times.push({ k: 'add', ms: Date.now() - t0 });
  if (!drawn) { console.error(`round ${i}: no wall drawn`); return; }
  // Select it, drag it 0.5 m north.
  const [ax, ay] = await planPoint(x + 1, y);
  const [bx, by] = await planPoint(x + 1, y + 0.5);
  let t1 = Date.now();
  await page.mouse.click(ax, ay); await page.waitForTimeout(150);
  const v0 = await ev(async () => (await import('/src/engine/session.ts')).useSession.getState().version);
  await page.mouse.move(ax, ay); await page.mouse.down(); await page.mouse.move(bx, by, { steps: 10 }); await page.mouse.up();
  await until(async () => (await ev(async () => (await import('/src/engine/session.ts')).useSession.getState().version)) > v0, 5000);
  times.push({ k: 'move', ms: Date.now() - t1 });
  // Undo, redo with the keys.
  for (const [k, name] of [['Control+z', 'undo'], ['Control+y', 'redo']]) {
    const v = await ev(async () => (await import('/src/engine/session.ts')).useSession.getState().version);
    t1 = Date.now(); await page.keyboard.press(k);
    await until(async () => (await ev(async () => (await import('/src/engine/session.ts')).useSession.getState().version)) > v, 5000);
    times.push({ k: name, ms: Date.now() - t1 });
  }
  // Selected still: Delete.
  const ids = await ev(async () => (await import('/src/app/store.ts')).useUi.getState().selected);
  t1 = Date.now();
  if (!ids.length) await page.mouse.click(bx, by);
  await page.keyboard.press('Delete');
  const gone = await until(async () => (await walls()) === n0, 5000);
  if (!gone) { await ev(async () => { const s = await import('/src/engine/session.ts'); const w = [...s.useSession.getState().nodes.values()].filter((n) => n.type === 'IfcWall').pop(); if (w) await s.execute('element.delete', { ids: [w.id] }); }); }
  times.push({ k: 'del', ms: Date.now() - t1 });
  await page.mouse.move(10, 10);
}

const rows = [];
let times = [];
rows.push(await sample(0, []));
for (let i = 1; i <= rounds; i++) {
  if (heapAt.length === 2 && i === heapAt[0]) { await cdp.send('HeapProfiler.enable'); await cdp.send('HeapProfiler.startSampling', { samplingInterval: 16384 }); }
  const b0 = await busy();
  if (profiled.has(i)) { await cdp.send('Profiler.enable'); await cdp.send('Profiler.setSamplingInterval', { interval: 200 }); await cdp.send('Profiler.start'); }
  if (mouse) { await mouseRound(i); } else {
  const x = (i % 20) * 0.7, y = -6 - Math.floor(i / 20) * 0.9;
  const add = await timed('architecture.addWall', { storeyId, x1: x, y1: y, x2: x + 0.6, y2: y, height: 2.8 });
  times.push({ k: 'add', ms: add.ms });
  const ids = newIds(add.r);
  if (!ids.length) { console.error(`round ${i}: addWall gave ${JSON.stringify(add.r)} ${add.err ?? ''}`); break; }
  times.push({ k: 'move', ms: (await timed('element.transform', { ids, op: 'move', by: [0.05, 0.05] })).ms });
  const param = await timed('element.setParam', { ids, pset: 'Lapin_Perf', name: 'Round', kind: 'text', value: String(i) });
  if (i === 1 && param.err) console.error(`setParam: ${param.err}`);
  times.push({ k: 'param', ms: param.ms });
  times.push({ k: 'undo', ms: (await timedStep('undo')).ms });
  times.push({ k: 'redo', ms: (await timedStep('redo')).ms });
  times.push({ k: 'del', ms: (await timed('element.delete', { ids })).ms });
  }
  if (hover) {
    const all = await ev(async () => [...(await import('/src/engine/session.ts')).useSession.getState().nodes.values()].filter((n) => /^Ifc(Wall|Door|CurtainWall|Furnishing|Space|BuildingElementProxy)/.test(n.type)).map((n) => n.id));
    const pick = all[(i * 7) % all.length];
    await ev(async (id) => (await import('/src/app/store.ts')).useUi.setState({ selection: id, selected: [id] }), pick);
    const box = await page.locator('[data-testid=pane-0]').boundingBox();
    if (box) for (let k = 0; k < 12; k++) await page.mouse.move(box.x + box.width * (0.2 + 0.05 * k), box.y + box.height * (0.3 + 0.03 * ((k * 5 + i) % 13)), { steps: 2 });
    await ev(async () => (await import('/src/app/store.ts')).useUi.setState({ selection: null, selected: [] }));
  }
  if (!stay && i % 5 === 0) {
    const t = tabList[(i / 5) % tabList.length];
    const t0 = Date.now(); await openTabAt(t); await page.waitForTimeout(300); times.push({ k: 'tab', ms: Date.now() - t0 - 300 });
  }
  await page.waitForTimeout(400);
  const b1 = await busy();
  times.push({ k: 'main', ms: b1.TaskDuration - b0.TaskDuration }, { k: 'script', ms: b1.ScriptDuration - b0.ScriptDuration }, { k: 'layout', ms: b1.LayoutDuration + b1.RecalcStyleDuration - b0.LayoutDuration - b0.RecalcStyleDuration });
  if (profiled.has(i)) {
    const { profile } = await cdp.send('Profiler.stop');
    const self = new Map();
    const dt = profile.timeDeltas; const byId = new Map(profile.nodes.map((n) => [n.id, n]));
    const total = new Map();
    for (let k = 0; k < profile.samples.length; k++) {
      const n = byId.get(profile.samples[k]); const f = n.callFrame;
      const key = `${f.functionName || '(anon)'} ${f.url.replace(/^.*\/src\//, '').replace(/\?.*$/, '')}:${f.lineNumber + 1}`;
      self.set(key, (self.get(key) ?? 0) + (dt[k] ?? 0) / 1000);
    }
    const top = [...self].sort((a, b) => b[1] - a[1]).slice(0, 25);
    console.log(`profile of round ${i} (ms self):\n${top.map(([k, v]) => `  ${v.toFixed(0).padStart(6)}  ${k}`).join('\n')}`);
    // Inclusive time per function: the parents of the samples walked up.
    const parent = new Map(); for (const n of profile.nodes) for (const c of n.children ?? []) parent.set(c, n.id);
    for (let k = 0; k < profile.samples.length; k++) {
      const seen = new Set();
      for (let id = profile.samples[k]; id != null; id = parent.get(id)) {
        const f = byId.get(id).callFrame; const key = `${f.functionName || '(anon)'} ${f.url.replace(/^.*\/src\//, '').replace(/\?.*$/, '')}:${f.lineNumber + 1}`;
        if (seen.has(key)) continue; seen.add(key);
        total.set(key, (total.get(key) ?? 0) + (dt[k] ?? 0) / 1000);
      }
    }
    const inc = [...total].filter(([k]) => /src\/|\.tsx?:/.test(k) || !/^\(/.test(k)).sort((a, b) => b[1] - a[1]).slice(0, 40);
    console.log(`profile of round ${i} (ms inclusive):\n${inc.map(([k, v]) => `  ${v.toFixed(0).padStart(6)}  ${k}`).join('\n')}`);
  }
  if (heapAt.length === 2 && i === heapAt[1]) {
    await cdp.send('HeapProfiler.collectGarbage');
    const { profile } = await cdp.send('HeapProfiler.getSamplingProfile');
    await cdp.send('HeapProfiler.stopSampling');
    const name = (f) => `${f.functionName || '(anon)'} ${f.url.replace(/^.*\/src\//, '').replace(/^.*\/deps\//, 'deps/').replace(/\?.*$/, '')}:${f.lineNumber + 1}`;
    const self = new Map(), incl = new Map();
    const walk = (n, path) => {
      const k = name(n.callFrame);
      const size = n.selfSize;
      self.set(k, (self.get(k) ?? 0) + size);
      const here = [...path, k];
      for (const p of new Set(here)) incl.set(p, (incl.get(p) ?? 0) + size);
      for (const c of n.children) walk(c, here);
    };
    walk(profile.head, []);
    const mb = (v) => (v / 2 ** 20).toFixed(1);
    console.log(`heap kept from round ${heapAt[0]} to ${heapAt[1]}, by where it was made (MB self):\n${[...self].sort((a, b) => b[1] - a[1]).slice(0, 25).map(([k, v]) => `  ${mb(v).padStart(7)}  ${k}`).join('\n')}`);
    console.log(`(MB inclusive, the app's own):\n${[...incl].filter(([k]) => !/^\(|deps\//.test(k)).sort((a, b) => b[1] - a[1]).slice(0, 40).map(([k, v]) => `  ${mb(v).padStart(7)}  ${k}`).join('\n')}`);
  }
  if (process.env.PERF_EACH) { const r = times.slice(times.findLastIndex((t) => t.k === 'add')); console.log(`round ${i}: ${r.map((t) => `${t.k} ${Math.round(t.ms)}`).join(', ')}`); }
  if (i % every === 0) { rows.push(await sample(i, times)); times = []; }
}
// --snapshot file.heapsnapshot: the page's heap at the end, for DevTools (Memory → Load) or a script to read who holds what.
if (arg('--snapshot', null)) {
  const { createWriteStream } = await import('node:fs');
  const out = createWriteStream(resolve(arg('--snapshot', null)));
  cdp.on('HeapProfiler.addHeapSnapshotChunk', (e) => out.write(e.chunk));
  await cdp.send('HeapProfiler.enable');
  await cdp.send('HeapProfiler.collectGarbage');
  await cdp.send('HeapProfiler.takeHeapSnapshot', { reportProgress: false });
  await new Promise((r) => out.end(r));
  console.log(`▸ heap snapshot: ${arg('--snapshot', null)}`);
}
if (errors.length) console.log(`page errors: ${[...new Set(errors)].slice(0, 5).join(' | ')}`);
if (outFile) writeFileSync(outFile, JSON.stringify({ project, rounds, tabs: tabList, rows }, null, 2));
await browser.close();
stop();
process.exit(0);
