import { describe, expect, it } from 'vitest';
// The module list first: civil and entourage import each other through it (forum topic 439).
import '../../platform/modules';
import { kindsToPlace, type ProjectKind } from './entourage';

const picture = (id: string, category: string): ProjectKind => ({ id, name: id, height: 1.7, width: 0.6, category, color: '#ccc', face: 'none' });

/** Entourage variation (GitHub #13): what a row or an area picks among with Mix. */
describe('kindsToPlace', () => {
  it('is the kind chosen alone without Mix', () => {
    expect(kindsToPlace('woman', false, [])).toEqual(['woman']);
  });

  it('mixes the kinds of the chosen one\'s group, the bus and the truck only when one of them was chosen', () => {
    expect(kindsToPlace('woman', true, [])).toEqual(['man', 'woman', 'child', 'phone']);
    expect(kindsToPlace('car', true, [])).toEqual(['car', 'suv', 'van']);
    expect(kindsToPlace('bus', true, [])).toEqual(['car', 'suv', 'van', 'truck', 'bus']);
    expect(kindsToPlace('cyclist', true, [])).toEqual(['bicycle', 'cyclist']);
  });

  it('mixes a picture kind with the project\'s pictures of its group', () => {
    const pics = [picture('a', 'person'), picture('b', 'car'), picture('c', 'person')];
    expect(kindsToPlace('a', true, pics)).toEqual(['a', 'c']);
  });
});
