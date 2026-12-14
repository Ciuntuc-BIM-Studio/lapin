/**
 * Plant providers (SDK 1.5, docs/plan-plant-providers.md): a library an extension brings (TreeGen) draws the realistic view's
 * plants of the species it takes, with its own geometry and materials, in place of Lapin's own generator (vegetation.ts).
 *
 * - Asynchronous. A plant is drawn by Lapin's own prototype first; its provider's is asked for in the background, one at a
 *   time with a frame between (a generator on the main thread never holds a frame for more than one plant), and swapped in
 *   when ready (the listeners told, the view drawn again). A slow, failing or absent provider never blocks a frame or the
 *   opening of a model: its plants stay Lapin's.
 * - Instanced. A species has a few prototypes from a provider (`seeds`, 4 by default), each plant one of them by its own seed,
 *   turned and scaled by Lapin (Z up) as Lapin's own are: a site of thousands of plants is a few dozen draw calls.
 * - Levels. The provider gives the near level and, if it likes, the middle and far ones; a middle one it leaves out is its near
 *   one, a far one it leaves out is Lapin's own far cards (cheap, lit as Lapin's).
 * - Lighting. Its materials are adopted (roomLight3d.ts, adoptLighting): a copy of three's light loop they made is given
 *   Lapin's additions, so a library that copies three's chunks still compiles and lamps stay in their rooms.
 * - The path tracer. A part may give its own stand-in; else Lapin makes a plain one (its colour and picture, never metal,
 *   leaves alpha-cut), since the tracer draws a shader-patched or ORM-packed material black.
 * - Ownership. What a provider returns is Lapin's from then on: when the provider is taken out (the function addPlantProvider
 *   returned) or the profile changes, every geometry, material and picture it gave is disposed, the plants drawn by Lapin's
 *   own again, and the provider's own `dispose` called.
 * - Off the main thread (S2). A provider may give `generate` (its prototype as plain data, plantData.ts, grown in its own Web
 *   Worker and handed over as transferables: plantWorker.ts) and `build` (its materials made of that data, cheap); Lapin then
 *   keeps the data in its IndexedDB cache (plantCache.ts) by provider, version, species, seed and profile, so a project opened
 *   again skips the generation, and lets go of the pictures' copies in memory once the GPU has them.
 * - Memory. The prototypes of every provider together are held to a cap by profile (`PLANT_MEMORY_CAP`): past it, a species'
 *   further prototypes stay Lapin's own (one note in the console).
 */

import * as THREE from 'three';
import { mixSeed, type PlantSpecies } from './vegetation';
import { adoptLighting } from './roomLight3d';
import { hydratePlantData, plantDataProblem, standardPrototype, wasFreed, type HydratedPlant, type PlantData } from './plantData';
import { plantCache, plantCacheKey } from './plantCache';

/** How detailed a provider's plants are: Mobile (the default: light meshes, 256 px pictures) or Game. */
export type PlantProfile = 'mobile' | 'game';
export const PLANT_PROFILES: readonly PlantProfile[] = ['mobile', 'game'];

/** Prototypes per species from a provider when it does not say (each plant one of them by its seed), and the most it may ask. */
export const DEFAULT_SEEDS = 4;
export const MAX_SEEDS = 16;

/** What a provider is asked for: one prototype of a species. */
export interface PlantRequest {
  /** The species as the project holds it: name, Latin name and type when known, Lapin's kind, colour, height and crown (m). */
  species: Readonly<PlantSpecies>;
  /** The prototype's seed (stable for the species and index: the same plant every time). */
  seed: number;
  /** Which of the species' prototypes (0 … seeds − 1). */
  index: number;
  profile: PlantProfile;
  /** Aborted when the answer is no longer wanted (the provider taken out, the profile changed). */
  signal: AbortSignal;
}

