import { createHash } from 'node:crypto';
import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../engine/protocol';
import { photoImageId, photoImageOf, photoOf, photoTexturesOn, tintFor } from './photoTextures';
import { defaultSetFor, hdUrl, HD_MAPS, LIBRARY_URL, setOf, TEXTURE_SETS, type TextureSet } from './textureLibrary';
import { hdBlob, hdKey, hdTargets, type MapCache } from './textureHd';

const node = (id: string, type: string, props: Record<string, unknown> = {}, name = id) => ({ id, type, name, props } as unknown as NodeDto);
const project = (on: boolean | undefined) => node('p', 'IfcProject', on === undefined ? {} : { photoTextures: on });
const nodesOf = (...ns: NodeDto[]) => new Map(ns.map((n) => [n.id, n]));

describe('photographed textures out of the box (forum topic 660, item 4)', () => {
  it('are the project\'s choice: on when it says so, off in a project saved before (no mark)', () => {
    expect(photoTexturesOn(nodesOf(project(true)))).toBe(true);
    expect(photoTexturesOn(nodesOf(project(undefined)))).toBe(false);
    expect(photoTexturesOn(nodesOf())).toBe(false);
  });

  it('give each default kind its set, a few names more precise; insulation and the unknown none', () => {
    expect(defaultSetFor('brick', 'Brick')?.id).toBe('Bricks085');
    expect(defaultSetFor('concrete', 'Beton C25/30')?.id).toBe('Concrete034');
    expect(defaultSetFor('plaster', 'Tencuială')?.id).toBe('PaintedPlaster017');
    expect(defaultSetFor('wood', 'Parquet')?.id).toBe('WoodFloor043');
    expect(defaultSetFor('wood', 'Timber cladding')?.id).toBe('WoodSiding009');
    expect(defaultSetFor('earth', 'Soil')?.id).toBe('Ground106');
    expect(defaultSetFor(null, 'Roof tiles')?.id).toBe('RoofingTiles014A');
    expect(defaultSetFor('stone', 'Gravel')?.id).toBe('Gravel022');
    expect(defaultSetFor('insulation', 'Mineral wool')).toBeUndefined();
    expect(defaultSetFor(null, 'Something')).toBeUndefined();
  });

  it('tint a set to the material\'s colour against its mean, at most twice brighter', () => {
    const same = tintFor('#967564', '#967564')!;
    expect(same.r).toBeCloseTo(1, 5);
    expect(same.g).toBeCloseTo(1, 5);
    const yellow = tintFor('#ffff00', '#bebebc')!;
    expect(yellow.r).toBeGreaterThan(1);
    expect(yellow.b).toBe(0);
    expect(tintFor('#ffffff', '#101010')!.r).toBe(2);
    expect(tintFor('#ffffff', undefined)).toBeNull();
  });

  it('show a material without an image of its own as its kind\'s set, tinted, only when the project has them on', () => {
    const brick = node('m', 'IfcMaterial', { color: '#b5523b' }, 'Brick');
    const on = photoOf(brick, nodesOf(project(true), brick), '/')!;
    expect(on.set.id).toBe('Bricks085');
    expect(on.named).toBe(false);
    expect(on.own.id).toBe('photo:Bricks085:color');
    expect(on.own.url).toBe('/textures/ambientcg/Bricks085/Color.jpg');
    expect([on.own.width, on.own.height]).toEqual(on.set.size);
    expect(on.relief.normal?.id).toBe('photo:Bricks085:normal');
    expect(on.relief.bump?.id).toBe('photo:Bricks085:height');
    expect(on.tint).not.toBeNull();
    // Off (a project saved before): its drawn texture, as it always showed.
    expect(photoOf(brick, nodesOf(project(false), brick))).toBeNull();
    // Texture none, or an image of its own: no photograph.
    const none = node('n', 'IfcMaterial', { texture: 'none' }, 'Brick');
    expect(photoOf(none, nodesOf(project(true), none))).toBeNull();
    const img = node('i', 'IfcImage', { mime: 'image/png', data: 'AAAA' });
    const own = node('o', 'IfcMaterial', { textureImage: 'i' }, 'Brick');
    expect(photoOf(own, nodesOf(project(true), own, img))).toBeNull();
  });

  it('show a set a material names without images as it is, whatever the project says', () => {
    const named = node('m', 'IfcMaterial', { textureSet: 'ambientcg/Tiles107', textureSize: [0.5, 0.5], color: '#ff0000' }, 'Anything');
    const p = photoOf(named, nodesOf(project(false), named))!;
    expect(p.set.id).toBe('Tiles107');
    expect(p.named).toBe(true);
    expect(p.tint).toBeNull();
    expect([p.own.width, p.own.height]).toEqual([0.5, 0.5]);
  });

  it('name each shown map by set and map, and read the name back', () => {
    const s = TEXTURE_SETS[0];
    expect(photoImageOf(photoImageId(s, 'roughness'))).toEqual({ set: s.id, map: 'roughness' });
    expect(photoImageOf('some-image-id')).toBeNull();
  });
});

