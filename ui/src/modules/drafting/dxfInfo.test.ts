/** The DXF import dialog's first question: the engine's answer, or why there is none, never neither (forum topic 217). */

import { describe, expect, it, vi } from 'vitest';

vi.mock('../../engine/session', () => ({ engine: { call: vi.fn() } }));
vi.mock('../../engine/client', () => ({ LONG_TIMEOUT_MS: 600_000 }));

import { engine } from '../../engine/session';
import { NO_ANSWER, readDxfInfo, sizeInMetres, surfaceCounts, surfacesTo, terrainSummary, unitFactor, unitsReading } from './dxfInfo';

const call = engine.call as unknown as ReturnType<typeof vi.fn>;

describe('reading a DXF for the import dialog', () => {
  it('asks the engine with the long wait and gives its answer', async () => {
    call.mockResolvedValueOnce({ version: 'AC1032' });
    const r = await readDxfInfo<{ version: string }>({ name: 'plan.dxf', path: 'C:\\Výkresy\\plan.dxf' }, 'v1');
    expect(r).toEqual({ info: { version: 'AC1032' } });
    expect(call).toHaveBeenCalledWith('doc.query', { name: 'drafting.dxfInfo', args: { name: 'plan.dxf', path: 'C:\\Výkresy\\plan.dxf', viewId: 'v1' } }, { timeoutMs: 600_000 });
  });

  it('says why when the engine refuses the file', async () => {
    call.mockRejectedValueOnce(new Error('This is a binary DXF.'));
    expect(await readDxfInfo({ name: 'b.dxf', path: '/b.dxf' }, 'v1')).toEqual({ problem: NO_ANSWER, detail: 'This is a binary DXF.' });
  });

  it('says so when the engine does not answer in time, or answers nothing', async () => {
    call.mockRejectedValueOnce(new Error('The engine did not answer doc.query within 600 s.'));
    expect(await readDxfInfo({ name: 'big.dxf', path: '/big.dxf' }, 'v1')).toMatchObject({ problem: NO_ANSWER });
    call.mockResolvedValueOnce(null);
    expect(await readDxfInfo({ name: 'x.dxf', data: 'AA==' }, 'v1')).toEqual({ problem: NO_ANSWER });
  });
});

describe('what the dialog says, in every language', () => {
  it('translates the general sentence and the engine’s reasons, the block named kept', async () => {
    const { loadAllLanguages, translate, LANGUAGES } = await import('../../i18n');
    await loadAllLanguages();
    const block = 'The drawing unfolds into more than 2,000,000 entities through its block „Okno-1” (blocks inserted inside blocks, or an array insert), more than Lapin brings in at once. Purge or explode what is not needed in the CAD program, then import it again.';
    const phrases = [
      NO_ANSWER,
      'This is a binary DXF; Lapin reads DXF files saved as text (ASCII). Save it again as DXF without the Binary option (in AutoCAD: Save As → Tools → Options → DXF Options), then import it.',
      'This is a DWG file, not a DXF. Save it as DXF (in AutoCAD: Save As → AutoCAD DXF), then import it.',
      'This file is not a DXF Lapin can read: it has no DXF sections (HEADER, ENTITIES…).',
      'The drawing has more than 2,000,000 entities, more than Lapin brings in at once. Split it, or purge what is not needed in the CAD program, then import it again.',
    ];
    for (const { id } of LANGUAGES.filter((l) => l.id !== 'en')) {
      for (const p of phrases) expect(translate(p, id), `${id}: ${p}`).toBeTruthy();
      expect(translate(block, id), id).toContain('Okno-1');
    }
    // Loading every language takes about 5 s on a busy machine, the default limit.
  }, 30000);

  it('translates the 3D surfaces line, its counts and the note on ACIS solids', async () => {
    const { loadAllLanguages, translate, LANGUAGES } = await import('../../i18n');
    await loadAllLanguages();
    const phrases = [
      '3D surfaces', 'into the model',
      '3DFACE, polyface and polygon meshes and MESH entities, as references in the model on the view\'s storey: one per layer for the 3D faces, one per mesh while there are few; selected, moved, hidden, seen in 3D and in schedules, in the layer\'s colour',
    ];
    const note = 'Left out: 2 3DSOLID, 1 REGION. These are ACIS solids and surfaces, which Lapin does not read; save them as meshes in the CAD program (MESHSMOOTH, or export to OBJ or STL) to bring them in.';
    for (const { id } of LANGUAGES.filter((l) => l.id !== 'en')) {
      for (const p of phrases) expect(translate(p, id), `${id}: ${p}`).toBeTruthy();
      expect(translate('3D faces: 12', id), id).toContain('12');
      expect(translate('Meshes: 3', id), id).toContain('3');
      expect(translate(note, id), id).toContain('2 3DSOLID, 1 REGION');
    }
  }, 30000);
});

