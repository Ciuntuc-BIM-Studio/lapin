import { describe, expect, it } from 'vitest';
import { Cancelled, DEFAULT_RATE, duration, estimateSeconds, newItem, pending, rateOf, readItem, runQueue, stillFileName, syncViews, totalSeconds, type QueueItem } from './renderQueue';

/** A queue run on a list, the list updated as the store would be. */
function harness(items: QueueItem[], failing: Record<string, string | 'cancel'> = {}) {
  const list = items.map((i) => ({ ...i }));
  const order: string[] = [];
  const hooks = {
    render: async (i: QueueItem) => {
      order.push(i.name);
      const f = failing[i.name];
      if (f === 'cancel') throw new Cancelled();
      if (f) throw new Error(f);
      return `${i.name}.png`;
    },
    update: (index: number, patch: Partial<QueueItem>) => { list[index] = { ...list[index], ...patch }; },
    now: (() => { let t = 0; return () => (t += 2000); })(),
  };
  return { list, order, run: () => runQueue(list, hooks), failing };
}

const views = () => [newItem('a', 'Facade'), newItem('b', 'Lobby'), newItem('c', 'Roof'), newItem(null, '3D')];

describe('the queue runs', () => {
  it('the ticked views in the list order, one after another', async () => {
    const h = harness(views());
    h.list[1].on = false;
    const r = await h.run();
    expect(h.order).toEqual(['Facade', 'Roof', '3D']);
    expect(r).toEqual({ done: 3, failed: 0, cancelled: false });
    expect(h.list.map((i) => i.status)).toEqual(['done', 'waiting', 'done', 'done']);
    expect(h.list[0].file).toBe('Facade.png');
    expect(h.list[0].seconds).toBe(2);
  });

  it('goes on with the next view when one fails, and says why', async () => {
    const h = harness(views(), { Lobby: 'out of memory' });
    const r = await h.run();
    expect(h.order).toEqual(['Facade', 'Lobby', 'Roof', '3D']);
    expect(r).toEqual({ done: 3, failed: 1, cancelled: false });
    expect(h.list[1].status).toBe('error');
    expect(h.list[1].error).toBe('out of memory');
  });

  it('resumes after an error: the ones done are not rendered again, the one that failed is tried again', async () => {
    const h = harness(views(), { Lobby: 'GPU lost' });
    await h.run();
    expect(pending(h.list).map((i) => i.name)).toEqual(['Lobby']);
    expect(pending(h.list, false)).toEqual([]);
    h.order.length = 0;
    delete h.failing.Lobby;
    const r = await h.run();
    expect(h.order).toEqual(['Lobby']);
    expect(r).toEqual({ done: 1, failed: 0, cancelled: false });
    expect(h.list.every((i) => i.status === 'done')).toBe(true);
    expect(h.list[1].error).toBeUndefined();
  });

  it('stops when told to, leaving that picture and the rest waiting, and takes up from there', async () => {
    const h = harness(views(), { Lobby: 'cancel' });
    const r = await h.run();
    expect(r.cancelled).toBe(true);
    expect(h.order).toEqual(['Facade', 'Lobby']);
    expect(h.list.map((i) => i.status)).toEqual(['done', 'waiting', 'waiting', 'waiting']);
    h.order.length = 0;
    delete h.failing.Lobby;
    await h.run();
    expect(h.order).toEqual(['Lobby', 'Roof', '3D']);
  });
});

