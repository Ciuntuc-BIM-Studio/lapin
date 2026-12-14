/**
 * A plant provider's prototype as the render bridge's file takes it (docs/plan-plant-providers.md S6, decision 3477): its near
 * level's geometry put in the plant's frame as the view draws it (the prototype's `fix`: Z up, its foot at the origin, the species'
 * height), each role's parts in one mesh, and its own pictures (albedo, normal, ORM) for `mesh.realistic`, read back from the plant
 * cache (the view's textures let go of their pixels once uploaded). A provider without data there goes as Lapin's own prototype.
 */

import * as THREE from 'three';
import type { PlantData, PlantGeometryData, PlantTextureData } from './plantData';
import { readyPrototype, slotData, type PlantSlot } from './plantProviders';
import type { PlantSpecies } from './vegetation';
import { base64, type EncodedMesh, type ProtoLook } from './realisticLook';

const b64 = (a: Float32Array | Uint32Array): string => base64(new Uint8Array(a.buffer, a.byteOffset, a.byteLength));

/** Numbers of an attribute as floats (an integer one read as 0–1 when normalized). */
function floats(a: { array: ArrayLike<number>; normalized?: boolean }, kind: Float32Array | Uint8Array | Uint8ClampedArray | Uint16Array | Int8Array | Int16Array | Uint32Array): (i: number) => number {
  const scale = !a.normalized ? 1 : kind instanceof Uint8Array || kind instanceof Uint8ClampedArray ? 255 : kind instanceof Uint16Array ? 65535 : kind instanceof Int8Array ? 127 : kind instanceof Int16Array ? 32767 : 1;
  return (i) => a.array[i] / scale;
}

/**
 * A role's parts as one mesh in the plant's frame: positions and normals through `fix`, colours (white without), uvs (0 without),
 * and tangents (three's, from the provider's own uvs: the tangent along u, the handedness towards +v, which is the picture's top
 * once its rows are turned top first, as glTF's normal map convention has it) for its normal map.
 */
export function meshOf(parts: PlantGeometryData[], fix: THREE.Matrix4): EncodedMesh | null {
  const pos: number[] = [], nor: number[] = [], uv: number[] = [], col: number[] = [], tan: number[] = [], idx: number[] = [];
  let tangents = true;
  for (const g of parts) {
    const p = g.attributes.position;
    const n = p.array.length / 3;
    const base = pos.length / 3;
    const geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.Float32BufferAttribute(Array.from({ length: n * 3 }, (_, i) => floats(p, p.array)(i)), 3));
    const nn = g.attributes.normal;
    if (nn && nn.itemSize === 3) geo.setAttribute('normal', new THREE.Float32BufferAttribute(Array.from({ length: n * 3 }, (_, i) => floats(nn, nn.array)(i)), 3));
    const t = g.attributes.uv;
    if (t && t.itemSize === 2) geo.setAttribute('uv', new THREE.Float32BufferAttribute(Array.from({ length: n * 2 }, (_, i) => floats(t, t.array)(i)), 2));
    geo.setIndex(g.index ? Array.from(g.index) : Array.from({ length: n }, (_, i) => i));
    if (!geo.getAttribute('normal')) geo.computeVertexNormals();
    geo.applyMatrix4(fix);
    const N = geo.getAttribute('normal');
    for (let i = 0; i < n; i++) { const v = new THREE.Vector3(N.getX(i), N.getY(i), N.getZ(i)).normalize(); nor.push(v.x, v.y, v.z); }
    for (const x of geo.getAttribute('position').array as Float32Array) pos.push(x);
    if (geo.getAttribute('uv')) for (const x of geo.getAttribute('uv').array as Float32Array) uv.push(x);
    else for (let i = 0; i < n * 2; i++) uv.push(0);
    if (geo.getAttribute('uv')) {
      geo.computeTangents();
      const T = geo.getAttribute('tangent');
      for (let i = 0; i < n; i++) tan.push(T.getX(i), T.getY(i), T.getZ(i), T.getW(i) < 0 ? -1 : 1);
    } else tangents = false;
    const c = g.attributes.color;
    if (c && (c.itemSize === 3 || c.itemSize === 4)) { const C = floats(c, c.array); for (let i = 0; i < n; i++) col.push(C(i * c.itemSize), C(i * c.itemSize + 1), C(i * c.itemSize + 2)); }
    else for (let i = 0; i < n * 3; i++) col.push(1);
    const ix = geo.getIndex()!;
    for (let i = 0; i < ix.count; i++) idx.push(base + ix.getX(i));
    geo.dispose();
  }
  if (!idx.length) return null;
  return {
    positions: b64(new Float32Array(pos)), normals: b64(new Float32Array(nor)), uvs: b64(new Float32Array(uv)), colors: b64(new Float32Array(col)), indices: b64(new Uint32Array(idx)),
    ...(tangents ? { tangents: b64(new Float32Array(tan)) } : {}),
  };
}

/** A picture as `mesh.realistic` reads an image: rows top first (the data's last row first: a DataTexture's row 0 is v = 0). */
export function pictureOf(t: PlantTextureData | undefined): { width: number; height: number; rgba: string } | null {
  if (!t) return null;
  const out = new Uint8Array(t.width * t.height * 4);
  for (let y = 0; y < t.height; y++) out.set(t.data.subarray((t.height - 1 - y) * t.width * 4, (t.height - y) * t.width * 4), y * t.width * 4);
  return { width: t.width, height: t.height, rgba: base64(out) };
}

/** A provider's prototype as the file takes it, from its data and its fix; its leaves cut at `cutoff`. */
export function ownLook(key: string, data: PlantData, fix: THREE.Matrix4, cutoff: number): ProtoLook | null {
  const near = data.levels[0];
  if (!near) return null;
  const byRole = (role: 'leaves' | 'wood') => near.parts.filter((p) => p.role === role);
  const leaves = byRole('leaves'), wood = byRole('wood');
  const leavesMesh = meshOf(leaves.map((p) => p.geometry), fix);
  if (!leavesMesh) return null;
  const skin = (parts: typeof leaves, leaf: boolean) => {
    const m = parts[0] ? data.materials[parts[0].material] : undefined;
    const tx = m?.textures ?? {};
    const o: Record<string, unknown> = {};
    for (const k of ['albedo', 'normal', 'orm'] as const) { const pic = pictureOf(tx[k]); if (pic) o[k] = pic; }
    if (leaf) o.cutoff = cutoff;
    return o;
  };
  return {
    key, look: 'own', ownColour: !!data.ownColour, leaves: leavesMesh, wood: wood.length ? meshOf(wood.map((p) => p.geometry), fix) : null,
    skins: { leaves: skin(leaves, true), ...(wood.length ? { wood: skin(wood, false) } : {}) },
  };
}

/** The slot's prototype as the file takes it, when it is ready and its data is in the cache; else null (Lapin's own goes). */
export async function providerLook(slot: PlantSlot, species: Readonly<PlantSpecies>): Promise<ProtoLook | null> {
  const ready = readyPrototype(slot);
  if (!ready) return null;
  const data = await slotData(slot, species);
  if (!data) return null;
  const leaf = ready.levels[0].parts.find((p) => p.role === 'leaves')?.material as THREE.Material | undefined;
  const cutoff = leaf && leaf.alphaTest > 0 ? leaf.alphaTest : 0.5;
  return ownLook(slot.key, data, ready.fix, cutoff);
}
