import { describe, expect, it } from 'vitest';
import { KINDS, addPlantKind, addedKind, budgetOf, kindOf, prototypeKey, type MeshData, LEVEL_PX, LIVE_TRIANGLES, VARIANTS, chooseLevels, levelOf, placementOf, plantsOf, prototype, random, triangles, type PlantKind } from './vegetation';

/** The library's sizes (Plantings.Catalog), one or two of each kind: height, crown (diameter). */
const SIZES: [PlantKind, number, number][] = [
  ['broadleaf', 9, 6], ['broadleaf', 15, 12], ['broadleaf', 11, 4.5], ['fruit', 5, 5], ['fruit', 10, 7], ['fir', 30, 7], ['fir', 8, 3],
  ['pine', 20, 7], ['pine', 10, 4], ['shrub', 3, 2.5], ['shrub', 1.5, 1.5], ['hedge', 2.5, 1], ['hedge', 0.8, 0.8], ['ground', 0.05, 0.3],
];

const box = (a: Float32Array) => {
  const lo = [Infinity, Infinity, Infinity], hi = [-Infinity, -Infinity, -Infinity];
  for (let i = 0; i < a.length; i += 3) for (let k = 0; k < 3; k++) { lo[k] = Math.min(lo[k], a[i + k]); hi[k] = Math.max(hi[k], a[i + k]); }
  return { lo, hi };
};

describe('detailed vegetation', () => {
  it('grows the same plant from the same seed, and another from another', () => {
    const a = prototype('broadleaf', 9, 6, 2), b = prototype('broadleaf', 9, 6, 2), c = prototype('broadleaf', 9, 6, 3);
    expect(a.levels[0].leaves.positions).toEqual(b.levels[0].leaves.positions);
    expect(a.levels[0].wood!.positions).toEqual(b.levels[0].wood!.positions);
    expect(a.levels[0].leaves.positions).not.toEqual(c.levels[0].leaves.positions);
    const r1 = random(42), r2 = random(42);
    for (let i = 0; i < 20; i++) expect(r1()).toBe(r2());
  });

  it('places neighbours differently and the same plant the same way', () => {
    const sp = { name: 'Lime', kind: 'broadleaf' as const, color: '#4f8a3a', height: 9, crown: 6 };
    const seen = new Set<string>();
    for (let seed = 100; seed < 140; seed++) {
      const p = placementOf({ seed, h: 9, species: sp });
      expect(placementOf({ seed, h: 9, species: sp })).toEqual(p);
      expect(p.variant).toBeGreaterThanOrEqual(0);
      expect(p.variant).toBeLessThan(VARIANTS);
      seen.add(`${p.variant}:${p.turn.toFixed(3)}`);
    }
    // Forty seeds in a row: forty different turns, every variant taken.
    expect(seen.size).toBe(40);
    expect(new Set([...seen].map((s) => s.split(':')[0])).size).toBe(VARIANTS);
  });

  it('keeps every kind within its budget of triangles, the lighter levels lighter, inside its height and crown', () => {
    for (const [kind, h, crown] of SIZES) {
      for (let v = 0; v < VARIANTS; v++) {
        const p = prototype(kind, h, crown, v);
        const tris = p.levels.map((l) => triangles(l.leaves) + triangles(l.wood));
        expect(tris[0], `${kind} ${h} m`).toBeLessThanOrEqual(budgetOf(kind));
        expect(tris[1]).toBeLessThan(tris[0]);
        expect(tris[2]).toBeLessThan(tris[1]);
        expect(tris[2], `${kind} far`).toBeLessThanOrEqual(kind === 'ground' ? 8 : 260);
        const { lo, hi } = box(p.levels[0].leaves.positions);
        expect(lo[2]).toBeGreaterThanOrEqual(-0.01);
        expect(hi[2]).toBeLessThanOrEqual(h * 1.12 + 0.05);
        const r = crown / 2;
        expect(Math.max(-lo[0], hi[0], -lo[1], hi[1]), `${kind} ${h} m within its crown`).toBeLessThanOrEqual(r * (kind === 'ground' ? 2.6 : 1.3) + 0.1);
        // Every array as long as the vertices say, every index a vertex.
        for (const l of p.levels) for (const m of [l.leaves, l.wood]) {
          if (!m) continue;
          const n = m.positions.length / 3;
          expect(m.normals.length).toBe(3 * n);
          expect(m.colors.length).toBe(3 * n);
          expect(m.uvs.length).toBe(2 * n);
          expect(Math.max(...m.indices)).toBeLessThan(n);
          expect([...m.positions].every(Number.isFinite)).toBe(true);
        }
      }
    }
  });

  it('chooses a level by the plant on screen', () => {
    expect(levelOf('broadleaf', LEVEL_PX[0] + 1)).toBe(0);
    expect(levelOf('broadleaf', LEVEL_PX[0] - 1)).toBe(1);
    expect(levelOf('broadleaf', LEVEL_PX[1] - 1)).toBe(2);
    expect(levelOf('ground', 20)).toBe(0);
    expect(levelOf('ground', 5)).toBe(1);
    expect(levelOf('ground', 1)).toBe(2);
  });

  it('steps the farthest plants down where the budget would be passed', () => {
    const n = 300;
    const px = Array.from({ length: n }, (_, i) => 1000 - i);
    const kinds = Array.from({ length: n }, () => 'broadleaf' as PlantKind);
    const cost = (_: number, level: number) => [4000, 900, 120][level];
    const free = chooseLevels(px, kinds, cost, Infinity);
    expect([...free].every((l) => l === 0)).toBe(true);
    const tight = chooseLevels(px, kinds, cost, 200_000);
    let used = 0;
    for (let i = 0; i < n; i++) used += cost(i, tight[i]);
    // Within the budget, but for the far level, which every plant keeps at least.
    const far = [...tight].filter((l) => l === 2).length;
    expect(used).toBeLessThanOrEqual(200_000 + far * cost(0, 2));
    expect(far).toBeGreaterThan(0);
    // The nearest keep the plant itself; the levels only grow going away.
    expect(tight[0]).toBe(0);
    for (let i = 1; i < n; i++) expect(tight[i]).toBeGreaterThanOrEqual(tight[i - 1]);
    expect(LIVE_TRIANGLES).toBeGreaterThan(200 * 4000);
  });

  it('reads a planting\'s plants as the engine sends them', () => {
    const plants = plantsOf({
      id: 'p1',
      species: [{ name: 'Apple', kind: 'fruit', color: '#6aa24c', height: 5, crown: 5 }, { name: 'Odd', kind: 'cactus', color: '#000', height: 2, crown: 1 }],
      plants: [0, 1, 2, 3, 5.5, 2.75, 77, 1, 4, 5, 6, 2, 0.5, 9, 0, 0, 0, 0, 0, 1, 3],
    });
    expect(plants).toHaveLength(2);
    expect(plants[0]).toMatchObject({ node: 'p1', x: 1, y: 2, z: 3, h: 5.5, r: 2.75, seed: 77 });
    expect(plants[0].species.kind).toBe('fruit');
    // An unknown kind drawn as a broadleaf, as the engine draws it.
    expect(plants[1].species.kind).toBe('broadleaf');
    expect(KINDS).toContain('ground');
  });
});

