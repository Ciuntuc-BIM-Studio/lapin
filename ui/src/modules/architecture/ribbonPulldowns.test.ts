import { beforeAll, describe, expect, it } from 'vitest';
import { shownPulldownTool } from '../../shell/pulldown';
import type { RibbonTabDef, ToolDef } from '../../platform/module';

/** Forum topic 439 (docs/plan-ui-consolidation.md T1): variants of one element sit under one button, none is lost. */
const flat = (tools: readonly ToolDef[]): ToolDef[] => tools.flatMap((t) => [t, ...flat(t.items ?? [])]);

/** The pulldowns of this step (forum topic 439). */
const NEW = ['architecture.curtainTools', 'architecture.attachRoofTools', 'architecture.attachBottomTools', 'architecture.areaTools', 'architecture.slopeMarks', 'architecture.entranceTools', 'architecture.stairSchedules', 'architecture.sunshadeSchedules'];
let archTab: RibbonTabDef;
let bandTools: ToolDef[];
const group = (label: string) => archTab.groups.find((g) => g.label === label)!;

describe('Architecture ribbon pulldowns', () => {
  beforeAll(async () => {
    const { modules } = await import('../../platform/modules');
    archTab = modules.find((m) => m.id === 'architecture')!.tabs!.find((t) => t.id === 'architecture')!;
    bandTools = archTab.groups.flatMap((g) => [...g.tools, ...(g.small ?? [])]);
  }, 120_000);

  it('gathers the variants and keeps each tool reachable by its id', () => {
    const ids = new Set(flat(bandTools).map((t) => t.id));
    for (const id of [
      'architecture.curtainWall', 'architecture.curtainFromLines', 'architecture.curtainSystem', 'architecture.curtainSystemOnFace',
      'architecture.attachRoof', 'architecture.detachRoof', 'architecture.attachBottom', 'architecture.detachBottom',
      'architecture.areaOutline', 'architecture.areaAdd', 'architecture.areaSubtract',
      'architecture.floorSlopePoint', 'architecture.floorSlopeLine', 'architecture.floorSlopeArrow', 'architecture.floorSlopeRegion',
      'architecture.entranceSteps', 'architecture.entranceRamp', 'architecture.underStairSchedule', 'architecture.stairPiecesSchedule',
      'architecture.sunshadeSchedule', 'architecture.rollerShutterSchedule',
    ]) expect(ids.has(id), id).toBe(true);
  });

  it('keeps the main tools large, one click away', () => {
    const large = (label: string) => group(label).tools.filter((t) => !t.items);
    // Wall and Roof are split buttons (decision 2421): the button presses the tool, its arrow opens the variants.
    expect(group('Build').tools.map((t) => t.items?.[0]?.id ?? t.id)).toEqual(['architecture.wall', 'architecture.opening', 'architecture.slab', 'architecture.roof']);
    expect(group('Build').tools.filter((t) => t.split).map((t) => t.id)).toEqual(['architecture.wallTools', 'architecture.roofTools']);
    expect(large('Room').length).toBe(1);
    expect(large('Area').length).toBe(1);
    expect(large('Circulation').length).toBe(3);
  });

  it('puts each pulldown under its first tool, with no id used twice', () => {
    const pulldowns = bandTools.filter((t) => t.items?.length);
    for (const id of NEW) expect(pulldowns.some((p) => p.id === id), id).toBe(true);
    for (const p of pulldowns.filter((x) => !x.split)) {
      if (NEW.includes(p.id)) expect(p.label).toBe(p.items![0].label);
      expect(shownPulldownTool(p, null, {})).toBe(p);
      expect(shownPulldownTool(p, null, { [p.id]: p.items![1]?.id ?? p.items![0].id }).id).toBe(p.items![1]?.id ?? p.items![0].id);
    }
    const mine = flat(bandTools.filter((t) => NEW.includes(t.id))).map((t) => t.id);
    expect(new Set(mine).size).toBe(mine.length);
    // a variant gathered into a pulldown is no longer a button of its own beside it
    const loose = new Set(archTab.groups.flatMap((g) => [...g.tools, ...(g.small ?? [])]).map((t) => t.id));
    for (const id of mine.filter((i) => !NEW.includes(i))) expect(loose.has(id), id).toBe(false);
  });

  it('splits Wall and Roof: the button presses the shown tool, the variants stay reachable', () => {
    const wallSplit = bandTools.find((t) => t.id === 'architecture.wallTools')!;
    const roofSplit = bandTools.find((t) => t.id === 'architecture.roofTools')!;
    expect(wallSplit.items!.map((t) => t.id)).toEqual(['architecture.wall', 'architecture.curvedWall', 'architecture.wallFromSolids']);
    expect(roofSplit.items!.map((t) => t.id)).toEqual(['architecture.roof', 'architecture.roofConfigurator', 'architecture.joinRoofs']);
    for (const p of [wallSplit, roofSplit]) {
      expect(shownPulldownTool(p, null, {})).toBe(p.items![0]);
      expect(shownPulldownTool(p, null, { [p.id]: p.items![1].id })).toBe(p.items![1]);
      expect(shownPulldownTool(p, p.items![2]?.id ?? p.items![1].id, {}).id).toBe(p.items![2]?.id ?? p.items![1].id);
    }
    // a pulldown without the flag still shows itself and opens its list
    const plain = bandTools.find((t) => t.id === 'architecture.curtainTools')!;
    expect(plain.split).toBeUndefined();
    expect(shownPulldownTool(plain, null, {})).toBe(plain);
  });

  it('presses the shown tool on a split button and opens the list on the arrow', async () => {
    const { pressTool, openPulldownAt } = await import('../../shell/pulldown');
    const { useUi } = await import('../../app/store');
    const wallSplit = bandTools.find((t) => t.id === 'architecture.wallTools')!;
    useUi.setState({ tool: null });
    pressTool(wallSplit, null);
    expect(useUi.getState().tool).toBe('architecture.wall');
    // from Commands… or a quick slot (run) it presses the same tool
    useUi.setState({ tool: null });
    wallSplit.run!();
    expect(useUi.getState().tool).toBe('architecture.wall');
    const { useContextMenu } = await import('../../shell/ContextMenu');
    useContextMenu.setState({ at: null, items: [] });
    expect(useContextMenu.getState().items.length).toBe(0);
    const el = { getBoundingClientRect: () => ({ left: 10, bottom: 20 }) } as unknown as HTMLElement;
    openPulldownAt(wallSplit, el);
    expect(useContextMenu.getState().items.map((i) => i.label)).toEqual(['Wall', 'Curved wall', 'Wall from solids']);
    expect(useContextMenu.getState().at).toEqual({ x: 10, y: 22 });
    // a plain pulldown still opens its list on the button itself
    useContextMenu.setState({ at: null, items: [] });
    pressTool(bandTools.find((t) => t.id === 'architecture.curtainTools')!, el);
    expect(useContextMenu.getState().items.length).toBe(4);
    expect(useUi.getState().tool).toBe('architecture.wall');
  });

  it('leaves fewer buttons in the crowded groups than before', () => {
    expect(group('Build').small!.length).toBeLessThanOrEqual(5);
    expect(group('Slopes').small!.length).toBeLessThanOrEqual(3);
    expect(group('Area').small!.length).toBeLessThanOrEqual(3);
  });
});
