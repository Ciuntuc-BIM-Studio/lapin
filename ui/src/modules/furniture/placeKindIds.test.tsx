import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import type { ToolDef } from '../../platform/module';
import { modules } from '../../platform/modules';

const testIds = (html: string) => [...html.matchAll(/data-testid="([^"]+)"/g)].map((m) => m[1]);

/** The Place tool's kind picker is on screen twice while the tool is on (the command line's bar and Tool Properties): each its own id. */
describe('the Place furniture tool\'s kind picker', () => {
  it('has distinct test ids in the bar and in Tool Properties, the bar keeping furniture-kind', () => {
    const furniture = modules.find((m) => m.id === 'furniture')!;
    const place = furniture.tabs!.flatMap((t) => t.groups.flatMap((g) => g.tools.flatMap((x) => [x, ...(x.items ?? [])]))).find((t): t is ToolDef => (t as ToolDef).id === 'furniture.place')!;
    const Options = place.options!;
    const Properties = place.properties!;
    const bar = testIds(renderToStaticMarkup(<Options />));
    const props = testIds(renderToStaticMarkup(<Properties />));
    expect(bar).toContain('furniture-kind');
    expect(props).toContain('furniture-kind-properties');
    expect(props).not.toContain('furniture-kind');
    expect(bar.filter((id) => props.includes(id))).toEqual([]);
  });
});
