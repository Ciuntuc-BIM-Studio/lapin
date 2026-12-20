import { beforeAll, beforeEach, describe, expect, it, vi } from 'vitest';
import type { ToolDef } from '../../platform/module';
import type { SupportsDto } from './nodeSupports';

const query = vi.hoisted(() => vi.fn());
vi.mock('../../engine/session', async (orig) => ({ ...(await orig<typeof import('../../engine/session')>()), query }));

/**
 * The Supports group's Support button works as the loads' does (the captain's ask on the Structure panel): one button with a small arrow
 * whose list has Fixed, Pinned, Roller allowing X and Y, Roller allowing only X, Roller allowing only Y, and Custom.
 */
const CHOICES: { id: string; label: string; preset: string }[] = [
  { id: 'analysis.support.fixed', label: 'Fixed support', preset: 'fixed' },
  { id: 'analysis.support.pinned', label: 'Pinned support', preset: 'pinned' },
  { id: 'analysis.support.roller', label: 'Roller (allows X and Y)', preset: 'roller' },
  { id: 'analysis.support.rollerAlongX', label: 'Roller (allows X only)', preset: 'rollerAlongX' },
  { id: 'analysis.support.rollerAlongY', label: 'Roller (allows Y only)', preset: 'rollerAlongY' },
  { id: 'analysis.support.custom', label: 'Custom support', preset: 'custom' },
];

let split: ToolDef;
beforeAll(async () => {
  const { modules } = await import('../../platform/modules');
  const group = modules.find((m) => m.id === 'analysis')!.tabs!.find((t) => t.id === 'structure')!.groups.find((g) => g.label === 'Supports')!;
  expect(group.tools.length + (group.small?.length ?? 0)).toBe(1);
  split = group.tools[0]!;
}, 120_000);

describe('the Support button of the Supports group', () => {
  it('is one split button, with the Support tool\'s old id, listing the six choices in the order asked', () => {
    expect(split.id).toBe('analysis.support');
    expect(split.split).toBe(true);
    expect(split.items!.map((t) => [t.id, t.label])).toEqual(CHOICES.map((c) => [c.id, c.label]));
  });

  it('shows Fixed first, then the choice that is on, then the one picked last', async () => {
    const { shownPulldownTool } = await import('../../shell/pulldown');
    expect(shownPulldownTool(split, null, {}).id).toBe('analysis.support.fixed');
    expect(shownPulldownTool(split, 'analysis.support.rollerAlongY', {}).id).toBe('analysis.support.rollerAlongY');
    expect(shownPulldownTool(split, null, { 'analysis.support': 'analysis.support.custom' }).id).toBe('analysis.support.custom');
  });

  it('opens its list from the arrow and turns on the choice picked, which is then the tool that is on', async () => {
    const { openPulldownAt, usePulldownActive } = await import('../../shell/pulldown');
    const { useContextMenu } = await import('../../shell/ContextMenu');
    const { useUi } = await import('../../app/store');
    const { isSupportTool } = await import('./nodeSupports');
    useUi.setState({ tool: null });
    useContextMenu.setState({ at: null, items: [] });
    openPulldownAt(split, { getBoundingClientRect: () => ({ left: 10, bottom: 20 }) } as unknown as HTMLElement);
    const items = useContextMenu.getState().items;
    expect(items.map((i) => i.label)).toEqual(CHOICES.map((c) => c.label));
    items[3]!.onSelect();
    expect(useUi.getState().tool).toBe('analysis.support.rollerAlongX');
    expect(isSupportTool(useUi.getState().tool)).toBe(true);
    expect(usePulldownActive.getState()['analysis.support']).toBe('analysis.support.rollerAlongX');
    useUi.setState({ tool: null });
    expect(isSupportTool(useUi.getState().tool)).toBe(false);
  });
});

describe('a pick with each choice', () => {
  const nodes: SupportsDto = {
    supports: [], derived: [],
    nodes: [{ node: 'N7', at: [2, 3, 0], storeyId: 's0', placed: null }],
  };
  const ctx = (execute: ReturnType<typeof vi.fn>) => ({ storeyId: 's0', viewId: 'v', execute });
  beforeEach(() => { query.mockReset(); query.mockResolvedValue(nodes); });

  for (const c of CHOICES) {
    it(`places the support on the node under the click with the ${c.preset} preset (${c.label})`, async () => {
      const tool = split.items!.find((t) => t.id === c.id)!;
      expect(tool.gesture).toEqual({ kind: 'point' });
      const execute = vi.fn().mockResolvedValue(undefined);
      await tool.complete!({ points: [{ x: 2.1, y: 3.05 }] }, ctx(execute));
      // The node is placed by its id and where it was read, so the engine refuses it once a cut elsewhere has renumbered the nodes.
      expect(execute).toHaveBeenCalledExactlyOnceWith('analysis.placeSupport', { node: 'N7', nodeAt: [2, 3, 0], preset: c.preset });
    });

    it(`places the support on the beam's axis between its nodes with the ${c.preset} preset (${c.label}), which the analysis cuts there`, async () => {
      query.mockResolvedValue({ ...nodes, bars: [{ id: 'B1', name: 'Beam 1', storeyId: 's0', points: [[0, 5, 3], [6, 5, 3]] }] });
      const tool = split.items!.find((t) => t.id === c.id)!;
      const execute = vi.fn().mockResolvedValue(undefined);
      await tool.complete!({ points: [{ x: 3, y: 5.05 }] }, ctx(execute));
      expect(query).toHaveBeenCalledWith('analysis.supports', { bars: true });
      expect(execute).toHaveBeenCalledExactlyOnceWith('analysis.placeSupport', { at: [3, 5, 3], host: 'B1', preset: c.preset });
    });
  }

  it('places nothing on a beam the view in front hides (review of the pull request)', async () => {
    const { useShownHere } = await import('../../viewport/cad/shown');
    query.mockResolvedValue({ ...nodes, bars: [{ id: 'B1', name: 'Beam 1', storeyId: 's0', points: [[0, 5, 3], [6, 5, 3]] }] });
    const execute = vi.fn().mockResolvedValue(undefined);
    useShownHere.setState({ owner: 'plan', hides: (id) => id === 'B1' });
    try {
      await split.items![0]!.complete!({ points: [{ x: 3, y: 5.05 }] }, ctx(execute));
      expect(execute).not.toHaveBeenCalled();
      useShownHere.setState({ owner: null, hides: null });
      await split.items![0]!.complete!({ points: [{ x: 3, y: 5.05 }] }, ctx(execute));
      expect(execute).toHaveBeenCalledExactlyOnceWith('analysis.placeSupport', { at: [3, 5, 3], host: 'B1', preset: 'fixed' });
    } finally {
      useShownHere.setState({ owner: null, hides: null });
    }
  });

  it('places nothing where no analysis node or beam is near the click', async () => {
    const execute = vi.fn();
    await split.items![2]!.complete!({ points: [{ x: 9, y: 9 }] }, ctx(execute));
    expect(execute).not.toHaveBeenCalled();
  });
});