/** One mesh of a level: a geometry and its material, drawn instanced. */
export interface PlantPart {
  geometry: THREE.BufferGeometry;
  material: THREE.Material;
  /** Leaves are tinted by the species' colour, wood by Lapin's bark colour, unless the prototype keeps its own colour. Default leaves. */
  role?: 'leaves' | 'wood';
  /** The shadow's materials (an alpha-cut or wind-moved part's). */
  depthMaterial?: THREE.Material;
  distanceMaterial?: THREE.Material;
  /** What the path tracer draws it with; Lapin makes a plain one when absent (tracerMaterialOf). */
  tracerMaterial?: THREE.Material;
  /** Casts shadows (default true). */
  castShadow?: boolean;
}

/** One level of detail: its parts. */
export interface PlantLevel { parts: PlantPart[] }

/** A provider's prototype. */
export interface PlantPrototype {
  /** [near, middle?, far?]: a middle level left out is the near one, a far one left out is Lapin's own far cards. */
  levels: (PlantLevel | null | undefined)[];
  /** Which way is up in its geometry: 'z' (Lapin's) by default, or 'y' (three's, most libraries'): Lapin turns it. */
  up?: 'z' | 'y';
  /** 'height' (the default): scaled so its near level is the species' height, its foot at the origin; 'none': as it is. */
  fit?: 'height' | 'none';
  /** Its materials carry their own colour: Lapin's species colour and per-plant tint are not applied (the selection still is). */
  ownColour?: boolean;
}

/**
 * A source of plants for the species it accepts (an extension's, SDK 1.5). It answers with `prototype` (three.js objects made
 * where it likes), or with `generate` and `build` (S2: plain data, made in its worker, cached by Lapin).
 */
export interface PlantProvider {
  /** Its name, unique among providers (the extension's id). */
  id: string;
  /** Whether it draws this species (asked once per species while it is registered). */
  accepts(species: Readonly<PlantSpecies>): boolean;
  /** One prototype, or null when it has none after all (Lapin's stays). Rejections are taken as null. */
  prototype?(request: PlantRequest): Promise<PlantPrototype | null>;
  /** One prototype as plain data (plantData.ts), grown off the main thread (plantWorker); null when it has none. */
  generate?(request: PlantRequest): Promise<PlantData | null>;
  /** Its materials made of the data (generated now or read from the cache), on the main thread; Lapin's plain PBR ones without it. */
  build?(plant: HydratedPlant, request: PlantRequest): PlantPrototype | null;
  /** The version of what `generate` makes (the library's and its own): the cache's key, so another version generates again. */
  version?: string;
  /** Prototypes per species (1 … 16, default 4). */
  seeds?: number;
  /** How many prototypes its `generate` may be asked for at once (its workers; 1 … 8, default 2). */
  parallel?: number;
  /** Called once it is taken out, after Lapin has let go of everything it gave. */
  dispose?(): void;
}

// ─── Ready prototypes, as the vegetation layer draws them ─────────────────

export interface ReadyPart {
  geometry: THREE.BufferGeometry;
  material: THREE.Material;
  role: 'leaves' | 'wood';
  depthMaterial?: THREE.Material;
  distanceMaterial?: THREE.Material;
  tracer: THREE.Material;
  castShadow: boolean;
}
export interface ReadyLevel { parts: ReadyPart[]; tris: number }
export interface ReadyPrototype {
  /** Near, middle and far; a null far level is Lapin's own. */
  levels: [ReadyLevel, ReadyLevel, ReadyLevel | null];
  /** From the provider's frame to the plant's (its foot at the origin, Z up, the species' nominal height). */
  fix: THREE.Matrix4;
  ownColour: boolean;
}

/** Which of a provider's prototypes a plant takes. */
export interface PlantSlot {
  provider: string;
  /** The key of the prototype (provider, species, index, profile): the vegetation layer's prototype and batch key. */
  key: string;
  seed: number;
  index: number;
}

type Entry = { state: 'pending' | 'ready' | 'failed' | 'capped'; ready?: ReadyPrototype; bytes?: number };

