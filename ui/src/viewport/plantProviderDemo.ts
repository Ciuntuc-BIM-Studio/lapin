/**
 * A development-only plant provider (SDK 1.5, plantProviders.ts) to see the swap in the realistic view: the broadleaf and fruit
 * trees become stylised lollipop trees (a trunk and a faceted crown, made Y up as most libraries make them), each a little
 * late, as a real generator is. Its crown's material copies three's light loop into its shader as TreeGen does (the case
 * Lapin's lighting adopts) and is metal (the case the path tracer's stand-in fixes). On with localStorage
 * `lapin.dev.plantProvider` = `1` before the 3D view opens; Viewport3D imports it only under `import.meta.env.DEV`, so no
 * build carries it.
 *
 * `lapin.dev.plantProvider` = `worker` grows them instead in a Web Worker as plain data (S2: `generate`, plantWorker.ts, a
 * checkered crown picture handed over as pixels), cached by Lapin in IndexedDB and drawn with Lapin's plain materials: the
 * second opening of a project reads them from the cache.
 */

import * as THREE from 'three';
import { addPlantProvider, type PlantLevel, type PlantProvider } from './plantProviders';
import { plantWorker } from './plantWorker';

/** The light loop as this module found it when it loaded (TreeGen reads it so: a copy, not the include). */
const LOOP = THREE.ShaderChunk.lights_fragment_begin;

function crownMaterial(): THREE.MeshStandardMaterial {
  const m = new THREE.MeshStandardMaterial({ color: '#ffffff', roughness: 0.6, metalness: 1, flatShading: true });
  m.onBeforeCompile = (shader) => {
    shader.fragmentShader = shader.fragmentShader.replace('#include <lights_fragment_begin>', LOOP);
  };
  m.customProgramCacheKey = () => 'lapin-demo-crown';
  return m;
}

function level(detail: number, seed: number): PlantLevel {
  const rnd = (k: number) => ((Math.sin(seed * 12.9898 + k * 78.233) * 43758.5453) % 1 + 1) % 1;
  const trunk = new THREE.CylinderGeometry(0.12, 0.2, 2.4, 6 + detail * 2).translate(0, 1.2, 0);
  const crown = new THREE.IcosahedronGeometry(1.6 + rnd(1) * 0.6, detail).scale(1, 1.2 + rnd(2) * 0.4, 1).translate(0, 3.6, 0);
  return {
    parts: [
      { geometry: crown, material: crownMaterial(), role: 'leaves' },
      { geometry: trunk, material: new THREE.MeshStandardMaterial({ color: '#8a7a6a', roughness: 0.9 }), role: 'wood' },
    ],
  };
}

/**
 * The worker's code (a blob): a cone trunk and a lumpy ball crown, Y up, as plain arrays, 0.7 s late; a 64² checkered picture.
 * Plain JS with no import, as an extension's worker is built.
 */
