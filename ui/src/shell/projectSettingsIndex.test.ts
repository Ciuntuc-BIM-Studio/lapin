import { describe, expect, it } from 'vitest';
import { PROJECT_GROUPS, PROJECT_INDEX, searchProject } from './projectSettingsIndex';

describe('Project settings, the index', () => {
  it('names only tools that exist and open something, each once, in known groups', async () => {
    const { findTool } = await import('../platform/modules');
    const seen = new Set<string>();
    for (const e of PROJECT_INDEX) {
      expect(PROJECT_GROUPS).toContain(e.group);
      const key = e.tool ?? `standards:${e.standards}`;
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
  it('puts Precision (Display quality) under Project with where it is kept', () => {
    const e = PROJECT_INDEX.find((x) => x.tool === 'view.displayQuality')!;
    expect(e.group).toBe('Project');
    expect(e.note).toMatch(/Precision in this project/);
  });
});
