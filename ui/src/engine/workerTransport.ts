/**
 * The engine in a Web Worker (the web build): started once, with the engine
 * folder next to the page; its frames come back as transferred buffers. A
 * lazy part the engine fetches the first time it needs it (worker/engine.worker.ts)
 * is said to `onPart`: loading, loaded, or failed.
 *
 * A call the worker works in one go cannot be reached to stop it, so it is stopped by stopping the worker (report #148,
 * decision 1361): `restart` ends it, and the next connection starts a new one that brings back the project from the
 * recovery journal the old one was writing, before it says it is ready: the work up to the call stopped, which was never
 * in the journal (an edit is written when it is done).
 */

import type { EngineTransport } from './client';

export type PartState = 'loading' | 'loaded' | 'failed';

/**
 * A lazy part of the engine that could not be fetched. The runtime remembers an assembly it could not load for as long as
 * it runs, so only a new page brings the part; the project can still be saved, and the recovery journal keeps the work.
 */
export const ENGINE_PART_FAILED = 'This part of Lapin could not be downloaded. Check the connection, save your work and reload the page.';

/** What the worker posts (worker/engine.worker.ts). */
export interface WorkerMessage {
  ready?: boolean; failed?: string; frame?: ArrayBuffer; part?: string; state?: PartState;
  /** The recovery journal the engine writes now (it starts a new one when the project is saved or another opened). */
  journal?: string;
  /** At `ready` after a restart: why the journal could not be brought back, or null when it was. */
  restored?: string | null;
}

/** The worker, or a stand-in for it (the tests). */
export type WorkerLike = Pick<Worker, 'postMessage' | 'terminate'> & { onmessage: ((ev: MessageEvent<WorkerMessage>) => void) | null; onerror: ((ev: ErrorEvent) => void) | null };

export function workerTransport(engineFolder = new URL('engine/', document.baseURI).href, onPart?: (name: string, state: PartState) => void,
  makeWorker: () => WorkerLike = () => new Worker(new URL('./worker/engine.worker.ts', import.meta.url), { type: 'module' }) as WorkerLike): EngineTransport {
  let partFailed = false;
  let worker: WorkerLike | null = null;
  let journal: string | null = null;
  /** The journal the next worker brings back, and what to tell when it has. */
  let resume: { journal: string; done: (error: string | null) => void } | null = null;
  return {
    retries: false,
    // What the engine answers each time it reaches for the part that did not come is the runtime's own text.
    explain: (error) => (partFailed && /could not load|assembly|typeload|method not found/i.test(error) ? ENGINE_PART_FAILED : error),
    restart: () => {
      const w = worker;
      worker = null;
      w?.terminate();
      const from = journal;
      if (!from) return Promise.reject(new Error('The engine was started again, but there was no work of yours to bring back.'));
      return new Promise<void>((resolve, reject) => { resume = { journal: from, done: (error) => (error == null ? resolve() : reject(new Error(error))) }; });
    },
    connect: ({ onOpen, onMessage, onClose }) => new Promise<void>((resolve, reject) => {
      const w = makeWorker();
      worker = w;
      const restoring = resume;
      resume = null;
      let up = false;
      w.onmessage = (ev) => {
        if (worker !== w) return;
        const d = ev.data;
        if (d.frame) onMessage(d.frame);
        else if (d.journal !== undefined) journal = d.journal;
        else if (d.part && d.state) { partFailed ||= d.state === 'failed'; onPart?.(d.part, d.state); }
        else if (d.ready) {
          up = true;
          onOpen({
            send: (text, options) => w.postMessage(options?.stoppable ? { call: text, stoppable: true } : { call: text }),
            close: () => { if (worker === w) worker = null; w.terminate(); },
          });
          resolve();
          restoring?.done(d.restored ?? null);
        } else if (d.failed !== undefined) {
          w.terminate();
          restoring?.done(d.failed);
          reject(new Error(`The engine could not start: ${d.failed}`));
        }
      };
      w.onerror = (e) => {
        if (worker !== w) return;
        if (up) onClose();
        else { restoring?.done(e.message); reject(new Error(`The engine could not start: ${e.message}`)); }
      };
      w.postMessage(restoring ? { start: engineFolder, restore: restoring.journal } : { start: engineFolder });
    }),
  };
}