describe('3D surfaces made a terrain (decision 960)', () => {
  it('asks for a terrain only with the Civil module and not as a link', () => {
    expect(surfacesTo('terrain', false, true)).toBe('terrain');
    expect(surfacesTo('terrain', true, true)).toBe('proxy');
    expect(surfacesTo('terrain', false, false)).toBe('proxy');
    expect(surfacesTo('proxy', false, true)).toBe('proxy');
  });

  it('sums up the terrains made and how much of the file they kept', () => {
    expect(terrainSummary(undefined)).toBe('');
    expect(terrainSummary([])).toBe('');
    expect(terrainSummary([{ id: 'a', name: 'TIN', layer: 'TIN', points: 16, triangles: 18, kept: 18 }])).toBe('1 terrain from 3D surfaces (18 of 18 triangles kept as the TIN)');
    expect(terrainSummary([
      { id: 'a', name: 'TIN', layer: 'TIN', points: 16, triangles: 18, kept: 18 },
      { id: 'b', name: 'SITE', layer: 'SITE', points: 8, triangles: 12, kept: 0 },
    ])).toBe('2 terrains from 3D surfaces (18 of 30 triangles kept as the TIN)');
  });

  it('translates the choice, its notes and its refusals', async () => {
    const { loadAllLanguages, translate, LANGUAGES } = await import('../../i18n');
    await loadAllLanguages();
    const phrases = [
      'Model reference (proxy)', 'Terrain',
      "Where the 3D surfaces go: references in the model, or a terrain for each layer (its triangles kept as the terrain's TIN when they are a ground's surface, else triangulated from their corners; a terrain already in the project is left as it is)",
      '3D surfaces inside blocks kept as symbols are left out: a symbol is 2D.',
      'A linked DXF cannot make a terrain: import it (not as a link) to make its 3D surfaces a terrain, or bring them as model references.',
      'This edition has no terrains (the Civil module): bring the 3D surfaces as model references.',
    ];
    const notes: [string, string[]][] = [
      ["The 3D surfaces of layer TIN-2 are not a ground's surface (it has faces standing vertical (14)): its terrain is triangulated from their corners.", ['TIN-2', '14']],
      ["The 3D surfaces of layer TIN-2 are not a ground's surface (it has two heights at (12.5, 7): 101.2 and 103.4): its terrain is triangulated from their corners.", ['TIN-2', '12.5, 7', '101.2', '103.4']],
      ["The 3D surfaces of layer TIN-2 are not a ground's surface (two of its faces lie over one another near (3.25, 4)): its terrain is triangulated from their corners.", ['TIN-2', '3.25, 4']],
      ["The 3D surfaces of layer TIN-2 are not a ground's surface (it has no face with an area in plan): its terrain is triangulated from their corners.", ['TIN-2']],
      ['The 3D surfaces of layer WALL make no terrain: their corners lie in a line in plan.', ['WALL']],
      ["The project's terrain (Survey 2024) is left as it was: the new terrain stands beside it, on its datum.", ['Survey 2024']],
    ];
    for (const { id } of LANGUAGES.filter((l) => l.id !== 'en')) {
      for (const p of phrases) expect(translate(p, id), `${id}: ${p}`).toBeTruthy();
      for (const [note, kept] of notes) {
        const t = translate(note, id);
        expect(t, `${id}: ${note}`).not.toBe(note);
        for (const k of kept) expect(t, `${id}: ${note}`).toContain(k);
      }
    }
  }, 30000);
});

describe('the summary’s surfaces', () => {
  it('counts the 3D faces and the meshes, none when the file has none', () => {
    expect(surfaceCounts({ lines: 4, faces3d: 120, meshes: 2 })).toEqual({ faces3d: 120, meshes: 2 });
    expect(surfaceCounts({ lines: 4 })).toEqual({ faces3d: 0, meshes: 0 });
  });
});

/** The units the import dialog proposes (decision 998, stage 3): what $INSUNITS says, or unitless, and the size they give. */
describe('the units read from a DXF', () => {
  it('says what $INSUNITS says, that the file is unitless, or that its size reads otherwise', () => {
    expect(unitsReading({ factor: 0.001, name: 'mm', guessed: false, insunits: 4, declared: 'mm' })).toEqual({ phrase: 'the file says {0}', args: ['mm'] });
    expect(unitsReading({ factor: 0.001, name: 'mm', guessed: true, insunits: 0, declared: null })).toEqual({ phrase: 'unitless ($INSUNITS 0): guessed {0}', args: ['mm'] });
    expect(unitsReading({ factor: 1, name: 'm', guessed: true, insunits: 4, declared: 'mm' })).toEqual({ phrase: 'the file says {0}, its size reads as {1}', args: ['mm', 'm'] });
    // An older engine's summary, without them: as before.
    expect(unitsReading({ factor: 0.01, name: 'cm', guessed: false })).toEqual({ phrase: 'the file says {0}', args: ['cm'] });
  });

  it('gives the drawing\'s size in metres in the unit chosen, the file\'s when left as it says', () => {
    const ext = { min: [0, 0], max: [12000, 8000] };
    const r = (n: number) => String(Math.round(n * 100) / 100);
    expect(sizeInMetres(ext, unitFactor('auto', { factor: 0.001 }), r)).toBe('12 × 8 m');
    expect(sizeInMetres(ext, unitFactor('cm', { factor: 0.001 }), r)).toBe('120 × 80 m');
    expect(sizeInMetres(null, 1, r)).toBeNull();
  });
});

import { proposedLayers, type LapinDxfInfo } from './dxfInfo';

/** A DXF Lapin wrote: its proposed conversions as Convert layers… remembers them (forum topic 361, decision 1523). */
describe('a Lapin DXF', () => {
  const info: LapinDxfInfo = {
    byLapin: true, profile: 'BIM round-trip', profileId: 'round-trip', map: 'IFC class', mapId: 'ifc',
    proposals: [{ layer: 'IfcWall', converter: 'walls', category: 'walls' }, { layer: 'IfcColumn', converter: 'columns', category: 'columns' }],
    elements: [], otherElements: 0, types: [],
  };
  it('proposes each layer its converter, keeping the options already chosen for that converter', () => {
    const mem: Record<string, { converter: string | null; options: Record<string, unknown> }> = {
      IfcWall: { converter: 'walls', options: { height: 3 } }, IfcColumn: { converter: 'beams', options: { x: 1 } },
    };
    expect(proposedLayers(info, (l) => mem[l] ?? null)).toEqual([
      { layer: 'IfcWall', converter: 'walls', options: { height: 3 } },
      { layer: 'IfcColumn', converter: 'columns', options: {} },
    ]);
  });
});
