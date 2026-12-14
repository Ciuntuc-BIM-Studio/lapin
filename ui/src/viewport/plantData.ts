/**
 * A plant provider's prototype as plain data (SDK 1.5, docs/plan-plant-providers.md S2): typed arrays and numbers only, so a
 * provider can grow it in a Web Worker and hand it over as transferables (nothing generated on the main thread), Lapin can
 * keep it in its IndexedDB cache (plantCache.ts) and write it to the render bridge's GLB (S6) without the library.
 *
 * - `levels`: near, middle (optional), far (optional), each of parts: a role, a geometry (its attributes by three's names:
 *   position, normal, uv, color and any of the library's own, and an index) and the name of its material.
 * - `materials`: by name, each with its pictures (albedo, normal, orm: glTF's packing, occlusion red, roughness green, metalness
 *   blue) as RGBA8 pixels, and plain parameters.
 * - `extra`: anything else the provider's `build` needs (structured-cloneable), never read by Lapin.
 *
 * `hydratePlantData` turns it into three.js geometries and textures on the main thread (cheap: no generation, only copies the
 * GPU takes); the provider's `build` makes its own materials of them, or Lapin's `standardPrototype` makes plain PBR ones.
 * The pictures' copies in memory are let go of once the GPU has them (`freeAfterUpload`): the cache holds them, and a new view
 * asks for them again (plantProviders.ts, attachPlantRenderer).
 */

import * as THREE from 'three';
import type { PlantPrototype } from './plantProviders';

export type PlantArray = Float32Array | Uint8Array | Uint8ClampedArray | Int8Array | Uint16Array | Int16Array | Uint32Array;

/** A geometry's attribute: its numbers, how many a vertex has, whether integers read as 0–1. */
export interface PlantAttributeData { array: PlantArray; itemSize: number; normalized?: boolean }
export interface PlantGeometryData { attributes: Record<string, PlantAttributeData>; index?: Uint16Array | Uint32Array }

/** A picture: RGBA8 pixels, `width × height`, with its own smaller copies when it has them (leaves' alpha kept in them). */
export interface PlantTextureData {
  width: number;
  height: number;
  data: Uint8Array | Uint8ClampedArray;
  mipmaps?: { width: number; height: number; data: Uint8Array | Uint8ClampedArray }[];
  /** 'srgb' for a colour picture (albedo); data otherwise. */
  colorSpace?: 'srgb' | 'linear';
  /** 'repeat' (bark) or 'clamp' (the default: a leaf's card). */
  wrap?: 'repeat' | 'clamp';
}

export interface PlantMaterialData {
  /** Its pictures, by name: albedo, normal, orm (others the provider's own build reads). */
  textures?: Record<string, PlantTextureData>;
  /** A colour (#rrggbb) multiplying the albedo; alpha cut (0–1) for leaves; drawn on both sides. */
  color?: string;
  alphaTest?: number;
  doubleSided?: boolean;
  /** Plain numbers or strings of its own (structured-cloneable). */
  params?: Record<string, unknown>;
}

export interface PlantPartData { role: 'leaves' | 'wood'; geometry: PlantGeometryData; material: string; castShadow?: boolean }
export interface PlantLevelData { parts: PlantPartData[] }

export interface PlantData {
  /** [near, middle?, far?], as PlantPrototype's levels. */
  levels: (PlantLevelData | null)[];
  materials: Record<string, PlantMaterialData>;
  up?: 'z' | 'y';
  fit?: 'height' | 'none';
  ownColour?: boolean;
  extra?: unknown;
}

/** The data as three.js objects: the same shape, geometries and textures made (shared between levels where the data is). */
export interface HydratedPlant {
  data: PlantData;
  levels: ({ parts: { role: 'leaves' | 'wood'; geometry: THREE.BufferGeometry; material: string; castShadow: boolean }[] } | null)[];
  textures: Record<string, Record<string, THREE.DataTexture>>;
}

const isArray = (a: unknown): a is PlantArray => ArrayBuffer.isView(a) && !(a instanceof DataView);