interface Registered {
  provider: PlantProvider;
  seeds: number;
  parallel: number;
  entries: Map<string, Entry>;
  controller: AbortController;
}

/** What changed: a prototype ready, or a provider gone (its prototypes about to be disposed: let go of them now). */
export type PlantProviderEvent = { type: 'ready'; key: string } | { type: 'removed'; provider: string } | { type: 'added'; provider: string };

const PROVIDERS: Registered[] = [];
const LISTENERS = new Set<(e: PlantProviderEvent) => void>();
/** A species' provider (or none), by speciesKey, asked once while the providers stay the same. */
const ACCEPTS = new Map<string, Registered | null>();
let profile: PlantProfile = 'mobile';

/** The memory every provider's prototypes may take together, by profile (bytes: their geometry and pictures). */
export const PLANT_MEMORY_CAP: Record<PlantProfile, number> = { mobile: 256 * 1024 * 1024, game: 512 * 1024 * 1024 };
let memoryCap: number | null = null;
/** Another cap (tests, a computer with little memory); null goes back to the profile's. */
export function setPlantMemoryCap(bytes: number | null): void { memoryCap = bytes; }
const capOf = () => memoryCap ?? PLANT_MEMORY_CAP[profile];

/** What the providers did (for the guide's and the performance scripts, and the console). */
export interface PlantProviderStats { ready: number; pending: number; failed: number; capped: number; bytes: number; generated: number; cached: number; generateMs: number; buildMs: number; firstReadyMs: number | null }
const STATS = { generated: 0, cached: 0, generateMs: 0, buildMs: 0, since: 0, firstReadyMs: null as number | null };
let cappedNoted = false;

export function plantProviderStats(): PlantProviderStats {
  let ready = 0, pending = 0, failed = 0, capped = 0, bytes = 0;
  for (const r of PROVIDERS) for (const e of r.entries.values()) {
    if (e.state === 'ready') { ready++; bytes += e.bytes ?? 0; } else if (e.state === 'pending') pending++; else if (e.state === 'failed') failed++; else capped++;
  }
  return { ready, pending, failed, capped, bytes, generated: STATS.generated, cached: STATS.cached, generateMs: Math.round(STATS.generateMs), buildMs: Math.round(STATS.buildMs), firstReadyMs: STATS.firstReadyMs };
}

/** The statistics started again (the time to the first swap measured from now). */
export function resetPlantProviderStats(): void {
  Object.assign(STATS, { generated: 0, cached: 0, generateMs: 0, buildMs: 0, since: performance.now(), firstReadyMs: null });
}

const usedBytes = () => { let n = 0; for (const r of PROVIDERS) for (const e of r.entries.values()) if (e.state === 'ready') n += e.bytes ?? 0; return n; };

const emit = (e: PlantProviderEvent) => { for (const l of [...LISTENERS]) { try { l(e); } catch (err) { console.warn('Lapin: a plant provider listener failed', err); } } };

/** Told when a provider's prototype is ready, or a provider comes or goes; returns what stops it. */
export function onPlantProviders(listener: (e: PlantProviderEvent) => void): () => void {
  LISTENERS.add(listener);
  return () => { LISTENERS.delete(listener); };
}

/** A species' identity for the providers: its name, Latin name, Lapin kind and type. */
export const speciesKey = (s: Readonly<PlantSpecies>): string => `${s.name}|${s.latin ?? ''}|${s.kind}|${s.type ?? ''}${s.provider ? `|${s.provider}:${s.ref ?? ''}` : ''}`;

/** A string's hash (FNV-1a), for a species' seeds. */
function hashOf(text: string): number {
  let h = 0x811c9dc5;
  for (let i = 0; i < text.length; i++) h = Math.imul(h ^ text.charCodeAt(i), 0x01000193);
  return h >>> 0;
}

