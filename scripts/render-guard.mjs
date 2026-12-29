#!/usr/bin/env node
// The 3D view's quality guard (decision 1208; docs/plan-instancing.md, "Quality guard"): what the speed work on the 3D view
// (merged drawing, decisions 1206 and 1209; distance levels, 1207) changes in the picture, measured.
//
// A small residential block is built through the engine's commands (or a project opened), the 3D view is put at fixed camera
// poses, and each case (a display: Drawing, Diagram, Medium, Realistic; a visual style: shaded, edges, X-ray, wireframe; a state:
// section box, isolation, a selection and a hover) is drawn three times in the same page, one right after the other:
//
//   base     every element drawn as itself (localStorage lapin.merge3d = '0' and lapin.lod3d = '0', as before decision 1206);
//   merged   the merged drawing, distance levels off: must be the same picture as base, up to anti-aliasing noise;
//   current  the defaults (merged, distance levels on): may differ from merged only where the levels leave something out
//            (small elements' edges and specks far away), and must be the same picture when they leave nothing out.
//   moved    (the cases seen whole) the camera turned a few frames at the lowest resolution while moving (decision 1229,
//            dynamicResolution.ts: its step forced to the floor), put back and left still: the view must be drawn again at
//            the full resolution by itself (its canvas the screen's size) and be the same picture as current.
//
// Each picture is the view's own drawing (its canvas, no interface over it), saved as PNG in build/render-guard/ with a
// difference picture beside each pair (changed pixels red, the rest the base faded). Per pair: the mean absolute error (0–255
// over the colour channels), the share of pixels whose largest channel difference is over PIXEL_T, and the largest mean
// difference of a BLOCK × BLOCK pixel block (a local change a mean hides). The table is printed; the run exits 1 when a pair is
// over its tolerance (TOLERANCE below).
//
//   node scripts/render-guard.mjs [--project file.lapin] [--storeys 3] [--gpu] [--only regex] [--size 960x600] [--out dir]
//     --gpu        Chrome on the machine's graphics chip (ANGLE on Metal) instead of SwiftShader (the default: the same
//                  pixels on every run and machine)
//     --only re    the cases whose name matches
//     --list       the cases, not run
//
// The engine is built first (pnpm build:engine). CHROME: the browser to drive (default: the installed Google Chrome).
import { spawn } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:net';
import { tmpdir } from 'node:os';
import { basename, dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { newWindowToken, windowUrl } from './engine-env.mjs';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const args = process.argv.slice(2);
const arg = (n, d) => (args.includes(n) ? args[args.indexOf(n) + 1] : d);
const project = arg('--project', null);
const storeys = Number(arg('--storeys', 3));
const gpu = args.includes('--gpu');
const only = arg('--only', null);
const [width, height] = arg('--size', '960x600').split('x').map(Number);
const outDir = resolve(arg('--out', join(root, 'build', 'render-guard')));
// LAPIN_MERGE_TRANSPARENT=0|1: see-through parts one by one, or merged per chunk whatever the order, in the merged and current
// pictures (localStorage lapin.merge3dTransparent); unset: the default, merged in drawing order (decision 1210).
const seeThrough = process.env.LAPIN_MERGE_TRANSPARENT ?? null;

/** A pixel is changed when one of its channels differs by more than this (0–255). */
export const PIXEL_T = 24;
/** The block the local difference is measured over (px). */
export const BLOCK = 16;
/**
 * What a pair may differ by. merge: the merged drawing against every element drawn alone, the same picture up to the
 * rasteriser's noise (world coordinates computed once, so an edge pixel or a coplanar face may round the other way).
 * lod: the distance levels against the merged drawing; when the levels leave nothing out, the merge's tolerance.
 */
export const TOLERANCE = {
  merge: { changedPct: 0.25, maxBlock: 16 },
  // Far away (the block a few hundred pixels across) coplanar faces already fight in the unmerged picture (the depth buffer's
  // precision at that distance); which of them wins a pixel follows the order of the draws, which the merge changes.
  mergeFar: { changedPct: 0.5, maxBlock: 48 },
  lod: { changedPct: 6, maxBlock: 255 },
  // The still frame after a move at a lower resolution against the one before it: the same picture.
  still: { changedPct: 0.05, maxBlock: 4 },
};

/** The fixed poses: the block seen whole, a corner near, the block far away (where the distance levels act). */
const POSES = {
  whole: { azimuth: 0.75, pitch: -0.5, scale: 1 },
  near: { azimuth: 0.6, pitch: -0.25, scale: 0.3, at: [0, 0] },
  far: { azimuth: 0.75, pitch: -0.5, scale: 4.5 },
  // Low along a facade, its panes one behind another (the glass cases, decision 1210).
  along: { azimuth: 0.08, pitch: -0.12, scale: 0.8 },
};

/** The cases: a display, a visual style, a pose, and what is on (section box, isolation, selection, hover). */
const CASES = [];
const add = (profile, style, pose, state = {}) => CASES.push({ name: [profile, style, pose, ...Object.keys(state)].join('-'), profile, style, pose, state });
for (const profile of ['drawing', 'diagram', 'medium', 'realistic']) {
  for (const style of ['shaded', 'edges']) for (const pose of ['whole', 'near']) add(profile, style, pose);
  add(profile, 'edges', 'far');
  add(profile, 'edges', 'whole', { select: true, hover: true });
  add(profile, profile === 'drawing' ? 'edges' : 'shaded', 'whole', { sectionBox: true });
  add(profile, 'shaded', 'whole', { isolate: true });
}
add('drawing', 'xray', 'whole');
add('drawing', 'xray', 'near');
add('medium', 'xray', 'whole');
add('drawing', 'wireframe', 'whole');
add('drawing', 'wireframe', 'far');
// The glass alone (the windows isolated): panes seen through one another from several sides, where the order three draws
// see-through objects in shows (decision 1210: merged in that order).
for (const [profile, style, pose] of [['drawing', 'shaded', 'whole'], ['drawing', 'edges', 'along'], ['drawing', 'shaded', 'near'], ['medium', 'shaded', 'whole'], ['medium', 'shaded', 'along']]) add(profile, style, pose, { glass: true });
const cases = CASES.filter((c) => !only || new RegExp(only).test(c.name));
if (args.includes('--list')) { for (const c of cases) console.log(c.name); process.exit(0); }

const { chromium } = await import('playwright-core');
const { resolveProduct } = await import('./product.mjs');
const free = () => new Promise((r) => { const s = createServer(); s.listen(0, '127.0.0.1', () => { const p = s.address().port; s.close(() => r(p)); }); });
const temp = mkdtempSync(join(tmpdir(), 'lapin-render-guard-'));
const manifest = join(temp, 'product.json');
writeFileSync(manifest, JSON.stringify(resolveProduct(root, 'lapin'), null, 2));
mkdirSync(outDir, { recursive: true });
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
const engine = spawn('dotnet', [join(root, `engine/src/Host/Lapin.Host/bin/${config}/net10.0/Lapin.Host.dll`), '--product', manifest, '--modules-dir', join(root, 'engine/artifacts/modules'),
  '--user-dir', join(temp, 'user'), '--port', String(enginePort), '--parent-pid', String(process.pid)], { env: { ...process.env, LAPIN_WINDOW_TOKEN: windowToken } });
children.push(engine);
const ui = spawn('pnpm', ['--filter', 'ui', 'exec', 'vite', '--port', String(uiPort), '--strictPort'], {
  cwd: root, detached: true,
  env: { ...process.env, VITE_ENGINE_URL: windowUrl(enginePort, windowToken), LAPIN_PRODUCT_FILE: manifest, LAPIN_VITE_CACHE_DIR: join(root, 'ui', 'node_modules', '.vite-render-guard') },
});
ui.group = true;
children.push(ui);
await Promise.all([ready(engine, 'LAPIN_HOST_READY', 'the engine'), ready(ui, 'Local:', 'the UI')]);

const chromeArgs = gpu
  ? ['--use-angle=metal', '--enable-gpu', '--ignore-gpu-blocklist']
  : ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'];
const browser = await chromium.launch({ ...(process.env.CHROME ? { executablePath: process.env.CHROME } : { channel: 'chrome' }), args: ['--disable-renderer-backgrounding', '--disable-background-timer-throttling', '--force-device-scale-factor=1', ...chromeArgs] });
const page = await browser.newPage({ viewport: { width: width + 602, height: height + 89 }, deviceScaleFactor: 1 });
const errors = [];
page.on('pageerror', (e) => errors.push(`${e.message} @ ${(e.stack ?? '').split('\n').slice(1, 4).join(' ').replace(/\s+/g, ' ')}`));
page.on('dialog', (d) => void d.accept());
page.on('console', (m) => { if (m.type() === 'error' && !/WebSocket|favicon|net::/.test(m.text())) errors.push(m.text().slice(0, 300)); });
await page.addInitScript((seeThrough) => {
  try {
    localStorage.setItem('lapin.prefs', JSON.stringify({ flowChosen: true })); localStorage.setItem('lapin.render3d', 'drawing');
    if (seeThrough !== null) localStorage.setItem('lapin.merge3dTransparent', seeThrough);
  } catch { /* kept */ }
}, seeThrough);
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
await page.waitForTimeout(1500);

// Without a project: a small residential block (three flats a storey, the tower of scripts/perf-3d-view.mjs cut down), its
// storeys copied: facades with windows (glass: see-through, and letting light through in Realistic), doors, partitions,
// rooms, a slab, a stair, tables, round tables and turned chairs (copies of their type's body, drawn as instances in the merged
// pictures: the `inst` column, decision 2407).
if (!project) {
  const built = await ev(async (storeys) => {
    const { execute, useSession } = await import('/src/engine/session.ts');
    const nodes = () => [...useSession.getState().nodes.values()];
    const storeyId = nodes().filter((n) => n.type === 'IfcBuildingStorey').sort((a, b) => Number(a.props.elevation ?? 0) - Number(b.props.elevation ?? 0))[0].id;
    const failed = [];
    const run = async (c, a) => { const r = await execute(c, a); if (!r) failed.push(`${c}: ${useSession.getState().error}`); return r; };
    const idOf = (r) => (r && typeof r === 'object' ? r.id ?? r.ids?.[0] : null);
    const W = 21, D = 18, flat = 7;
    const facade = [];
    for (const [x1, y1, x2, y2] of [[0, 0, W, 0], [W, 0, W, D], [W, D, 0, D], [0, D, 0, 0]]) facade.push({ id: idOf(await run('architecture.addWall', { storeyId, x1, y1, x2, y2, height: 3 })), len: Math.hypot(x2 - x1, y2 - y1) });
    const corridor = [];
    for (const y of [8, 10]) for (let x = 0; x < W; x += flat) corridor.push(idOf(await run('architecture.addWall', { storeyId, x1: x, y1: y, x2: x + flat, y2: y, height: 3 })));
    for (let x = flat; x < W; x += flat) { await run('architecture.addWall', { storeyId, x1: x, y1: 0, x2: x, y2: 8, height: 3 }); await run('architecture.addWall', { storeyId, x1: x, y1: 10, x2: x, y2: D, height: 3 }); }
    const parts = [];
    for (let x = 0; x < W; x += flat) for (const y of [4, 14]) parts.push(idOf(await run('architecture.addWall', { storeyId, x1: x, y1: y, x2: x + flat * 0.6, y2: y, height: 3 })));
    for (const f of [facade[0], facade[2]]) for (let a = 0.6; a + 2 < f.len; a += flat / 3) await run('architecture.addWindow', { wallId: f.id, along: a + 0.6, width: 1.2, height: 1.5, sill: 0.9 });
    for (const f of [facade[1], facade[3]]) for (const a of [3, 15]) await run('architecture.addWindow', { wallId: f.id, along: a, width: 1.2, height: 1.5, sill: 0.9 });
    for (const w of corridor) await run('architecture.addDoor', { wallId: w, along: 1.2, width: 0.9, height: 2.1 });
    for (const w of parts) await run('architecture.addDoor', { wallId: w, along: 2.5, width: 0.8, height: 2.1 });
    await run('architecture.addSlab', { storeyId, points: [[0, 0], [W, 0], [W, D], [0, D]] });
    for (let x = 0; x < W; x += flat) for (const [y0, y1] of [[0, 4], [4, 8], [10, 14], [14, D]]) await run('architecture.addRoom', { storeyId, points: [[x, y0], [x + flat, y0], [x + flat, y1], [x, y1]], name: 'Room' });
    await run('architecture.addStair', { storeyId, x: 9, y: 8.2, x2: 13, y2: 8.2, width: 1.2 });
    for (let x = 0; x < W; x += flat) for (const y of [2, 16]) await run('furniture.place', { storeyId, kind: 'table', x: x + 3.5, y });
    // Copies of one type turned (decision 2408: drawn as instances in the merged pictures): a round table on a pedestal (its
    // silhouette lines) and a chair a quarter turn round in each flat.
    const round = idOf(await run('furniture.createType', { kind: 'table', name: 'Round table', spec: { shape: 'round', base: 'pedestal', width: 1.1 } }));
    for (let x = 0; x < W; x += flat) {
      if (round) await run('furniture.place', { storeyId, typeId: round, x: x + 1.6, y: 12, against: false });
      const chair = idOf(await run('furniture.place', { storeyId, kind: 'chair', x: x + 5.2, y: 6, against: false }));
      if (chair) await run('element.update', { id: chair, attrs: { rotation: 90 } });
    }
    if (storeys > 1) {
      const before = new Set(nodes().filter((n) => n.type === 'IfcBuildingStorey').map((n) => n.id));
      await run('storey.createMany', { heights: Array(storeys - 1).fill(3), start: 3, name: 'Level {n}' });
      const above = nodes().filter((n) => n.type === 'IfcBuildingStorey' && !before.has(n.id)).map((n) => n.id);
      const own = nodes().filter((n) => n.storeyId === storeyId || n.parentId === storeyId).filter((n) => !/^Ifc(Door|Window|OpeningElement)$/.test(n.type)).map((n) => n.id);
      if (above.length) await run('element.copyToStoreys', { ids: own, storeyIds: above, hosted: true });
    }
    return { failed: [...new Set(failed)].slice(0, 8), nodes: useSession.getState().nodes.size, render: useSession.getState().render.size };
  }, storeys);
  console.log(`▸ block built: ${JSON.stringify(built)}`);
}

// The 3D view in front, whole, at a fixed sun (the project's, at noon on the summer solstice), the canvas at the size asked.
await ev(async () => {
  const s = await import('/src/app/store.ts');
  s.openTab(s.useUi.getState().pane, { ...s.emptyPane('3d'), storeyId: null });
  s.useUi.setState({ selection: null, selected: [] });
}, null);
await page.waitForFunction(() => !!document.querySelector('[data-testid=pane-0] canvas'), null, { timeout: 60_000 });
await page.waitForTimeout(1500);
const canvasSize = await ev(() => { const c = document.querySelector('[data-testid=pane-0] canvas'); return [c.width, c.height]; });
// The project's sun at one moment (the Medium and Realistic displays take today's date): the same pictures on every run.
await ev(async () => { const { setSun } = await import('/src/modules/core/sun.ts'); setSun({ date: '2026-06-21', hour: 14 }); }, null);
await page.waitForTimeout(800);
const sun = await ev(async () => {
  const { useSunlight } = await import('/src/platform/sunlight.ts').catch(() => ({}));
  const st = useSunlight?.getState?.();
  return st ? { dir: st.dir, label: st.label } : null;
});
console.log(`▸ canvas ${canvasSize.join(' × ')}, sun ${JSON.stringify(sun)}, ${gpu ? 'GPU' : 'SwiftShader'}`);
// The model's box and a few elements for the states (one window and one wall selected and hovered, a flat isolated).
const model = await ev(async () => {
  const { useSession } = await import('/src/engine/session.ts');
  const { useCamera } = await import('/src/viewport/camera.ts');
  const api = useCamera.getState().api;
  api.fit(false);
  const c = useCamera.getState();
  const render = useSession.getState().render;
  const nodes = useSession.getState().nodes;
  const ofType = (t) => [...render.keys()].filter((id) => nodes.get(id)?.type === t);
  const walls = ofType('IfcWall'), windows = ofType('IfcWindow'), doors = ofType('IfcDoor');
  const box = api.boxOf([...render.keys()]);
  return { pose: { azimuth: c.azimuth, pitch: c.pitch, distance: c.distance, target: c.target }, box, select: [walls[0], windows[0]].filter(Boolean), hover: windows[1] ?? doors[0] ?? null, isolate: [...walls.slice(0, 6), ...windows.slice(0, 4), ...doors.slice(0, 2)], windows };
});

/** One case put on: its display, style, pose and states. */
const put = (c) => ev(async ([c, model, POSES]) => {
  const st = await import('/src/app/store.ts');
  const { setRenderProfile } = await import('/src/viewport/render3d.ts');
  const { useCamera } = await import('/src/viewport/camera.ts');
  const { useSectionBox } = await import('/src/viewport/sectionBox.ts');
  const { isolateIds, resetTemporary } = await import('/src/viewport/temporary.ts');
  const { useTagHover } = await import('/src/viewport/tagTarget.ts');
  setRenderProfile(c.profile);
  st.useUi.setState({ visualStyle: c.style, selection: c.state.select ? model.select[0] : null, selected: c.state.select ? model.select : [] });
  useTagHover.setState({ element: c.state.hover ? model.hover : null, tag: null });
  const b = model.box;
  useSectionBox.setState({ box: c.state.sectionBox ? { min: [b.min.x - 1, b.min.y - 1, b.min.z - 1], max: [b.min.x + (b.max.x - b.min.x) * 0.6, b.max.y + 1, b.min.z + (b.max.z - b.min.z) * 0.55] } : null, hidden: true });
  resetTemporary();
  if (c.state.isolate) isolateIds(model.isolate);
  if (c.state.glass) isolateIds(model.windows);
  const p = POSES[c.pose];
  const target = p.at ? { x: b.min.x + p.at[0], y: b.min.y + p.at[1], z: b.min.z + 1.5 } : model.pose.target;
  useCamera.getState().api.orbitTo({ azimuth: p.azimuth, pitch: p.pitch, distance: model.pose.distance * p.scale, target }, false);
  // The display's sun is asked of the engine: answered before the pictures.
  await (await import('/src/modules/core/sun.ts')).applySun();
}, [c, model, POSES]);

/**
 * The switches set (merge, levels), the view drawn until it holds still: no merge to come, the probes and the rooms' light
 * baked, two frames in a row; then its own drawing as PNG.
 */
const shot = (merge, lod) => ev(async ([merge, lod]) => {
  const { setMergeWanted } = await import('/src/viewport/merged3d.ts');
  const { setLodWanted } = await import('/src/viewport/mergedLod.ts');
  const { useCamera } = await import('/src/viewport/camera.ts');
  setMergeWanted(merge);
  setLodWanted(lod);
  const frame = () => new Promise((r) => requestAnimationFrame(() => requestAnimationFrame(() => r())));
  const host = () => document.querySelector('[data-merged]');
  const layer = () => window.__lapinScene?.userData?.merged;
  const end = performance.now() + 90_000;
  let still = 0, why = null;
  while (performance.now() < end && still < 3) {
    window.__lapinRedraw?.();
    await frame();
    await new Promise((r) => setTimeout(r, 120));
    const h = host();
    const waitingProbes = Number(h?.dataset.probes?.split('/')[3] ?? 0);
    const waitingBounce = Number(h?.dataset.bounce?.split('/')[3] ?? 0);
    const busy = layer()?.busy ?? false;
    still = !busy && !waitingProbes && !waitingBounce ? still + 1 : 0;
    why = { busy, waitingProbes, waitingBounce, probes: h?.dataset.probes, bounce: h?.dataset.bounce, readout: h?.dataset.merged };
  }
  const m = layer();
  const stats = m ? { through: m.enabled ? `${m.stats.throughOn}/${m.stats.through}` : '-', merged: m.stats.merged, alone: m.stats.alone, batches: m.stats.batches, instanced: m.enabled ? m.stats.instanced : 0, linesHidden: m.enabled ? m.stats.linesHidden : 0, facesHidden: m.enabled ? m.stats.facesHidden : 0, enabled: m.enabled } : null;
  return { png: useCamera.getState().api.snapshot(1e6), stats, settled: still >= 3, why };
}, [merge, lod]);

/**
 * The camera turned a few frames with the resolution while moving at its floor (the controller's step forced each frame), put
 * back where it was and left still: whether the moving frames were drawn smaller, and whether the still one is the full size by
 * itself (before any picture is taken, which draws at the full resolution in any case).
 */
const moveAndRest = () => ev(async () => {
  const { useCamera } = await import('/src/viewport/camera.ts');
  const { SCALES, MOVING_STEPS, setDynResForced, setMovingFxForced } = await import('/src/viewport/dynamicResolution.ts');
  setDynResForced(true);
  // The effects while moving (decision 2347) at their last step too: the still frame must have them all back.
  setMovingFxForced(true);
  const fx = window.__lapinScene?.userData?.movingFx;
  const api = useCamera.getState().api;
  const dyn = window.__lapinScene?.userData?.dynRes;
  const host = () => document.querySelector('[data-dynres]');
  const canvas = document.querySelector('[data-testid=pane-0] canvas');
  const frame = () => new Promise((r) => requestAnimationFrame(() => r()));
  const c = useCamera.getState();
  const start = { azimuth: c.azimuth, pitch: c.pitch, distance: c.distance, target: { ...c.target } };
  let smallest = Infinity;
  for (let i = 1; i <= 8; i++) {
    if (dyn) dyn.level = SCALES.length - 1;
    if (fx) fx.level = MOVING_STEPS - 1;
    api.orbitTo({ azimuth: start.azimuth + 0.04 * Math.sin(i) }, false);
    await frame();
    await frame();
    smallest = Math.min(smallest, canvas.width / Math.max(1, canvas.clientWidth * devicePixelRatio));
  }
  api.orbitTo(start, false);
  await frame();
  // Still: drawn again at the full resolution by itself, IDLE_MS after the last move (longer after slow frames, at most 1 s).
  const t0 = performance.now();
  while (performance.now() - t0 < 3000 && canvas.width !== Math.round(canvas.clientWidth * devicePixelRatio)) await new Promise((r) => setTimeout(r, 50));
  await frame();
  await frame();
  const restoredMs = Math.round(performance.now() - t0);
  const restored = canvas.width === Math.round(canvas.clientWidth * devicePixelRatio) && Number(host()?.dataset.dynres?.split('/')[0]) === 1
    && Number(document.querySelector('[data-moving-fx]')?.getAttribute('data-moving-fx')?.split('/')[0] ?? 0) === 0;
  setDynResForced(undefined);
  setMovingFxForced(undefined);
  dyn?.reset();
  fx?.reset();
  return { smallest: +smallest.toFixed(3), restored, restoredMs, readout: host()?.dataset.dynres ?? null };
}, null);

/** Two pictures compared in the page: the measures and a difference picture. */
const compare = (a, b) => ev(async ([a, b, PIXEL_T, BLOCK]) => {
  const pixels = async (url) => {
    const bmp = await createImageBitmap(await (await fetch(url)).blob());
    const c = new OffscreenCanvas(bmp.width, bmp.height);
    const g = c.getContext('2d');
    g.drawImage(bmp, 0, 0);
    return g.getImageData(0, 0, bmp.width, bmp.height);
  };
  const [pa, pb] = [await pixels(a), await pixels(b)];
  if (pa.width !== pb.width || pa.height !== pb.height) return { error: 'sizes differ' };
  const w = pa.width, h = pa.height, A = pa.data, B = pb.data;
  const out = new ImageData(w, h);
  const bw = Math.ceil(w / BLOCK), bh = Math.ceil(h / BLOCK);
  const blocks = new Float64Array(bw * bh), counts = new Float64Array(bw * bh);
  let sum = 0, changed = 0;
  for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) {
    const i = 4 * (y * w + x);
    const d0 = Math.abs(A[i] - B[i]), d1 = Math.abs(A[i + 1] - B[i + 1]), d2 = Math.abs(A[i + 2] - B[i + 2]);
    const mean = (d0 + d1 + d2) / 3, big = Math.max(d0, d1, d2);
    sum += mean;
    const k = Math.floor(y / BLOCK) * bw + Math.floor(x / BLOCK);
    blocks[k] += mean; counts[k]++;
    const grey = 255 - (255 - (A[i] + A[i + 1] + A[i + 2]) / 3) * 0.25;
    if (big > PIXEL_T) { changed++; out.data[i] = 255; out.data[i + 1] = 0; out.data[i + 2] = 0; } else { out.data[i] = grey; out.data[i + 1] = grey; out.data[i + 2] = grey; }
    out.data[i + 3] = 255;
  }
  let maxBlock = 0;
  for (let k = 0; k < blocks.length; k++) maxBlock = Math.max(maxBlock, blocks[k] / Math.max(counts[k], 1));
  const c = new OffscreenCanvas(w, h);
  c.getContext('2d').putImageData(out, 0, 0);
  const blob = await c.convertToBlob({ type: 'image/png' });
  const diff = await new Promise((r) => { const f = new FileReader(); f.onload = () => r(f.result); f.readAsDataURL(blob); });
  return { mae: +(sum / (w * h)).toFixed(3), changedPct: +((100 * changed) / (w * h)).toFixed(3), maxBlock: +maxBlock.toFixed(1), diff };
}, [a, b, PIXEL_T, BLOCK]);

