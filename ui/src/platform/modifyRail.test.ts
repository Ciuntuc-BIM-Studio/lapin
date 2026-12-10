/** The shared Modify group is on the Architecture tab only; the right rail holds all of it (decision 2450). */
import { describe, expect, it } from 'vitest';

describe('Modify: one ribbon tab, and the right rail', () => {
  it('is on the Architecture tab only, whatever the other tabs include', async () => {
    const { ribbonTabs, modules } = await import('./modules');
    const tabs = ribbonTabs();
    const shared = modules.find((m) => m.id === 'core')!.sharedGroups!.modify;
    const ids = [...shared.tools, ...(shared.small ?? [])].map((t) => t.id);
    expect(ids.length).toBeGreaterThan(20);
    const withModify = tabs.filter((t) => t.groups.some((g) => [...g.tools, ...(g.small ?? [])].some((x) => x.id === 'modify.pin')));
    expect(withModify.map((t) => t.id)).toEqual(['architecture']);
    expect(tabs.find((t) => t.id === 'architecture')!.groups.map((g) => g.label)).toContain('Modify');
  }, 60_000);

  it('keeps every tool findable, and the rail default reaches the whole group: singles for the most used, dropdowns for the rest', async () => {
    const { modules, findTool, railIds } = await import('./modules');
    const shared = modules.find((m) => m.id === 'core')!.sharedGroups!.modify;
    const ids = [...shared.tools, ...(shared.small ?? [])].map((t) => t.id);
    const rail = railIds().filter((s): s is string => !!s).map((id) => findTool(id)!);
    const reached = new Set(rail.flatMap((t) => [t.id, ...(t.items ?? []).map((x) => x.id)]));
    for (const id of ids) {
      expect(findTool(id), id).not.toBeNull();
      expect(reached.has(id), id).toBe(true);
    }
    const singles = rail.filter((t) => !t.items).map((t) => t.id);
    for (const id of ['modify.move', 'modify.copy', 'modify.rotate', 'modify.mirror', 'modify.align', 'modify.trimExtend', 'modify.delete']) expect(singles).toContain(id);
    expect(rail.length).toBeLessThanOrEqual(14);
    const dropdowns = rail.filter((t) => t.items && t.id.startsWith('modify.rail'));
    expect(dropdowns.map((t) => t.label)).toEqual(['Transform', 'Edit', 'Element']);
    expect(dropdowns.every((t) => t.items!.every((x) => !singles.includes(x.id)))).toBe(true);
  }, 60_000);

  it('does not overwrite a rail the user set', async () => {
    const { railIds } = await import('./modules');
    const mine = ['modify.move', 'modify.copy', ...Array(38).fill(null)];
    const slots = railIds({ '@right': mine } as never);
    expect(slots.filter(Boolean)).toEqual(['modify.move', 'modify.copy']);
  }, 60_000);
});