function providerOf(species: Readonly<PlantSpecies>): Registered | null {
  const k = speciesKey(species);
  let r = ACCEPTS.get(k);
  if (r === undefined) {
    r = null;
    for (const p of PROVIDERS) {
      let yes = false;
      try { yes = !!p.provider.accepts(species); } catch (err) { console.warn(`Lapin: the plant provider "${p.provider.id}" failed on accepts()`, err); }
      if (yes) { r = p; break; }
    }
    ACCEPTS.set(k, r);
  }
  return r;
}

/**
 * The prototype a plant of a species takes from its provider (the first registered that accepts it), chosen by the plant's
 * own seed among the species' few; null when no provider takes the species.
 */
export function plantSlot(species: Readonly<PlantSpecies>, plantSeed: number): PlantSlot | null {
  const r = providerOf(species);
  if (!r) return null;
  const index = mixSeed(plantSeed, 11) % r.seeds;
  const seed = mixSeed(hashOf(species.latin || species.name), index) % 1_000_000;
  return { provider: r.provider.id, key: `pp|${r.provider.id}|${speciesKey(species)}|${index}|${profile}`, seed, index };
}

/**
 * The slot's prototype when ready; else null, and it is asked for (once) in the background: the caller draws Lapin's own
 * meanwhile and is told (`ready`) when it can swap.
 */
export function slotPrototype(slot: PlantSlot, species: Readonly<PlantSpecies>): ReadyPrototype | null {
  const r = PROVIDERS.find((p) => p.provider.id === slot.provider);
  if (!r) return null;
  const e = r.entries.get(slot.key);
  if (e) return e.ready ?? null;
  r.entries.set(slot.key, { state: 'pending' });
  QUEUE.push({ r, key: slot.key, request: { species: { ...species }, seed: slot.seed, index: slot.index, profile, signal: r.controller.signal } });
  pump();
  return null;
}

/** The slot's prototype when it is ready, without asking for it (the render bridge's file, S6). */
export function readyPrototype(slot: PlantSlot): ReadyPrototype | null {
  return PROVIDERS.find((p) => p.provider.id === slot.provider)?.entries.get(slot.key)?.ready ?? null;
}

/**
 * The plain data a provider's prototype was made of (S2's `generate`), read back from the cache, for the render bridge's file
 * (docs/plan-plant-providers.md S6: its geometry and pictures, which the view's textures no longer hold once uploaded); null for a
 * provider without `generate`, without a cache, or a prototype the cache no longer has.
 */
export async function slotData(slot: PlantSlot, species: Readonly<PlantSpecies>): Promise<PlantData | null> {
  const r = PROVIDERS.find((p) => p.provider.id === slot.provider);
  const cache = plantCache();
  if (!r?.provider.generate || !cache) return null;
  const profileOf = slot.key.slice(slot.key.lastIndexOf('|') + 1);
  try {
    const data = await cache.get(plantCacheKey(r.provider.id, r.provider.version ?? '0', speciesKey(species), slot.seed, profileOf));
    return data && !plantDataProblem(data) ? data : null;
  } catch { return null; }
}

// ─── The queue: one prototype at a time (a few for a worker's), a frame between ─────

const QUEUE: { r: Registered; key: string; request: PlantRequest }[] = [];
/** Prototypes being asked for now: one made on the main thread (`prototype`) at a time, a worker's (`generate`) a few. */
let running = 0;
let idleWaiters: (() => void)[] = [];

/** How many of a provider's prototypes may be asked for at once: `parallel` for a worker's (2 by default), else one. */
const limitOf = (r: Registered) => (r.provider.generate ? r.parallel : 1);

function settleIdle() {
  if (running || QUEUE.length) return;
  const w = idleWaiters;
  idleWaiters = [];
  for (const f of w) f();
}

function pump(): void {
  while (QUEUE.length && running < limitOf(QUEUE[0].r)) start(QUEUE.shift()!);
  if (!QUEUE.length) settleIdle();
}

