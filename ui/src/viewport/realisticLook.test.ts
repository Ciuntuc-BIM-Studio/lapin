import { afterEach, describe, expect, it } from 'vitest';
import type { NodeDto } from '../engine/protocol';
import { drawnOf } from '../shell/renderRealistic';
import { carriesPlants, planSend, type RenderOptions } from '../shell/renderLinks';
import { plantingLook, plantingSignature, prototypeLook } from './realisticLook';
import { addPlantKind, placementOf, plantsOf, prototype, prototypeKey, triangles, type MeshData, type PlantingPlants } from './vegetation';

const reply = (plants: number[]): PlantingPlants => ({
  id: 'P1',
  species: [
    { name: 'Lime', kind: 'broadleaf', color: '#5A9440', height: 9, crown: 6 },
    { name: 'Lawn', kind: 'ground', color: '#7fae4f', height: 0.2, crown: 0.3 },
  ],
  plants,
});

/** Seven numbers a plant (species, x, y, z, height, crown radius, seed), as civil.plantInstances sends them. */
const FIELD = [0, 1, 2, 0.1, 9, 3, 11, 0, 5, 2, 0.2, 8.5, 2.9, 12, 1, 3, 3, 0, 0.2, 0.15, 13, 0, 9, 9, 0.3, 9, 3, 14];

const decode = (b64: string, kind: 'f' | 'u'): Float32Array | Uint32Array => {
  const bytes = Uint8Array.from(atob(b64), (c) => c.charCodeAt(0));
  return kind === 'f' ? new Float32Array(bytes.buffer) : new Uint32Array(bytes.buffer);
};

describe('the realistic look a render link takes (R5)', () => {
  let undo: (() => void) | null = null;
  afterEach(() => { undo?.(); undo = null; });

  it('gives each plant its prototype, place, turn, scale and tint as the view draws it, eleven numbers a plant', () => {
    const r = reply(FIELD);
    const { planting, needs } = plantingLook(r, 'civil.plantInstances', ['soil', 'edge']);
    const plants = plantsOf(r);
    expect(planting.plants).toHaveLength(plants.length * 11);
    expect(planting.keep).toEqual(['edge', 'soil']);
    expect(planting.reply).toBe(r);
    plants.forEach((p, i) => {
      const place = placementOf(p);
      const row = planting.plants.slice(i * 11, i * 11 + 11);
      expect(planting.prototypes[row[0]]).toBe(prototypeKey(p.species.kind, p.species.height, p.species.crown, place.variant, p.species.color));
      expect(planting.species[row[1]].name).toBe(p.species.name);
      expect(row.slice(2, 5)).toEqual([p.x, p.y, p.z]);
      expect(row.slice(5, 10)).toEqual([place.turn, place.scale, ...place.tint]);
      expect(row[10]).toBe(p.seed);
    });
    // One prototype asked for each key, however many plants use it.
    expect(needs.map((n) => n.key)).toEqual(planting.prototypes);
    // The leaves' colour is the species' (lower case), the bark by kind; grass is drawn plain.
    expect(planting.species.find((s) => s.name === 'Lime')).toMatchObject({ leaf: '#5a9440', look: 'foliage', kind: 'broadleaf' });
    expect(planting.species.find((s) => s.name === 'Lawn')).toMatchObject({ look: 'plain', kind: 'ground' });
  });

  it('grows an extension\'s coloured kind white-leaved (the colour is in its geometry) and keyed by its colour', () => {
    undo = addPlantKind('test-flower', { grow: (h, r, level) => prototype('shrub', h, r * 2, 0).levels[level], budget: 4000, leaves: 'plain', coloured: true, small: true });
    const r: PlantingPlants = { id: 'B', species: [{ name: 'Rose', kind: 'test-flower', color: '#D02040', height: 0.6, crown: 0.4 }], plants: [0, 0, 0, 0, 0.6, 0.2, 5] };
    const { planting, needs } = plantingLook(r, 'garden.plantInstances', []);
    expect(planting.species[0]).toMatchObject({ leaf: '#ffffff', look: 'plain' });
    expect(needs[0].key).toContain('#D02040');
    expect(needs[0].colour).toBe('#D02040');
  });

  it('sends a prototype\'s level 0 whole, its bark none for grass', () => {
    const { needs } = plantingLook(reply(FIELD), 'civil.plantInstances', []);
    for (const need of needs) {
      const look = prototypeLook(need);
      const level = prototype(need.kind, need.height, need.crown, need.variant, need.colour).levels[0];
      const check = (enc: NonNullable<typeof look.wood>, m: MeshData) => {
        const n = decode(enc.positions, 'f').length / 3;
        expect(n).toBe(m.positions.length / 3);
        expect(decode(enc.normals, 'f').length).toBe(n * 3);
        expect(decode(enc.uvs, 'f').length).toBe(n * 2);
        expect(decode(enc.colors, 'f').length).toBe(n * 3);
        expect(decode(enc.indices, 'u').length / 3).toBe(triangles(m));
        expect(Array.from(decode(enc.positions, 'f').slice(0, 6))).toEqual(Array.from(m.positions.slice(0, 6)));
      };
      check(look.leaves, level.leaves);
      if (need.kind === 'ground') { expect(look.wood).toBeNull(); expect(look.look).toBe('plain'); }
      else { expect(look.wood).not.toBeNull(); check(look.wood!, level.wood!); expect(look.look).toBe('foliage'); }
    }
  });

  it('fingerprints a planting by its reply and its kept parts, not their order', () => {
    const a = plantingSignature(reply(FIELD), ['soil', 'edge']);
    expect(plantingSignature(reply([...FIELD]), ['edge', 'soil'])).toBe(a);
    const moved = [...FIELD]; moved[1] = 1.5;
    expect(plantingSignature(reply(moved), ['soil', 'edge'])).not.toBe(a);
    expect(plantingSignature(reply(FIELD), ['soil'])).not.toBe(a);
  });

  it('takes a material\'s drawn texture with its colour and size, never over its own image', () => {
    const mat = (props: Record<string, unknown>): NodeDto => ({ id: 'm', type: 'IfcMaterial', name: 'Brick', parentId: null, props } as unknown as NodeDto);
    const nodes = new Map<string, NodeDto>();
    expect(drawnOf(mat({ color: '#B5653A' }), nodes)).toEqual({ kind: 'brick', color: '#b5653a', size: [0.52, 0.52] });
    expect(drawnOf(mat({ color: '#b5653a', textureSize: [1, 0.5] }), nodes)?.size).toEqual([1, 0.5]);
    nodes.set('img', { id: 'img', type: 'LapinImage', name: 'own', parentId: null, props: { data: 'AAAA', mime: 'image/png' } } as unknown as NodeDto);
    expect(drawnOf(mat({ color: '#b5653a', textureImage: 'img' }), nodes)).toBeNull();
    expect(drawnOf({ ...mat({ color: '#ffffff' }), name: 'Mystery' }, new Map())).toBeNull();
  });

  it('a link carries the plants as asked, the realistic ones only in GLB and glTF', () => {
    const options: RenderOptions = { viewId: null, phase: null, origin: 'base', lights: true, cameras: true, sun: false, sunDate: null, sunHour: null, flat: false, live: true, plants: 'simple' };
    const plan = planSend({ available: true, links: [], formats: [], target: 'twinmotion', path: '/p/house.render.glb', newLink: false, options });
    expect(plan.kind === 'create' && plan.args.plants).toBe('simple');
    expect(carriesPlants('glb')).toBe(true);
    expect(carriesPlants('gltf')).toBe(true);
    expect(carriesPlants('fbx')).toBe(false);
  });
});
