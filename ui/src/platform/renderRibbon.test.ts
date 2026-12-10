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
});