/** Why data is not a plant's (the first problem found), or null. Checked before it is cached or drawn. */
export function plantDataProblem(d: unknown): string | null {
  const data = d as PlantData;
  if (!data || typeof data !== 'object' || !Array.isArray(data.levels) || !data.levels[0]) return 'no near level';
  if (!data.materials || typeof data.materials !== 'object') return 'no materials';
  for (const l of data.levels) {
    if (!l) continue;
    if (!Array.isArray(l.parts) || !l.parts.length) return 'a level without parts';
    for (const p of l.parts) {
      const pos = p?.geometry?.attributes?.position;
      if (!pos || !isArray(pos.array) || pos.itemSize !== 3 || pos.array.length < 9) return 'a part without positions';
      const count = pos.array.length / 3;
      for (const [name, a] of Object.entries(p.geometry.attributes)) if (!isArray(a.array) || !(a.itemSize >= 1 && a.itemSize <= 4) || a.array.length !== count * a.itemSize) return `the attribute ${name} does not match the positions`;
      const ix = p.geometry.index;
      if (ix !== undefined) {
        if (!(ix instanceof Uint16Array || ix instanceof Uint32Array) || ix.length % 3) return 'an index that is not triangles';
        for (let i = 0; i < ix.length; i++) if (ix[i] >= count) return 'an index past the vertices';
      }
      if (!data.materials[p.material]) return `no material ${p.material}`;
    }
  }
  for (const [name, m] of Object.entries(data.materials)) for (const [k, t] of Object.entries(m?.textures ?? {})) {
    if (!t || !(t.width >= 1 && t.height >= 1) || !(t.data instanceof Uint8Array || t.data instanceof Uint8ClampedArray) || t.data.length !== t.width * t.height * 4) return `the picture ${name}.${k} is not RGBA8 of its size`;
  }
  return null;
}

/** Every typed array's buffer in the data, once each: what a worker transfers and what the cache stores. */
export function plantBuffers(data: PlantData): ArrayBuffer[] {
  const out = new Set<ArrayBuffer>();
  const add = (a: ArrayBufferView | undefined) => { if (a && a.buffer instanceof ArrayBuffer) out.add(a.buffer); };
  for (const l of data.levels) for (const p of l?.parts ?? []) {
    for (const a of Object.values(p.geometry.attributes)) add(a.array);
    add(p.geometry.index);
  }
  for (const m of Object.values(data.materials)) for (const t of Object.values(m.textures ?? {})) { add(t.data); for (const x of t.mipmaps ?? []) add(x.data); }
  return [...out];
}

/** Its size in bytes (the arrays it holds): what the memory cap and the cache count. */
export const plantDataBytes = (data: PlantData): number => plantBuffers(data).reduce((n, b) => n + b.byteLength, 0);

function geometryOf(g: PlantGeometryData): THREE.BufferGeometry {
  const out = new THREE.BufferGeometry();
  for (const [name, a] of Object.entries(g.attributes)) out.setAttribute(name, new THREE.BufferAttribute(a.array, a.itemSize, !!a.normalized));
  if (g.index) out.setIndex(new THREE.BufferAttribute(g.index, 1));
  if (!g.attributes.normal) out.computeVertexNormals();
  out.computeBoundingBox();
  out.computeBoundingSphere();
  return out;
}

/** A picture as a DataTexture: mipmapped (its own smaller copies, else the GPU's), its copy in memory freed once uploaded. */
export function textureOf(t: PlantTextureData, name = ''): THREE.DataTexture {
  const data = t.data instanceof Uint8ClampedArray ? new Uint8Array(t.data.buffer, t.data.byteOffset, t.data.length) : t.data;
  const tex = new THREE.DataTexture(data, t.width, t.height, THREE.RGBAFormat, THREE.UnsignedByteType);
  tex.name = name;
  tex.colorSpace = t.colorSpace === 'srgb' ? THREE.SRGBColorSpace : THREE.NoColorSpace;
  tex.magFilter = THREE.LinearFilter;
  tex.minFilter = THREE.LinearMipmapLinearFilter;
  tex.wrapS = tex.wrapT = t.wrap === 'repeat' ? THREE.RepeatWrapping : THREE.ClampToEdgeWrapping;
  if (t.mipmaps?.length) {
    tex.generateMipmaps = false;
    tex.mipmaps = [{ data, width: t.width, height: t.height }, ...t.mipmaps.map((m) => ({ data: m.data instanceof Uint8ClampedArray ? new Uint8Array(m.data.buffer, m.data.byteOffset, m.data.length) : m.data, width: m.width, height: m.height }))] as unknown as THREE.DataTexture['mipmaps'];
  } else tex.generateMipmaps = true;
  tex.anisotropy = 4;
  tex.needsUpdate = true;
  freeAfterUpload(tex);
  return tex;
}

