import { afterEach, describe, expect, it, vi } from 'vitest';
import * as THREE from 'three';

// The light loop as three ships it, read before Lapin's additions go in (as a library that copies it when it loads finds it).
const STOCK_LOOP = THREE.ShaderChunk.lights_fragment_begin;

import { addPlantProvider, DEFAULT_SEEDS, plantProfile, plantProviders, plantSlot, readyOf, setPlantProfile, tracerMaterialOf, whenPlantProvidersIdle, type PlantPrototype, type PlantProvider, type PlantRequest } from './plantProviders';
import { adoptLighting, installRoomLight, lightsInShader, patchLightsBegin } from './roomLight3d';
import { VegetationLayer } from './vegetation3d';
import { plantsOf, type PlantInstance, type PlantSpecies } from './vegetation';

const LIME: PlantSpecies = { name: 'Lime (Tilia)', latin: 'Tilia cordata', type: 'tree', kind: 'broadleaf', color: '#4f8a3a', height: 9, crown: 6 };
const BOX: PlantSpecies = { name: 'Boxwood (Buxus)', latin: 'Buxus sempervirens', type: 'bush', kind: 'hedge', color: '#3d7a3f', height: 0.8, crown: 0.8 };

/** A test provider's prototype: a box `h` high, Y up, its foot at y = 2 (to be brought down), with a crown and a trunk. */
function boxTree(h = 4): PlantPrototype {
  const crown = new THREE.BoxGeometry(2, h, 2).translate(0, 2 + h / 2, 0);
  const trunk = new THREE.BoxGeometry(0.2, 2, 0.2).translate(0, 2, 0);
  const metal = new THREE.MeshStandardMaterial({ color: '#ffffff', metalness: 1, map: new THREE.Texture() });
  return {
    up: 'y',
    levels: [{ parts: [{ geometry: crown, material: metal, role: 'leaves' }, { geometry: trunk, material: new THREE.MeshStandardMaterial(), role: 'wood' }] }],
  };
}

/** A provider of box trees for broadleaves, answering each prototype when `release` is called (or at once). */
function testProvider(opts: { manual?: boolean; seeds?: number; fail?: boolean } = {}) {
  const asked: PlantRequest[] = [];
  const waiting: (() => void)[] = [];
  const given: PlantPrototype[] = [];
  const provider: PlantProvider = {
    id: 'test.boxes',
    seeds: opts.seeds,
    accepts: (s) => s.kind === 'broadleaf',
    prototype: (req) => {
      asked.push(req);
      if (opts.fail) return Promise.reject(new Error('no tree today'));
      const p = boxTree();
      given.push(p);
      if (!opts.manual) return Promise.resolve(p);
      return new Promise((res) => waiting.push(() => res(p)));
    },
    dispose: vi.fn(),
  };
  return { provider, asked, given, release: () => { while (waiting.length) waiting.shift()!(); } };
}

const CAM = { kind: 'perspective' as const, eye: [0, -60, 10] as const, fovDeg: 50, heightPx: 900 };

function plants(n: number, species = LIME): PlantInstance[] {
  return Array.from({ length: n }, (_, i) => ({ node: 'p1', species, x: i * 8, y: 0, z: 0, h: species.height, r: species.crown / 2, seed: 100 + i }));
}

const geometriesIn = (layer: VegetationLayer) => {
  const out = new Set<THREE.BufferGeometry>();
  for (const c of layer.group.children) { const m = c as THREE.InstancedMesh; if (m.count > 0) out.add(m.geometry); }
  return out;
};

let undo: (() => void)[] = [];
afterEach(async () => { for (const u of undo.reverse()) u(); undo = []; await whenPlantProvidersIdle(); if (plantProfile() !== 'mobile') setPlantProfile('mobile'); });

