import { describe, it, expect } from 'vitest';
import { buildElementBvh, raycastElementBvh, type BvhItem } from './bvhPick';

describe('bvhPick (O(log N) 3D picking)', () => {
  it('finds exact nearest hit across 20,000 elements in milliseconds', () => {
    const items: BvhItem[] = [];
    for (let i = 0; i < 200; i++) {
      for (let j = 0; j < 100; j++) {
        items.push({
          id: `e_${i}_${j}`,
          minX: i * 2, minY: j * 2, minZ: 0,
          maxX: i * 2 + 1, maxY: j * 2 + 1, maxZ: 3,
        });
      }
    }
    const bvh = buildElementBvh(items);
    const hits = raycastElementBvh(bvh, items, [100.5, 50.5, 10], [0, 0, -1]);
    expect(hits.length).toBe(1);
    expect(hits[0].id).toBe('e_50_25');
    expect(hits[0].t).toBeCloseTo(7, 4);
  });

  it('returns multiple hits sorted nearest-first along a horizontal ray', () => {
    const items: BvhItem[] = [
      { id: 'far', minX: 10, minY: 0, minZ: 0, maxX: 11, maxY: 2, maxZ: 2 },
      { id: 'near', minX: 2, minY: 0, minZ: 0, maxX: 3, maxY: 2, maxZ: 2 },
      { id: 'miss', minX: 2, minY: 10, minZ: 0, maxX: 3, maxY: 12, maxZ: 2 },
    ];
    const bvh = buildElementBvh(items);
    const hits = raycastElementBvh(bvh, items, [0, 1, 1], [1, 0, 0]);
    expect(hits.map((h) => h.id)).toEqual(['near', 'far']);
  });
});
