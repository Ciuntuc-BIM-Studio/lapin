import { beforeAll, describe, expect, it } from 'vitest';
import type { LapinModule, ToolDef } from '../platform/module';

/** Forum topic 439 (docs/plan-ui-consolidation.md T1, the tabs step): variants of one element under one button in every module's tabs; none is lost. */
const flat = (tools: readonly ToolDef[]): ToolDef[] => tools.flatMap((t) => [t, ...flat(t.items ?? [])]);

/** Per module and group: the buttons it may hold at most now (large + small), and the tool ids that must still be reachable. */
const GROUPS: { mod: string; tab: string; group: string; max: number; ids: string[] }[] = [
  { mod: 'structure', tab: 'structure', group: 'Foundation', max: 3, ids: ['structure.strip', 'structure.pad', 'structure.padsUnderColumns', 'structure.pile', 'structure.pileCap', 'structure.pilesUnderFootings'] },
  { mod: 'structure', tab: 'structure', group: 'Frame', max: 2, ids: ['structure.column', 'structure.columnsAtGrid', 'structure.beam'] },
  { mod: 'structure', tab: 'structure', group: 'Trusses', max: 1, ids: ['structure.trussFromLines', 'structure.replaceFrameLines', 'structure.memberFramesSchedule'] },
  { mod: 'wood', tab: 'wood', group: 'Schedule', max: 1, ids: ['wood.schedule', 'wood.roofTimber', 'wood.boards', 'wood.panels', 'wood.clt'] },
  { mod: 'steel', tab: 'steel', group: 'Members', max: 2, ids: ['steel.member', 'steel.column', 'steel.joist', 'steel.convert'] },
  { mod: 'steel', tab: 'steel', group: 'Ends', max: 1, ids: ['steel.mitre', 'steel.fit'] },
  { mod: 'steel', tab: 'steel', group: 'Schedules', max: 1, ids: ['steel.members', 'steel.parts'] },
  { mod: 'rebar', tab: 'rebar', group: 'Bars', max: 5, ids: ['rebar.straight', 'rebar.L', 'rebar.U', 'rebar.stirrup', 'rebar.tie', 'rebar.dot', 'rebar.polyline', 'rebar.userShape', 'rebar.alongEdges', 'rebar.spreadLine', 'rebar.asSection', 'rebar.split'] },
  { mod: 'rebar', tab: 'rebar', group: 'Sets', max: 1, ids: ['rebar.set', 'rebar.setRegion'] },
  { mod: 'rebar', tab: 'rebar', group: 'Schedule', max: 5, ids: ['rebar.schedule', 'rebar.bendingSchedule', 'rebar.shapes'] },
  { mod: 'civil', tab: 'site', group: 'Terrain', max: 10, ids: ['civil.terrainOutline', 'civil.terrainPicked', 'civil.splitTerrain', 'civil.mergeTerrains', 'civil.landxml', 'civil.landxmlExport'] },
  { mod: 'civil', tab: 'site', group: 'Import', max: 3, ids: ['civil.dem', 'civil.heightmap', 'civil.pointCloudTerrain', 'civil.dxfPoints', 'civil.contourTerrain', 'civil.geojson', 'civil.cityjson', 'civil.orthophoto', 'civil.pointCloudBuildings'] },
  { mod: 'civil', tab: 'site', group: 'Earthworks', max: 4, ids: ['civil.platform', 'civil.platformHole', 'civil.ditch', 'civil.brush'] },
  { mod: 'civil', tab: 'site', group: 'Landscape', max: 5, ids: ['civil.path', 'civil.roadFromLinework', 'civil.corridor', 'civil.retainingWall', 'civil.plant', 'civil.plantingZone', 'civil.portal', 'civil.tunnel'] },
  { mod: 'civil', tab: 'site', group: 'Drainage', max: 3, ids: [] },
  { mod: 'civil', tab: 'site', group: 'Entourage', max: 2, ids: [] },
  { mod: 'sitework', tab: 'site', group: 'Drawings', max: 2, ids: ['sitework.formworkPlan', 'sitework.formworkPlanAbove', 'sitework.schedule.formwork', 'sitework.schedule.scaffold'] },
  { mod: 'garden', tab: 'site', group: 'Garden', max: 4, ids: ['garden.bed', 'garden.row', 'garden.plot', 'garden.greenhouse'] },
  { mod: 'architecture', tab: 'interior', group: 'Painter', max: 4, ids: ['architecture.finishPainter', 'architecture.paintFinish', 'architecture.paintPick', 'architecture.paintClear', 'architecture.paintSplitRect', 'architecture.paintSplitLine'] },
  { mod: 'architecture', tab: 'interior', group: 'Ceiling', max: 3, ids: ['architecture.ceilingInRoom', 'architecture.ceilingLight', 'architecture.ceilingDiffuser'] },
  { mod: 'architecture', tab: 'interior', group: 'Skirtings', max: 3, ids: [] },
  { mod: 'architecture', tab: 'architecture', group: 'Balconies', max: 4, ids: ['architecture.balcony', 'architecture.balconyOutline', 'architecture.galleryEdge', 'architecture.balconyConfigurator'] },
  { mod: 'architecture', tab: 'architecture', group: 'Joins', max: 6, ids: ['architecture.join', 'architecture.mitreNew', 'architecture.joinCapture'] },
  { mod: 'architecture', tab: 'architecture', group: 'Sweeps', max: 3, ids: ['architecture.wallSweep', 'architecture.wallReveal', 'architecture.sweepSelected', 'architecture.revealSelected'] },
  { mod: 'furniture', tab: 'interior', group: 'Furniture', max: 1, ids: ['furniture.chairsAround'] },
  { mod: 'furniture', tab: 'interior', group: 'Schedules', max: 1, ids: ['furniture.schedule', 'furniture.byRoom', 'furniture.kitchenUnits', 'furniture.cutList'] },
  { mod: 'drafting', tab: 'draft', group: 'Shapes', max: 1, ids: ['cad.union', 'cad.subtract', 'cad.intersect', 'cad.merge'] },
  { mod: 'drafting', tab: 'draft', group: 'Fill', max: 2, ids: ['cad.hatch', 'cad.hatchDraw', 'cad.saveHatch'] },
  { mod: 'drafting', tab: 'draft', group: 'Linework', max: 2, ids: ['cad.linework', 'cad.lwJoin', 'cad.lwTrim', 'cad.lwExtend', 'cad.lwReset'] },
  { mod: 'drafting', tab: 'annotate', group: 'Sheets', max: 3, ids: ['cad.revcloud'] },
  { mod: 'drafting', tab: 'annotate', group: 'Dimension', max: 6, ids: ['cad.dimAdd', 'cad.dimDel'] },
  { mod: 'analysis', tab: 'structure', group: 'Loads', max: 4, ids: ['analysis.areaLoad', 'analysis.lineLoad', 'analysis.pointLoad', 'analysis.importLoads', 'analysis.importCases'] },
  { mod: 'analysis', tab: 'structure', group: 'Supports', max: 1, ids: ['analysis.support', 'analysis.support.fixed', 'analysis.support.pinned', 'analysis.support.roller', 'analysis.support.rollerAlongX', 'analysis.support.rollerAlongY', 'analysis.support.custom'] },
  { mod: 'phases', tab: 'manage', group: 'Phase of selection', max: 1, ids: ['phases.created', 'phases.demolish', 'phases.temporary'] },
  { mod: 'core', tab: 'view', group: 'Panels', max: 1, ids: ['view.panels.default', 'view.panels.swapped', 'view.panels.bothLeft', 'view.panels.bothRight', 'view.panels.floatBrowser', 'view.panels.floatProps'] },
  { mod: 'core', tab: 'view', group: 'Render', max: 3, ids: ['view.render', 'view.renderSettings', 'view.renderMovie', 'view.renderQueue'] },
  { mod: 'core', tab: 'view', group: 'Cut', max: 2, ids: ['view.sectionBox', 'view.sectionBoxFitSelection', 'view.cutAtPlan'] },
  { mod: 'core', tab: 'view', group: 'Select', max: 7, ids: ['view.hide', 'view.isolate', 'view.unhide', 'view.3dActiveStorey', 'view.3dStoreyAndBelow', 'view.3dAllStoreys'] },
  { mod: 'core', tab: 'manage', group: 'Settings', max: 14, ids: ['manage.profiles', 'manage.profileLibraries'] },
];
/** Tools that every module still offers, by id, whichever pulldown holds them (it never loses one). */
const MUST: string[] = GROUPS.flatMap((g) => g.ids);

