import { describe, expect, it } from 'vitest';
import { adjustRunner, amendQueue, argOf, openAdjustLast, optionLabel, panelShown, paramLabel, staleBy, takeFocus, useAdjustPanel } from './adjustLast';
import { useSession } from '../engine/session';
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
    // A choice (what several regions become, R1): the index of another of its options.
    const mode: AdjustValue = { name: 'mode', kind: 'choice', value: [0], options: ['new', 'each', 'join'] };
    expect(argOf(mode, 2)).toBe(2);
    expect(argOf(mode, 0)).toBeNull();
    expect(argOf(mode, 3)).toBeNull();
    expect(optionLabel('each')).toBe('A solid each');
    expect(paramLabel('mode')).toBe('Make');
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

  it('forgets a refused value: the next change of another component does not send it again (audit 28.12.2026)', async () => {
    const sent: Record<string, unknown>[] = [];
    // The engine refuses a move of 99 along X (amendLast answers undefined), and takes anything else.
    const r = adjustRunner(async (args) => { sent.push(args); return (args.by as number[] | undefined)?.[0] === 99 ? undefined : {}; });
    const by: AdjustValue = { name: 'by', kind: 'vector', value: [1, 2, 0] };
    r.set(by, 99, 0);
    await Promise.resolve(); await Promise.resolve(); await Promise.resolve();
    // The model still has [1, 2, 0], and the field shows it again; Y changed to 5 is [1, 5, 0].
    r.set(by, 5, 1);
    await Promise.resolve(); await Promise.resolve(); await Promise.resolve();
    expect(sent).toEqual([{ by: [99, 2, 0] }, { by: [1, 5, 0] }]);
  });

  it('sends a refused value again when it is typed again (audit 28.12.2026)', async () => {
    const sent: Record<string, unknown>[] = [];
    const r = adjustRunner(async (args) => { sent.push(args); return undefined; });
    const len: AdjustValue = { name: 'distance', kind: 'length', value: [0.5] };
    r.set(len, 9, 0);
    await Promise.resolve(); await Promise.resolve(); await Promise.resolve();
    r.set(len, 9, 0);
    await Promise.resolve(); await Promise.resolve(); await Promise.resolve();
    expect(sent).toEqual([{ distance: 9 }, { distance: 9 }]);
  });

  it('puts the cursor in the panel once per Shift+F9, not again when the panel is mounted anew (audit 28.12.2026)', () => {
    useSession.setState({ doc: { adjust: state() } as never });
    expect(openAdjustLast()).toBe(true);
    expect(takeFocus()).toBe(true);
    // The other pane clicked, or a table view left: the panel mounts again over the same step, and the keys stay the model's.
    expect(takeFocus()).toBe(false);
    expect(openAdjustLast()).toBe(true);
    expect(takeFocus()).toBe(true);
    useSession.setState({ doc: null });
  });

  it('shows for a step of another project numbered as one closed before (audit 28.12.2026)', () => {
    const doc = (adjust: AdjustState | null) => ({ doc: { adjust } as never });
    // Step 5 of a project is a move; another element selected (or the ×) closes its panel for that step.
    useSession.setState(doc(state({ seq: 5 })));
    useAdjustPanel.setState({ dismissed: 5 });
    expect(panelShown(useSession.getState().doc?.adjust, useAdjustPanel.getState().dismissed)).toBe(false);
    // A new project: its steps are numbered from one again, and its fifth is an offset.
    useSession.setState(doc(null));
    useSession.setState(doc(state({ seq: 5 })));
    expect(panelShown(useSession.getState().doc?.adjust, useAdjustPanel.getState().dismissed)).toBe(true);
    useSession.setState({ doc: null });
  });
});
