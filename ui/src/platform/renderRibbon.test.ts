/** The render tools stand in a group before Graphics, whose many tools run past a 1536 px window (the filming of the render tutorial). */
import { describe, expect, it } from 'vitest';

describe('View tab: the render tools', () => {
  it('are in a Render group that comes before the long Graphics group', async () => {
    const { ribbonTabs } = await import('./modules');
    const view = ribbonTabs().find((t) => t.id === 'view')!;
    const labels = view.groups.map((g) => g.label);
    expect(labels).toContain('Render');
    expect(labels.indexOf('Render')).toBeLessThan(labels.indexOf('Graphics'));
    const render = view.groups.find((g) => g.label === 'Render')!.tools.flatMap((t) => [t, ...(t.items ?? [])]).map((t) => t.id);
    for (const id of ['view.displayQuality', 'view.render', 'view.renderMovie', 'view.renderQueue']) expect(render).toContain(id);
    const graphics = view.groups.find((g) => g.label === 'Graphics')!.tools.map((t) => t.id);
    expect(graphics).not.toContain('view.displayQuality');
  }, 60_000);

  it('has a Render tab of shortcuts beside it, nothing moved off View (forum topic 660, decision 5043)', async () => {
    const { ribbonTabs } = await import('./modules');
    const tabs = ribbonTabs();
    const render = tabs.find((t) => t.id === 'render')!;
    expect(render).toBeTruthy();
    expect(tabs.indexOf(render)).toBeLessThan(tabs.findIndex((t) => t.id === 'view'));
    const groups = Object.fromEntries(render.groups.map((g) => [g.label, [...g.tools, ...(g.small ?? [])].flatMap((t) => [t, ...(t.items ?? [])]).map((t) => t.id)]));
    expect(groups.Camera).toEqual(expect.arrayContaining(['view.camera', 'view.saveView3d']));
    expect(groups.Lighting).toContain('view.sun');
    expect(groups.Materials).toContain('manage.materials');
    expect(groups.Render).toEqual(expect.arrayContaining(['view.render', 'view.renderSettings', 'view.renderMovie', 'view.renderQueue', 'view.displayQuality']));
    expect(groups.Send).toEqual(['render.sendToRenderer', 'render.sendToBlender']);
    // Still where they were.
    const view = tabs.find((t) => t.id === 'view')!;
    const viewIds = view.groups.flatMap((g) => [...g.tools, ...(g.small ?? [])]).flatMap((t) => [t, ...(t.items ?? [])]).map((t) => t.id);
    for (const id of ['view.render', 'view.sun', 'view.displayQuality', 'view.camera']) expect(viewIds).toContain(id);
  }, 60_000);
});
