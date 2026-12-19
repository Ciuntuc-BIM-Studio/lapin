import { describe, expect, it } from 'vitest';
import { createPreview, type PreviewDeps } from './preview';

/** A fake engine: what was called, in order; a timer run by hand; builds that may be held. */
function fake(opts: { refuse?: boolean; fail?: boolean } = {}) {
  const calls: string[] = [];
  let pending: (() => void) | null = null;
  let release: (() => void) | null = null;
  const statuses: string[] = [];
  const deps: PreviewDeps<{ at: number }> = {
    begin: async () => { calls.push('begin'); return !opts.refuse; },
    apply: async (s) => {
      calls.push(`apply ${s.at}`);
      if (hold) await new Promise<void>((r) => { release = r; });
      return !opts.fail;
    },
    commit: async () => { calls.push('commit'); },
    rollback: async () => { calls.push('rollback'); },
    status: (s) => statuses.push(s),
    wait: (fn) => { pending = fn; return 1; },
    stop: () => { pending = null; },
  };
  let hold = false;
  const flush = async () => { const f = pending; pending = null; f?.(); for (let i = 0; i < 10; i++) await Promise.resolve(); };
  return { calls, deps, statuses, flush, holdBuilds: (on: boolean) => { hold = on; }, release: () => { const r = release; release = null; r?.(); } };
}

const tick = async () => { for (let i = 0; i < 10; i++) await Promise.resolve(); };

describe('the shell\'s live preview (decision 3843)', () => {
  it('opens the step at the first build only, builds the newest draft after the delay, and Done commits it once', async () => {
    const f = fake();
    const p = createPreview(f.deps);
    expect(p.open).toBe(false);
    p.schedule({ at: 1 });
    p.schedule({ at: 2 });
    expect(f.calls).toEqual([]);
    await f.flush();
    expect(f.calls).toEqual(['begin', 'apply 2']);
    expect(p.open).toBe(true);
    p.schedule({ at: 3 });
    await f.flush();
    expect(f.calls).toEqual(['begin', 'apply 2', 'apply 3']);
    // Done with the draft last built: nothing built again, the step kept.
    expect(await p.done({ at: 3 })).toBe(true);
    expect(f.calls).toEqual(['begin', 'apply 2', 'apply 3', 'commit']);
    expect(p.open).toBe(false);
  });

  it('builds on Done a draft newer than the last preview, the pending timer dropped', async () => {
    const f = fake();
    const p = createPreview(f.deps);
    p.schedule({ at: 1 });
    await f.flush();
    p.schedule({ at: 2 });
    await p.done({ at: 2 });
    expect(f.calls).toEqual(['begin', 'apply 1', 'apply 2', 'commit']);
  });

  it('builds one draft at a time: a gesture during a build is built after it, the newest only', async () => {
    const f = fake();
    const p = createPreview(f.deps);
    f.holdBuilds(true);
    p.schedule({ at: 1 });
    await f.flush();
    expect(f.calls).toEqual(['begin', 'apply 1']);
    p.schedule({ at: 2 });
    await f.flush();
    p.schedule({ at: 3 });
    await f.flush();
    expect(f.calls).toEqual(['begin', 'apply 1']);
    f.holdBuilds(false);
    f.release();
    await tick();
    expect(f.calls).toEqual(['begin', 'apply 1', 'apply 3']);
  });

  it('Cancel takes the step back; with no build made there is nothing to take back', async () => {
    const f = fake();
    const p = createPreview(f.deps);
    await p.cancel();
    expect(f.calls).toEqual([]);
    p.schedule({ at: 1 });
    await f.flush();
    p.schedule({ at: 2 }); // pending, dropped
    await p.cancel();
    expect(f.calls).toEqual(['begin', 'apply 1', 'rollback']);
    expect(p.open).toBe(false);
  });

  it('waits when the step cannot open (a script is editing): Done says there was no step', async () => {
    const f = fake({ refuse: true });
    const p = createPreview(f.deps);
    p.schedule({ at: 1 });
    await f.flush();
    expect(f.calls).toEqual(['begin']);
    expect(f.statuses).toContain('blocked');
    expect(await p.done({ at: 1 })).toBe(false);
    expect(f.calls).toEqual(['begin']);
  });

  it('says a build refused, and keeps the step for the next gesture', async () => {
    const f = fake({ fail: true });
    const p = createPreview(f.deps);
    p.schedule({ at: 1 });
    await f.flush();
    expect(f.statuses).toContain('failed');
    expect(p.open).toBe(true);
  });

  it('Done with no draft (the body sent to the Parts editor) commits what was built', async () => {
    const f = fake();
    const p = createPreview(f.deps);
    p.schedule({ at: 1 });
    await f.flush();
    await p.done(null);
    expect(f.calls).toEqual(['begin', 'apply 1', 'commit']);
  });

  it('holds the step open before any build for a command of its own, and restarts it from the model as it was (decision 3885)', async () => {
    const f = fake();
    const p = createPreview(f.deps);
    expect(await p.hold()).toBe(true);
    expect(f.calls).toEqual(['begin']);
    expect(p.open).toBe(true);
    // Held again: the same step, not a second one.
    expect(await p.hold()).toBe(true);
    p.schedule({ at: 1 });
    await f.flush();
    expect(f.calls).toEqual(['begin', 'apply 1']);
    // Restarted: taken back, closed; the next build opens a new step and builds even the draft built before.
    await p.restart();
    expect(p.open).toBe(false);
    p.schedule({ at: 1 });
    await f.flush();
    expect(f.calls).toEqual(['begin', 'apply 1', 'rollback', 'begin', 'apply 1']);
    await p.cancel();
    expect(f.calls.at(-1)).toBe('rollback');
  });

  it('says blocked when the step cannot be held', async () => {
    const f = fake({ refuse: true });
    const p = createPreview(f.deps);
    expect(await p.hold()).toBe(false);
    expect(f.statuses).toContain('blocked');
  });
});
