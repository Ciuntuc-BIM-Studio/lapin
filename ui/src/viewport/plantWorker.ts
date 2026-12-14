/**
 * A plant provider's Web Worker (SDK 1.5, docs/plan-plant-providers.md S2): `plantWorker` gives a provider a `generate` that
 * asks its worker for a prototype's data (plantData.ts) and gets it back transferred, so a generator never runs on the main
 * thread. The worker is the provider's own (an extension builds it into its plug-in, as a blob); it answers this protocol:
 *
 *   main → worker   { id, request: { species, seed, index, profile }, extra }  a prototype wanted (extra: the provider's own)
 *   main → worker   { id, cancel: true }                                    no longer wanted (it may stop or answer anyway)
 *   worker → main   { id, data }  (data's buffers in the transfer list)      or  { id, error: 'why' }  or  { id, data: null }
 *
 * Several workers (`size`) share the requests, each one at a time. A worker that fails (an error event) is replaced, its
 * requests rejected. `terminate` stops them all.
 */

import type { PlantData } from './plantData';
import { plantBuffers } from './plantData';
import type { PlantRequest } from './plantProviders';

/** What a worker is sent: the request without its signal. */
export type PlantWorkerRequest = Omit<PlantRequest, 'signal'>;

export interface PlantWorkerPool {
  /** Asks a worker for a prototype; `extra` (structured-cloneable) goes with it, the provider's own (its species' name in its library). */
  generate(request: PlantRequest, extra?: unknown): Promise<PlantData | null>;
  terminate(): void;
  /** Requests sent and not answered. */
  readonly pending: number;
}

interface Slot { worker: Worker; busy: number }

/** A pool of `size` workers (1 by default) made by `make`. */
export function plantWorker(make: () => Worker, size = 1): PlantWorkerPool {
  let next = 1;
  let gone = false;
  const waiting = new Map<number, { resolve: (d: PlantData | null) => void; reject: (e: unknown) => void; slot: Slot }>();
  const slots: Slot[] = [];
  const spawn = (): Slot => {
    const slot: Slot = { worker: make(), busy: 0 };
    slot.worker.onmessage = (e: MessageEvent<{ id: number; data?: PlantData | null; error?: string }>) => {
      const w = waiting.get(e.data?.id);
      if (!w) return;
      waiting.delete(e.data.id);
      slot.busy--;
      if (e.data.error) w.reject(new Error(e.data.error));
      else w.resolve(e.data.data ?? null);
    };
    slot.worker.onerror = (e) => {
      e.preventDefault?.();
      const i = slots.indexOf(slot);
      for (const [id, w] of waiting) if (w.slot === slot) { waiting.delete(id); w.reject(new Error(e.message || 'the plant worker failed')); }
      try { slot.worker.terminate(); } catch { /* gone */ }
      if (i >= 0 && !gone) slots[i] = spawn();
    };
    return slot;
  };
  for (let i = 0; i < Math.max(1, Math.min(8, Math.round(size))); i++) slots.push(spawn());
  return {
    get pending() { return waiting.size; },
    generate(request, extra) {
      if (gone) return Promise.resolve(null);
      const { signal, ...plain } = request;
      if (signal?.aborted) return Promise.resolve(null);
      const slot = slots.reduce((a, b) => (b.busy < a.busy ? b : a));
      const id = next++;
      return new Promise<PlantData | null>((resolve, reject) => {
        waiting.set(id, { resolve, reject, slot });
        slot.busy++;
        signal?.addEventListener('abort', () => {
          if (!waiting.has(id)) return;
          waiting.delete(id);
          slot.busy--;
          slot.worker.postMessage({ id, cancel: true });
          resolve(null);
        }, { once: true });
        slot.worker.postMessage({ id, request: { ...plain, species: { ...plain.species } } satisfies PlantWorkerRequest, extra });
      });
    },
    terminate() {
      gone = true;
      for (const [, w] of waiting) w.resolve(null);
      waiting.clear();
      for (const s of slots) { try { s.worker.terminate(); } catch { /* gone */ } }
      slots.length = 0;
    },
  };
}

/** For a worker's own code: its answer posted with its data's buffers transferred (a copy of this is what a worker runs). */
export function postPlantData(post: (message: unknown, transfer: Transferable[]) => void, id: number, data: PlantData | null): void {
  post({ id, data }, data ? plantBuffers(data) : []);
}
