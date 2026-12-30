/** The Properties panel from descriptor files (forum topic 571): a layout resolved against the registry and what an element has. */

import { describe, expect, it, vi } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { mergeRegistries, registryOf, resolveLayout, shownFor, type ClassLayout, type LayoutItem } from './descriptors';
import { PropRow } from './PropRow';
import shellProperties from './properties.json';
import architectureProperties from '../../modules/architecture/props/properties.json';
import wallLayout from '../../modules/architecture/props/wall.json';

const registry = mergeRegistries(registryOf(shellProperties), registryOf(architectureProperties));
/** The rows the shell and the architecture module draw for a wall (wallRows.tsx, genericRows.tsx). */
const WALL_ROWS = new Set([
  'layer', 'storey', 'baseOffset', 'baseElevation', 'pinned', 'linkedTo',
  'type', 'buildUp', 'ownMaterial', 'thickness', 'height', 'length', 'axisLength', 'referenceLine', 'referenceOffset', 'arcRise', 'arcRadius', 'arcAngle', 'lean', 'leanFrom', 'leanOpenings', 'profile', 'layersRun',
  'top', 'topOffset', 'finishedFloor', 'startShape', 'startAngle', 'endShape', 'endAngle', 'wrapTop', 'wrapBottom', 'thicknessTop', 'thicknessEnd', 'taperFace', 'taperLayer', 'assemblyData',
]);
/** A wall's sections today (its Wall section, the core's layer and joins, the architecture's, other modules'). */
const WALL_SECTIONS = ['wall', 'autoJoin', 'layerExtents', 'wallSweeps', 'paintedFinishes', 'areaRole', 'woodWall', 'earthChecks', 'elementPhase'];
/** The class fields a wall shows (an unconnected one: its height), its base offset left out (a row draws it). */
const WALL_FIELDS = ['height', 'finishedFloor', 'cutPriority', 'roofTop', 'hatchAlign'];

const names = (items: readonly LayoutItem[]) => items.map((i) => (i.kind === 'section' ? `@${i.id}` : i.name));

describe('resolveLayout: the wall', () => {
  const r = resolveLayout(wallLayout, registry, { rows: WALL_ROWS, sections: WALL_SECTIONS, fields: WALL_FIELDS });

  it('puts Basic first with General, Geometry and Location, each its rows in the layout\'s order', () => {
    const basic = r.tabs.model?.main.basic ?? [];
    expect(basic.map((g) => g.label)).toEqual(['General', 'Geometry', 'Location']);
    expect(names(basic[0].items)).toEqual(['type', 'buildUp', 'ownMaterial', 'layer']);
    expect(names(basic[1].items)).toEqual(['thickness', 'height', 'length', 'axisLength', 'referenceLine', 'referenceOffset', 'arcRise', 'arcRadius', 'arcAngle', 'lean', 'leanFrom', 'leanOpenings', 'profile', 'layersRun']);
    expect(names(basic[2].items)).toEqual(['storey', 'baseOffset', 'baseElevation', 'top', 'topOffset', 'finishedFloor', 'pinned', 'linkedTo']);
    expect(basic[1].id).toBe('model.basic.Geometry');
  });

  it('puts what is the wall\'s own under Advanced, a module\'s section where the layout names it and a class field drawn by its generic row', () => {
    const advanced = r.tabs.model?.main.advanced ?? [];
    expect(advanced.map((g) => g.label)).toEqual(['Ends', 'Joins', 'Construction', 'Sweeps and reveals', 'Painted finishes']);
    const joins = advanced[1].items;
    expect(names(joins)).toEqual(['@autoJoin', 'cutPriority', 'topUnderRoof']);
    expect(joins[2]).toMatchObject({ kind: 'field', field: 'roofTop' });
    // Made from solids: its section does not show for this wall, so the sub-category is left out.
    expect(advanced.some((g) => g.label === 'Made from solids')).toBe(false);
  });

  it('maps the proposal\'s tabs onto today\'s: Display onto 2D / View, Data onto Data / Info', () => {
    expect(names(r.tabs.view?.groups[0].items ?? [])).toEqual(['hatchAlignment']);
    expect(r.tabs.data?.groups.map((g) => g.label)).toEqual(['Identity', 'Performance']);
  });

  it('leaves the sections it does not place for the panel to show where they were, and covers the fields its rows draw', () => {
    expect(r.unplacedSections).toEqual(['wall', 'woodWall', 'earthChecks', 'elementPhase']);
    expect(r.unplacedFields).toEqual([]);
    expect(r.warnings).toEqual([]);
  });

  it('letters the rows its picture measures', () => {
    const geometry = r.tabs.model?.main.basic?.[1];
    expect(geometry?.picture).toBe('Geometry');
    expect(geometry?.items.filter((i) => i.kind !== 'section' && i.letter).map((i) => [i.kind !== 'section' && i.name, i.kind !== 'section' && i.letter]))
      .toEqual([['thickness', 'A'], ['height', 'B'], ['length', 'C']]);
  });

  it('shows a new class field no row draws as one left over', () => {
    const more = resolveLayout(wallLayout, registry, { rows: WALL_ROWS, sections: [], fields: [...WALL_FIELDS, 'somethingNew'] });
    expect(more.unplacedFields).toEqual(['somethingNew']);
  });
});

