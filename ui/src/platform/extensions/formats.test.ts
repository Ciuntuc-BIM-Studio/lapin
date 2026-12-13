import { describe, expect, it } from 'vitest';
import { furniturePack } from './fixtures';
import { formatCount, formatRows } from './formats';
import { filterCatalogue } from './install';
import { validateManifest, type FormatCapability, type Manifest } from './manifest';

/** A Python script that declares formats (a module would need its own fields; a script is the smallest code kind). */
const plugin = (formats: unknown, over: Partial<Manifest> = {}): Manifest => furniturePack({
  id: 'org.example.sketchup-import', name: 'SketchUp import', kind: 'script', permissions: ['files.read', 'model.write'],
  contents: { file: 'skp_import.py' }, formats: formats as FormatCapability[], ...over,
});

const skp: FormatCapability = { name: 'SketchUp', extensions: ['skp'], import: true, limits: ['SketchUp 2017 and newer.', 'Components come in as meshes.'] };

describe('a format plugin\'s manifest (decision 3250)', () => {
  it('takes formats with what each does and its known limits', () => {
    expect(validateManifest(plugin([skp, { name: 'DWG', extensions: ['dwg'], import: true, export: false, xref: true }]))).toEqual([]);
  });

  it('keeps formats for extensions with code', () => {
    expect(validateManifest(furniturePack({ formats: [skp] }))).toContain('formats are for an extension with code (a module or a script).');
  });

  it('says what is wrong with a format', () => {
    const e = (f: unknown) => validateManifest(plugin(f));
    expect(e([])).toContain('formats must be a list of 1 to 16 formats.');
    expect(e(Array.from({ length: 17 }, (_, i) => ({ name: `F${i}`, import: true })))).toContain('formats must be a list of 1 to 16 formats.');
    expect(e([{ name: 'Vectorworks' }])).toContain('The format „Vectorworks” does something: import, export or xref must be true.');
    expect(e([{ name: '', import: true }])).toContain('A format\'s name is required, at most 60 characters.');
    expect(e([skp, { ...skp, name: 'sketchup' }])).toContain('The format „sketchup” is listed twice.');
    expect(e([{ name: 'SketchUp', import: 'yes' }])).toContain('A format\'s import must be true or false.');
    expect(e([{ ...skp, extensions: ['.skp'] }])).toContain('A format\'s extensions must be 1 to 8 file extensions, lowercase, without the dot (vwx).');
    expect(e([{ ...skp, limits: ['x'.repeat(201)] }])).toContain('A format\'s limits must be at most 12 sentences of at most 200 characters.');
    expect(e([{ ...skp, readsColours: true }])).toContain('A format has no field readsColours.');
    expect(e(['SketchUp'])).toContain('Each format is { name, extensions?, import?, export?, xref?, limits? }.');
  });
});

describe('the Formats tab', () => {
  const dwgA = plugin([{ name: 'dwg', extensions: ['dwg'], import: true, xref: true, limits: ['R2004 to R2018.'] }], { id: 'org.example.dwg', name: 'DWG reader' });
  const dwgB = plugin([{ name: 'DWG', extensions: ['dwg', 'dxf'], export: true }, skp], { id: 'org.example.cad', name: 'CAD pack' });
  const list = [dwgA, dwgB, furniturePack()];

  it('lists each format once, with every extension that handles it and what each does', () => {
    const rows = formatRows(list, new Set());
    expect(rows.map((r) => r.name)).toEqual(['DWG', 'SketchUp']);
    const dwg = rows[0];
    // The name as the first extension by name writes it ("CAD pack" before "DWG reader").
    expect(dwg.name).toBe('DWG');
    expect(dwg.extensions).toEqual(['dwg', 'dxf']);
    expect([dwg.import, dwg.export, dwg.xref]).toEqual([true, true, true]);
    expect(dwg.providers.map((p) => [p.name, p.import, p.export, p.xref])).toEqual([['CAD pack', false, true, false], ['DWG reader', true, false, true]]);
    expect(dwg.providers[1].limits).toEqual(['R2004 to R2018.']);
    expect(formatCount(list)).toBe(2);
    expect(formatCount([furniturePack()])).toBe(0);
  });

  it('puts the installed provider first and finds a format by its name, file extension or provider', () => {
    const rows = formatRows(list, new Set(['org.example.dwg']));
    expect(rows[0].providers.map((p) => [p.name, p.installed])).toEqual([['DWG reader', true], ['CAD pack', false]]);
    expect(formatRows(list, new Set(), 'skp').map((r) => r.name)).toEqual(['SketchUp']);
    expect(formatRows(list, new Set(), 'dwg reader').map((r) => r.name)).toEqual(['DWG']);
    expect(formatRows(list, new Set(), 'vectorworks')).toEqual([]);
  });

  it('lets Browse find an extension by a format it handles', () => {
    expect(filterCatalogue(list, { search: 'skp' }).map((m) => m.id)).toEqual(['org.example.cad']);
    expect(filterCatalogue(list, { search: 'sketchup' }).map((m) => m.id)).toEqual(['org.example.cad']);
  });
});
