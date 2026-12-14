/**
 * The realistic view's look as a render link's file takes it (docs/plan-render-bridge.md R5, decision 1090): what the 3D view in
 * its Realistic quality draws that only the interface makes, put in the shape the engine's `mesh.realistic` reads, so the GLB
 * Twinmotion reloads shows the same plants. One generator: every plant is the view's own (vegetation.ts: its prototype by
 * `prototypeKey`, its level 0; its place, turn, scale and tint by `placementOf`; its leaves' and bark's colours by
 * vegetation3d.ts), an extension's kinds of plant included. The engine writes them as nodes of their prototypes' meshes.
 * Pure (no three.js scene, no DOM), so it is tested in vitest.
 */

import { placementOf, plantsOf, prototype, prototypeKey, type MeshData, type PlantingPlants, type PlantInstance, type PlantKind } from './vegetation';
import { barkOf, leafColour, plainLeaves } from './vegetation3d';

/** Bytes as base64 (in pieces: one call of a big array would overflow). */
export function base64(bytes: Uint8Array): string {
  let s = '';
  for (let i = 0; i < bytes.length; i += 0x8000) s += String.fromCharCode(...bytes.subarray(i, i + 0x8000));
  return btoa(s);
}

/** A typed array's bytes (little-endian, as every machine Lapin runs on keeps them) as base64. */
const b64 = (a: Float32Array | Uint32Array): string => base64(new Uint8Array(a.buffer, a.byteOffset, a.byteLength));

/** A mesh as the engine reads it: each array's bytes in base64. */
export interface EncodedMesh { positions: string; normals: string; uvs: string; colors: string; indices: string; /** A plant provider's (xyz, w), four a vertex. */ tangents?: string }
export const encodeMesh = (m: MeshData): EncodedMesh => ({ positions: b64(m.positions), normals: b64(m.normals), uvs: b64(m.uvs), colors: b64(m.colors), indices: b64(m.indices) });

/** What grows a prototype: its kind, nominal height and crown, variant and (for a coloured kind) its colour. */
export interface ProtoRequest { key: string; kind: PlantKind; height: number; crown: number; variant: number; colour: string }

/**
 * A prototype as `mesh.realistic` reads it: its key, how its leaves are drawn, its bark (none for grass) and its foliage, level 0; a
 * plant provider's (`own`, providerLook.ts) with its own pictures per part and whether it keeps its own colours.
 */
export interface ProtoLook {
  key: string; look: 'foliage' | 'plain' | 'own'; wood: EncodedMesh | null; leaves: EncodedMesh;
  skins?: { leaves?: Record<string, unknown>; wood?: Record<string, unknown> }; ownColour?: boolean;
}

export function prototypeLook(r: ProtoRequest): ProtoLook {
  const level = prototype(r.kind, r.height, r.crown, r.variant, r.colour).levels[0];
  return { key: r.key, look: plainLeaves(r.kind) ? 'plain' : 'foliage', wood: level.wood && level.wood.indices.length ? encodeMesh(level.wood) : null, leaves: encodeMesh(level.leaves) };
}

/** A species as the file's materials take it: its leaves' colour (white for a kind that grew coloured), its bark's, its leaves' look. */
export interface SpeciesLook { name: string; kind: string; leaf: string; bark: string; look: 'foliage' | 'plain' }

/** A planting as `mesh.realistic` reads it. `plants`: eleven numbers each (prototype, species, x, y, z, turn, scale, tint r g b, seed). */
export interface PlantingLook {
  id: string;
  source: string;
  /** The source's reply it grew from, as it came: the engine asks again at each write and uses the plants only while it still answers so. */
  reply: PlantingPlants;
  /** The parts of the element's body left seen (a raised bed's soil). */
  keep: string[];
  species: SpeciesLook[];
  prototypes: string[];
  plants: number[];
}

/**
 * A planting's plants as the file takes them, and the prototypes they need (by key). `own` gives a plant's provider prototype's key
 * when the file can carry it (its look is sent by the caller, providerLook.ts), else null: Lapin's own prototype.
 */
export function plantingLook(reply: PlantingPlants, source: string, keep: string[], own?: (p: PlantInstance) => string | null): { planting: PlantingLook; needs: ProtoRequest[] } {
  const plants = plantsOf(reply);
  const species: SpeciesLook[] = [];
  const speciesIndex = new Map<string, number>();
  const protos: string[] = [];
  const protoIndex = new Map<string, number>();
  const needs: ProtoRequest[] = [];
  const flat: number[] = [];
  for (const p of plants) {
    let s = speciesIndex.get(p.species.name);
    if (s === undefined) {
      s = species.length;
      speciesIndex.set(p.species.name, s);
      species.push({ name: p.species.name, kind: p.species.kind, leaf: leafColour(p).toLowerCase(), bark: barkOf(p.species.kind).toLowerCase(), look: plainLeaves(p.species.kind) ? 'plain' : 'foliage' });
    }
    const place = placementOf(p);
    const provided = own?.(p) ?? null;
    const key = provided ?? prototypeKey(p.species.kind, p.species.height, p.species.crown, place.variant, p.species.color);
    let k = protoIndex.get(key);
    if (k === undefined) {
      k = protos.length;
      protoIndex.set(key, k);
      protos.push(key);
      if (!provided) needs.push({ key, kind: p.species.kind, height: p.species.height, crown: p.species.crown, variant: place.variant, colour: p.species.color });
    }
    flat.push(k, s, p.x, p.y, p.z, place.turn, place.scale, place.tint[0], place.tint[1], place.tint[2], p.seed);
  }
  return { planting: { id: reply.id, source, reply, keep: [...keep].sort(), species, prototypes: protos, plants: flat }, needs };
}

/** A short fingerprint of what a planting's look was made from (its reply and the parts kept): sent again only when it moves. */
export function plantingSignature(reply: PlantingPlants, keep: readonly string[]): string {
  const text = JSON.stringify([reply.species, reply.plants, [...keep].sort()]);
  let h1 = 0x811c9dc5, h2 = 0;
  for (let i = 0; i < text.length; i++) { h1 = Math.imul(h1 ^ text.charCodeAt(i), 0x01000193); h2 = (Math.imul(h2, 31) + text.charCodeAt(i)) | 0; }
  return `${text.length}.${(h1 >>> 0).toString(36)}.${(h2 >>> 0).toString(36)}`;
}

/** Pixels as `mesh.realistic` reads an image. */
export const imageLook = (p: { width: number; height: number; rgba: Uint8Array }) => ({ width: p.width, height: p.height, rgba: base64(p.rgba) });