function start(job: { r: Registered; key: string; request: PlantRequest }): void {
  running++;
  // A frame (a task) before each: a generator on the main thread never holds more than one prototype's time.
  setTimeout(() => {
    const { r, key, request } = job;
    const live = () => PROVIDERS.includes(r) && !request.signal.aborted && r.entries.get(key)?.state === 'pending';
    const done = () => { running--; pump(); settleIdle(); };
    if (!live()) { r.entries.delete(key); done(); return; }
    // Past the memory cap: this prototype stays Lapin's (said once).
    if (usedBytes() >= capOf()) {
      r.entries.set(key, { state: 'capped' });
      if (!cappedNoted) { cappedNoted = true; console.info(`Lapin: the plant providers' prototypes reached ${Math.round(capOf() / 1048576)} MB; further ones stay Lapin's own.`); }
      done();
      return;
    }
    let answer: Promise<PlantPrototype | null>;
    try { answer = Promise.resolve(r.provider.generate ? fromData(r, request) : r.provider.prototype!(request)); } catch (err) { answer = Promise.reject(err); }
    answer.then((proto) => {
      if (!live()) { if (proto) disposePrototype(proto); return; }
      const ready = proto ? readyOf(proto, request.species) : null;
      if (!ready) {
        if (proto) disposePrototype(proto);
        r.entries.set(key, { state: 'failed' });
        return;
      }
      r.entries.set(key, { state: 'ready', ready, bytes: prototypeBytes(ready) });
      if (STATS.firstReadyMs === null) STATS.firstReadyMs = Math.round(performance.now() - STATS.since);
      emit({ type: 'ready', key });
    }, (err) => {
      if (!request.signal.aborted) console.warn(`Lapin: the plant provider "${r.provider.id}" failed on ${request.species.name} (${request.index})`, err);
      if (PROVIDERS.includes(r) && r.entries.get(key)?.state === 'pending') r.entries.set(key, { state: 'failed' });
    }).finally(done);
  }, 0);
}

/**
 * A prototype from data: read from the cache, else generated (in the provider's worker) and cached; then made into three.js
 * objects and given the provider's materials (`build`) or Lapin's plain ones.
 */
async function fromData(r: Registered, request: PlantRequest): Promise<PlantPrototype | null> {
  const p = r.provider;
  const cache = plantCache();
  const key = plantCacheKey(p.id, p.version ?? '0', speciesKey(request.species), request.seed, request.profile);
  let data: PlantData | null = null;
  if (cache) {
    try { data = await cache.get(key); } catch (err) { console.warn('Lapin: the plant cache could not be read', err); }
    if (data && plantDataProblem(data)) data = null;
    if (data) STATS.cached++;
  }
  if (!data) {
    const t0 = performance.now();
    data = await p.generate!(request);
    STATS.generateMs += performance.now() - t0;
    if (!data || request.signal.aborted) return null;
    const why = plantDataProblem(data);
    if (why) throw new Error(`its data is not a plant's: ${why}`);
    STATS.generated++;
    if (cache) cache.put(key, data).catch((err) => console.warn('Lapin: the plant cache could not be written', err));
  }
  if (request.signal.aborted) return null;
  const t1 = performance.now();
  const hydrated = hydratePlantData(data);
  let proto: PlantPrototype | null;
  try { proto = p.build ? p.build(hydrated, request) : standardPrototype(hydrated); } catch (err) { disposeHydrated(hydrated); throw err; }
  STATS.buildMs += performance.now() - t1;
  if (!proto) disposeHydrated(hydrated);
  return proto;
}

function disposeHydrated(h: HydratedPlant) {
  for (const l of h.levels) for (const p of l?.parts ?? []) p.geometry.dispose();
  for (const m of Object.values(h.textures)) for (const t of Object.values(m)) t.dispose();
}

/** Resolves once no prototype is being asked for (tests, the guide's and the performance scripts). */
export function whenPlantProvidersIdle(): Promise<void> {
  if (!running && !QUEUE.length) return Promise.resolve();
  return new Promise((res) => idleWaiters.push(res));
}

// ─── A prototype checked and put in Lapin's frame ─────────────────────────