const WORKER = `
const rnd = (s, k) => ((Math.sin(s * 12.9898 + k * 78.233) * 43758.5453) % 1 + 1) % 1;
function ball(seg, r, cy, seed) {
  const pos = [], nor = [], uv = [], idx = [];
  for (let i = 0; i <= seg; i++) for (let j = 0; j <= seg * 2; j++) {
    const th = Math.PI * i / seg, ph = 2 * Math.PI * j / (seg * 2);
    const n = [Math.sin(th) * Math.cos(ph), Math.cos(th), Math.sin(th) * Math.sin(ph)];
    const k = r * (1 + 0.12 * Math.sin(5 * th + seed) * Math.cos(3 * ph));
    pos.push(n[0] * k, cy + n[1] * k * 1.2, n[2] * k); nor.push(...n); uv.push(j / (seg * 2), i / seg);
  }
  for (let i = 0; i < seg; i++) for (let j = 0; j < seg * 2; j++) { const a = i * (seg * 2 + 1) + j, b = a + seg * 2 + 1; idx.push(a, b, a + 1, b, b + 1, a + 1); }
  return { attributes: { position: { array: new Float32Array(pos), itemSize: 3 }, normal: { array: new Float32Array(nor), itemSize: 3 }, uv: { array: new Float32Array(uv), itemSize: 2 } }, index: new Uint32Array(idx) };
}
function trunk(seg) {
  const pos = [], idx = [];
  for (let j = 0; j <= seg; j++) { const a = 2 * Math.PI * j / seg; pos.push(0.2 * Math.cos(a), 0, 0.2 * Math.sin(a), 0.12 * Math.cos(a), 2.6, 0.12 * Math.sin(a)); }
  for (let j = 0; j < seg; j++) { const a = 2 * j; idx.push(a, a + 2, a + 1, a + 1, a + 2, a + 3); }
  return { attributes: { position: { array: new Float32Array(pos), itemSize: 3 } }, index: new Uint32Array(idx) };
}
function checker(n) {
  const d = new Uint8Array(n * n * 4);
  for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) { const on = ((x >> 3) + (y >> 3)) & 1, i = (y * n + x) * 4; d[i] = on ? 90 : 60; d[i + 1] = on ? 170 : 120; d[i + 2] = on ? 70 : 50; d[i + 3] = 255; }
  return { width: n, height: n, data: d, colorSpace: 'srgb' };
}
const cancelled = new Set();
self.onmessage = (e) => {
  const { id, cancel, request } = e.data;
  if (cancel) { cancelled.add(id); return; }
  const until = Date.now() + 700;
  while (Date.now() < until) { /* the generator's time, off the main thread */ }
  if (cancelled.delete(id)) return;
  const s = request.seed, r = 1.6 + rnd(s, 1) * 0.6;
  const level = (seg) => ({ parts: [{ role: 'leaves', geometry: ball(seg, r, 3.6, s), material: 'crown' }, { role: 'wood', geometry: trunk(seg), material: 'bark' }] });
  const data = { up: 'y', levels: [level(16), level(6)], materials: { crown: { textures: { albedo: checker(64) } }, bark: { color: '#8a7a6a' } } };
  const buffers = [];
  for (const l of data.levels) for (const p of l.parts) { for (const a of Object.values(p.geometry.attributes)) buffers.push(a.array.buffer); buffers.push(p.geometry.index.buffer); }
  buffers.push(data.materials.crown.textures.albedo.data.buffer);
  self.postMessage({ id, data }, buffers);
};
`;

let installed = false;

export function installDemoPlantProvider(): void {
  let on: string | null = null;
  try { on = localStorage.getItem('lapin.dev.plantProvider'); } catch { /* no storage */ }
  if ((on !== '1' && on !== 'worker') || installed) return;
  installed = true;
  if (on === 'worker') {
    const url = URL.createObjectURL(new Blob([WORKER], { type: 'text/javascript' }));
    const pool = plantWorker(() => new Worker(url), 2);
    const remove = addPlantProvider({
      id: 'lapin.dev.lollipop-worker', version: '1', seeds: 4,
      accepts: (s) => s.kind === 'broadleaf' || s.kind === 'fruit',
      generate: (req) => pool.generate(req),
      dispose: () => { pool.terminate(); URL.revokeObjectURL(url); },
    });
    (globalThis as unknown as { __lapinDemoPlants?: () => void }).__lapinDemoPlants = remove;
    console.info('Lapin (dev): the lollipop plant provider runs in a worker; __lapinDemoPlants() takes it out.');
    return;
  }
  const provider: PlantProvider = {
    id: 'lapin.dev.lollipop',
    seeds: 4,
    accepts: (s) => s.kind === 'broadleaf' || s.kind === 'fruit',
    prototype: ({ seed, signal }) => new Promise((resolve) => {
      const t = setTimeout(() => resolve({ up: 'y', levels: [level(2, seed), level(1, seed)] }), 700);
      signal.addEventListener('abort', () => { clearTimeout(t); resolve(null); });
    }),
  };
  const remove = addPlantProvider(provider);
  (globalThis as unknown as { __lapinDemoPlants?: () => void }).__lapinDemoPlants = remove;
  console.info('Lapin (dev): the lollipop plant provider is on; __lapinDemoPlants() takes it out.');
}