describe('the library\'s higher resolution, on demand (decision 5084)', () => {
  it('has every set at 2K (colour, normal, roughness) under lapinbim.com, with its hashes', () => {
    expect(LIBRARY_URL).toBe('https://lapinbim.com/library/textures/');
    for (const s of TEXTURE_SETS) {
      expect(s.hd?.res, s.id).toBe('2k');
      for (const m of HD_MAPS) expect(s.hd?.files[m]?.sha256, `${s.id} ${m}`).toMatch(/^[0-9a-f]{64}$/);
      expect(hdUrl(s, 'color')).toBe(`https://lapinbim.com/library/textures/${s.id}/2k/Color.jpg`);
    }
  });

  const fake = (bytes: Uint8Array): TextureSet => ({
    ...TEXTURE_SETS[0], id: `Fake${bytes.length}`,
    hd: { res: '2k', files: { color: { path: 'Fake/2k/Color.jpg', bytes: bytes.length, sha256: createHash('sha256').update(bytes).digest('hex') } } },
  });
  const memory = (): MapCache & { map: Map<string, Blob> } => {
    const map = new Map<string, Blob>();
    return { map, get: async (k) => map.get(k) ?? null, put: async (k, b) => { map.set(k, b); } };
  };

  it('fetches a map once, checks it against its hash and keeps it; from the cache the next time', async () => {
    const bytes = new Uint8Array([1, 2, 3, 4, 5]);
    const s = fake(bytes);
    const cache = memory();
    let calls = 0;
    const ok = (async () => { calls++; return new Response(bytes); }) as unknown as typeof fetch;
    const blob = await hdBlob(s, 'color', ok, cache);
    expect(blob?.size).toBe(5);
    expect(cache.map.has(hdKey(s, 'color'))).toBe(true);
    await hdBlob(s, 'color', ok, cache);
    expect(calls).toBe(1);
    // No map at that resolution: nothing fetched.
    expect(await hdBlob(s, 'normal', ok, cache)).toBeNull();
  });

  it('refuses a file that is not the registered one, and an offline fetch: the shipped map stays', async () => {
    const s = fake(new Uint8Array([9, 9, 9]));
    const wrong = (async () => new Response(new Uint8Array([1, 1, 1]))) as unknown as typeof fetch;
    expect(await hdBlob(s, 'color', wrong, memory())).toBeNull();
    const offline = (async () => { throw new TypeError('Failed to fetch'); }) as unknown as typeof fetch;
    expect(await hdBlob(s, 'color', offline, null)).toBeNull();
  });

  it('knows which shown images are which set\'s maps: the photographed defaults and the images copied from a named set', () => {
    const mat = node('m', 'IfcMaterial', { textureSet: 'ambientcg/Concrete034', textureImage: 'img1', normalImage: 'img2', aoImage: 'img3' });
    const t = hdTargets(['photo:Bricks085:color', 'photo:Bricks085:ao', 'img1', 'img2', 'img3', 'other'], nodesOf(mat));
    expect(t.get('photo:Bricks085:color')).toEqual({ set: setOf('ambientcg/Bricks085'), map: 'color' });
    expect(t.has('photo:Bricks085:ao')).toBe(false);
    expect(t.get('img1')?.map).toBe('color');
    expect(t.get('img2')?.map).toBe('normal');
    expect(t.has('img3')).toBe(false);
    expect(t.has('other')).toBe(false);
  });
});
