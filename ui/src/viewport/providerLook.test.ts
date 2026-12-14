import { afterEach, describe, expect, it } from 'vitest';
import * as THREE from 'three';
import { meshOf, ownLook, pictureOf, providerLook } from './providerLook';
import { plantingLook } from './realisticLook';
import { addPlantProvider, plantSlot, readyOf, slotPrototype, whenPlantProvidersIdle } from './plantProviders';
import { memoryPlantCache, setPlantCache } from './plantCache';
import type { PlantData } from './plantData';
import type { PlantSpecies } from './vegetation';

const LIME: PlantSpecies = { name: 'Lime (Tilia)', latin: 'Tilia cordata', type: 'tree', kind: 'broadleaf', color: '#4f8a3a', height: 9, crown: 6 };

const f32 = (b: string) => { const u = Uint8Array.from(atob(b), (c) => c.charCodeAt(0)); return new Float32Array(u.buffer); };
const u32 = (b: string) => { const u = Uint8Array.from(atob(b), (c) => c.charCodeAt(0)); return new Uint32Array(u.buffer); };

/** A provider's plant: a crown box 4 high from y = 2 and a trunk, Y up, 2×2 pictures whose rows tell apart. */
function data(): PlantData {
  const geo = (w: number, h: number, y0: number) => {
    const g = new THREE.BoxGeometry(w, h, w).translate(0, y0 + h / 2, 0);
    return { attributes: { position: { array: g.getAttribute('position').array as Float32Array, itemSize: 3 }, normal: { array: g.getAttribute('normal').array as Float32Array, itemSize: 3 }, uv: { array: g.getAttribute('uv').array as Float32Array, itemSize: 2 } }, index: new Uint32Array(g.getIndex()!.array) };
  };
  const pic = () => ({ width: 2, height: 2, data: new Uint8Array([1, 1, 1, 255, 2, 2, 2, 255, 9, 9, 9, 255, 8, 8, 8, 255]) });
  return {
    up: 'y', ownColour: true,
    levels: [{ parts: [{ role: 'leaves', geometry: geo(2, 4, 2), material: 'leaf' }, { role: 'wood', geometry: geo(0.2, 2, 0), material: 'bark' }] }],
    materials: { leaf: { textures: { albedo: pic(), normal: pic(), orm: pic() } }, bark: { textures: { albedo: pic() } } },
  };
}

afterEach(() => setPlantCache(undefined));

