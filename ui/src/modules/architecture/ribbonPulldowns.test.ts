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
    expect(large('Build').map((t) => t.id)).toEqual(['architecture.wall', 'architecture.opening', 'architecture.slab', 'architecture.roof']);
    expect(large('Build').length).toBe(4);
    expect(large('Room').length).toBe(1);
    expect(large('Area').length).toBe(1);
    expect(large('Circulation').length).toBe(3);
  });

  it('puts each pulldown under its first tool, with no id used twice', () => {
    const pulldowns = bandTools.filter((t) => t.items?.length);
    for (const id of NEW) expect(pulldowns.some((p) => p.id === id), id).toBe(true);
    for (const p of pulldowns) {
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

  it('leaves fewer buttons in the crowded groups than before', () => {
    expect(group('Build').small!.length).toBeLessThanOrEqual(5);
    expect(group('Slopes').small!.length).toBeLessThanOrEqual(3);
    expect(group('Area').small!.length).toBeLessThanOrEqual(3);
  });
});
