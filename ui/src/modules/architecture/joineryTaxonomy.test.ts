import { describe, expect, it } from 'vitest';
import { classLabel, geometryOffer, offeredOperations, reclassified, shows, withLod, type Family, type Taxonomy } from './joineryTaxonomy';

const hinged: Family = { key: 'hinged', label: 'Hinged & swinging', subtypes: [{ code: 'D-01', label: 'Single swing' }], applies: { acting: 'applicable', handing: 'applicable', swingDirection: 'applicable', operationMode: 'applicable' }, operations: ['swing-left', 'swing-right', 'fixed'] };
const sliding: Family = { key: 'sliding', label: 'Sliding', subtypes: [{ code: 'D-20', label: 'Single-track sliding' }], applies: { acting: 'na', handing: 'na', swingDirection: 'na', operationMode: 'applicable' }, operations: ['door-sliding-left', 'door-sliding-right', 'fixed'] };
const opening: Family = { key: 'opening', label: 'Opening', subtypes: [{ code: 'D-60', label: 'Opening' }], applies: { acting: 'na', handing: 'na', swingDirection: 'na', operationMode: 'na' }, operations: [] };
const assembly: Family = { key: 'assembly', label: 'Assembly', subtypes: [{ code: 'D-70', label: 'Custom' }], applies: { acting: 'conditional', handing: 'conditional', swingDirection: 'conditional', operationMode: 'conditional' }, operations: null };
const tax: Taxonomy = {
  categories: ['door', 'window', 'assembly', 'curtain-wall'], operationModes: ['manual', 'automatic'], lods: [100, 200, 300], modelSources: ['builtin', 'box'],
  door: { categories: [{ key: 'door', families: ['hinged', 'sliding', 'opening'] }, { key: 'assembly', families: ['assembly'] }], properties: ['acting', 'handing', 'swingDirection', 'operationMode'], families: [hinged, sliding, opening, assembly] },
  window: { categories: [], properties: [], families: [] },
};

describe('joinery taxonomy (decision 943)', () => {
  it('hides what does not apply', () => {
    expect(shows(sliding, 'handing')).toBe(false);
    expect(shows(hinged, 'handing')).toBe(true);
    expect(shows(assembly, 'handing')).toBe(true);
    expect(shows(undefined, 'handing')).toBe(true);
  });

  it('offers the family\'s operations and keeps those in use', () => {
    const all = ['fixed', 'swing-left', 'swing-right', 'door-sliding-left', 'door-sliding-right'];
    expect(offeredOperations(all, sliding, [])).toEqual(['fixed', 'door-sliding-left', 'door-sliding-right']);
    expect(offeredOperations(all, sliding, ['swing-left'])).toEqual(['fixed', 'swing-left', 'door-sliding-left', 'door-sliding-right']);
    expect(offeredOperations(all, assembly, [])).toEqual(all);
    expect(offeredOperations(all, undefined, [])).toEqual(all);
  });

  it('moves a classification to a family the category has, dropping what no longer fits', () => {
    expect(reclassified(tax, 'door', { category: 'door', family: 'hinged', subtype: 'D-01', operationMode: 'manual' }, { category: 'assembly' }))
      .toEqual({ category: 'assembly', family: 'assembly', subtype: null, operationMode: 'manual' });
    expect(reclassified(tax, 'door', { category: 'door', family: 'hinged', subtype: 'D-01', operationMode: 'automatic' }, { family: 'opening' }))
      .toEqual({ category: 'door', family: 'opening', subtype: null, operationMode: null });
  });

  it('offers Apply its geometry only for a code of the type\'s own that has one (forum topic 325)', () => {
    const fam: Family = { ...hinged, subtypes: [{ code: 'D-01', label: 'Single swing', geometry: true }, { code: 'D-03', label: 'Uneven double (leaf-and-a-half)', geometry: false }] };
    expect(geometryOffer(fam, { category: 'door', family: 'hinged', subtype: 'D-01' }, true)).toBe('apply');
    expect(geometryOffer(fam, { category: 'door', family: 'hinged', subtype: 'D-03' }, true)).toBe('none');
    // No code, or worked out from the panels: nothing to apply.
    expect(geometryOffer(fam, { category: 'door', family: 'hinged', subtype: null }, true)).toBeNull();
    expect(geometryOffer(fam, { category: 'door', family: 'hinged', subtype: 'D-01' }, false)).toBeNull();
    expect(geometryOffer(fam, null, true)).toBeNull();
  });

  it('names a classification by its code and label, else its family', () => {
    expect(classLabel(tax, 'door', { category: 'door', family: 'hinged', subtype: 'D-01' })).toBe('D-01 Single swing');
    expect(classLabel(tax, 'door', { category: 'door', family: 'sliding', subtype: null })).toBe('Sliding');
  });

  it('gives a LOD to one plan symbol at a time', () => {
    const plan = [{ name: 'A', lods: [100, 200] }, { name: 'B', lods: [300] }];
    expect(withLod(plan, 1, 200, true)).toEqual([{ name: 'A', lods: [100] }, { name: 'B', lods: [200, 300] }]);
    expect(withLod(plan, 0, 100, false)).toEqual([{ name: 'A', lods: [200] }, { name: 'B', lods: [300] }]);
  });
});

describe('level of development labels', () => {
  it('name 300 as 300+ in the ticks as in the preview, and offer every level the engine lists', async () => {
    const { lodLabel } = await import('./joineryTaxonomy');
    expect(lodLabel(100)).toBe('LOD 100');
    expect(lodLabel(200)).toBe('LOD 200');
    expect(lodLabel(300)).toBe('LOD 300+');
  });
});
