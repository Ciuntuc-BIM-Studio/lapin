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
 */

import * as THREE from 'three';
import { mixSeed, type PlantSpecies } from './vegetation';
import { adoptLighting } from './roomLight3d';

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

/** A source of plants for the species it accepts (an extension's, SDK 1.5). */
export interface PlantProvider {
  /** Its name, unique among providers (the extension's id). */
  id: string;
  /** Whether it draws this species (asked once per species while it is registered). */
  accepts(species: Readonly<PlantSpecies>): boolean;
  /** One prototype, or null when it has none after all (Lapin's stays). Rejections are taken as null. */
  prototype(request: PlantRequest): Promise<PlantPrototype | null>;
  /** Prototypes per species (1 … 16, default 4). */
  seeds?: number;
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

type Entry = { state: 'pending' | 'ready' | 'failed'; ready?: ReadyPrototype };

interface Registered {
  provider: PlantProvider;
  seeds: number;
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

const emit = (e: PlantProviderEvent) => { for (const l of [...LISTENERS]) { try { l(e); } catch (err) { console.warn('Lapin: a plant provider listener failed', err); } } };

/** Told when a provider's prototype is ready, or a provider comes or goes; returns what stops it. */
export function onPlantProviders(listener: (e: PlantProviderEvent) => void): () => void {
  LISTENERS.add(listener);
  return () => { LISTENERS.delete(listener); };
}

/** A species' identity for the providers: its name, Latin name, Lapin kind and type. */
export const speciesKey = (s: Readonly<PlantSpecies>): string => `${s.name}|${s.latin ?? ''}|${s.kind}|${s.type ?? ''}`;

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

// ─── The queue: one prototype at a time, a frame between ─────────────────

const QUEUE: { r: Registered; key: string; request: PlantRequest }[] = [];
let running = false;
let idleWaiters: (() => void)[] = [];

function settleIdle() {
  if (running || QUEUE.length) return;
  const w = idleWaiters;
  idleWaiters = [];
  for (const f of w) f();
}

function pump(): void {
  if (running) return;
  const job = QUEUE.shift();
  if (!job) { settleIdle(); return; }
  running = true;
  // A frame (a task) before each: a generator on the main thread never holds more than one prototype's time.
  setTimeout(() => {
    const { r, key, request } = job;
    const live = () => PROVIDERS.includes(r) && !request.signal.aborted && r.entries.get(key)?.state === 'pending';
    const done = () => { running = false; pump(); };
    if (!live()) { r.entries.delete(key); done(); return; }
    let answer: Promise<PlantPrototype | null>;
    try { answer = Promise.resolve(r.provider.prototype(request)); } catch (err) { answer = Promise.reject(err); }
    answer.then((proto) => {
      if (!live()) { if (proto) disposePrototype(proto); return; }
      const ready = proto ? readyOf(proto, request.species) : null;
      if (!ready) {
        if (proto) disposePrototype(proto);
        r.entries.set(key, { state: 'failed' });
        return;
      }
      r.entries.set(key, { state: 'ready', ready });
      emit({ type: 'ready', key });
    }, (err) => {
      if (!request.signal.aborted) console.warn(`Lapin: the plant provider "${r.provider.id}" failed on ${request.species.name} (${request.index})`, err);
      if (PROVIDERS.includes(r) && r.entries.get(key)?.state === 'pending') r.entries.set(key, { state: 'failed' });
    }).finally(done);
  }, 0);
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
  if (typeof provider.accepts !== 'function' || typeof provider.prototype !== 'function') throw new Error(`The plant provider "${provider.id}" needs accepts() and prototype().`);
  if (PROVIDERS.some((p) => p.provider.id === provider.id)) throw new Error(`There is a plant provider "${provider.id}" already.`);
  const seeds = provider.seeds === undefined ? DEFAULT_SEEDS : Math.round(provider.seeds);
  if (!(seeds >= 1 && seeds <= MAX_SEEDS)) throw new Error(`The plant provider "${provider.id}" asks for 1 to ${MAX_SEEDS} prototypes per species.`);
  const r: Registered = { provider, seeds, entries: new Map(), controller: new AbortController() };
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

/** SDK 1.5: another profile: every provider's prototypes let go of and asked for again, Lapin's own drawn meanwhile. */
export function setPlantProfile(p: PlantProfile): void {
  if (!PLANT_PROFILES.includes(p)) throw new Error(`"${p}" is not a plant profile (${PLANT_PROFILES.join(', ')}).`);
  if (p === profile) return;
  profile = p;
  for (const r of PROVIDERS) {
    r.controller.abort();
    r.controller = new AbortController();
    for (let k = QUEUE.length - 1; k >= 0; k--) if (QUEUE[k].r === r) QUEUE.splice(k, 1);
    release(r);
  }
  settleIdle();
}