describe('the plant providers’ registry (SDK 1.5)', () => {
  it('refuses a provider without an id, accepts() or prototype(), a second with the same id, or a seed count out of range', () => {
    expect(() => addPlantProvider({} as PlantProvider)).toThrow(/id/);
    expect(() => addPlantProvider({ id: 'x', accepts: () => true } as unknown as PlantProvider)).toThrow(/prototype/);
    const t = testProvider();
    undo.push(addPlantProvider(t.provider));
    expect(() => addPlantProvider({ ...t.provider })).toThrow(/already/);
    expect(() => addPlantProvider({ ...t.provider, id: 'other', seeds: 40 })).toThrow(/1 to 16/);
    expect(plantProviders()).toEqual(['test.boxes']);
  });

  it('gives a species a few prototypes (4 by default), each plant one by its seed, the same one every time', () => {
    const t = testProvider();
    undo.push(addPlantProvider(t.provider));
    expect(plantSlot(BOX, 1)).toBeNull();
    const keys = new Set<string>(), seeds = new Set<number>();
    for (let s = 0; s < 400; s++) { const slot = plantSlot(LIME, s)!; keys.add(slot.key); seeds.add(slot.seed); }
    expect(keys.size).toBe(DEFAULT_SEEDS);
    expect(seeds.size).toBe(DEFAULT_SEEDS);
    expect(plantSlot(LIME, 7)).toEqual(plantSlot(LIME, 7));
    // The profile is part of the key: Mobile by default.
    expect(plantSlot(LIME, 7)!.key).toMatch(/\|mobile$/);
  });

  it('takes the seed count the provider asks for', () => {
    const t = testProvider({ seeds: 2 });
    undo.push(addPlantProvider(t.provider));
    expect(new Set(Array.from({ length: 200 }, (_, s) => plantSlot(LIME, s)!.key)).size).toBe(2);
  });

  it('puts a prototype in Lapin’s frame: turned Z up, its near level the species’ height, its foot at the origin', () => {
    const ready = readyOf(boxTree(4), LIME)!;
    expect(ready.levels[1]).toBe(ready.levels[0]);
    expect(ready.levels[2]).toBeNull();
    const box = new THREE.Box3();
    for (const p of ready.levels[0].parts) { p.geometry.computeBoundingBox(); box.union(p.geometry.boundingBox!.clone().applyMatrix4(ready.fix)); }
    expect(box.min.z).toBeCloseTo(0, 6);
    expect(box.max.z).toBeCloseTo(LIME.height, 6);
    expect(box.max.y - box.min.y).toBeCloseTo(2 * LIME.height / 5, 6);
    expect(readyOf({ levels: [] }, LIME)).toBeNull();
    expect(readyOf({ levels: [{ parts: [{ geometry: new THREE.BufferGeometry(), material: new THREE.MeshBasicMaterial() }] }] }, LIME)).toBeNull();
  });

  it('gives the path tracer a plain stand-in: its colour and picture, never metal, leaves alpha-cut and both sides', () => {
    const src = new THREE.MeshStandardMaterial({ color: '#88aa66', metalness: 1, map: new THREE.Texture(), metalnessMap: new THREE.Texture() });
    const t = tracerMaterialOf(src, 'leaves');
    expect(t.metalness).toBe(0);
    expect(t.metalnessMap).toBeNull();
    expect(t.map).toBe(src.map);
    expect(t.alphaTest).toBe(0.5);
    expect(t.side).toBe(THREE.DoubleSide);
    expect(t.color.getHexString()).toBe('88aa66');
    expect(tracerMaterialOf(src, 'leaves')).toBe(t);
    expect(tracerMaterialOf(new THREE.MeshStandardMaterial({ metalness: 1 }), 'wood').alphaTest).toBe(0);
  });
});