describe('a kind of plant an extension adds (SDK 1.2)', () => {
  /** A tuft: one triangle per level, its colour the species'. */
  const tuft = (h: number, r: number, level: number, rnd: () => number, colour: string): { wood: MeshData | null; leaves: MeshData } => {
    const c = parseInt(colour.slice(1, 3), 16) / 255;
    return { wood: null, leaves: { positions: new Float32Array([0, 0, 0, r, 0, 0, 0, 0, h * (1 + level + rnd())]), normals: new Float32Array(9), uvs: new Float32Array(6), colors: new Float32Array([c, c, c, c, c, c, c, c, c]), indices: new Uint32Array([0, 1, 2]) } };
  };

  it('is grown by its own function, kept per colour when coloured, chosen like grass when small, and taken out again', () => {
    expect(kindOf('garden-test')).toBe('broadleaf');
    const off = addPlantKind('garden-test', { grow: tuft, budget: 10, leaves: 'plain', small: true, coloured: true });
    expect(kindOf('garden-test')).toBe('garden-test');
    expect(budgetOf('garden-test')).toBe(10);
    expect(addedKind('garden-test')?.leaves).toBe('plain');
    const red = prototype('garden-test', 0.5, 0.3, 1, '#ff0000');
    expect(red.levels).toHaveLength(3);
    expect(triangles(red.levels[0].leaves)).toBe(1);
    expect(red.levels[0].leaves.colors[0]).toBeCloseTo(1);
    // The same plant at every level (one seed), another variant another; its colour in its key.
    expect(prototype('garden-test', 0.5, 0.3, 1, '#ff0000').levels[0].leaves.positions).toEqual(red.levels[0].leaves.positions);
    expect(prototypeKey('garden-test', 0.5, 0.3, 1, '#ff0000')).not.toBe(prototypeKey('garden-test', 0.5, 0.3, 1, '#00ff00'));
    expect(prototypeKey('broadleaf', 9, 6, 1, '#ff0000')).toBe(prototypeKey('broadleaf', 9, 6, 1, '#00ff00'));
    // Small: its level by the tuft's size on screen, as grass.
    expect(levelOf('garden-test', 10)).toBe(levelOf('ground', 10));
    off();
    expect(kindOf('garden-test')).toBe('broadleaf');
  });

  it('never replaces one of the app\'s kinds, and needs a name, grow() and a budget', () => {
    expect(() => addPlantKind('broadleaf', { grow: tuft, budget: 10 })).toThrow(/Lapin's own/);
    expect(() => addPlantKind('Bad Name', { grow: tuft, budget: 10 })).toThrow();
    expect(() => addPlantKind('garden-x', { grow: tuft, budget: 0 })).toThrow();
  });
});
