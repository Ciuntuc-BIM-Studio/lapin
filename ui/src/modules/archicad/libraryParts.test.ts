import { describe, expect, it } from 'vitest';
import { formulaCount, mergeSources, partOutcome, type PartReport } from './libraryParts';
import { baseFileActions, HOST_SECTIONS } from '../../shell/fileActions';

const part = (over: Partial<PartReport>): PartReport => ({ file: 'x.gsm', name: 'x', kind: 'window', subtype: 'Window (Wall)', makes: true, why: null, size: '1200 × 1400', ...over });

describe('Archicad library parts (AC4)', () => {
  it('keeps each part once, by its path or its name, in the order picked', () => {
    const had = [{ name: 'a.gsm', path: '/l/a.gsm' }, { name: 'b.gsm', data: 'AAA' }];
    expect(mergeSources(had, [{ name: 'a.gsm', path: '/l/a.gsm' }, { name: 'c.gsm', path: '/l/c.gsm' }, { name: 'b.gsm', data: 'BBB' }, { name: 'c.gsm', path: '/l/c.gsm' }]))
      .toEqual([...had, { name: 'c.gsm', path: '/l/c.gsm' }]);
  });

  it('says what a part becomes, else why not, and its formulas translated of all', () => {
    expect(partOutcome(part({}))).toBe('Window type');
    expect(partOutcome(part({ kind: 'beam' }))).toBe('Beam type');
    expect(partOutcome(part({ kind: 'object', makes: false, why: 'Lapin does not run GDL' }))).toBe('Lapin does not run GDL');
    expect(formulaCount(part({}))).toBe('');
    expect(formulaCount(part({ translated: 2, formulas: [1, 2, 3].map((i) => ({ parameter: `p${i}`, gdl: '', lapin: null, why: null, script: 'parameter' })) }))).toBe('2 / 3');
  });

  it('is in File → Import as Archicad library part…', () => {
    expect(baseFileActions().find((a) => a.id === 'file.archicadLibraryParts')?.menu).toBe('archicad-library-parts');
    const subs = HOST_SECTIONS.flatMap((s) => s.ids).filter((e) => typeof e !== 'string');
    expect(subs.find((e) => typeof e !== 'string' && e.sub === 'Import')).toMatchObject({ ids: expect.arrayContaining(['file.archicadLibraryParts']) });
  });
});