let mods: readonly LapinModule[];
beforeAll(async () => { mods = (await import('../platform/modules')).modules; }, 120_000);

describe('Ribbon pulldowns of every tab (forum topic 439)', () => {
  it('keeps every grouped tool resolvable, by id, in its module', async () => {
    const { allTools, findTool } = await import('../platform/modules');
    expect(allTools().length).toBeGreaterThan(0);
    const missing = MUST.filter((id) => !findTool(id));
    expect(missing).toEqual([]);
  });

  it('puts each tool of a group inside its buttons, and leaves fewer buttons in the crowded groups', () => {
    for (const g of GROUPS) {
      const m = mods.find((x) => x.id === g.mod)!;
      expect(m, g.mod).toBeTruthy();
      const groups = (m.tabs ?? []).filter((t) => t.id === g.tab).flatMap((t) => t.groups).filter((x) => x.label === g.group);
      expect(groups.length, `${g.mod}/${g.tab}/${g.group}`).toBeGreaterThan(0);
      const buttons = groups.flatMap((x) => [...x.tools, ...(x.small ?? [])]);
      expect(buttons.length, `${g.mod}/${g.tab}/${g.group}`).toBeLessThanOrEqual(g.max);
      const inside = new Set(flat(buttons).map((t) => t.id));
      for (const id of g.ids) expect(inside.has(id), `${g.mod}/${g.group}: ${id}`).toBe(true);
    }
  });

  it('uses no tool id twice inside one pulldown or split button, and gives each its first tool\'s name unless it names itself', () => {
    for (const m of mods) for (const t of m.tabs ?? []) for (const g of t.groups) {
      const buttons = [...g.tools, ...(g.small ?? [])].filter((b) => b.items?.length);
      for (const b of buttons) {
        const ids = b.items!.map((i) => i.id);
        expect(new Set(ids).size, b.id).toBe(ids.length);
        if (b.split) expect(b.label).toBe(b.items![0].label);
      }
    }
  });

  it('keeps Join walls a split button with Mitre new corners and the capture distance as variants', () => {
    const m = mods.find((x) => x.id === 'architecture')!;
    const g = m.tabs!.find((t) => t.id === 'architecture')!.groups.find((x) => x.label === 'Joins')!;
    const b = g.tools[0];
    expect(b.split).toBe(true);
    expect(b.items!.map((i) => i.id)).toEqual(['architecture.join', 'architecture.mitreNew', 'architecture.joinCapture']);
  });

  it('labels the two Site import pulldowns neutrally and keeps their icons', () => {
    const m = mods.find((x) => x.id === 'civil')!;
    const g = m.tabs!.find((t) => t.id === 'site')!.groups.find((x) => x.label === 'Import')!;
    const by = (id: string) => [...g.tools, ...(g.small ?? [])].find((t) => t.id === id)!;
    expect(by('civil.terrainImportTools').label).toBe('Import terrain');
    expect(by('civil.mapDataTools').label).toBe('Import map data');
    expect(by('civil.terrainImportTools').icon).toBeTruthy();
    expect(by('civil.mapDataTools').icon).toBeTruthy();
  });

  it('keeps the Draft tab one low band: its own groups hold small buttons only, every tool still there', async () => {
    const { findTool } = await import('../platform/modules');
    const draft = mods.find((x) => x.id === 'drafting')!.tabs!.find((t) => t.id === 'draft')!;
    for (const g of draft.groups) {
      expect(g.tools.length, `Draft/${g.label}`).toBe(0);
      expect((g.small ?? []).length, `Draft/${g.label}`).toBeLessThanOrEqual(9);
    }
    const ids = ['cad.line', 'cad.pline', 'cad.spline', 'cad.rect', 'cad.circle', 'cad.arc', 'cad.ellipse', 'cad.freehand', 'cad.revcloud', 'cad.wipeout', 'cad.move', 'cad.copy', 'cad.rotate', 'cad.mirror', 'cad.stretch', 'cad.scale', 'cad.array', 'cad.erase', 'cad.offset', 'cad.trim', 'cad.extend', 'cad.fillet', 'cad.connect', 'cad.chamfer', 'cad.join', 'cad.explode', 'cad.divide', 'cad.measureAlong', 'cad.symbol', 'cad.saveSymbol', 'cad.linework', 'drafting.convert', 'drafting.convertLayers', 'drafting.layers', 'cad.layerVis', 'drafting.importDxf', 'drafting.importTrace', 'drafting.order.front', 'drafting.orderSteps'];
    const inside = new Set(flat(draft.groups.flatMap((g) => [...g.tools, ...(g.small ?? [])])).map((t) => t.id));
    for (const id of ids) { expect(findTool(id), id).toBeTruthy(); }
    expect([...inside].filter((id) => ids.includes(id)).length).toBeGreaterThan(30);
  });

  it('lets the Draft groups bring named buttons out in Comfortable, every one with a description', async () => {
    const draft = mods.find((x) => x.id === 'drafting')!.tabs!.find((t) => t.id === 'draft')!;
    for (const g of draft.groups) expect(g.named, `Draft/${g.label}`).toBeGreaterThan(0);
    const cad = flat(draft.groups.flatMap((g) => [...g.tools, ...(g.small ?? [])])).filter((t) => t.id.startsWith('cad.') && !t.id.startsWith('cad.lw') && !['cad.intersect', 'cad.merge', 'cad.hatchDraw'].includes(t.id));
    expect(cad.filter((t) => !t.tooltip).map((t) => t.id)).toEqual([]);
  });
});