describe('a provider’s plants in the vegetation layer', () => {
  it('draws Lapin’s own first, swaps the provider’s in when ready, and frames are never held', async () => {
    const t = testProvider({ manual: true });
    undo.push(addPlantProvider(t.provider));
    const layer = new VegetationLayer();
    undo.push(() => layer.dispose());
    const changed = vi.fn();
    layer.onChange = changed;
    layer.set('p1', [...plants(12), ...plants(3, BOX)]);
    expect(layer.relevel(CAM)).toBe(true);
    expect(layer.last.provided).toBe(0);
    const own = geometriesIn(layer);
    // Asked in the background, one at a time: nothing yet.
    expect(t.asked.length).toBe(0);
    await new Promise((r) => setTimeout(r, 5));
    expect(t.asked.length).toBe(1);
    expect(t.asked[0].species).toMatchObject({ name: 'Lime (Tilia)', latin: 'Tilia cordata', type: 'tree', height: 9, crown: 6, color: '#4f8a3a' });
    expect(t.asked[0].profile).toBe('mobile');
    // Answered one by one until every prototype the plants take is ready.
    for (let k = 0; k < 2 * DEFAULT_SEEDS; k++) { t.release(); await new Promise((r) => setTimeout(r, 3)); }
    await whenPlantProvidersIdle();
    expect(changed).toHaveBeenCalled();
    expect(layer.relevel(CAM)).toBe(true);
    expect(t.asked.length).toBeLessThanOrEqual(DEFAULT_SEEDS);
    // The broadleaves are the provider's now (near and middle levels); the boxwoods Lapin's own.
    const now = geometriesIn(layer);
    const providers = new Set(t.given.flatMap((p) => p.levels[0]!.parts.map((x) => x.geometry)));
    expect([...now].some((g) => providers.has(g))).toBe(true);
    expect(layer.last.provided).toBeGreaterThan(0);
    expect(layer.last.provided).toBeLessThanOrEqual(12);
    expect(own.size).toBeGreaterThan(0);
    // Instanced by prototype: no more batches than prototypes × levels × parts, whatever the number of plants.
    expect(layer.last.batches).toBeLessThanOrEqual(3 * DEFAULT_SEEDS * 3);
  });

  it('places the provider’s instances as Lapin’s, its fix applied: turned about Z, scaled by the plant', async () => {
    const t = testProvider();
    undo.push(addPlantProvider(t.provider));
    const layer = new VegetationLayer();
    undo.push(() => layer.dispose());
    const one: PlantInstance = { node: 'p1', species: LIME, x: 5, y: 7, z: 1, h: 18, r: 6, seed: 3 };
    layer.set('p1', [one]);
    layer.relevel(CAM);
    await whenPlantProvidersIdle();
    layer.relevel(CAM);
    const mesh = layer.group.children.find((c) => (c as THREE.InstancedMesh).count > 0 && t.given.some((p) => p.levels[0]!.parts[0].geometry === (c as THREE.InstancedMesh).geometry)) as THREE.InstancedMesh;
    expect(mesh).toBeTruthy();
    const m = new THREE.Matrix4();
    mesh.getMatrixAt(0, m);
    mesh.geometry.computeBoundingBox();
    const box = mesh.geometry.boundingBox!.clone().applyMatrix4(m);
    // Twice the species' height (18 m against 9 m), standing on its point: the tree's top at 1 + 18 m, its crown from a fifth
    // of the way up (the trunk's foot at 1 m).
    expect(box.max.z).toBeCloseTo(19, 5);
    expect(box.min.z).toBeCloseTo(1 + 18 / 5, 5);
  });

  it('keeps Lapin’s own far cards unless the provider gives a far level', async () => {
    const t = testProvider();
    undo.push(addPlantProvider(t.provider));
    const layer = new VegetationLayer();
    undo.push(() => layer.dispose());
    layer.set('p1', plants(4));
    const far = { kind: 'perspective' as const, eye: [0, -3000, 10] as const, fovDeg: 50, heightPx: 900 };
    layer.relevel(far);
    await whenPlantProvidersIdle();
    layer.relevel(far);
    expect(layer.last.levels[2]).toBe(4);
    const drawn = geometriesIn(layer);
    const providers = new Set(t.given.flatMap((p) => p.levels[0]!.parts.map((x) => x.geometry)));
    expect([...drawn].some((g) => providers.has(g))).toBe(false);
  });

  it('gives the path tracer the stand-ins, in the species’ colour unless the prototype keeps its own', async () => {
    const t = testProvider();
    undo.push(addPlantProvider(t.provider));
    const layer = new VegetationLayer();
    undo.push(() => layer.dispose());
    layer.group.visible = true;
    layer.set('p1', plants(2));
    layer.relevel(CAM);
    await whenPlantProvidersIdle();
    layer.relevel(CAM);
    const traced = layer.traceInstances();
    const leaves = traced.filter((x) => (x.material as THREE.MeshStandardMaterial).userData.plantTracer && x.material.userData.foliage);
    expect(leaves.length).toBe(2);
    for (const x of leaves) {
      expect((x.material as THREE.MeshStandardMaterial).metalness).toBe(0);
      expect(x.colour).not.toBeNull();
    }
  });

  it('a failing provider leaves Lapin’s own plants, and says so once per prototype', async () => {
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    const t = testProvider({ fail: true });
    undo.push(addPlantProvider(t.provider));
    const layer = new VegetationLayer();
    undo.push(() => layer.dispose());
    layer.set('p1', plants(6));
    layer.relevel(CAM);
    await whenPlantProvidersIdle();
    layer.relevel(CAM);
    await whenPlantProvidersIdle();
    expect(layer.last.provided).toBe(0);
    expect(warn.mock.calls.length).toBe(t.asked.length);
    warn.mockRestore();
  });

  it('taken out: Lapin’s own plants again, everything the provider gave disposed, its dispose() called', async () => {
    const t = testProvider();
    const remove = addPlantProvider(t.provider);
    const layer = new VegetationLayer();
    undo.push(() => layer.dispose());
    layer.set('p1', plants(8));
    layer.relevel(CAM);
    await whenPlantProvidersIdle();
    layer.relevel(CAM);
    expect(layer.last.provided).toBeGreaterThan(0);
    const disposed = new Set<unknown>();
    for (const p of t.given) for (const part of p.levels[0]!.parts) {
      part.geometry.addEventListener('dispose', () => disposed.add(part.geometry));
      part.material.addEventListener('dispose', () => disposed.add(part.material));
    }
    remove();
    remove();
    expect(t.provider.dispose).toHaveBeenCalledTimes(1);
    expect(disposed.size).toBe(t.given.length * 4);
    // Its meshes left the view at once (before the next frame), and the next frame draws Lapin's own.
    const left = new Set(t.given.flatMap((p) => p.levels[0]!.parts.map((x) => x.geometry)));
    expect(layer.group.children.some((c) => left.has((c as THREE.InstancedMesh).geometry))).toBe(false);
    layer.relevel(CAM);
    expect(layer.last.provided).toBe(0);
    expect(layer.last.plants).toBe(8);
  });

  it('another profile: prototypes let go of and asked for again in it', async () => {
    const t = testProvider();
    undo.push(addPlantProvider(t.provider));
    const layer = new VegetationLayer();
    undo.push(() => layer.dispose());
    layer.set('p1', plants(1));
    layer.relevel(CAM);
    await whenPlantProvidersIdle();
    setPlantProfile('game');
    layer.relevel(CAM);
    await whenPlantProvidersIdle();
    expect(t.asked.map((a) => a.profile)).toEqual(['mobile', 'game']);
    expect(t.asked[0].signal.aborted).toBe(true);
    expect(() => setPlantProfile('ultra' as 'game')).toThrow(/profile/);
  });

  it('reads the Latin name and type the engine sends with a species', () => {
    const [p] = plantsOf({ id: 'z', species: [{ name: 'Lime (Tilia)', kind: 'broadleaf', color: '#4f8a3a', height: 9, crown: 6, latin: 'Tilia cordata', type: 'tree' }], plants: [0, 1, 2, 0, 9, 3, 5] });
    expect(p.species.latin).toBe('Tilia cordata');
    expect(p.species.type).toBe('tree');
    const [q] = plantsOf({ id: 'z', species: [{ name: 'X', kind: 'broadleaf', color: '#4f8a3a', height: 9, crown: 6 }], plants: [0, 1, 2, 0, 9, 3, 5] });
    expect('latin' in q.species).toBe(false);
  });
});

