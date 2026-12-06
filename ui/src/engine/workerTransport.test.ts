import { describe, expect, it } from 'vitest';
import { EngineClient } from './client';
import { workerTransport, type WorkerLike, type WorkerMessage } from './workerTransport';
import { encodeFrame } from './frame';

/** A worker the test drives by hand: what the page posted, and what the engine in it says. */
class FakeWorker implements WorkerLike {
  posted: Record<string, unknown>[] = [];
  terminated = false;
  onmessage: ((ev: MessageEvent<WorkerMessage>) => void) | null = null;
  onerror: ((ev: ErrorEvent) => void) | null = null;
  postMessage(m: unknown) { this.posted.push(m as Record<string, unknown>); }
  terminate() { this.terminated = true; }
  say(m: WorkerMessage) { this.onmessage?.({ data: m } as MessageEvent<WorkerMessage>); }
  reply(id: number, result: unknown) { this.say({ frame: encodeFrame({ id, result }, []) }); }
  calls() { return this.posted.filter((p) => p.call).map((p) => ({ ...JSON.parse(p.call as string), stoppable: p.stoppable })); }
}

const tick = () => new Promise((r) => setTimeout(r, 0));

async function started() {
  const workers: FakeWorker[] = [];
  const client = new EngineClient(workerTransport('https://x/engine/', undefined, () => { const w = new FakeWorker(); workers.push(w); return w; }));
  const status: boolean[] = [];
  client.onStatus((c) => status.push(c));
  const up = client.start();
  workers[0].say({ journal: 'a.jsonl' });
  workers[0].say({ ready: true });
  await up;
  return { client, workers, status };
}

describe('the engine in a worker, stopped midway (report #148, decision 1361)', () => {
  it('marks a stoppable call for the worker, which waits for the journal before it runs it', async () => {
    const { client, workers } = await started();
    void client.call('doc.execute', { command: 'steel.importSdnf' }, { stoppable: true }).catch(() => undefined);
    void client.call('doc.query', { name: 'x' }).catch(() => undefined);
    expect(workers[0].calls().map((c) => [c.method, c.stoppable])).toEqual([['doc.execute', true], ['doc.query', undefined]]);
  });

  it('restarts: the call waiting fails, a new worker brings back the journal the old one was writing, then the connection is back', async () => {
    const { client, workers, status } = await started();
    // Saving started a new journal: that one is the one brought back.
    workers[0].say({ journal: 'b.jsonl' });
    const importing = client.call('doc.execute', { command: 'steel.importSdnf' }, { stoppable: true });
    const restarted = client.restart('Cancelled.');
    await expect(importing).rejects.toThrow('Cancelled.');
    expect(workers[0].terminated).toBe(true);
    expect(status).toEqual([true, false]);
    await tick();
    expect(workers[1].posted[0]).toEqual({ start: 'https://x/engine/', restore: 'b.jsonl' });
    // What the stopped worker still says is not heard.
    workers[0].reply(1, { done: true });
    workers[1].say({ journal: 'b.jsonl' });
    workers[1].say({ ready: true, restored: null });
    await restarted;
    expect(status).toEqual([true, false, true]);
    // Calls go to the new worker.
    const asked = client.call('doc.query', { name: 'y' });
    workers[1].reply(workers[1].calls()[0].id, 42);
    await expect(asked).resolves.toBe(42);
    // A later restart brings back the same journal (the new engine writes on in it).
    void client.restart('Cancelled.').catch(() => undefined);
    await tick();
    expect(workers[2].posted[0]).toEqual({ start: 'https://x/engine/', restore: 'b.jsonl' });
  });

  it('says why the work could not be brought back, the engine up all the same', async () => {
    const { client, workers, status } = await started();
    const restarted = client.restart('Cancelled.');
    await tick();
    workers[1].say({ ready: true, restored: 'The journal has no start.' });
    await expect(restarted).rejects.toThrow('The journal has no start.');
    expect(status).toEqual([true, false, true]);
  });

  it('is not offered by an engine that cannot restart', () => {
    expect(new EngineClient(async () => 'ws://test').restartable).toBe(false);
    expect(new EngineClient(workerTransport('https://x/engine/', undefined, () => new FakeWorker())).restartable).toBe(true);
  });
});
