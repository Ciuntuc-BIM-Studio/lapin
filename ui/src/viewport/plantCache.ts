/**
 * The plant providers' cache (SDK 1.5, docs/plan-plant-providers.md S2): a provider's generated prototypes (plantData.ts)
 * kept between sessions, so a project opened again draws its plants without generating them. Keyed by the provider's id and
 * version, the species, the seed and the profile: another version of the library generates again.
 *
 * In the browser and the desktop app it is IndexedDB (`lapin-plants`), held to a size (the least recently used dropped
 * first); without IndexedDB (tests, a private window that refuses it) nothing is kept, and a failing store is only a
 * warning: the plants are generated as without a cache.
 */

import { plantDataBytes, type PlantData } from './plantData';

export interface PlantCache {
  get(key: string): Promise<PlantData | null>;
  put(key: string, data: PlantData): Promise<void>;
  /** Everything a provider kept (its id), or everything. */
  clear(provider?: string): Promise<void>;
}

/** The cache's key: provider id, its version, the species, the seed and the profile. */
export const plantCacheKey = (provider: string, version: string, species: string, seed: number, profile: string): string =>
  `${provider}|${version}|${species}|${seed}|${profile}`;

/** The size the IndexedDB cache is held to (its least recently used prototypes dropped past it). */
export const PLANT_CACHE_BYTES = 768 * 1024 * 1024;

/** A cache in memory (tests; a session that refuses IndexedDB could use it too), held to `cap` bytes, least recently used first out. */
export function memoryPlantCache(cap = 256 * 1024 * 1024): PlantCache & { readonly size: number; readonly bytes: number } {
  const map = new Map<string, { data: PlantData; bytes: number }>();
  let bytes = 0;
  return {
    get size() { return map.size; },
    get bytes() { return bytes; },
    async get(key) {
      const e = map.get(key);
      if (!e) return null;
      map.delete(key); map.set(key, e);
      return e.data;
    },
    async put(key, data) {
      const old = map.get(key);
      if (old) { bytes -= old.bytes; map.delete(key); }
      const b = plantDataBytes(data);
      if (b > cap) return;
      map.set(key, { data, bytes: b });
      bytes += b;
      for (const [k, e] of map) { if (bytes <= cap) break; map.delete(k); bytes -= e.bytes; }
    },
    async clear(provider) {
      for (const [k, e] of [...map]) if (!provider || k.startsWith(`${provider}|`)) { map.delete(k); bytes -= e.bytes; }
    },
  };
}

const DB = 'lapin-plants', DATA = 'data', META = 'meta', VERSION = 1;

function request<T>(r: IDBRequest<T>): Promise<T> {
  return new Promise((res, rej) => { r.onsuccess = () => res(r.result); r.onerror = () => rej(r.error); });
}

/**
 * The IndexedDB cache: the data by key in one store, { key, provider, bytes, used } in another (indexed by `used`), so that
 * marking a prototype used never writes its data again.
 */
export function indexedDbPlantCache(cap = PLANT_CACHE_BYTES, idb: IDBFactory = indexedDB): PlantCache {
  let db: Promise<IDBDatabase> | null = null;
  const open = () => (db ??= new Promise<IDBDatabase>((res, rej) => {
    const r = idb.open(DB, VERSION);
    r.onupgradeneeded = () => {
      r.result.createObjectStore(DATA);
      r.result.createObjectStore(META, { keyPath: 'key' }).createIndex('used', 'used');
    };
    r.onsuccess = () => res(r.result);
    r.onerror = () => rej(r.error);
    r.onblocked = () => rej(new Error('the plant cache is blocked by another window'));
  }));
  const stores = async (mode: IDBTransactionMode) => {
    const t = (await open()).transaction([DATA, META], mode);
    return { data: t.objectStore(DATA), meta: t.objectStore(META) };
  };
  let trimming: Promise<void> | null = null;
  const trim = () => (trimming ??= (async () => {
    try {
      const s = await stores('readwrite');
      const all = await request(s.meta.index('used').getAll()) as { key: string; bytes: number }[];
      let total = all.reduce((n, r) => n + r.bytes, 0);
      // Oldest first (the index's order): dropped until it fits.
      for (const r of all) { if (total <= cap) break; s.data.delete(r.key); s.meta.delete(r.key); total -= r.bytes; }
    } finally { trimming = null; }
  })());
  return {
    async get(key) {
      const s = await stores('readwrite');
      const [data, meta] = await Promise.all([request(s.data.get(key)) as Promise<PlantData | undefined>, request(s.meta.get(key)) as Promise<{ used: number } | undefined>]);
      if (!data || !meta) return null;
      meta.used = Date.now();
      s.meta.put(meta);
      return data;
    },
    async put(key, data) {
      const bytes = plantDataBytes(data);
      if (bytes > cap) return;
      const s = await stores('readwrite');
      s.data.put(data, key);
      await request(s.meta.put({ key, provider: key.slice(0, key.indexOf('|')), bytes, used: Date.now() }));
      void trim().catch(() => undefined);
    },
    async clear(provider) {
      const s = await stores('readwrite');
      if (!provider) { s.data.clear(); await request(s.meta.clear()); return; }
      const keys = await request(s.meta.getAllKeys()) as string[];
      for (const k of keys) if (k.startsWith(`${provider}|`)) { s.data.delete(k); s.meta.delete(k); }
    },
  };
}

let cache: PlantCache | null | undefined;

/** The cache the providers use: IndexedDB where there is one, else none (null). */
export function plantCache(): PlantCache | null {
  if (cache === undefined) {
    try { cache = typeof indexedDB !== 'undefined' ? indexedDbPlantCache() : null; } catch { cache = null; }
  }
  return cache;
}

/** Another cache (tests), or none (null); undefined goes back to the default. */
export function setPlantCache(c: PlantCache | null | undefined): void { cache = c; }

/** SDK 1.5: a provider's cached prototypes dropped (its settings' Clear cache), or every provider's. */
export async function clearPlantCache(provider?: string): Promise<void> {
  const c = plantCache();
  if (c) await c.clear(provider);
}