describe('a provider’s materials with Lapin’s lighting', () => {
  it('a light loop copied before Lapin’s additions gets them; one that includes the chunk or has them is left as it is', () => {
    expect(STOCK_LOOP).not.toContain('lapinSkyKeep');
    expect(installRoomLight()).toBe(true);
    // A TreeGen-like copy: the loop edited (its leaves' transmitted light before RE_Direct), pasted in place of the include.
    const edited = STOCK_LOOP.replace(/(getDirectionalLightInfo\([\s\S]*?)(RE_Direct\()/, '$1 reflectedLight.directDiffuse += vec3( 0.0 );\n$2');
    const fragment = `#include <common>\n#include <lights_pars_begin>\nvoid main() {\n${edited}\n#include <lights_fragment_end>\n}`;
    const out = lightsInShader(fragment);
    expect(out).toContain('float lapinSkyKeep = 1.0;');
    expect(out).toContain('#define LAPIN_LIGHTS');
    expect(out.split('lapinInBox( lapinWorld, lapinPointLo[ i ]').length).toBe(2);
    expect(out).toContain('lapinRoomIrradiance');
    expect(out).toContain('reflectedLight.directDiffuse += vec3( 0.0 );');
    expect(lightsInShader(out)).toBe(out);
    const own = '#include <lights_pars_begin>\nvoid main() {\n#include <lights_fragment_begin>\n}';
    expect(lightsInShader(own)).toBe(own);
    // Without three's light declarations (a shader of its own) nothing is added: lapinInBox would not be declared.
    expect(lightsInShader(edited)).toBe(edited);
    expect(patchLightsBegin('void main() {}')).toBeNull();
    // The end chunk reads lapinSkyKeep only after Lapin's own loop: a copy left as it is still compiles.
    expect(THREE.ShaderChunk.lights_fragment_end).toContain('defined( LAPIN_LIGHTS )');
  });

  it('an adopted material runs its own hook, then Lapin’s, even when its library sets another later; its program key stays its own', () => {
    installRoomLight();
    const m = new THREE.MeshStandardMaterial();
    m.onBeforeCompile = (s) => { s.fragmentShader = s.fragmentShader.replace('#include <lights_fragment_begin>', STOCK_LOOP); };
    m.customProgramCacheKey = () => 'its-own';
    adoptLighting(m);
    adoptLighting(m);
    const shader = { fragmentShader: '#include <lights_pars_begin>\nvoid main() {\n#include <lights_fragment_begin>\n}', vertexShader: '', uniforms: {} } as unknown as THREE.WebGLProgramParametersWithUniforms;
    m.onBeforeCompile(shader, {} as THREE.WebGLRenderer);
    expect(shader.fragmentShader).toContain('float lapinSkyKeep = 1.0;');
    expect(m.customProgramCacheKey()).toBe('its-own|lapin-lights');
    // Its library sets another hook (TreeGen's wind): still followed by Lapin's.
    m.onBeforeCompile = (s) => { s.fragmentShader = s.fragmentShader.replace('#include <lights_fragment_begin>', `// wind\n${STOCK_LOOP}`); };
    const again = { fragmentShader: '#include <lights_pars_begin>\nvoid main() {\n#include <lights_fragment_begin>\n}' } as unknown as THREE.WebGLProgramParametersWithUniforms;
    m.onBeforeCompile(again, {} as THREE.WebGLRenderer);
    expect(again.fragmentShader).toContain('// wind');
    expect(again.fragmentShader).toContain('float lapinSkyKeep = 1.0;');
    // Two adopted materials with the default key (their hooks' text) never share a program.
    const a = new THREE.MeshStandardMaterial(), b = new THREE.MeshStandardMaterial();
    a.onBeforeCompile = (s) => { s.defines = { A: 1 }; };
    b.onBeforeCompile = (s) => { s.defines = { B: 1 }; };
    adoptLighting(a); adoptLighting(b);
    expect(a.customProgramCacheKey()).not.toBe(b.customProgramCacheKey());
  });
});

describe('levels and budgets with a provider (S3)', () => {
  it('chooseLevels takes a provider’s plant’s own sizes on screen, and passes over a step that saves nothing', async () => {
    const { chooseLevels, levelOf } = await import('./vegetation');
    const px = [150, 150, 60];
    const kinds = ['broadleaf', 'broadleaf', 'broadleaf'];
    // Plant 1 a provider’s in Game (near from 180 px): its middle level at 150 px; plant 0 Lapin’s, near.
    const t = (i: number) => (i === 1 ? [180, 34] : null);
    expect([...chooseLevels(px, kinds, () => 10, 1e9, t)]).toEqual([0, 1, levelOf('broadleaf', 60)]);
    // A middle level as heavy as the near one (the provider gave none): over the budget, it goes to the far cards.
    const cost = (_: number, l: number) => (l < 2 ? 1000 : 10);
    expect([...chooseLevels([500, 400], kinds, cost, 1500)]).toEqual([0, 2]);
  });

  it('holds a site of a provider’s heavy plants to the profile’s budget, Lapin’s far cards beyond', async () => {
    const { PROFILE_TRIANGLES, prototype, triangles } = await import('./vegetation');
    // Lapin's far cards are always drawn (the last level): the most a far plant costs.
    const farMost = Math.max(...[0, 1, 2, 3].map((v) => { const l = prototype('broadleaf', 9, 6, v, LIME.color).levels[2]; return triangles(l.wood) + triangles(l.leaves); }));
    // A heavy prototype: a sphere of ~20k triangles.
    const heavy = (): PlantPrototype => ({ up: 'y', levels: [{ parts: [{ geometry: new THREE.SphereGeometry(2, 100, 100).translate(0, 3, 0), material: new THREE.MeshStandardMaterial(), role: 'leaves' }] }] });
    const provider: PlantProvider = { id: 'test.heavy', accepts: (s) => s.kind === 'broadleaf', prototype: async () => heavy() };
    undo.push(addPlantProvider(provider));
    const layer = new VegetationLayer();
    undo.push(() => layer.dispose());
    // 400 trees in a 20 × 20 grid 8 m apart, seen from near one corner.
    const many: PlantInstance[] = Array.from({ length: 400 }, (_, i) => ({ node: 'p1', species: LIME, x: (i % 20) * 8, y: Math.floor(i / 20) * 8, z: 0, h: 9, r: 3, seed: i }));
    layer.set('p1', many);
    const cam = { kind: 'perspective' as const, eye: [-10, -10, 6] as const, fovDeg: 50, heightPx: 900 };
    layer.relevel(cam);
    await whenPlantProvidersIdle();
    layer.relevel(cam);
    expect(layer.last.provided).toBeGreaterThan(0);
    const per = 19_800;
    expect(layer.last.triangles).toBeLessThanOrEqual(PROFILE_TRIANGLES.mobile + per + layer.last.levels[2] * farMost);
    expect(layer.last.triangles).toBeGreaterThan(PROFILE_TRIANGLES.mobile / 2);
    expect(layer.last.levels[2]).toBeGreaterThan(0);
    // Game: a larger budget, so at least as many plants in detail.
    const mobileNear = layer.last.levels[0] + layer.last.levels[1];
    setPlantProfile('game');
    layer.relevel(cam);
    await whenPlantProvidersIdle();
    layer.relevel(cam);
    expect(layer.last.triangles).toBeLessThanOrEqual(PROFILE_TRIANGLES.game + per + layer.last.levels[2] * farMost);
    expect(layer.last.levels[0] + layer.last.levels[1]).toBeGreaterThanOrEqual(mobileNear);
  });
});
