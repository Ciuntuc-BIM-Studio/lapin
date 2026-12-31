/**
 * The door, window, roof and floor panels from layouts (forum topic 571, step 4; decision 5182): the layout places each field and
 * section of the class once, and whatever it does not place is still shown (Advanced › More, a module's section where it was), so
 * the panel offers exactly the fields and sections it did, with the labels the engine gives them.
 */

import { describe, expect, it } from 'vitest';
import { mergeRegistries, registryOf, resolveLayout, type LayoutItem } from './descriptors';
import type { PropertyLayoutDef } from '../../platform/module';
import { CLASS_PROPERTIES, WALL_PROPERTIES } from '../../modules/architecture/wallRows';
import { GENERIC_ROWS } from './genericRows';
import shellProperties from './properties.json';
import architectureProperties from '../../modules/architecture/props/properties.json';
import roofProperties from '../../modules/architecture/props/roofProperties.json';
import roofFields from './fixtures/roofFields.json';

const registry = mergeRegistries(registryOf(shellProperties), registryOf(architectureProperties), registryOf(roofProperties));
const layoutOf = (cls: string) => CLASS_PROPERTIES.find((d) => d.classes.includes(cls)) as PropertyLayoutDef;
const placedNames = (r: ReturnType<typeof resolveLayout>): string[] =>
  Object.values(r.tabs).flatMap((t) => [...(t?.main.basic ?? []), ...(t?.main.advanced ?? []), ...(t?.groups ?? [])]).flatMap((g) => g.items.map((i: LayoutItem) => (i.kind === 'section' ? `@${i.id}` : i.name)));

/** What the engine gives a class as fields (ArchitectureModule.cs) and the module sections that show for it. */
const CLASSES: Record<string, { fields: string[]; sections: string[] }> = {
  IfcDoor: { fields: [], sections: ['layer', 'joinery', 'egress', 'woodOpening', 'elementPhase'] },
  IfcWindow: { fields: [], sections: ['layer', 'joinery', 'woodOpening', 'elementPhase'] },
  IfcSlab: { fields: ['offset', 'cutPriority'], sections: ['layer', 'slab', 'floorSlopes', 'layerExtents', 'edgeFinish', 'paintedFinishes', 'elementPhase'] },
  IfcRoof: { fields: (roofFields as { key: string }[]).map((f) => f.key), sections: ['layer', 'roof', 'roofPanels', 'woodRoof', 'elementPhase'] },
};

describe.each(Object.keys(CLASSES))('the %s panel', (cls) => {
  const def = layoutOf(cls);
  const { fields, sections } = CLASSES[cls];
  const rows = new Set([...Object.keys(GENERIC_ROWS), ...Object.keys(def.rows)]);
  const present = sections.filter((s) => !(def.replaces ?? []).includes(s));
  // The elevation's own field (a slab's offset, a roof's eave offset) is drawn by the offset row, as the wall's.
  const shown = fields.filter((f) => f !== 'offset' && f !== 'eaveOffset');
  const r = resolveLayout(def.layout, registry, { rows, sections: present, fields: shown });

  it('has a layout every name of which the registry knows, with the same Basic as the wall', () => {
    expect(r.warnings).toEqual([]);
    const basic = r.tabs.model?.main.basic?.map((g) => g.label) ?? [];
    expect(basic).toEqual(['General', 'Geometry', 'Location']);
    const wall = WALL_PROPERTIES.layout.tabs.Design as Record<string, Record<string, string[]>>;
    expect(Object.keys(wall.Basic)).toEqual(basic);
  });

  it('shows every field and every section of the class exactly once, placed or left to Advanced › More', () => {
    const placed = placedNames(r);
    expect(new Set(placed).size).toBe(placed.length);
    const fieldsHere = placed.filter((n) => shown.includes(registry[n]?.field ?? n));
    const loose = r.unplacedFields;
    expect([...fieldsHere.map((n) => registry[n]?.field ?? n), ...loose].sort()).toEqual([...shown].sort());
    const sectionsHere = placed.filter((n) => n.startsWith('@')).map((n) => n.slice(1));
    expect([...sectionsHere, ...r.unplacedSections].sort()).toEqual([...present].sort());
  });

  it('draws the placement rows the panel had (storey, offset, elevation, pinned, linked to) in Location', () => {
    const location = r.tabs.model?.main.basic?.find((g) => g.label === 'Location');
    expect(location?.items.map((i) => (i.kind === 'section' ? '' : i.name))).toEqual(['storey', 'baseOffset', 'baseElevation', 'pinned', 'linkedTo']);
  });
});

describe('the roof\'s registry', () => {
  it('gives each field the label the engine gives it', () => {
    for (const f of roofFields as { key: string; label: string }[]) {
      const d = registry[f.key];
      if (d) expect([f.key, d.label]).toEqual([f.key, f.label]);
    }
  });
});
