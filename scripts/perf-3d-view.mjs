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
//     --displays a,b the displays measured after it in the same page (each: its draws, frame time; `displays` in --out)
//     --stress       the generated tower with curved furniture, glass in three tints, separation lines and gates (stress-tower.mjs)
//     --profile f    a CPU profile of the turning frames (the main thread's work, by function), printed
//     --profile-out f.cpuprofile   that profile written whole (Chrome's format: DevTools opens it; scripts/perf-profile.mjs sums it)
//     --out f.json   the samples written
//     --drag         the camera moved on every frame (a drag), not every other one; fps is then 1000 / the frame's time
//     --size WxH     the page's size (default 1600x900); --dpr 2 a Retina screen's density (default 1)
//     --shot f.png   a picture of the view after the run (--back k: the camera k times as far first), and the sun's cascades
//     --pan s        panned with the mouse (right button) for s seconds, sampled every 10 s; --pan-heap s0: allocations from s0, 20 s;
//                    --cpu k: the page's processor k times slower meanwhile; PERF_RENDERS=1: the components drawn again, counted
//   PERF_WIRE=1: what the engine sent, by the method it answered or the event it sent, and the first 60 messages in order
//                    (decision 5325: the model sent twice, as the open's diff and as a snapshot asked after it, showed here)
//     --zoom         the camera moved in and out on every turn instead of round (the sun's shadows fitted again each frame)
//   LAPIN_SHADOWS=auto|single|cascades|sharp: the sun's shadows in the medium and realistic displays (localStorage
//   lapin.render3d.live, decision 1450); unset: the setting (Automatic). A shader that does not compile is reported.
//   PERF_EVAL='js': evaluated in the page before the picture (--shot); PERF_CONSOLE=1: the page's warnings and errors printed.
//   LAPIN_MERGE=0 in the page (localStorage lapin.merge3d = '0') draws every element on its own, as before decision 1206.
//   LAPIN_INSTANCE=0 (localStorage lapin.instance3d = '0'): copies of a shared mesh merged per chunk, not drawn as instances
//   (decision 2408). The draws count a multi-draw (an instance batch) as one, its ranges apart (`multi`).
//   LAPIN_DYNRES=0|1: the resolution while moving off or on (localStorage lapin.dynRes, decision 1229); unset: the setting
//   (Automatic). The turning frames' scale is printed (the canvas's width over the full one: median and lowest).
//   LAPIN_MOVINGFX=0|1: the effects while moving (decision 2347) off or on; unset: the setting (Automatic). The step the turning
//   frames ended at is printed (fx: 0 all effects, 1 no shade in corners, 2 no glow and far small elements left out).
//
// The engine is built first (pnpm build:engine). CHROME: the browser to drive (default: the installed Google Chrome).
import { spawn, execFileSync } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:net';
import { tmpdir } from 'node:os';
import { basename, dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright-core';
import { engineEnv, newWindowToken, windowUrl } from './engine-env.mjs';
import { resolveProduct } from './product.mjs';
import { buildTower } from './stress-tower.mjs';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const args = process.argv.slice(2);
const arg = (n, d) => (args.includes(n) ? args[args.indexOf(n) + 1] : d);
const project = arg('--project', null);
const storeys = Number(arg('--storeys', 28));
// --stress: the tower with curved furniture, glass in three tints, separation lines and gates (stress-tower.mjs, decision 2348).
const stress = args.includes('--stress');
// --displays a,b,c: after the first display, each of these in turn in the same page (the scale guard's one session).
const moreDisplays = (arg('--displays', '') || '').split(',').filter(Boolean);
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
const instance = process.env.LAPIN_INSTANCE !== '0';
const mergeWorker = process.env.LAPIN_MERGE_WORKER === '1';
// LAPIN_MERGE_TRANSPARENT=0|1: see-through parts one by one, or merged per chunk regardless of order (localStorage
// lapin.merge3dTransparent); unset: the default (merged in drawing order where that is exact, decision 1210).
const mergeTransparent = process.env.LAPIN_MERGE_TRANSPARENT ?? null;
const outFile = arg('--out', null);
const dynRes = process.env.LAPIN_DYNRES ?? null;
// LAPIN_MOVINGFX=0|1: the effects while moving off or on (localStorage lapin.movingFx, decision 2347); unset: the setting (Automatic).
const movingFx = process.env.LAPIN_MOVINGFX ?? null;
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
const windowToken = newWindowToken();
const config = process.env.LAPIN_ENGINE_CONFIG ?? 'Debug';
// PERF_ENGINE_ROOT: another checkout's engine (its build) under this one's interface: which side a change is on.
const engineRoot = process.env.PERF_ENGINE_ROOT ?? root;
const engine = spawn('dotnet', [join(engineRoot, `engine/src/Host/Lapin.Host/bin/${config}/net10.0/Lapin.Host.dll`), '--product', manifest, '--modules-dir', join(engineRoot, 'engine/artifacts/modules'),
  '--user-dir', join(temp, 'user'), '--port', String(enginePort), '--parent-pid', String(process.pid)], { env: { ...engineEnv(), LAPIN_WINDOW_TOKEN: windowToken } });
children.push(engine);
engine.stderr.on('data', (d) => { if (process.env.PERF_ENGINE_LOG) process.stderr.write(d); });
const ui = spawn('pnpm', ['--filter', 'ui', 'exec', 'vite', '--port', String(uiPort), '--strictPort'], {
  cwd: root, detached: true,
  env: { ...process.env, VITE_ENGINE_URL: windowUrl(enginePort, windowToken), LAPIN_PRODUCT_FILE: manifest, LAPIN_VITE_CACHE_DIR: join(root, 'ui', 'node_modules', '.vite-perf3d') },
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
page.on('pageerror', (e) => { errors.push(e.message); if (process.env.PERF_CONSOLE) console.log('page error: ' + e.message.slice(0, 400)); });
page.on('dialog', (d) => void d.accept());
if (process.env.PERF_CONSOLE) page.on('response', (r) => { if (r.status() >= 400) console.log(`console response ${r.status()}: ${r.url().slice(0, 200)}`); });
page.on('console', (m) => { if (m.text().startsWith('▸')) console.log(m.text()); if (process.env.PERF_CONSOLE && (m.type() === 'warning' || m.type() === 'error')) console.log('console ' + m.type() + ': ' + m.text().slice(0, 300)); if (/Shader Error|Program Info Log|VALIDATE_STATUS/.test(m.text())) errors.push(m.text().slice(0, 400)); });
if (process.env.PERF_UPLOADS) await page.addInitScript(() => { window.__traceUploads = true; });
// PERF_WIRE=1: the bytes the engine sends, by the method answered or the event sent (window.__wireBy), printed at the end.
if (process.env.PERF_WIRE) await page.addInitScript(() => { window.__traceWire = true; });
// PERF_RENDERS=1: the components React drew again while panning (--pan), counted by name (a stand-in for React's devtools hook).
if (process.env.PERF_RENDERS) await page.addInitScript(() => {
  const counts = (window.__renders = new Map());
  // Fibers are not extensible in React's development build: what each was last seen with, kept aside.
  const marks = new WeakMap();
  window.__rendersOn = false;
  const nameOf = (t) => (typeof t === 'function' ? t.displayName || t.name : t && typeof t === 'object' ? (t.displayName || t.render?.displayName || t.render?.name || t.type?.name) : null);
  // Each component drawn again, and apart (`^name`) those that began a redraw (their parent component was not drawn again).
  const walk = (f, under) => {
    for (let x = f; x; x = x.sibling) {
      const n = nameOf(x.type);
      // Drawn in this commit: its props or its hooks are not those seen at the last commit (on the fiber or its other copy).
      const seen = marks.get(x) ?? (x.alternate && marks.get(x.alternate));
      const again = !!(n && seen && (seen[0] !== x.memoizedProps || seen[1] !== x.memoizedState));
      if (n) { const m = [x.memoizedProps, x.memoizedState]; marks.set(x, m); if (x.alternate) marks.set(x.alternate, m); }
      if (again) { counts.set(n, (counts.get(n) ?? 0) + 1); if (!under) counts.set('^' + n, (counts.get('^' + n) ?? 0) + 1); }
      if (x.child) walk(x.child, n ? again : under);
    }
  };
  window.__REACT_DEVTOOLS_GLOBAL_HOOK__ = { supportsFiber: true, renderers: new Map(), inject() { return 1; }, onCommitFiberRoot(_id, root) { if (window.__rendersOn) walk(root.current, false); }, onCommitFiberUnmount() {}, onPostCommitFiberRoot() {}, checkDCE() {} };
});
await page.addInitScript(([merge, lod, mergeWorker, display, mergeTransparent, dynRes, shadows, movingFx, instance]) => {
  try { localStorage.setItem('lapin.instance3d', instance ? '1' : '0'); } catch { /* kept */ }
  try { if (dynRes !== null) localStorage.setItem('lapin.dynRes', dynRes); } catch { /* kept */ }
  try { if (movingFx !== null) localStorage.setItem('lapin.movingFx', movingFx); } catch { /* kept */ }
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
      // Their triangles and lines too, times the instances (drawElementsInstanced: mode, count, type, offset, n; drawArraysInstanced: mode, first, count, n).
      if (f) proto[name] = function (...x) { stats.draws++; stats.instanced++; const e = (name === 'drawArraysInstanced' ? x[2] : x[1]) * (name === 'drawArraysInstanced' ? x[3] : x[4]); if (x[0] === 4) stats.triangles += e / 3; else if (x[0] === 1) stats.lines += e / 2; return f.apply(this, x); };
    }
  };
  wrap(window.WebGL2RenderingContext?.prototype);
  wrap(window.WebGLRenderingContext?.prototype);
  // A multi-draw (three's BatchedMesh, the merged instances until decision 3590) is one call that draws many ranges: counted as
  // one draw, its triangles and lines summed, and the ranges it drew counted apart (`multi`), and the calls (`multiCalls`): ANGLE
  // runs each range as a draw of its own (Metal, Direct3D 11), so the draws the graphics chip makes are `real`.
  stats.multi = 0;
  stats.multiCalls = 0;
  const getExt = window.WebGL2RenderingContext?.prototype.getExtension;
  if (getExt) window.WebGL2RenderingContext.prototype.getExtension = function (name) {
    const ext = getExt.call(this, name);
    if (name === 'WEBGL_multi_draw' && ext && !ext.__counted) {
      ext.__counted = true;
      const count = (mode, counts, offset, n) => { stats.draws++; stats.multiCalls++; let e = 0; for (let i = 0; i < n; i++) e += counts[offset + i]; stats.multi += n; if (mode === 4) stats.triangles += e / 3; else if (mode === 1) stats.lines += e / 2; };
      const de = ext.multiDrawElementsWEBGL, da = ext.multiDrawArraysWEBGL;
      ext.multiDrawElementsWEBGL = function (mode, counts, co, type, offsets, oo, n) { count(mode, counts, co, n); return de.call(this, mode, counts, co, type, offsets, oo, n); };
      ext.multiDrawArraysWEBGL = function (mode, firsts, fo, counts, co, n) { count(mode, counts, co, n); return da.call(this, mode, firsts, fo, counts, co, n); };
    }
    return ext;
  };
  // The bytes the engine sends the page (every WebSocket message), for what a project's opening costs on the wire.
  window.__wsBytes = 0;
  const WS = window.WebSocket;
  window.WebSocket = class extends WS {
    constructor(...a) {
      super(...a);
      const methods = new Map();
      const by = (window.__wireBy ??= new Map());
      this.addEventListener('message', (e) => {
        const d = e.data;
        const n = typeof d === 'string' ? d.length : d.byteLength ?? d.size ?? 0;
        window.__wsBytes += n;
        if (!window.__traceWire) return;
        let head = null;
        try {
          if (typeof d === 'string') head = JSON.parse(d);
          else { const len = new DataView(d).getUint32(4, true); head = JSON.parse(new TextDecoder().decode(new Uint8Array(d, 8, len))); }
        } catch { /* not a frame */ }
        const k = head?.event ? `event ${head.event}` : head && typeof head.id === 'number' ? (methods.get(head.id) ?? 'answer ?') : '?';
        const o = by.get(k) ?? { n: 0, bytes: 0 };
        o.n++; o.bytes += n; by.set(k, o);
        (window.__wireLog ??= []).push(`${Math.round(performance.now())} ← ${k} ${n}`);
      });
      if (window.__traceWire) { const send = this.send.bind(this); this.send = (t) => { try { const m = JSON.parse(String(t)); if (typeof m.id === 'number') methods.set(m.id, m.method); (window.__wireLog ??= []).push(`${Math.round(performance.now())} → ${m.method}`); } catch { /* binary */ } return send(t); }; }
    }
  };
  // PERF_UPLOADS=1: who uploads buffers while turning (each bufferData's callers, counted; window.__uploads).
  if (window.__traceUploads) {
    const up = (window.__uploads = new Map());
    const p = window.WebGL2RenderingContext?.prototype;
    const f = p.bufferData;
    p.bufferData = function (...x) { if (window.__uploadsOn) { const k = (new Error().stack ?? '').split('\n').slice(2, 12).map((l) => l.trim().replace(/^at /, '').replace(/\(?https?:[^)]*\/(src|deps)\//, '$1/').replace(/\?[^:]*:/, ':')).join(' < '); up.set(k, (up.get(k) ?? 0) + 1); } return f.apply(this, x); };
  }
  const raf = window.requestAnimationFrame.bind(window);
  window.requestAnimationFrame = (cb) => raf((t) => { const t0 = performance.now(); try { cb(t); } finally { stats.frameMs += performance.now() - t0; } });
}, [merge, lod, mergeWorker, display, mergeTransparent, dynRes, shadows, movingFx, instance]);
await page.goto(`http://localhost:${uiPort}/`);
try {
  await page.waitForFunction(() => { const b = [...document.querySelectorAll('button')].find((x) => /new project/i.test(x.textContent ?? '')); return b && !b.disabled; }, null, { timeout: 300_000 });
} catch (e) {
  // What the page shows instead (a start screen that never came: an error, a module that did not load).
  console.log(`▸ the start screen did not come: ${JSON.stringify((await page.evaluate(() => document.body?.innerText ?? '')).slice(0, 600))}`);
  // Which of the app's modules does not load (an import that throws shows here).
  for (const m of ['/src/boot.tsx', '/src/platform/extensions/host.ts']) console.log(`▸ import ${m}: ${await page.evaluate(async (m) => { try { await import(m); return 'ok'; } catch (e) { return String(e); } }, m)}`);
  throw e;
}
const ev = (fn, a) => page.evaluate(fn, a);

let openMs = null;
if (project) {
  const bytes = readFileSync(resolve(project)).toString('base64');
  const t0 = Date.now();
  const ok = await ev(async ([name, b64]) => {
    const bin = Uint8Array.from(atob(b64), (c) => c.charCodeAt(0));
    return (await import('/src/engine/files.ts')).openProjectBytes(name, bin);
  }, [basename(project), bytes]);
  if (!ok) throw new Error('the project did not open');
  openMs = Date.now() - t0;
  console.log(`▸ opened ${basename(project)} in ${openMs} ms, ${(await ev(() => window.__wsBytes) / 2 ** 20).toFixed(1)} MB received from the engine`);
} else {
  await page.getByRole('button', { name: /new project/i }).first().click();
}
await page.waitForSelector('[data-testid=pane-0]', { timeout: 60_000 });
await page.waitForTimeout(2000);
// The view's looks asked once the engine has opened the project (on a loaded machine the page's own ask may time out while it opens).
if (project) await ev(async () => { const { query } = await import('/src/engine/session.ts'); const { setLooks } = await import('/src/platform/looks.ts'); const l = await query('view.looks3d', { id: '3d' }); if (l) setLooks('visibility', l); });

// Without a project: a residential tower, one storey of flats built and copied to the storeys above (3.00 m each).
if (!project) {
  const t0 = Date.now();
  const built = await buildTower(ev, { storeys, stress });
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
const settle = async () => {
  let last = '', since = Date.now();
  const end = Date.now() + 120_000;
  while (Date.now() < end) {
    const now = await ev(() => `${document.querySelector('[data-merged]')?.getAttribute('data-merged') ?? ''}|${document.querySelector('[data-merged-why]')?.getAttribute('data-merged-why') ?? ''}`);
    if (now !== last) { last = now; since = Date.now(); } else if (Date.now() - since > 2000 && (!merge || /^[1-9]/.test(now))) break;
    await page.waitForTimeout(250);
  }
};
await settle();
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
// Why the elements drawn alone are (MergedLayer.stats.why, decision 2344), and their share of those with something to draw.
// The elements drawn from the instances (decision 2408): the readout's seventh field, and the instance batches.
// By class too (decision 2433: the doors and windows drawn as copies, beside the furniture), and the copies merged per chunk
// because fewer than INSTANCE_FROM elements share their mesh.
const readUnmerged = () => ev(async () => {
  const h = document.querySelector('[data-merged-why]');
  const m = window.__lapinScene?.userData?.merged;
  if (!h) return null;
  const { useSession } = await import('/src/engine/session.ts');
  const nodes = useSession.getState().nodes;
  const instancedBy = {};
  for (const r of m?.records.values() ?? []) if (r.inst.length) { const t = nodes.get(r.id)?.type ?? '?'; instancedBy[t] = (instancedBy[t] ?? 0) + 1; }
  return { why: Object.fromEntries((h.getAttribute('data-merged-why') || '').split(',').filter(Boolean).map((x) => { const [k, n] = x.split(':'); return [k, Number(n)]; })), aloneShare: Number(h.getAttribute('data-merged-alone') ?? 0), instanced: m?.stats.instanced ?? 0, instBatches: m?.stats.instBatches ?? 0, copies: m?.stats.copies ?? 0, copiesFew: m?.stats.copiesFew ?? 0, instancedBy };
});
const unmerged = await readUnmerged();
if (unmerged) console.log(`▸ unmerged: ${(unmerged.aloneShare * 100).toFixed(2)} % of the drawn elements alone; why: ${JSON.stringify(unmerged.why)}; instanced: ${unmerged.instanced} elements in ${unmerged.instBatches} batches ${JSON.stringify(unmerged.instancedBy)}; copies ${unmerged.copies}, ${unmerged.copiesFew} too few to instance`);
// PERF_PROBE='js': evaluated in the page once the view has settled (before turning), its answer printed.
if (process.env.PERF_PROBE) console.log('▸ probe', JSON.stringify(await ev(process.env.PERF_PROBE)).slice(0, 4000));
console.log(`▸ ${gl.renderer}, canvas ${gl.size?.join(' × ')}, merge ${merge ? 'on' : 'off'}, lod ${lod ? 'on' : 'off'}, display ${display}, style ${style}, merged/alone/draws/linesHidden/facesHidden/worker/instanced ${gl.merged}, instancing ${instance ? 'on' : 'off'}`);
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
    s.draws = 0; s.instanced = 0; s.multi = 0; s.multiCalls = 0; s.triangles = 0; s.lines = 0; s.frameMs = 0;
    const c = useCamera.getState();
    if (zoom) api?.orbitTo({ distance: c.distance * (i % 2 ? 1 / 0.97 : 0.97) }, false);
    else api?.orbitTo({ azimuth: c.azimuth + 0.03 }, false);
    const t0 = performance.now();
    await next();
    if (!drag) await next();
    const cv = document.querySelector('[data-testid=pane-0] canvas');
    const fxNow = Number(document.querySelector('[data-moving-fx]')?.getAttribute('data-moving-fx')?.split('/')[0] ?? 0);
    out.push({ draws: s.draws, real: s.draws - s.multiCalls + s.multi, instanced: s.instanced, multi: s.multi, triangles: Math.round(s.triangles), lines: Math.round(s.lines), frameMs: s.frameMs, wallMs: performance.now() - t0, scale: cv ? cv.width / Math.max(1, cv.clientWidth * devicePixelRatio) : 1, fx: fxNow });
  }
  return out;
}, [n, drag, zoom]);
const median = (xs) => { const s = [...xs].sort((a, b) => a - b); return s.length ? s[Math.floor(s.length / 2)] : null; };
const summary = (rows) => ({
  draws: median(rows.map((r) => r.draws)), real: median(rows.map((r) => r.real)), instanced: median(rows.map((r) => r.instanced)), multi: median(rows.map((r) => r.multi)), triangles: median(rows.map((r) => r.triangles)), lines: median(rows.map((r) => r.lines)),
  frameMs: +median(rows.map((r) => r.frameMs)).toFixed(1), fps: +(1000 / median(rows.map((r) => r.wallMs / (drag ? 1 : 2)))).toFixed(1),
  // The last half's frames (after the resolution while moving has found its step): their wall time and scale.
  wallMsLate: +median(rows.slice(Math.floor(rows.length / 2)).map((r) => r.wallMs)).toFixed(1),
  scale: +median(rows.slice(Math.floor(rows.length / 2)).map((r) => r.scale)).toFixed(2), lowestScale: +Math.min(...rows.map((r) => r.scale)).toFixed(2),
  fx: Math.max(...rows.slice(Math.floor(rows.length / 2)).map((r) => r.fx ?? 0)),
});
const cdp = await page.context().newCDPSession(page);
if (profileFrames) { await cdp.send('Profiler.enable'); await cdp.send('Profiler.setSamplingInterval', { interval: 200 }); await cdp.send('Profiler.start'); }
if (process.env.PERF_UPLOADS) await ev(async () => {
  window.__uploadsOn = true;
  const m = window.__lapinScene?.userData?.merged;
  const { useSession } = await import('/src/engine/session.ts');
  const nodes = useSession.getState().nodes;
  const { stateOf } = await import('/src/viewport/merged3d.ts');
  window.__leftBy = new Map();
  const leave = m.leave.bind(m);
  m.leave = (r) => { const now = stateOf(r.object); const d = []; if (r.baked) for (let i = 0; i < Math.max(now.length, r.baked.length); i++) if (now[i] !== r.baked[i]) { d.push(i + ':' + r.baked[i] + '>' + now[i]); if (d.length > 3) break; } const k = `${nodes.get(r.id)?.type} vis=${r.object.visible} ${d.join(' ')}`; window.__leftBy.set(k, (window.__leftBy.get(k) ?? 0) + 1); return leave(r); };
});
const first = await turn(frames);
if (process.env.PERF_UPLOADS) console.log('▸ left while turning:\n' + (await ev(() => [...window.__leftBy].sort((a, b) => b[1] - a[1]).slice(0, 10).map(([k, v]) => `  ${v}  ${k}`).join('\n'))));
if (process.env.PERF_UPLOADS) console.log('▸ uploads while turning:\n' + (await ev(() => [...window.__uploads].sort((a, b) => b[1] - a[1]).slice(0, 6).map(([k, v]) => `  ${v}  ${k}`).join('\n'))));
const wsMB = +((await ev(() => window.__wsBytes)) / 2 ** 20).toFixed(1);
if (process.env.PERF_WIRE) console.log((await ev(() => (window.__wireLog ?? []).slice(0, 60).join('\n'))));
if (process.env.PERF_WIRE) console.log('▸ sent by the engine, by method:\n' + (await ev(() => [...(window.__wireBy ?? new Map())].sort((a, b) => b[1].bytes - a[1].bytes).slice(0, 25).map(([k, v]) => `  ${(v.bytes / 2 ** 20).toFixed(2).padStart(8)} MB  ${String(v.n).padStart(6)}×  ${k}`).join('\n'))));
const result = { openMs, wsMB, gpu: gl.renderer, merge, instance, lod, mergeWorker, display, style, dynRes, movingFx, shadows, zoom, unmerged, size: [pageW, pageH, dpr], mergeTime, turning: summary(first), memory: [] };
console.log(`▸ turning: ${JSON.stringify(result.turning)}`);
// The other displays (--displays), each in the same page: the profile switched, the merge left to settle, turned again.
result.displays = [{ display, turning: result.turning, unmerged }];
for (const d of moreDisplays) {
  await ev(async (d) => { (await import('/src/viewport/render3d.ts')).setRenderProfile(d); }, d);
  await page.waitForTimeout(1000);
  await settle();
  const um = await readUnmerged();
  const t = summary(await turn(frames));
  result.displays.push({ display: d, turning: t, unmerged: um });
  console.log(`▸ ${d} turning: ${JSON.stringify(t)}${um ? `; ${(um.aloneShare * 100).toFixed(2)} % alone` : ''}`);
}
// The page's heap after a collection, and the engine's resident size, once the view has turned.
result.pageHeapMB = await ev(() => { try { window.gc?.(); } catch { /* none */ } return Math.round((performance.memory?.usedJSHeapSize ?? 0) / 2 ** 20); });
result.engineMB = engineMB();
// What the engine's heap holds (session.memory, decision 2345): its collector's heap and its builds' reads.
result.engineMemory = await ev(async () => { try { return await (await import('/src/engine/session.ts')).engine.call('session.memory'); } catch { return null; } });
const em = result.engineMemory;
console.log(`▸ memory: page heap ${result.pageHeapMB} MB, engine ${result.engineMB} MB${em ? ` (heap ${Math.round(em.heapBytes / 2 ** 20)} MB, committed ${Math.round(em.committedBytes / 2 ** 20)} MB, reads ${em.reads} own + ${em.sharedReads} shared)` : ''}`);
if (profileFrames) {
  const { profile } = await cdp.send('Profiler.stop');
  if (arg('--profile-out', null)) writeFileSync(arg('--profile-out', null), JSON.stringify(profile));
  const self = new Map(); const byId = new Map(profile.nodes.map((n) => [n.id, n]));
  for (let k = 0; k < profile.samples.length; k++) {
    const f = byId.get(profile.samples[k]).callFrame;
    const key = `${f.functionName || '(anon)'} ${f.url.replace(/^.*\/(src|deps)\//, '$1/').replace(/\?.*$/, '')}:${f.lineNumber + 1}`;
    self.set(key, (self.get(key) ?? 0) + (profile.timeDeltas[k] ?? 0) / 1000);
  }
  console.log(`profile (ms self):\n${[...self].sort((a, b) => b[1] - a[1]).slice(0, 25).map(([k, v]) => `  ${v.toFixed(0).padStart(6)}  ${k}`).join('\n')}`);
}
// Panned with the mouse for `--pan` seconds (forum topic 391, decision 4250): the right button held and the cursor moved on a
// circle without stopping, one step a frame, as a user pans; every 10 s the frames' intervals since the last sample (median,
// p95, the slowest, how many took over 100 ms), the page's heap, the objects in the scene and the renderer's geometries.
// Something that grows while panning shows as a column that climbs. --pan-heap s: from s seconds on, for 20 s, what the page
// allocated and not collected yet (PERF_HEAP_ALL=1: garbage too; =old: what outlived the young generation), by where it was made (the sampling heap profiler), printed.
const panSeconds = Number(arg('--pan', 0));
if (panSeconds > 0) {
  const heapAt = Number(arg('--pan-heap', -1));
  const box = await page.locator('[data-testid=pane-0] canvas').first().boundingBox();
  const cx = box.x + box.width / 2, cy = box.y + box.height / 2, r = Math.min(box.width, box.height) / 5;
  await ev(() => {
    const f = (window.__panFrames = []);
    let last = performance.now();
    const raf = window.requestAnimationFrame;
    const tick = (t) => { f.push(t - last); last = t; raf(tick); };
    raf(tick);
  });
  const sample = () => ev(() => {
    const f = window.__panFrames.splice(0).sort((a, b) => a - b);
    const q = (k) => (f.length ? +f[Math.min(f.length - 1, Math.floor(f.length * k))].toFixed(1) : null);
    let objects = 0;
    window.__lapinScene?.traverse(() => { objects++; });
    return { frames: f.length, p50: q(0.5), p95: q(0.95), max: q(1), over100: f.filter((x) => x > 100).length, heapMB: Math.round((performance.memory?.usedJSHeapSize ?? 0) / 2 ** 20), totalMB: Math.round((performance.memory?.totalJSHeapSize ?? 0) / 2 ** 20), objects };
  });
  await sample();
  result.pan = [];
  // --cpu k: the page's processor k times slower (Chrome's throttling), as on a slower machine than the one measuring.
  const slower = Number(arg('--cpu', 1));
  if (slower > 1) await cdp.send('Emulation.setCPUThrottlingRate', { rate: slower });
  await page.mouse.move(cx + r, cy);
  await page.mouse.down({ button: 'right' });
  if (process.env.PERF_RENDERS) await ev(() => { window.__rendersOn = true; });
  const t0 = Date.now();
  let nextSample = t0 + 10_000, step = 0, profiling = false, profiled = false;
  while (Date.now() - t0 < panSeconds * 1000) {
    const a = (step++ / 240) * Math.PI * 2;
    await page.mouse.move(cx + r * Math.cos(a), cy + r * Math.sin(a));
    await page.waitForTimeout(16);
    const s = (Date.now() - t0) / 1000;
    if (heapAt >= 0 && !profiling && !profiled && s >= heapAt) { profiling = true; profiled = true; await cdp.send('HeapProfiler.enable'); await cdp.send('HeapProfiler.startSampling', { samplingInterval: 16384, ...(process.env.PERF_HEAP_ALL ? { includeObjectsCollectedByMajorGC: true, includeObjectsCollectedByMinorGC: process.env.PERF_HEAP_ALL !== 'old' } : {}) }); }
    if (profiling && s >= heapAt + 20) {
      profiling = false;
      const { profile } = await cdp.send('HeapProfiler.stopSampling');
      const by = new Map();
      const walk = (n, stack) => {
        const f = n.callFrame;
        const here = `${f.functionName || '(anon)'} ${f.url.replace(/^.*\/(src|deps)\//, '$1/').replace(/\?.*$/, '')}:${f.lineNumber + 1}`;
        const st = [here, ...stack].slice(0, 4);
        if (n.selfSize) by.set(st.join(' < '), (by.get(st.join(' < ')) ?? 0) + n.selfSize);
        for (const c of n.children) walk(c, st);
      };
      walk(profile.head, []);
      const total = [...by.values()].reduce((a, b) => a + b, 0);
      console.log(`▸ allocated in 20 s of panning${process.env.PERF_HEAP_ALL ? '' : ' and not collected yet'}: ${(total / 2 ** 20).toFixed(0)} MB; by where:\n${[...by].sort((a, b) => b[1] - a[1]).slice(0, 30).map(([k, v]) => `  ${(v / 2 ** 20).toFixed(1).padStart(7)} MB  ${k}`).join('\n')}`);
    }
    if (Date.now() >= nextSample) {
      nextSample += 10_000;
      const row = { s: Math.round((Date.now() - t0) / 1000), ...(await sample()) };
      result.pan.push(row);
      console.log(`  pan ${JSON.stringify(row)}`);
    }
  }
  await page.mouse.up({ button: 'right' });
  if (process.env.PERF_RENDERS) console.log(`▸ drawn again while panning (by component):\n${(await ev(() => [...window.__renders].sort((a, b) => b[1] - a[1]).filter(([k]) => k.startsWith('^')).slice(0, 25).map(([k, v]) => `  ${String(v).padStart(7)}  ${k}  (${window.__renders.get(k.slice(1))} in all)`).join('\n')))}`);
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
