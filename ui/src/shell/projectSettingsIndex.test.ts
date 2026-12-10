import { describe, expect, it } from 'vitest';
import { PROJECT_GROUPS, PROJECT_INDEX, entryKey, searchProject } from './projectSettingsIndex';

describe('Project settings, the index', () => {
  it('names only tools that exist and open something, each once, in known groups', async () => {
    const { findTool } = await import('../platform/modules');
    const seen = new Set<string>();
    for (const e of PROJECT_INDEX) {
      expect(PROJECT_GROUPS).toContain(e.group);
      const key = entryKey(e);
      expect(seen.has(key), key).toBe(false);
      seen.add(key);
      if (e.tool) { const t = findTool(e.tool); expect(t, e.tool).not.toBeNull(); expect(typeof t!.run, e.tool).toBe('function'); }
      else { expect(e.standards, key).toBeTruthy(); expect(e.label, key).toBeTruthy(); }
    }
  }, 120_000);
  it('leaves no group empty, and the Manage tool and every settings tool it indexes keep their ids', async () => {
    const { findTool } = await import('../platform/modules');
    for (const g of PROJECT_GROUPS) expect(PROJECT_INDEX.some((e) => e.group === g), g).toBe(true);
    for (const id of ['manage.projectSettings', 'manage.standards', 'manage.objectStyles', 'manage.hatchPatterns', 'manage.location', 'manage.tempDimensions']) expect(findTool(id), id).not.toBeNull();
  }, 120_000);
  it('searches by name, group or keyword, in any order, and skips what the edition lacks', () => {
    const label = (e: { tool: string | null; label?: string }) => (e.tool === 'rebar.settings' ? null : e.label ?? e.tool);
    expect(searchProject('', label).length).toBe(PROJECT_INDEX.length - 1);
    expect(searchProject('pens', label).map((e) => e.tool)).toContain('manage.objectStyles');
    expect(searchProject('naming rules', label).every((e) => e.group === 'Naming and rules')).toBe(true);
    expect(searchProject('rebar', label)).toEqual([]);
    expect(searchProject('zzz', label)).toEqual([]);
  });
  it('gathers lines and markers under Drafting standards, found by line weight or marker', () => {
    const label = (e: { tool: string | null; label?: string }) => e.label ?? e.tool;
    const lm = PROJECT_INDEX.filter((e) => e.section === 'Lines and markers');
    expect(lm.every((e) => e.group === 'Drafting standards')).toBe(true);
    expect(lm.map((e) => e.tool ?? e.label)).toEqual(expect.arrayContaining(['manage.objectStyles', 'Layers', 'Line types', 'Line ends', 'Frame lines', 'Marker symbols']));
    expect(searchProject('lines and markers', label).length).toBe(lm.length);
    expect(searchProject('weight', label).map((e) => e.tool ?? e.label)).toEqual(expect.arrayContaining(['manage.objectStyles', 'Layers', 'Line ends']));
  });
  it('lists what the Manage ribbon let go of, each still a tool by its id', async () => {
    const { findTool } = await import('../platform/modules');
    for (const id of ['manage.fieldAliases', 'manage.markRules', 'manage.thermalSettings', 'manage.mapTypes', 'manage.typePacks', 'manage.dxfProfiles', 'manage.classLayers', 'manage.cutOrder',
      'manage.documentTemplates', 'manage.titleBlocks', 'manage.symbols', 'manage.rules', 'manage.classifications', 'manage.projectFolder']) {
      expect(findTool(id), id).not.toBeNull();
      expect(PROJECT_INDEX.some((e) => e.tool === id), id).toBe(true);
    }
  }, 120_000);
  it('puts Display precision and the sun defaults under Project, each a dialog of its own (T3 step 4b, decisions 2631, 2633)', async () => {
    const { findTool } = await import('../platform/modules');
    for (const id of ['manage.displayPrecision', 'manage.sunDefaults']) {
      expect(PROJECT_INDEX.find((x) => x.tool === id)?.group, id).toBe('Project');
      expect(findTool(id), id).not.toBeNull();
    }
    // The 3D view's own settings are no longer listed as the project's; their tools keep their ids.
    expect(PROJECT_INDEX.some((x) => x.tool === 'view.sun' || x.tool === 'view.displayQuality')).toBe(false);
    for (const id of ['view.sun', 'view.displayQuality', 'view.renderSettings']) expect(findTool(id), id).not.toBeNull();
  }, 120_000);
});
