import { describe, expect, it } from 'vitest';
import { QUICK_FIELDS, fieldLabel } from './tag';
import { ELEMENT_FIELDS } from '../core/buildupTag';

/** In-app report #287: a tag's Shows said "Name" for the element's own name and "Type" for the type's; now each says which it reads. */
describe('the tag Shows labels', () => {
  it('keeps the stored keys and says whose name each reads', () => {
    expect(QUICK_FIELDS.find(([k]) => k === 'name')?.[1]).toBe('Element name');
    expect(QUICK_FIELDS.find(([k]) => k === 'type')?.[1]).toBe('Type name');
    expect(QUICK_FIELDS.slice(0, 4).map(([k]) => k)).toEqual(['mark', 'name', 'class', 'type']);
    expect(ELEMENT_FIELDS.map(([k]) => k)).toEqual(['name', 'type', 'mark']);
  });
  it('labels an option by its quick label, else as the engine names it', () => {
    expect(fieldLabel({ field: 'name', set: null, name: 'name' })).toBe('Element name');
    expect(fieldLabel({ field: 'Pset_X.Fire', set: 'Pset_X', name: 'Fire' })).toBe('Pset_X · Fire');
  });
});
