import { describe, expect, it } from 'vitest';
import { BUDGETS, flower, maize, rgb, vegetable } from './plants';

/** The seeded random the app hands a kind (mulberry32), so the plants grow as they will in the app. */
function random(seed: number): () => number {
  let a = seed | 0;
  return () => {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/** Sizes from the crop library: a radish to a pumpkin, a maize stalk, a marigold to a sunflower and a rose. */
const SIZES = {
  'garden-vegetable': [[0.2, 0.04], [0.35, 0.05], [0.25, 0.15], [0.6, 0.075], [1.5, 0.3], [0.5, 1.5]],
  'garden-maize': [[2.5, 0.25], [1.8, 0.2]],
  'garden-flower': [[0.3, 0.125], [0.4, 0.06], [1.0, 0.4], [2.0, 0.25], [0.9, 0.45]],
} as const;
const GROW = { 'garden-vegetable': vegetable, 'garden-maize': maize, 'garden-flower': flower } as const;
const tris = (m: { indices: Uint32Array }) => m.indices.length / 3;

describe('the garden\'s plants in the realistic view', () => {
  for (const kind of Object.keys(SIZES) as (keyof typeof SIZES)[]) {
    it(`${kind}: within its budget, lighter level by level, inside its height and spread, every number finite`, () => {
      for (const [h, r] of SIZES[kind]) {
        const levels = [0, 1, 2].map((l) => GROW[kind](h, r, l, random(42), '#e53935'));
        const t = levels.map((x) => tris(x.leaves));
        expect(t[0], `${kind} ${h} m`).toBeLessThanOrEqual(BUDGETS[kind]);
        expect(t[0]).toBeGreaterThan(t[1]);
        expect(t[1]).toBeGreaterThan(t[2]);
        expect(t[2]).toBeLessThanOrEqual(12);
        for (const { leaves } of levels) {
          expect(leaves.positions.every(Number.isFinite)).toBe(true);
          expect(leaves.colors.every((c) => c >= 0 && c <= 1.5)).toBe(true);
          expect(leaves.indices.every((i) => i < leaves.positions.length / 3)).toBe(true);
          for (let i = 0; i < leaves.positions.length; i += 3) {
            expect(Math.hypot(leaves.positions[i], leaves.positions[i + 1])).toBeLessThanOrEqual(Math.max(r, h * 0.2) * 1.6 + 0.05);
            expect(leaves.positions[i + 2]).toBeLessThanOrEqual(h * 1.15 + 0.02);
            expect(leaves.positions[i + 2]).toBeGreaterThanOrEqual(-1e-6);
          }
        }
      }
    });
  }

  it('grows the same plant from the same numbers, and a flower in its bloom\'s colour', () => {
    expect(vegetable(0.3, 0.15, 0, random(1)).leaves.positions).toEqual(vegetable(0.3, 0.15, 0, random(1)).leaves.positions);
    expect(vegetable(0.3, 0.15, 0, random(2)).leaves.positions).not.toEqual(vegetable(0.3, 0.15, 0, random(1)).leaves.positions);
    const red = flower(0.3, 0.12, 0, random(1), '#ff0000').leaves.colors;
    let reds = 0;
    for (let i = 0; i < red.length; i += 3) if (red[i] === 1 && red[i + 1] === 0) reds++;
    expect(reds).toBeGreaterThan(10);
    expect(rgb('#3f6fd8').map((x) => Math.round(x * 255))).toEqual([0x3f, 0x6f, 0xd8]);
    expect(rgb('nope')).toHaveLength(3);
  });
});
