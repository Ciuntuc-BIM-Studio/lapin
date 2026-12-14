import { afterEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';
import { freeAfterUpload, hydratePlantData, plantBuffers, plantDataBytes, plantDataProblem, setFreeAfterUpload, standardPrototype, textureOf, wasFreed, type PlantData } from './plantData';
import { memoryPlantCache, plantCacheKey, setPlantCache } from './plantCache';
import { plantWorker } from './plantWorker';
import { addPlantProvider, attachPlantRenderer, plantProviderStats, plantSlot, resetPlantProviderStats, setPlantMemoryCap, slotPrototype, whenPlantProvidersIdle, type PlantProvider, type PlantRequest } from './plantProviders';
import { VegetationLayer } from './vegetation3d';
import type { PlantInstance, PlantSpecies } from './vegetation';

const LIME: PlantSpecies = { name: 'Lime (Tilia)', latin: 'Tilia cordata', type: 'tree', kind: 'broadleaf', color: '#4f8a3a', height: 9, crown: 6 };
const OAK: PlantSpecies = { name: 'Oak', latin: 'Quercus robur', type: 'tree', kind: 'broadleaf', color: '#4f8a3a', height: 14, crown: 10 };

/** A box tree as data: a crown box (with an RGBA picture) over a trunk, Y up, `n²` pixels. */
function boxData(n = 8): PlantData {
  const box = (w: number, h: number, y0: number) => {
    const g = new THREE.BoxGeometry(w, h, w).translate(0, y0 + h / 2, 0);
    return { attributes: { position: { array: g.getAttribute('position').array as Float32Array, itemSize: 3 }, normal: { array: g.getAttribute('normal').array as Float32Array, itemSize: 3 }, uv: { array: g.getAttribute('uv').array as Float32Array, itemSize: 2 } }, index: new Uint32Array(g.getIndex()!.array) };
  };
  const crown = box(2, 4, 2), trunk = box(0.2, 2, 0);
  return {
    up: 'y',
    levels: [{ parts: [{ role: 'leaves', geometry: crown, material: 'leaf' }, { role: 'wood', geometry: trunk, material: 'bark' }] }, { parts: [{ role: 'leaves', geometry: crown, material: 'leaf' }] }],
    materials: {
      leaf: { textures: { albedo: { width: n, height: n, data: new Uint8Array(n * n * 4).fill(200), colorSpace: 'srgb' }, orm: { width: n, height: n, data: new Uint8Array(n * n * 4).fill(128) } } },
      bark: { color: '#806040', textures: { albedo: { width: n, height: n, data: new Uint8Array(n * n * 4).fill(90), wrap: 'repeat' } } },
    },
  };
}

const CAM = { kind: 'perspective' as const, eye: [0, -60, 10] as const, fovDeg: 50, heightPx: 900 };
const plants = (n: number, species = LIME): PlantInstance[] => Array.from({ length: n }, (_, i) => ({ node: 'p1', species, x: i * 8, y: 0, z: 0, h: species.height, r: species.crown / 2, seed: 100 + i }));

/** A data provider: counts what it generated, answers at once. */
function dataProvider(over: Partial<PlantProvider> = {}) {
  const asked: PlantRequest[] = [];
  const provider: PlantProvider = {
    id: 'test.data', version: '2.13.0', seeds: 2,
    accepts: (s) => s.kind === 'broadleaf',
    generate: async (req) => { asked.push(req); return boxData(); },
    dispose: vi.fn(),
    ...over,
  };
  return { provider, asked };
}

let undo: (() => void)[] = [];
afterEach(async () => { for (const u of undo.reverse()) u(); undo = []; await whenPlantProvidersIdle(); setPlantCache(undefined); setPlantMemoryCap(null); setFreeAfterUpload(true); });

describe('a plant as plain data (S2)', () => {
  it('is checked before it is cached or drawn', () => {
    expect(plantDataProblem(boxData())).toBeNull();
    expect(plantDataProblem({ levels: [], materials: {} })).toMatch(/near/);
    const d = boxData();
    d.levels[0]!.parts[0].geometry.attributes.uv.array = new Float32Array(3);
    expect(plantDataProblem(d)).toMatch(/uv/);
    const e = boxData();
    e.levels[0]!.parts[0].geometry.index = new Uint32Array([0, 1, 9999]);
    expect(plantDataProblem(e)).toMatch(/past/);
    const f = boxData();
    f.levels[0]!.parts[1].material = 'stone';
    expect(plantDataProblem(f)).toMatch(/stone/);
    const g = boxData();
    g.materials.leaf.textures!.albedo.data = new Uint8Array(5);
    expect(plantDataProblem(g)).toMatch(/RGBA8/);
  });

  it('names its buffers once each (shared geometry counted once), what a worker transfers and the cap counts', () => {
    const d = boxData(8);
    const buffers = plantBuffers(d);
    // crown (3 attributes + index) shared by two levels, trunk (3 + index), three pictures.
    expect(buffers.length).toBe(8 + 3);
    expect(plantDataBytes(d)).toBe(buffers.reduce((n, b) => n + b.byteLength, 0));
  });

  it('becomes three.js geometries and textures, a geometry shared between levels made once, and Lapin’s plain PBR materials', () => {
    const h = hydratePlantData(boxData());
    expect(h.levels[0]!.parts[0].geometry).toBe(h.levels[1]!.parts[0].geometry);
    expect(h.textures.leaf.albedo.colorSpace).toBe(THREE.SRGBColorSpace);
    expect(h.textures.bark.albedo.wrapS).toBe(THREE.RepeatWrapping);
    const p = standardPrototype(h);
    const leaf = p.levels[0]!.parts[0].material as THREE.MeshStandardMaterial;
    expect(leaf.map).toBe(h.textures.leaf.albedo);
    expect(leaf.roughnessMap).toBe(h.textures.leaf.orm);
    expect(leaf.metalnessMap).toBe(h.textures.leaf.orm);
    expect(leaf.alphaTest).toBe(0.5);
    expect(leaf.side).toBe(THREE.DoubleSide);
    const bark = p.levels[0]!.parts[1].material as THREE.MeshStandardMaterial;
    expect(bark.color.getHexString()).toBe('806040');
    expect(bark.metalness).toBe(0);
    expect(p.up).toBe('y');
  });

  it('lets go of a picture’s pixels once the GPU has it, keeping its size; marked so a new renderer asks again', () => {
    const t = textureOf({ width: 4, height: 4, data: new Uint8Array(64), mipmaps: [{ width: 2, height: 2, data: new Uint8Array(16) }] });
    expect(t.generateMipmaps).toBe(false);
    expect(t.mipmaps.length).toBe(2);
    expect(wasFreed(t)).toBe(false);
    t.onUpdate!(t);
    expect((t.image as { data: unknown }).data).toBeNull();
    expect(t.image.width).toBe(4);
    expect(t.mipmaps.length).toBe(0);
    expect(wasFreed(t)).toBe(true);
    // Off (an export reading them): kept.
    setFreeAfterUpload(false);
    const u = new THREE.DataTexture(new Uint8Array(4), 1, 1);
    freeAfterUpload(u);
    u.onUpdate!(u);
    expect((u.image as { data: unknown }).data).not.toBeNull();
  });
});

describe('the plant cache', () => {
  it('in memory: by key, the least recently used dropped past its size', async () => {
    const c = memoryPlantCache(plantDataBytes(boxData()) * 2 + 10);
    await c.put('a', boxData());
    await c.put('b', boxData());
    expect(await c.get('a')).not.toBeNull();
    await c.put('c', boxData());
    // b was the least recently used.
    expect(await c.get('b')).toBeNull();
    expect(await c.get('a')).not.toBeNull();
    expect(c.size).toBe(2);
    await c.clear('a');
    expect(c.size).toBe(2);
    await c.put('x|1', boxData());
    await c.clear('x');
    expect(await c.get('x|1')).toBeNull();
    expect(plantCacheKey('treegen', '2.13.0', 'Lime', 12, 'mobile')).toBe('treegen|2.13.0|Lime|12|mobile');
  });
});

describe('a provider that generates data', () => {
  it('is drawn: generated once per prototype, cached by provider, version, species, seed and profile, read from the cache the next time', async () => {
    const cache = memoryPlantCache();
    setPlantCache(cache);
    const t = dataProvider();
    let remove = addPlantProvider(t.provider);
    const layer = new VegetationLayer();
    undo.push(() => layer.dispose());
    layer.set('p1', plants(10));
    resetPlantProviderStats();
    layer.relevel(CAM);
    await whenPlantProvidersIdle();
    layer.relevel(CAM);
    expect(layer.last.provided).toBe(10);
    expect(t.asked.length).toBe(2);
    expect(cache.size).toBe(2);
    let stats = plantProviderStats();
    expect(stats).toMatchObject({ ready: 2, generated: 2, cached: 0 });
    expect(stats.bytes).toBeGreaterThan(0);
    expect(stats.firstReadyMs).not.toBeNull();
    // Taken out and added again (a project opened again): nothing generated, the cache read.
    remove();
    resetPlantProviderStats();
    remove = addPlantProvider(t.provider);
    undo.push(remove);
    layer.relevel(CAM);
    await whenPlantProvidersIdle();
    layer.relevel(CAM);
    expect(layer.last.provided).toBe(10);
    expect(t.asked.length).toBe(2);
    stats = plantProviderStats();
    expect(stats).toMatchObject({ generated: 0, cached: 2 });
  });

  it('another version generates again', async () => {
    const cache = memoryPlantCache();
    setPlantCache(cache);
    const a = dataProvider();
    const ra = addPlantProvider(a.provider);
    if (plantSlot(LIME, 1)) slotPrototype(plantSlot(LIME, 1)!, LIME);
    await whenPlantProvidersIdle();
    ra();
    const b = dataProvider({ version: '2.14.0' });
    undo.push(addPlantProvider(b.provider));
    slotPrototype(plantSlot(LIME, 1)!, LIME);
    await whenPlantProvidersIdle();
    expect(b.asked.length).toBe(1);
    expect(cache.size).toBe(2);
  });

  it('builds its own materials of the data when it gives build', async () => {
    setPlantCache(null);
    const made: THREE.Material[] = [];
    const t = dataProvider({
      build: (h) => {
        const m = new THREE.MeshLambertMaterial({ map: h.textures.leaf.albedo });
        made.push(m);
        return { up: 'y', ownColour: true, levels: h.levels.map((l) => (l ? { parts: l.parts.map((p) => ({ geometry: p.geometry, material: m, role: p.role })) } : null)) };
      },
    });
    undo.push(addPlantProvider(t.provider));
    const layer = new VegetationLayer();
    undo.push(() => layer.dispose());
    layer.set('p1', plants(3));
    layer.relevel(CAM);
    await whenPlantProvidersIdle();
    layer.relevel(CAM);
    expect(made.length).toBe(2);
    expect(layer.group.children.some((c) => (c as THREE.InstancedMesh).count > 0 && made.includes((c as THREE.InstancedMesh).material as THREE.Material))).toBe(true);
  });

  it('refuses data that is not a plant’s (Lapin’s own stay), and caches nothing of it', async () => {
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    const cache = memoryPlantCache();
    setPlantCache(cache);
    const t = dataProvider({ generate: async () => ({ levels: [], materials: {} }) });
    undo.push(addPlantProvider(t.provider));
    expect(slotPrototype(plantSlot(LIME, 1)!, LIME)).toBeNull();
    await whenPlantProvidersIdle();
    expect(slotPrototype(plantSlot(LIME, 1)!, LIME)).toBeNull();
    expect(cache.size).toBe(0);
    expect(warn).toHaveBeenCalledTimes(1);
    warn.mockRestore();
  });

  it('holds every provider’s prototypes to the memory cap: past it they stay Lapin’s', async () => {
    const info = vi.spyOn(console, 'info').mockImplementation(() => undefined);
    setPlantCache(null);
    const t = dataProvider();
    undo.push(addPlantProvider(t.provider));
    // Room for one prototype only (geometry and pictures).
    setPlantMemoryCap(plantDataBytes(boxData()));
    const layer = new VegetationLayer();
    undo.push(() => layer.dispose());
    layer.set('p1', [...plants(6), ...plants(6, OAK)]);
    layer.relevel(CAM);
    await whenPlantProvidersIdle();
    layer.relevel(CAM);
    const s = plantProviderStats();
    expect(s.ready).toBe(1);
    expect(s.capped).toBe(3);
    expect(info).toHaveBeenCalledTimes(1);
    expect(layer.last.provided).toBeGreaterThan(0);
    expect(layer.last.provided).toBeLessThan(12);
    info.mockRestore();
  });

  it('a new renderer after the pictures were let go of: the prototypes asked for again (from the cache)', async () => {
    const cache = memoryPlantCache();
    setPlantCache(cache);
    const t = dataProvider();
    undo.push(addPlantProvider(t.provider));
    const first = {}, second = {};
    attachPlantRenderer(first);
    const slot = plantSlot(LIME, 1)!;
    slotPrototype(slot, LIME);
    await whenPlantProvidersIdle();
    const ready = slotPrototype(slot, LIME)!;
    expect(ready).not.toBeNull();
    // The same renderer again: nothing.
    attachPlantRenderer(first);
    expect(slotPrototype(slot, LIME)).toBe(ready);
    // Its pictures uploaded (three calls onUpdate), then another renderer.
    const map = (ready.levels[0].parts[0].material as THREE.MeshStandardMaterial).map!;
    map.onUpdate!(map);
    attachPlantRenderer(second);
    expect(slotPrototype(slot, LIME)).toBeNull();
    await whenPlantProvidersIdle();
    expect(slotPrototype(slot, LIME)).not.toBeNull();
    expect(t.asked.length).toBe(1);
  });
});

/** A fake Worker: answers each request with `answer` on the next task; `cancel` messages recorded. */
class FakeWorker {
  onmessage: ((e: MessageEvent) => void) | null = null;
  onerror: ((e: ErrorEvent) => void) | null = null;
  sent: unknown[] = [];
  transfers: Transferable[][] = [];
  terminated = false;
  constructor(private answer: (req: { seed: number }) => PlantData | 'fail' | 'hang') {}
  postMessage(msg: { id: number; cancel?: boolean; request?: { seed: number } }) {
    this.sent.push(msg);
    if (msg.cancel || !msg.request) return;
    const a = this.answer(msg.request);
    if (a === 'hang') return;
    setTimeout(() => {
      if (a === 'fail') this.onerror?.({ message: 'boom', preventDefault() {} } as ErrorEvent);
      else this.onmessage?.({ data: { id: msg.id, data: a } } as MessageEvent);
    }, 0);
  }
  terminate() { this.terminated = true; }
}

describe('plantWorker', () => {
  const req = (seed: number, signal = new AbortController().signal): PlantRequest => ({ species: LIME, seed, index: 0, profile: 'mobile', signal });

  it('sends a request without its signal and resolves with the answer; shares requests between its workers', async () => {
    const made: FakeWorker[] = [];
    const pool = plantWorker(() => { const w = new FakeWorker(() => boxData()); made.push(w); return w as unknown as Worker; }, 2);
    const [a, b] = await Promise.all([pool.generate(req(1)), pool.generate(req(2))]);
    expect(plantDataProblem(a)).toBeNull();
    expect(plantDataProblem(b)).toBeNull();
    expect(made.length).toBe(2);
    expect(made.map((w) => w.sent.length)).toEqual([1, 1]);
    const sent = made[0].sent[0] as { request: Record<string, unknown> };
    expect(sent.request.signal).toBeUndefined();
    expect(sent.request.species).toEqual(LIME);
    pool.terminate();
    expect(made.every((w) => w.terminated)).toBe(true);
    expect(await pool.generate(req(3))).toBeNull();
  });

  it('an aborted request resolves with null and tells the worker; a failing worker rejects its requests and is replaced', async () => {
    const made: FakeWorker[] = [];
    let mode: 'hang' | 'fail' = 'hang';
    const pool = plantWorker(() => { const w = new FakeWorker(() => mode); made.push(w); return w as unknown as Worker; });
    const c = new AbortController();
    const p = pool.generate(req(1, c.signal));
    c.abort();
    expect(await p).toBeNull();
    expect(made[0].sent.some((m) => (m as { cancel?: boolean }).cancel)).toBe(true);
    expect(pool.pending).toBe(0);
    mode = 'fail';
    await expect(pool.generate(req(2))).rejects.toThrow(/boom/);
    expect(made.length).toBe(2);
    expect(made[0].terminated).toBe(true);
    pool.terminate();
  });
});

describe('a worker provider asked for several prototypes at once', () => {
  it('has up to `parallel` requests in flight; a main-thread provider one', async () => {
    setPlantCache(null);
    let now = 0, most = 0;
    const waiting: (() => void)[] = [];
    const t = dataProvider({
      seeds: 4, parallel: 3,
      generate: () => new Promise((res) => { now++; most = Math.max(most, now); waiting.push(() => { now--; res(boxData()); }); }),
    });
    undo.push(addPlantProvider(t.provider));
    for (let s = 0; s < 200; s++) slotPrototype(plantSlot(LIME, s)!, LIME);
    for (let k = 0; k < 10; k++) { await new Promise((r) => setTimeout(r, 2)); while (waiting.length) waiting.shift()!(); }
    await whenPlantProvidersIdle();
    expect(most).toBe(3);
    expect(() => addPlantProvider({ ...t.provider, id: 'x', parallel: 9 })).toThrow(/1 to 8/);
  });
});
