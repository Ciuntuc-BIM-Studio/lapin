/**
 * S9 (audit 2026-11-15): one Dimension tool and one Tag tool on the ribbon. The old dimension kinds and Tag a parameter stay
 * tools: their ids and letters resolve, and each starts the one tool set to its kind or source.
 */
import { beforeEach, describe, expect, it } from 'vitest';
import { useUi } from '../app/store';
import { cancel, useCad } from '../viewport/cad/session';

const OLD = [
  ['cad.dimLinear', 'linear'], ['cad.dimAngular', 'angular'], ['cad.dimRadius', 'radial'], ['cad.dimDiameter', 'diameter'],
  ['cad.dimArc', 'arc'], ['cad.dimSlope', 'slope'], ['cad.dimOrdinate', 'ordinate'], ['cad.dimCoord', 'coordinate'],
] as const;

beforeEach(() => {
  cancel(true);
  useUi.setState({ tool: null, selected: [], selection: null, dialog: null });
});

describe('one Dimension tool and one Tag tool (S9)', () => {
  it('are on the ribbon; the old kinds are not, but keep their ids', async () => {
    const { findTool, ribbonTabs } = await import('./modules');
    // A pulldown's or split button's items stand on the ribbon under it (forum topic 439).
    const shown = new Set(ribbonTabs().flatMap((t) => t.groups.flatMap((g) => [...g.tools, ...(g.small ?? [])].flatMap((x) => [x, ...(x.items ?? [])]).map((x) => x.id))));
    for (const id of ['drafting.dimension', 'cad.tag', 'drafting.roomDimensions', 'drafting.exteriorDimensions', 'level', 'tagOpenings']) expect(shown.has(id), id).toBe(true);
    for (const [id] of OLD) {
      expect(findTool(id), id).not.toBeNull();
      // Not a button of their own: items of the Dimension button's list (in-app report #258).
      expect(ribbonTabs().some((t) => t.groups.some((g) => [...g.tools, ...(g.small ?? [])].some((x) => x.id === id))), id).toBe(false);
      expect(findTool('drafting.dimension')!.items!.some((x) => x.id === id), id).toBe(true);
    }
    expect(shown.has('drafting.tagParameter')).toBe(false);
    expect(findTool('drafting.tagParameter')).not.toBeNull();
    expect(findTool('drafting.dimension')?.shortcut).toBe('DI');
    expect(findTool('level')?.shortcut).toBe('LL');
  }, 120_000);

  it('an old kind starts the Dimension tool at its kind; the main button starts it smart', async () => {
    const { findTool, activate } = await import('./modules');
    const { useSmartDim } = await import('../modules/drafting/smartDimension');
    useCad.setState({ host: { viewId: 'v', pickDraft: () => null, pickAny: () => null, shapeOf: () => null } });
    for (const [id, kind] of [...OLD, ['level', 'level'] as const]) {
      activate(findTool(id)!);
      await new Promise((r) => setTimeout(r, 0));
      expect(useCad.getState().command, id).toBe('DIMENSION');
      expect(useSmartDim.getState().kind, id).toBe(kind);
    }
    activate(findTool('drafting.dimension')!);
    await new Promise((r) => setTimeout(r, 0));
    expect(useSmartDim.getState().kind).toBe('smart');
  }, 120_000);

  it('the Dimension button is a split button: its arrow lists the kinds with their typed commands; picking Angle starts the tool at it', async () => {
    const { findTool } = await import('./modules');
    const { useSmartDim } = await import('../modules/drafting/smartDimension');
    const { openPulldown } = await import('../shell/pulldown');
    const { useContextMenu, closeContextMenu } = await import('../shell/ContextMenu');
    useCad.setState({ host: { viewId: 'v', pickDraft: () => null, pickAny: () => null, shapeOf: () => null } });
    const dim = findTool('drafting.dimension')!;
    expect(dim.split).toBe(true);
    openPulldown(dim, { x: 10, y: 10 });
    const list = useContextMenu.getState().items;
    expect(list.map((i) => i.label)).toEqual(['Smart', 'Aligned', 'Linear', 'Angle', 'Radius', 'Diameter', 'Arc length', 'Ordinate', 'Slope', 'Level', 'Spot coordinate']);
    expect(list.find((i) => i.label === 'Angle')?.shortcut).toBe('DAN');
    list.find((i) => i.label === 'Angle')!.onSelect!();
    await new Promise((r) => setTimeout(r, 0));
    expect(useCad.getState().command).toBe('DIMENSION');
    expect(useSmartDim.getState().kind).toBe('angular');
    closeContextMenu();
  }, 120_000);

  it('Tag a parameter starts the Tag tool at the parameter source', async () => {
    const { findTool, activate } = await import('./modules');
    const { useTagPrefs } = await import('../modules/drafting/tag');
    useCad.setState({ host: { viewId: 'v', pickDraft: () => null, pickAny: () => null, shapeOf: () => null } });
    activate(findTool('drafting.tagParameter')!);
    await new Promise((r) => setTimeout(r, 0));
    expect(useCad.getState().command).toBe('TAG');
    expect(useTagPrefs.getState().source).toBe('parameter');
  }, 120_000);
});