/** Textures whose copies in memory were let go of (a new renderer cannot upload them: they are asked for again). */
const FREED = new WeakSet<THREE.Texture>();
let freeing = true;

/** Whether pictures' copies in memory are let go of once uploaded (on by default; tests and exports may turn it off). */
export function setFreeAfterUpload(on: boolean): void { freeing = on; }

/**
 * A DataTexture's pixels let go of once the GPU has them (three calls `onUpdate` after the upload): its size kept (the path
 * tracer reads it), its data and its smaller copies dropped. Marked, so that a renderer that has not uploaded it yet (a 3D view
 * opened again) asks for its prototype again (plantProviders.ts).
 */
export function freeAfterUpload(tex: THREE.DataTexture): void {
  const before = tex.onUpdate;
  tex.onUpdate = (t: THREE.Texture) => {
    before?.call(tex, t);
    if (!freeing) return;
    const img = tex.image as { data: unknown; width: number; height: number };
    tex.image = { data: null, width: img.width, height: img.height } as unknown as typeof tex.image;
    tex.mipmaps = [];
    FREED.add(tex);
  };
}

export const wasFreed = (t: THREE.Texture): boolean => FREED.has(t);

/** The data as three.js geometries and textures (the same data array shared, not copied). */
export function hydratePlantData(data: PlantData): HydratedPlant {
  const textures: HydratedPlant['textures'] = {};
  for (const [m, md] of Object.entries(data.materials)) {
    textures[m] = {};
    for (const [k, t] of Object.entries(md.textures ?? {})) textures[m][k] = textureOf(t, `${m}-${k}`);
  }
  const made = new Map<PlantGeometryData, THREE.BufferGeometry>();
  const levels = data.levels.map((l) => (l ? {
    parts: l.parts.map((p) => {
      let g = made.get(p.geometry);
      if (!g) made.set(p.geometry, (g = geometryOf(p.geometry)));
      return { role: p.role === 'wood' ? 'wood' as const : 'leaves' as const, geometry: g, material: p.material, castShadow: p.castShadow !== false };
    }),
  } : null));
  return { data, levels, textures };
}

/**
 * Lapin's plain materials for hydrated data (a provider without a `build` of its own): physically based, the albedo as colour
 * (and alpha for leaves, cut at alphaTest or 0.5), the normal picture, roughness, metalness and occlusion from the ORM picture
 * (glTF's channels), both sides drawn where the data says, leaves always.
 */
export function standardPrototype(h: HydratedPlant): PlantPrototype {
  const mats = new Map<string, THREE.MeshStandardMaterial>();
  const materialOf = (name: string, role: 'leaves' | 'wood') => {
    const k = `${name}|${role}`;
    let m = mats.get(k);
    if (m) return m;
    const d = h.data.materials[name], t = h.textures[name] ?? {};
    m = new THREE.MeshStandardMaterial({
      name, color: d.color ?? '#ffffff', map: t.albedo ?? null, normalMap: t.normal ?? null,
      roughness: 1, roughnessMap: t.orm ?? null, metalness: t.orm ? 1 : 0, metalnessMap: t.orm ?? null, aoMap: t.orm ?? null,
      alphaTest: d.alphaTest ?? (role === 'leaves' && t.albedo ? 0.5 : 0),
      side: d.doubleSided || role === 'leaves' ? THREE.DoubleSide : THREE.FrontSide,
    });
    mats.set(k, m);
    return m;
  };
  return {
    up: h.data.up, fit: h.data.fit, ownColour: h.data.ownColour,
    levels: h.levels.map((l) => (l ? { parts: l.parts.map((p) => ({ geometry: p.geometry, material: materialOf(p.material, p.role), role: p.role, castShadow: p.castShadow })) } : null)),
  };
}
