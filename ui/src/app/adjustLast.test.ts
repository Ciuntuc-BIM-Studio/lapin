import { describe, expect, it } from 'vitest';
import { amendQueue, argOf, panelShown, paramLabel, staleBy } from './adjustLast';
import type { AdjustState, AdjustValue } from '../engine/protocol';

const state = (over: Partial<AdjustState> = {}): AdjustState => ({
  command: 'drafting.offset', label: 'Offset', seq: 7, ids: ['line', 'copy'],
  params: [{ name: 'distance', kind: 'length', value: [0.5], min: 1e-6 }], ...over,
});

describe('Adjust last operation', () => {
  it('shows while something is offered and the step was not dismissed', () => {
    expect(panelShown(state(), null)).toBe(true);
    expect(panelShown(state(), 7)).toBe(false);
    expect(panelShown(state({ seq: 8 }), 7)).toBe(true);
    expect(panelShown(state({ params: [] }), null)).toBe(false);
    expect(panelShown(null, null)).toBe(false);
  });

  it('goes stale when the selection names something the step did not touch', () => {
    expect(staleBy(state(), [])).toBe(false);
    expect(staleBy(state(), ['copy'])).toBe(false);
    expect(staleBy(state(), ['line', 'copy'])).toBe(false);
    expect(staleBy(state(), ['copy', 'wall'])).toBe(true);
    // Too many ids to send: never stale by the selection.
    expect(staleBy(state({ ids: [] }), ['wall'])).toBe(false);
  });

  it('makes the argument of one changed value', () => {
    const len: AdjustValue = { name: 'distance', kind: 'length', value: [0.5] };
    expect(argOf(len, 1.25)).toBe(1.25);
    expect(argOf(len, 0.5)).toBeNull();
    expect(argOf(len, Number.NaN)).toBeNull();
    const count: AdjustValue = { name: 'count', kind: 'count', value: [4] };
    expect(argOf(count, 5.6)).toBe(6);
    expect(argOf(count, 4.2)).toBeNull();
    const by: AdjustValue = { name: 'by', kind: 'vector', value: [0, 3, 0] };
    expect(argOf(by, 5, 1)).toEqual([0, 5, 0]);
    expect(argOf(by, 3, 1)).toBeNull();
    expect(argOf(by, 1, 3)).toBeNull();
  });

  it('names the values in words', () => {
    expect(paramLabel('by')).toBe('Displacement');
    expect(paramLabel('count')).toBe('Count');
    expect(paramLabel('somethingElse')).toBe('somethingElse');
  });

  it('sends one call at a time, the values asked meanwhile merged into the next', async () => {
    const sent: Record<string, unknown>[] = [];
    let release: () => void = () => undefined;
    const q = amendQueue((args) => { sent.push(args); return new Promise<void>((r) => { release = r; }); });
    const first = q.ask({ distance: 1 });
    expect(q.busy).toBe(true);
    q.ask({ distance: 2 });
    q.ask({ distance: 3, count: 5 });
    expect(sent).toEqual([{ distance: 1 }]);
    release();
    await Promise.resolve(); await Promise.resolve();
    expect(sent).toEqual([{ distance: 1 }, { distance: 3, count: 5 }]);
    release();
    await first;
    expect(q.busy).toBe(false);
    expect(sent.length).toBe(2);
  });
});