describe('the time estimated', () => {
  it('follows the pixels and the samples, and the speed measured on this computer', () => {
    const hd = newItem(null, 'a', { width: 1920, height: 1080, quality: 'normal' });
    const uhd = newItem(null, 'b', { width: 3840, height: 2160, quality: 'normal' });
    // The measured figure: 1080p × 256 samples in about a minute, with its denoise.
    expect(estimateSeconds(hd)).toBeGreaterThan(55);
    expect(estimateSeconds(hd)).toBeLessThan(75);
    expect(estimateSeconds(uhd)).toBeGreaterThan(estimateSeconds(hd) * 3.5);
    expect(estimateSeconds({ ...hd, quality: 'high' })).toBeGreaterThan(estimateSeconds(hd) * 3);
    expect(estimateSeconds({ ...hd, quality: 'draft' })).toBeLessThan(estimateSeconds(hd) / 2);
    // A faster computer: the speed measured on a picture, used for the next.
    const rate = rateOf(hd, 20);
    expect(rate).toBeGreaterThan(DEFAULT_RATE);
    expect(estimateSeconds(hd, rate)).toBeCloseTo(20, 0);
  });

  it('adds up what is left', () => {
    const items = [newItem(null, 'a'), newItem('x', 'b'), { ...newItem('y', 'c'), status: 'done' as const }, { ...newItem('z', 'd'), on: false }];
    expect(totalSeconds(items)).toBeCloseTo(2 * estimateSeconds(items[0]), 5);
  });

  it('reads aloud', () => {
    expect(duration(35)).toBe('35 s');
    expect(duration(250)).toBe('4 min 10 s');
    expect(duration(7500)).toBe('2 h 05 min');
  });
});

describe('the list', () => {
  it('keeps the settings of the views already listed, adds new ones unticked and drops the ones gone', () => {
    const old = [newItem('a', 'Facade', { on: true, width: 4000, height: 3000, quality: 'high' }), newItem('gone', 'Old')];
    const next = syncViews(old, [{ id: 'a', name: 'Facade (renamed)' }, { id: 'n', name: 'New' }]);
    expect(next.map((i) => i.name)).toEqual(['Facade (renamed)', 'New']);
    expect(next[0]).toMatchObject({ on: true, width: 4000, height: 3000, quality: 'high' });
    expect(next[1].on).toBe(false);
  });

  it('reads what was kept, each field checked, a finished one started over', () => {
    expect(readItem({ name: 'x', viewId: 'v', width: 99999, height: 99999, quality: 'ultra', format: 'tiff', status: 'done' })).toMatchObject({ viewId: 'v', quality: 'normal', format: 'png8', status: 'waiting' });
    expect(readItem({ name: 'x', width: 99999, height: 99999 })!.width).toBeLessThanOrEqual(16384);
    expect(readItem(null)).toBeNull();
    expect(readItem({ viewId: 3 })).toBeNull();
  });

  it('names a file by the project, the view and the size, with no character a file system refuses', () => {
    expect(stillFileName('Casa: Ionescu', 'Fațadă/sud', 3840, 2160, 'png')).toBe('Casa Ionescu - Fațadă sud 3840x2160.png');
    expect(stillFileName('', '', 10, 10, 'jpg')).toBe('render 10x10.jpg');
  });
});

describe('the Size list', () => {
  const it0 = { width: 1920, height: 1080, status: 'waiting' as const };
  it('choosing Custom keeps the size, opens the boxes and shows Custom even at a preset size', async () => {
    const { sizeChoice, sizePatch } = await import('./renderQueue');
    expect(sizeChoice(it0)).toBe('1080p');
    const p = sizePatch(it0, 'custom')!;
    expect(p).toMatchObject({ custom: true, width: 1920, height: 1080 });
    expect(sizeChoice({ ...it0, ...p })).toBe('custom');
  });
  it('a preset sets its size and closes the boxes; an odd size is Custom by itself', async () => {
    const { sizeChoice, sizePatch } = await import('./renderQueue');
    const p = sizePatch({ ...it0, status: 'done' }, '4K')!;
    expect(p).toMatchObject({ custom: false, width: 3840, height: 2160, status: 'waiting' });
    expect(sizeChoice({ ...p, width: 3840, height: 2160 } as never)).toBe('4K');
    expect(sizeChoice({ width: 1000, height: 700 })).toBe('custom');
    expect(sizePatch(it0, 'nope')).toBeNull();
  });
});