const isGeometry = (g: unknown): g is THREE.BufferGeometry => !!g && (g as THREE.BufferGeometry).isBufferGeometry === true && !!(g as THREE.BufferGeometry).getAttribute?.('position');
const isMaterial = (m: unknown): m is THREE.Material => !!m && (m as THREE.Material).isMaterial === true;
const trisOf = (g: THREE.BufferGeometry): number => Math.floor((g.getIndex()?.count ?? g.getAttribute('position').count) / 3);

/** The plain stand-ins the tracer draws a provider's materials with (made once per material, disposed with the prototype). */
const TRACERS = new WeakMap<THREE.Material, THREE.MeshStandardMaterial>();

/**
 * The path tracer's stand-in for a provider's material: its colour and picture (and its alpha picture), rough, never metal (an
 * ORM-packed or shader-patched material draws black there), its leaves alpha-cut and both sides drawn.
 */
export function tracerMaterialOf(src: THREE.Material, role: 'leaves' | 'wood'): THREE.MeshStandardMaterial {
  let out = TRACERS.get(src);
  if (out) return out;
  const s = src as THREE.MeshStandardMaterial;
  const map = s.map ?? null, alphaMap = s.alphaMap ?? null;
  const cut = role === 'leaves' && (map || alphaMap) ? (s.alphaTest > 0 ? s.alphaTest : 0.5) : (s.alphaTest ?? 0);
  out = new THREE.MeshStandardMaterial({
    color: s.color ? s.color.clone() : new THREE.Color(1, 1, 1), map, alphaMap, alphaTest: cut, transparent: false,
    side: THREE.DoubleSide, roughness: 0.9, metalness: 0, vertexColors: !!s.vertexColors,
  });
  out.name = `${src.name || src.type} (tracer)`;
  out.userData.plantTracer = true;
  if (role === 'leaves') out.userData.foliage = true;
  TRACERS.set(src, out);
  return out;
}

function levelOf(l: PlantLevel | null | undefined): ReadyLevel | null {
  if (!l || !Array.isArray(l.parts) || !l.parts.length) return null;
  const parts: ReadyPart[] = [];
  for (const p of l.parts) {
    if (!p || !isGeometry(p.geometry) || !isMaterial(p.material)) return null;
    const role = p.role === 'wood' ? 'wood' : 'leaves';
    adoptLighting(p.material);
    parts.push({
      geometry: p.geometry, material: p.material, role,
      depthMaterial: isMaterial(p.depthMaterial) ? p.depthMaterial : undefined,
      distanceMaterial: isMaterial(p.distanceMaterial) ? p.distanceMaterial : undefined,
      tracer: isMaterial(p.tracerMaterial) ? p.tracerMaterial : tracerMaterialOf(p.material, role),
      castShadow: p.castShadow !== false,
    });
  }
  return { parts, tris: parts.reduce((n, p) => n + trisOf(p.geometry), 0) };
}

/** A provider's answer as Lapin draws it, or null when it is not one (no near level, a part without geometry or material). */
export function readyOf(proto: PlantPrototype, species: Readonly<Pick<PlantSpecies, 'height'>>): ReadyPrototype | null {
  if (!proto || !Array.isArray(proto.levels)) return null;
  const near = levelOf(proto.levels[0]);
  if (!near) return null;
  const middle = levelOf(proto.levels[1]) ?? near;
  const far = levelOf(proto.levels[2]);
  const turn = proto.up === 'y' ? new THREE.Matrix4().makeRotationX(Math.PI / 2) : new THREE.Matrix4();
  const fix = turn.clone();
  if (proto.fit !== 'none') {
    const box = new THREE.Box3(), b = new THREE.Box3();
    for (const p of near.parts) {
      if (!p.geometry.boundingBox) p.geometry.computeBoundingBox();
      box.union(b.copy(p.geometry.boundingBox!).applyMatrix4(turn));
    }
    const high = box.max.z - box.min.z;
    if (!(high > 1e-6) || !Number.isFinite(high)) return null;
    const k = Math.max(0.01, species.height) / high;
    fix.premultiply(new THREE.Matrix4().makeScale(k, k, k)).premultiply(new THREE.Matrix4().makeTranslation(0, 0, -k * box.min.z));
  }
  return { levels: [near, middle, far], fix, ownColour: !!proto.ownColour };
}

