/**
 * The texture library's higher resolution, fetched on demand (forum topic 660, item 4; decision 5084). Lapin ships each set's maps
 * small (textureLibrary.ts); the library at lapinbim.com has them at 2K (colour, normal, roughness). They are fetched when the
 * render starts (for the sets the scene shows: a photographed default, or a set a material named and copied) and when a set is
 * chosen in Materials, checked against the register's SHA-256, and kept in this computer's cache (IndexedDB `lapin-textures`, in
 * the browser and in the desktop app's own data alike), so they come from the network once. The render swaps them into the
 * shown textures in place, and takes them out again when it stops (the live view keeps the small ones: graphics memory).
 * Offline, or while they come, the small ones are used: the render says it quietly (useTextureFetch) and never waits long.
 */

import * as THREE from 'three';
import { create } from 'zustand';
import type { NodeDto } from '../engine/protocol';
import { HD_MAPS, hdUrl, setOf, TEXTURE_SETS, type HdMap, type TextureSet } from './textureLibrary';
import { photoImageOf } from './photoTextures';

/** What the fetching says: how many maps are on their way, and whether the last ones could not come (offline). */
export const useTextureFetch = create<{ fetching: number; failed: boolean }>(() => ({ fetching: 0, failed: false }));

export interface MapCache {
  get(key: string): Promise<Blob | null>;
  put(key: string, blob: Blob): Promise<void>;
}

const DB = 'lapin-textures', STORE = 'maps';

/** The IndexedDB cache of the library's maps; null without IndexedDB (tests, a window that refuses it): nothing is kept. */
export function indexedDbMapCache(idb: IDBFactory | undefined = typeof indexedDB === 'undefined' ? undefined : indexedDB): MapCache | null {
  if (!idb) return null;
  let db: Promise<IDBDatabase> | null = null;
  const open = () => (db ??= new Promise<IDBDatabase>((res, rej) => {
    const r = idb.open(DB, 1);
    r.onupgradeneeded = () => { r.result.createObjectStore(STORE); };
    r.onsuccess = () => res(r.result);
    r.onerror = () => rej(r.error);
  }));
  const run = async <T>(mode: IDBTransactionMode, f: (s: IDBObjectStore) => IDBRequest<T>): Promise<T> => {
    const s = (await open()).transaction(STORE, mode).objectStore(STORE);
    return new Promise<T>((res, rej) => { const r = f(s); r.onsuccess = () => res(r.result); r.onerror = () => rej(r.error); });
  };
  return {
    get: async (key) => (await run<Blob | undefined>('readonly', (s) => s.get(key) as IDBRequest<Blob | undefined>)) ?? null,
    put: async (key, blob) => { await run('readwrite', (s) => s.put(blob, key)); },
  };
}

let cache: MapCache | null | undefined;
const mapCache = () => (cache === undefined ? (cache = indexedDbMapCache()) : cache);

/** The hex SHA-256 of some bytes. */
export async function sha256(bytes: ArrayBuffer): Promise<string> {
  const d = await crypto.subtle.digest('SHA-256', bytes);
  return [...new Uint8Array(d)].map((b) => b.toString(16).padStart(2, '0')).join('');
}

/** The cache's key of a set's map. */
export const hdKey = (s: TextureSet, map: HdMap): string => `${s.id}/${s.hd?.res ?? '2k'}/${map}`;

const inFlight = new Map<string, Promise<Blob | null>>();

/**
 * A set's higher-resolution map: from the cache, else fetched from the library and checked against its hash (a file that is not
 * the registered one is refused); null when the set has none or it cannot come (offline: the caller keeps the small map).
 */
export function hdBlob(s: TextureSet, map: HdMap, fetchFn: typeof fetch = fetch, store: MapCache | null = mapCache()): Promise<Blob | null> {
  const f = s.hd?.files[map];
  const url = hdUrl(s, map);
  if (!f || !url) return Promise.resolve(null);
  const key = hdKey(s, map);
  const known = inFlight.get(key);
  if (known) return known;
  const job = (async () => {
    const kept = await store?.get(key).catch(() => null);
    if (kept && kept.size === f.bytes) return kept;
    useTextureFetch.setState((st) => ({ fetching: st.fetching + 1 }));
    try {
      const r = await fetchFn(url);
      if (!r.ok) throw new Error(`${url}: ${r.status}`);
      const bytes = await r.arrayBuffer();
      if (bytes.byteLength !== f.bytes || await sha256(bytes) !== f.sha256) throw new Error(`${url}: not the registered file`);
      const blob = new Blob([bytes], { type: 'image/jpeg' });
      await store?.put(key, blob).catch(() => undefined);
      useTextureFetch.setState({ failed: false });
      return blob;
    } catch (e) {
      console.warn('Higher-resolution texture not fetched; the shipped one is used.', e);
      useTextureFetch.setState({ failed: true });
      return null;
    } finally {
      useTextureFetch.setState((st) => ({ fetching: Math.max(0, st.fetching - 1) }));
      inFlight.delete(key);
    }
  })();
  inFlight.set(key, job);
  return job;
}