describe('a plant provider’s prototype in the render bridge’s file (S6)', () => {
  it('goes in the plant’s frame (its fix: Z up, its foot at the origin, the species’ height), its colours white, its normals turned', () => {
    const d = data();
    const fix = readyOf({ up: 'y', levels: [{ parts: [{ geometry: new THREE.BoxGeometry(2, 4, 2).translate(0, 4, 0), material: new THREE.MeshBasicMaterial() }, { geometry: new THREE.BoxGeometry(0.2, 2, 0.2).translate(0, 1, 0), material: new THREE.MeshBasicMaterial() }] }] }, LIME)!.fix;
    const m = meshOf(d.levels[0]!.parts.map((p) => p.geometry), fix)!;
    const pos = f32(m.positions);
    let lo = Infinity, hi = -Infinity;
    for (let i = 2; i < pos.length; i += 3) { lo = Math.min(lo, pos[i]); hi = Math.max(hi, pos[i]); }
    expect(lo).toBeCloseTo(0, 5);
    expect(hi).toBeCloseTo(LIME.height, 5);
    expect([...f32(m.colors)].every((c) => c === 1)).toBe(true);
    // A face looking up the provider's +Y looks up Lapin's +Z.
    const nor = f32(m.normals);
    expect(Math.max(...Array.from({ length: nor.length / 3 }, (_, i) => nor[i * 3 + 2]))).toBeCloseTo(1, 5);
    // Both parts in one mesh, their indices following on.
    expect(u32(m.indices).length).toBe(72);
    expect(Math.max(...u32(m.indices))).toBe(pos.length / 3 - 1);
  });

  it('turns a picture’s rows top first, as the engine’s PNG takes them', () => {
    const p = pictureOf({ width: 2, height: 2, data: new Uint8Array([1, 1, 1, 255, 2, 2, 2, 255, 9, 9, 9, 255, 8, 8, 8, 255]) })!;
    expect([...Uint8Array.from(atob(p.rgba), (c) => c.charCodeAt(0))].slice(0, 4)).toEqual([9, 9, 9, 255]);
    expect(pictureOf(undefined)).toBeNull();
  });

  it('carries its own pictures per part, its leaves’ cut and whether it keeps its own colours', () => {
    const look = ownLook('pp|x|Lime|0|mobile', data(), new THREE.Matrix4(), 0.43)!;
    expect(look.look).toBe('own');
    expect(look.ownColour).toBe(true);
    expect(Object.keys(look.skins!.leaves!).sort()).toEqual(['albedo', 'cutoff', 'normal', 'orm']);
    expect(look.skins!.leaves!.cutoff).toBe(0.43);
    expect(Object.keys(look.skins!.wood!)).toEqual(['albedo']);
    expect(look.wood).not.toBeNull();
  });

  it('is read back from the cache for a ready prototype; a plant whose provider has none goes as Lapin’s own', async () => {
    setPlantCache(memoryPlantCache());
    const remove = addPlantProvider({ id: 'test.look', version: '1', seeds: 1, accepts: (s) => s.kind === 'broadleaf', generate: async () => data() });
    try {
      const slot = plantSlot(LIME, 5)!;
      expect(await providerLook(slot, LIME)).toBeNull();
      slotPrototype(slot, LIME);
      await whenPlantProvidersIdle();
      const look = (await providerLook(slot, LIME))!;
      expect(look.key).toBe(slot.key);
      expect(look.look).toBe('own');
      // The planting's plants take the provider's key where the resolver gives it, and need nothing of Lapin's then.
      const reply = { id: 'z', species: [{ name: LIME.name, kind: 'broadleaf', color: LIME.color, height: 9, crown: 6, latin: LIME.latin, type: 'tree' }], plants: [0, 1, 2, 0, 9, 3, 5, 0, 8, 2, 0, 9, 3, 6] };
      const own = plantingLook(reply, 'civil.plantInstances', [], () => slot.key);
      expect(own.planting.prototypes).toEqual([slot.key]);
      expect(own.needs).toEqual([]);
      const plain = plantingLook(reply, 'civil.plantInstances', []);
      expect(plain.needs.length).toBeGreaterThan(0);
    } finally { remove(); await whenPlantProvidersIdle(); }
  });
});

describe('a provider prototype’s tangents (S6)', () => {
  it('are sent for its normal map: four a vertex, unit, the handedness ±1, turned with the prototype', () => {
    const d = data();
    const fix = new THREE.Matrix4().makeRotationX(Math.PI / 2);
    const m = meshOf(d.levels[0]!.parts.map((p) => p.geometry), fix)!;
    const t = f32(m.tangents!);
    const n = f32(m.positions).length / 3;
    expect(t.length).toBe(n * 4);
    for (let i = 0; i < n; i++) {
      expect(Math.hypot(t[i * 4], t[i * 4 + 1], t[i * 4 + 2])).toBeCloseTo(1, 4);
      expect(Math.abs(t[i * 4 + 3])).toBe(1);
    }
    // A box's top face (the provider's +Y, Lapin's +Z after the turn): its tangent along the box's u, in the horizontal plane.
    const nor = f32(m.normals);
    const top = Array.from({ length: n }, (_, i) => i).find((i) => nor[i * 3 + 2] > 0.99)!;
    expect(Math.abs(t[top * 4 + 2])).toBeLessThan(1e-5);
  });
});