/** A prototype's memory: its geometries' arrays and its pictures (4 bytes a pixel, a third more for the smaller copies). */
export function prototypeBytes(p: ReadyPrototype): number {
  const geos = new Set<THREE.BufferGeometry>(), texs = new Set<THREE.Texture>();
  for (const l of p.levels) for (const part of l?.parts ?? []) {
    geos.add(part.geometry);
    const t = new Set<{ dispose(): void }>();
    texturesOf(part.material, t);
    for (const x of t) texs.add(x as THREE.Texture);
  }
  let n = 0;
  for (const g of geos) {
    for (const a of Object.values(g.attributes)) n += (a as THREE.BufferAttribute).array?.byteLength ?? 0;
    n += g.index?.array.byteLength ?? 0;
  }
  for (const t of texs) {
    const img = t.image as { width?: number; height?: number } | undefined;
    if (img?.width && img?.height) n += Math.round(img.width * img.height * 4 * (t.generateMipmaps || (t.mipmaps?.length ?? 0) > 1 ? 4 / 3 : 1));
  }
  return n;
}

function texturesOf(m: THREE.Material, into: Set<{ dispose(): void }>) {
  for (const v of Object.values(m as unknown as Record<string, unknown>)) if (v && (v as THREE.Texture).isTexture) into.add(v as THREE.Texture);
  const u = (m as THREE.ShaderMaterial).uniforms;
  if (u) for (const x of Object.values(u)) if (x?.value && (x.value as THREE.Texture).isTexture) into.add(x.value as THREE.Texture);
}

function disposeAll(levels: (PlantLevel | ReadyLevel | null | undefined)[]) {
  const all = new Set<{ dispose(): void }>();
  for (const l of levels) for (const p of l?.parts ?? []) {
    if (!p) continue;
    if (isGeometry(p.geometry)) all.add(p.geometry);
    for (const m of [p.material, p.depthMaterial, p.distanceMaterial, (p as ReadyPart).tracer ?? (p as PlantPart).tracerMaterial]) {
      if (!isMaterial(m)) continue;
      all.add(m);
      texturesOf(m, all);
      const t = TRACERS.get(m);
      if (t) { all.add(t); TRACERS.delete(m); }
    }
  }
  for (const d of all) { try { d.dispose(); } catch { /* already gone */ } }
}

const disposePrototype = (p: PlantPrototype) => disposeAll(p.levels ?? []);

/** Every prototype of a provider let go of: its listeners told first (so they drop them), then disposed. */
function release(r: Registered) {
  const ready = [...r.entries.values()].flatMap((e) => (e.ready ? [e.ready] : []));
  r.entries.clear();
  emit({ type: 'removed', provider: r.provider.id });
  for (const p of ready) disposeAll(p.levels);
}

// ─── Registering ──────────────────────────────────────────────────────────

/**
 * SDK 1.5: adds a plant provider; returns what takes it out again (its plants Lapin's own again, everything it gave disposed,
 * its `dispose` called). A provider with the id of one there already is refused.
 */
