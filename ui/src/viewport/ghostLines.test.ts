import { describe, expect, it } from 'vitest';
import { GHOST_RENDER_ORDER, ghostLineMaterial, litLineColour } from './ghostLines';
import { useUi } from '../app/store';
import { modules } from '../platform/modules';
import type { ToolDef } from '../platform/module';

/** The cutter ghost (decision 1233; the film findings of 06.12.2026): barely seen in the Realistic display, its holes dark dots. */
describe('a cutter\'s ghost in 3D', () => {
  it('is drawn through the faces that hide it, after them, untouched by tone mapping and fog, one material a colour', () => {
    const m = ghostLineMaterial('#e8590c');
    expect(m.depthTest).toBe(false);
    expect(m.depthWrite).toBe(false);
    expect(m.toneMapped).toBe(false);
    expect(m.fog).toBe(false);
    expect(m.color.getHexString()).toBe('e8590c');
    expect(ghostLineMaterial('#e8590c')).toBe(m);
    expect(GHOST_RENDER_ORDER).toBeGreaterThan(0);
  });

  it('is shown by default and View → Cutters hides it and shows it again, deleting nothing', () => {
    expect(useUi.getState().cutters).toBe(true);
    const tool = modules.flatMap((mod) => mod.tabs ?? []).flatMap((t) => t.groups).flatMap((g) => [...g.tools, ...(g.small ?? [])])
      .find((t): t is ToolDef => (t as ToolDef).id === 'view.cutters') as ToolDef & { run: () => void };
    expect(tool).toBeTruthy();
    tool.run();
    expect(useUi.getState().cutters).toBe(false);
    tool.run();
    expect(useUi.getState().cutters).toBe(true);
  });
});

/** A driving body's ghost (decision 3180; the film findings of 13.12.2026): blue while its part is selected, not the selection's colour. */
describe('a body-less element\'s lines when lit', () => {
  const BLUE = '#2f7ad1', SELECTED = '#b5532d', CUTTER = '#e8590c';
  it('keeps a reference ghost (a driving body) in its own blue, selected, under the cursor or neither', () => {
    expect(litLineColour(BLUE, true, SELECTED, true)).toBe(BLUE);
    expect(litLineColour(BLUE, true, '#ff00ff', true)).toBe(BLUE);
    expect(litLineColour(BLUE, false, SELECTED, true)).toBe(BLUE);
  });
  it('gives a cutter\'s ghost and plain linework the selection\'s colour when lit, their own back after', () => {
    expect(litLineColour(CUTTER, true, SELECTED)).toBe(SELECTED);
    expect(litLineColour(CUTTER, false, SELECTED)).toBe(CUTTER);
    expect(litLineColour('#333333', true, SELECTED)).toBe(SELECTED);
  });
  it('draws an opening\'s outline (no colour of its own) only while lit', () => {
    expect(litLineColour('', true, SELECTED)).toBe(SELECTED);
    expect(litLineColour('', false, SELECTED)).toBeNull();
  });
});
