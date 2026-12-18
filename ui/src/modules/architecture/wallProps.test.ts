/** The wall's Properties from descriptor files (forum topic 571): its rows, its layout and the registry agree. */

import { describe, expect, it } from 'vitest';
import { ARCHITECTURE_PROPERTIES, WALL_PROPERTIES, WALL_ROW_NAMES } from './wallRows';
import { GENERIC_ROWS } from '../../shell/props/genericRows';
import { mergeRegistries, registryOf, resolveLayout } from '../../shell/props/descriptors';
import shellProperties from '../../shell/props/properties.json';

describe('the wall\'s panel', () => {
  const registry = mergeRegistries(registryOf(shellProperties), ARCHITECTURE_PROPERTIES);
  it('has a descriptor for every row it draws', () => {
    expect(WALL_ROW_NAMES.filter((n) => !(n in registry))).toEqual([]);
  });
  it('places every row it draws, and stands in for the Wall section', () => {
    const rows = new Set([...Object.keys(GENERIC_ROWS), ...WALL_ROW_NAMES]);
    const r = resolveLayout(WALL_PROPERTIES.layout, registry, { rows, sections: [], fields: [] });
    const placed = Object.values(r.tabs).flatMap((t) => [...(t?.main.basic ?? []), ...(t?.main.advanced ?? []), ...(t?.groups ?? [])]).flatMap((g) => g.items).map((i) => (i.kind === 'section' ? i.id : i.name));
    expect(WALL_ROW_NAMES.filter((n) => !placed.includes(n))).toEqual([]);
    expect(Object.keys(GENERIC_ROWS).filter((n) => !placed.includes(n))).toEqual([]);
    expect(WALL_PROPERTIES.replaces).toEqual(['wall', 'layer']);
    expect(r.warnings).toEqual([]);
  });
});