const save = (name, url) => writeFileSync(join(outDir, name), Buffer.from(url.replace(/^data:image\/png;base64,/, ''), 'base64'));
const rows = [];
let failed = 0;
for (const c of cases) {
  const t0 = Date.now();
  await put(c);
  const base = await shot(false, false);
  const merged = await shot(true, false);
  const current = await shot(true, true);
  if (!base.png || !merged.png || !current.png) { console.log(`✗ ${c.name}: no picture (${[base, merged, current].map((x) => (x.png ? 'ok' : 'none')).join('/')}) ${[...new Set(errors)].slice(-2).join(' | ')}`); failed++; continue; }
  const dm = await compare(base.png, merged.png);
  const dl = await compare(merged.png, current.png);
  for (const [k, url] of [['base', base.png], ['merged', merged.png], ['current', current.png], ['diff-merge', dm.diff], ['diff-lod', dl.diff]]) save(`${c.name}.${k}.png`, url);
  // The still frame after a move at a lower resolution (decision 1229), for the cases seen whole.
  let mv = null;
  if (c.pose === 'whole') {
    const rest = await moveAndRest();
    const after = await shot(true, true);
    const d = after.png ? await compare(current.png, after.png) : { error: 'no picture' };
    if (after.png) { save(`${c.name}.moved.png`, after.png); save(`${c.name}.diff-moved.png`, d.diff); }
    mv = { ...rest, mae: d.mae, changedPct: d.changedPct, maxBlock: d.maxBlock, ok: !d.error && rest.restored && rest.smallest < 1 && d.changedPct <= TOLERANCE.still.changedPct && d.maxBlock <= TOLERANCE.still.maxBlock };
  }
  const leftOut = (current.stats?.linesHidden ?? 0) + (current.stats?.facesHidden ?? 0);
  const mergeTol = c.pose === 'far' ? TOLERANCE.mergeFar : TOLERANCE.merge;
  const lodTol = leftOut ? TOLERANCE.lod : mergeTol;
  const overMerge = dm.changedPct > mergeTol.changedPct || dm.maxBlock > mergeTol.maxBlock;
  const overLod = dl.changedPct > lodTol.changedPct || dl.maxBlock > lodTol.maxBlock;
  const ok = !overMerge && !overLod && base.settled && merged.settled && current.settled && (!mv || mv.ok);
  if (!ok) failed++;
  const row = { case: c.name, merged: merged.stats ? `${merged.stats.enabled ? merged.stats.merged : 0}/${merged.stats.batches}` : '-', instanced: merged.stats?.instanced ?? 0, through: merged.stats?.through ?? '-', merge: { mae: dm.mae, changedPct: dm.changedPct, maxBlock: dm.maxBlock }, lod: { mae: dl.mae, changedPct: dl.changedPct, maxBlock: dl.maxBlock, leftOut }, moved: mv && { smallest: mv.smallest, restored: mv.restored, mae: mv.mae, changedPct: mv.changedPct, maxBlock: mv.maxBlock, ok: mv.ok }, settled: base.settled && merged.settled && current.settled, ok, s: Math.round((Date.now() - t0) / 1000) };
  rows.push(row);
  if (!row.settled) console.log(`  not settled: ${JSON.stringify([base, merged, current].filter((x) => !x.settled).map((x) => x.why))}`);
  console.log(`${ok ? '✓' : '✗'} ${c.name.padEnd(38)} merged ${row.merged.padEnd(10)} inst ${String(row.instanced).padEnd(4)} glass ${String(row.through).padEnd(4)} merge: mae ${String(dm.mae).padStart(6)} changed ${String(dm.changedPct).padStart(6)} % block ${String(dm.maxBlock).padStart(5)} | lod (${leftOut} left out): mae ${String(dl.mae).padStart(6)} changed ${String(dl.changedPct).padStart(6)} % block ${String(dl.maxBlock).padStart(5)}${mv ? ` | moved (×${mv.smallest}, ${mv.restored ? 'full again' : 'NOT RESTORED'}): changed ${mv.changedPct} % block ${mv.maxBlock}` : ''}${row.settled ? '' : ' (not settled)'} ${row.s} s`);
}
writeFileSync(join(outDir, 'report.json'), JSON.stringify({ gpu, canvas: canvasSize, sun, tolerance: TOLERANCE, PIXEL_T, BLOCK, rows, errors: [...new Set(errors)].slice(0, 20) }, null, 2));
if (errors.length) console.log(`page errors: ${[...new Set(errors)].slice(0, 6).join(' | ')}`);
console.log(`${cases.length - failed}/${cases.length} within tolerance; pictures and report.json in ${outDir}`);
await Promise.race([browser.close(), new Promise((r) => setTimeout(r, 5000))]);
stop();
process.exit(failed ? 1 : 0);