export function addPlantProvider(provider: PlantProvider): () => void {
  if (!provider || typeof provider.id !== 'string' || !/^[\w.-]{1,80}$/.test(provider.id)) throw new Error('A plant provider has an id (letters, digits, dots, dashes).');
  if (typeof provider.accepts !== 'function' || (typeof provider.prototype !== 'function' && typeof provider.generate !== 'function')) throw new Error(`The plant provider "${provider.id}" needs accepts() and prototype() or generate().`);
  if (provider.build !== undefined && typeof provider.build !== 'function') throw new Error(`The plant provider "${provider.id}" has a build that is not a function.`);
  if (provider.version !== undefined && (typeof provider.version !== 'string' || !/^[\w.+-]{1,64}$/.test(provider.version))) throw new Error(`The plant provider "${provider.id}" has a version of letters, digits, dots, dashes and plus signs.`);
  if (PROVIDERS.some((p) => p.provider.id === provider.id)) throw new Error(`There is a plant provider "${provider.id}" already.`);
  const seeds = provider.seeds === undefined ? DEFAULT_SEEDS : Math.round(provider.seeds);
  if (!(seeds >= 1 && seeds <= MAX_SEEDS)) throw new Error(`The plant provider "${provider.id}" asks for 1 to ${MAX_SEEDS} prototypes per species.`);
  const parallel = provider.parallel === undefined ? 2 : Math.round(provider.parallel);
  if (!(parallel >= 1 && parallel <= 8)) throw new Error(`The plant provider "${provider.id}" asks for 1 to 8 prototypes at once.`);
  const r: Registered = { provider, seeds, parallel, entries: new Map(), controller: new AbortController() };
  PROVIDERS.push(r);
  ACCEPTS.clear();
  emit({ type: 'added', provider: provider.id });
  let gone = false;
  return () => {
    if (gone) return;
    gone = true;
    const i = PROVIDERS.indexOf(r);
    if (i < 0) return;
    PROVIDERS.splice(i, 1);
    ACCEPTS.clear();
    r.controller.abort();
    for (let k = QUEUE.length - 1; k >= 0; k--) if (QUEUE[k].r === r) QUEUE.splice(k, 1);
    release(r);
    try { provider.dispose?.(); } catch (err) { console.warn(`Lapin: the plant provider "${provider.id}" failed on dispose()`, err); }
    settleIdle();
  };
}

/** The providers' ids, in the order they are asked. */
export const plantProviders = (): string[] => PROVIDERS.map((p) => p.provider.id);

/** SDK 1.5: the profile providers are asked for (Mobile by default). */
export const plantProfile = (): PlantProfile => profile;

/** Every provider's prototypes let go of (asked for again as the plants are drawn), Lapin's own drawn meanwhile. */
function restart(): void {
  cappedNoted = false;
  for (const r of PROVIDERS) {
    r.controller.abort();
    r.controller = new AbortController();
    for (let k = QUEUE.length - 1; k >= 0; k--) if (QUEUE[k].r === r) QUEUE.splice(k, 1);
    release(r);
  }
  settleIdle();
}

/** SDK 1.5: another profile: every provider's prototypes let go of and asked for again, Lapin's own drawn meanwhile. */
export function setPlantProfile(p: PlantProfile): void {
  if (!PLANT_PROFILES.includes(p)) throw new Error(`"${p}" is not a plant profile (${PLANT_PROFILES.join(', ')}).`);
  if (p === profile) return;
  profile = p;
  restart();
}

let renderer: object | null = null;

/**
 * The renderer that draws the providers' prototypes (the 3D view's). Their pictures' copies in memory are let go of once
 * uploaded (plantData.ts), so another renderer (the 3D view opened again) could not upload them: when one comes and a
 * prototype's pictures were let go of, the prototypes are asked for again (from the cache: quickly). Returns what detaches it.
 */
export function attachPlantRenderer(r: object): () => void {
  if (renderer !== r) {
    const had = renderer !== null;
    renderer = r;
    if (had && PROVIDERS.some((p) => [...p.entries.values()].some((e) => e.ready && readyFreed(e.ready)))) restart();
  }
  return () => { /* kept: the next renderer is compared with it */ };
}

function readyFreed(p: ReadyPrototype): boolean {
  for (const l of p.levels) for (const part of l?.parts ?? []) {
    const t = new Set<{ dispose(): void }>();
    texturesOf(part.material, t);
    for (const x of t) if (wasFreed(x as THREE.Texture)) return true;
  }
  return false;
}