describe('resolveLayout: what it does not know', () => {
  const layout: ClassLayout = {
    object: 'Test', version: 1,
    tabs: { Design: { Basic: { General: ['type', 'noSuchProperty', 'storey', '@missingSection', '@parameters'] } }, Elsewhere: { X: ['type'] } },
  };

  it('skips an unknown name and an unknown tab with a warning, and goes on', () => {
    const warn = vi.fn();
    const r = resolveLayout(layout, registry, { rows: new Set(['type', 'storey']), sections: [], fields: [], warn });
    expect(names(r.tabs.model?.main.basic?.[0].items ?? [])).toEqual(['type', 'storey']);
    expect(warn).toHaveBeenCalledTimes(2);
    expect(warn.mock.calls[0][0]).toContain('noSuchProperty');
    expect(warn.mock.calls[1][0]).toContain('Elsewhere');
  });

  it('hides a known property the class does not have (no row, no field), without a warning', () => {
    const warn = vi.fn();
    const r = resolveLayout({ object: 'T', version: 1, tabs: { Design: { Basic: { General: ['type', 'cutPriority'] } } } }, registry, { rows: new Set(['type']), sections: [], fields: [], warn });
    expect(names(r.tabs.model?.main.basic?.[0].items ?? [])).toEqual(['type']);
    expect(warn).not.toHaveBeenCalled();
  });

  it('never crashes on a broken file: nothing placed, every section and field left for the panel', () => {
    const warn = vi.fn();
    const r = resolveLayout({ object: 'Broken', version: 1, tabs: 'oops' } as unknown as ClassLayout, registry, { rows: new Set(), sections: ['a'], fields: ['f'], warn });
    expect(r.tabs).toEqual({});
    expect(r.unplacedSections).toEqual(['a']);
    expect(r.unplacedFields).toEqual(['f']);
    expect(warn).toHaveBeenCalledTimes(1);
    const r2 = resolveLayout({ object: 'B', version: 1, tabs: { Design: { Basic: { General: 'type' } } } } as unknown as ClassLayout, registry, { rows: new Set(['type']), sections: [], fields: [], warn });
    expect(r2.tabs.model?.main.basic ?? []).toEqual([]);
  });

  it('places a property once, the first time a layout names it', () => {
    const r = resolveLayout({ object: 'T', version: 1, tabs: { Design: { Basic: { General: ['type'], Geometry: ['type', 'storey'] } } } }, registry, { rows: new Set(['type', 'storey']), sections: [], fields: [] });
    expect(r.tabs.model?.main.basic?.map((g) => names(g.items))).toEqual([['type'], ['storey']]);
  });
});

describe('the registries', () => {
  it('keeps the first registry\'s descriptor of a name and adds the others\' new names', () => {
    const merged = mergeRegistries({ a: { label: 'A', kind: 'text' } }, { a: { label: 'Other', kind: 'number' }, b: { label: 'B', kind: 'yesno' } }, undefined);
    expect(merged.a.label).toBe('A');
    expect(merged.b.kind).toBe('yesno');
    expect(registryOf(null)).toEqual({});
  });

  it('knows every property the wall\'s layout names', () => {
    const named = Object.values(wallLayout.tabs).flatMap((t) => Object.values(t as Record<string, unknown>)).flatMap((v) => (Array.isArray(v) ? v : Object.values(v as Record<string, string[]>).flat()));
    expect(named.filter((n) => !n.startsWith('@') && !(n in registry))).toEqual([]);
  });

  it('reads showIf', () => {
    expect(shownFor(registry.referenceOffset, { referenceLine: 'offset' })).toBe(true);
    expect(shownFor(registry.referenceOffset, { referenceLine: 'coreCentre' })).toBe(false);
    expect(shownFor(registry.thickness, {})).toBe(true);
  });
});

describe('PropRow', () => {
  it('is the dialog frame\'s row with the registry\'s label; changed, it has the dot and the reset to its type or its default', () => {
    const plain = renderToStaticMarkup(<PropRow d={registry.lean} name="lean"><input /></PropRow>);
    expect(plain).toContain('>Lean<');
    expect(plain).toContain('data-testid="prop-lean"');
    expect(plain).not.toContain('dframe-dot');
    const changed = renderToStaticMarkup(<PropRow d={registry.lean} name="lean" differs onReset={() => undefined}><input /></PropRow>);
    expect(changed).toContain('Differs from its type');
    expect(changed).toContain('Back to the type’s value');
    const byDefault = renderToStaticMarkup(<PropRow d={registry.startAngle} name="startAngle" differs onReset={() => undefined} letter="A"><input /></PropRow>);
    expect(byDefault).toContain('Back to the default');
    expect(byDefault).toContain('props-letter');
  });
});
