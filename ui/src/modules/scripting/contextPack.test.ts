import { describe, expect, it } from 'vitest';
import { buildContextPack, expandQueryTokens, matchCatalogue, matchRecipes, RECIPES } from './contextPack';
import type { Catalogue } from './logic';

const CAT: Catalogue = {
  commands: [
    { name: 'architecture.addWall', label: 'Wall', module: 'architecture', args: [{ name: 'storeyId', type: 'str' }, { name: 'x1', type: 'float' }, { name: 'height', type: 'float' }] },
    { name: 'structure.addColumn', label: 'Column', module: 'structure', args: [{ name: 'storeyId', type: 'str' }, { name: 'x', type: 'float' }, { name: 'y', type: 'float' }] },
    { name: 'architecture.addSlab', label: 'Floor', module: 'architecture', args: [{ name: 'storeyId', type: 'str' }, { name: 'points', type: 'list' }] },
  ],
  queries: [],
};

describe('Smart Context Pack (RO+EN pre-retrieval + cookbook + kernel vars)', () => {
  it('expands Romanian BIM terms with diacritics to English catalogue tokens', () => {
    const tokens = expandQueryTokens('Pune 6 stâlpi pe parter și un planșeu');
    expect(tokens).toContain('column');
    expect(tokens).toContain('storey');
    expect(tokens).toContain('slab');
  });

  it('pre-retrieves exact Python signatures for Romanian prompts', () => {
    const sigs = matchCatalogue(CAT, 'Creează pereți pe parter');
    expect(sigs[0]).toContain('lapin.architecture.add_wall(storey_id: str, x1: float, height: float)');
  });

  it('leaves out an old name kept for one release, offering its replacement', () => {
    const cat: Catalogue = {
      commands: [...CAT.commands, { name: 'architecture.addWallOld', label: 'Wall', module: 'architecture', args: [], deprecated: true, use: 'architecture.addWall' }],
      queries: [{ name: 'architecture.wallsOld', module: 'architecture', deprecated: true, use: 'architecture.walls' }],
    };
    const sigs = matchCatalogue(cat, 'wall', 20);
    expect(sigs.some((x) => x.includes('add_wall('))).toBe(true);
    expect(sigs.some((x) => x.includes('add_wall_old') || x.includes('walls_old'))).toBe(false);
  });

  it('matches relevant few-shot cookbook recipes and assembles a bounded context pack with kernel vars', () => {
    const recipes = matchRecipes('Pune 4 stâlpi pe o grilă');
    expect(recipes.some((r) => r.id === 'column-grid')).toBe(true);

    const pack = buildContextPack({
      prompt: 'Pune 4 stâlpi pe o grilă',
      catalogue: CAT,
      kernelVars: [{ name: 'storey_id', type: 'str', preview: "'s1'" }],
      contextAbove: 'dx = 5.0',
    });
    expect(pack).toContain('lapin.structure.add_column');
    expect(pack).toContain("storey_id: str = 's1'");
    expect(pack).toContain('dx = 5.0');
  });

  it('teaches the short API: a block first, and recipes written with the short names', () => {
    const pack = buildContextPack({ prompt: 'perete de 5 m', catalogue: CAT });
    expect(pack.indexOf('Short API')).toBe(0);
    expect(pack).toContain('wall(start, end, h=…');
    expect(pack).toContain('30*cm');
    const recipes = matchRecipes('Pune 4 stâlpi pe o grilă');
    expect(recipes.find((r) => r.id === 'column-grid')?.code).toContain('column((i * dx, j * dy), h=2.8)');
    // No recipe makes a creator's element by the long call any more (their short form exists), nor looks a storey up to pass it.
    for (const r of RECIPES) {
      expect(r.code).not.toMatch(/add_(wall|slab|column|beam|door|window)\(/);
      expect(r.code).not.toMatch(/storey_id = next\(/);
    }
  });
});