/** A set's higher-resolution maps fetched into the cache ahead (a set chosen in Materials), without waiting. */
export function prefetchHd(s: TextureSet): void {
  for (const map of HD_MAPS) void hdBlob(s, map);
}

/** The material attributes holding a copied set's images, by map. */
const IMAGE_KEYS: Record<string, HdMap> = { textureImage: 'color', normalImage: 'normal', roughnessImage: 'roughness' };

/**
 * Which shown image is which set's map: the photographed defaults' (`photo:<set>:<map>`) and the images a material copied from a
 * set it names (its textureSet).
 */
export function hdTargets(imageIds: Iterable<string>, nodes: ReadonlyMap<string, NodeDto>): Map<string, { set: TextureSet; map: HdMap }> {
  const byImage = new Map<string, { set: TextureSet; map: HdMap }>();
  for (const n of nodes.values()) {
    if (n.type !== 'IfcMaterial') continue;
    const s = setOf(n.props.textureSet);
    if (!s?.hd) continue;
    for (const [k, map] of Object.entries(IMAGE_KEYS)) if (typeof n.props[k] === 'string') byImage.set(n.props[k] as string, { set: s, map });
  }
  const out = new Map<string, { set: TextureSet; map: HdMap }>();
  for (const id of imageIds) {
    const photo = photoImageOf(id);
    if (photo) {
      const s = TEXTURE_SETS.find((x) => x.id === photo.set);
      if (s?.hd && (HD_MAPS as readonly string[]).includes(photo.map)) out.set(id, { set: s, map: photo.map as HdMap });
    } else if (byImage.has(id)) out.set(id, byImage.get(id)!);
  }
  return out;
}

/** An image element from a blob (an HTMLImageElement, so three flips it as it flips every other texture). */
function imageFrom(blob: Blob): Promise<HTMLImageElement> {
  return new Promise((res, rej) => {
    const url = URL.createObjectURL(blob);
    const img = new Image();
    img.onload = () => res(img);
    img.onerror = () => { URL.revokeObjectURL(url); rej(new Error('the texture did not decode')); };
    img.src = url;
  });
}

const swapped = new Set<THREE.Texture>();
/** The decoded higher-resolution images, by set and map: decoded once a session. */
const images = new Map<string, Promise<HTMLImageElement | null>>();

/**
 * The higher resolution swapped into the shown textures (`textures`: each with its image id) the library has: waits for them at
 * most `waitMs` (what comes later stays in the cache for the next render). Resolves with how many textures changed.
 */
export async function enableHd(textures: Iterable<[string, THREE.Texture]>, nodes: ReadonlyMap<string, NodeDto>, waitMs = 15_000): Promise<number> {
  const list = [...textures];
  const targets = hdTargets(list.map(([id]) => id), nodes);
  if (!targets.size) return 0;
  for (const { set, map } of targets.values()) {
    const key = hdKey(set, map);
    if (!images.has(key)) images.set(key, hdBlob(set, map).then((b) => (b ? imageFrom(b) : null)).catch(() => null).then((img) => { if (!img) images.delete(key); return img; }));
  }
  const timeout = new Promise<null>((res) => setTimeout(() => res(null), waitMs));
  let changed = 0;
  for (const [id, t] of list) {
    const target = targets.get(id);
    if (!target) continue;
    const img = await Promise.race([images.get(hdKey(target.set, target.map))!, timeout]);
    if (!img) continue;
    if (!swapped.has(t)) t.userData.lowImage = t.image;
    t.image = img;
    t.needsUpdate = true;
    swapped.add(t);
    changed++;
  }
  return changed;
}

/** The shipped maps back in the textures the render had swapped (the live view's graphics memory). */
export function disableHd(): number {
  let n = 0;
  for (const t of swapped) {
    if (t.userData.lowImage) { t.image = t.userData.lowImage; delete t.userData.lowImage; t.needsUpdate = true; n++; }
  }
  swapped.clear();
  return n;
}
