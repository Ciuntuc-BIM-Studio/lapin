import { describe, expect, it } from 'vitest';
import { meshFaceOutline } from './meshFaceOutline';

/** A mesh's flat face from its coplanar neighbours (forum topic 421, item 4, A3). */
describe('meshFaceOutline', () => {
  // A 2 × 1 box's top made of four triangles (two squares side by side), corners not shared (each triangle its own three),
  // and one side face standing at x = 2.
  const tri = (a: number[], b: number[], c: number[]) => [...a, ...b, ...c];
  const positions = new Float32Array([
    ...tri([0, 0, 1], [1, 0, 1], [1, 1, 1]), ...tri([0, 0, 1], [1, 1, 1], [0, 1, 1]),
    ...tri([1, 0, 1], [2, 0, 1], [2, 1, 1]), ...tri([1, 0, 1], [2, 1, 1], [1, 1, 1]),
    ...tri([2, 0, 0], [2, 1, 0], [2, 1, 1]), ...tri([2, 0, 0], [2, 1, 1], [2, 0, 1]),
  ]);

  it('joins the coplanar triangles across shared corners and leaves out corners along a straight side', () => {
    const o = meshFaceOutline(positions, null, 2)!;
    expect(o).toHaveLength(4);
    const xs = o.map((p) => p[0]).sort(), ys = o.map((p) => p[1]).sort();
    expect([xs[0], xs[3], ys[0], ys[3]]).toEqual([0, 2, 0, 1]);
    expect(o.every((p) => p[2] === 1)).toBe(true);
  });

  it('keeps to the face: the side standing beside the top is a face of its own', () => {
    const o = meshFaceOutline(positions, null, 4)!;
    expect(o).toHaveLength(4);
    expect(o.every((p) => p[0] === 2)).toBe(true);
  });

  it('reads an index and a matrix to the world, and refuses a degenerate triangle', () => {
    const pos = new Float32Array([0, 0, 0, 1, 0, 0, 1, 1, 0, 0, 1, 0]);
    const index = [0, 1, 2, 0, 2, 3];
    // Moved 5 along x (column-major, as three.js keeps it).
    const m = [1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 5, 0, 0, 1];
    const o = meshFaceOutline(pos, index, 1, m)!;
    expect(o.map((p) => p[0]).sort()).toEqual([5, 5, 6, 6]);
    expect(meshFaceOutline(new Float32Array([0, 0, 0, 1, 0, 0, 2, 0, 0]), null, 0)).toBeNull();
    expect(meshFaceOutline(pos, index, 9)).toBeNull();
  });
});
