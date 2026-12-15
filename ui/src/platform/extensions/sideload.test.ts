import { describe, expect, it } from 'vitest';
import { catalogueIds, consent, isPackageName, packageOf, partsText, permissionText, pythonRows, rowsOf, type LocalSummary } from './sideload';

const file = (name: string) => ({ name }) as File;

describe('install from a file (decision 3512)', () => {
  it('takes .lapinext and .zip files, in any case', () => {
    expect(isPackageName('Tools.lapinext')).toBe(true);
    expect(isPackageName('tools.ZIP')).toBe(true);
    expect(isPackageName('model.ifc')).toBe(false);
    expect(isPackageName('zip')).toBe(false);
  });

  it('finds the package among dropped files', () => {
    expect(packageOf([file('a.ifc'), file('b.lapinext'), file('c.zip')])?.name).toBe('b.lapinext');
    expect(packageOf([file('a.ifc')])).toBeNull();
    expect(packageOf(undefined)).toBeNull();
  });

  it('hands the catalogue ids to the engine', () => {
    expect(catalogueIds([{ id: 'a' }, { id: 'b' }])).toEqual(['a', 'b']);
  });

  it('says what a package contains', () => {
    expect(partsText({ python: [{ file: 'python/a.py', label: 'A' }], ui: true, engine: true })).toEqual(['A Python tool', 'An interface part', 'An engine part (C# code)']);
    expect(partsText({ python: [{ file: 'python/a.py', label: 'A' }, { file: 'python/b.py', label: 'B' }] })).toEqual(['Python tools']);
    expect(partsText(undefined)).toEqual([]);
  });

  it('words permissions as the store does, any other as written', () => {
    expect(permissionText('network')).toBe('Reach the internet');
    expect(permissionText('something.else')).toBe('something.else');
  });

  it('lets Install happen only for an installable package, and asks to accept what runs code', () => {
    const ok: LocalSummary = { installable: true, problems: [], parts: { python: [{ file: 'python/a.py', label: 'A' }] } };
    expect(consent(ok)).toEqual({ canInstall: true, runsCode: true });
    expect(consent({ installable: true, problems: [], parts: {} }).runsCode).toBe(false);
    expect(consent({ installable: false, problems: ['Its package was replaced.'] }).canInstall).toBe(false);
    expect(consent({ installable: true, problems: ['x'] }).canInstall).toBe(false);
    expect(consent({}).canInstall).toBe(false);
  });
});

describe('a package\'s Python tools in My tools', () => {
  it('gives a file with no tool header one from the manifest', () => {
    const [row] = pythonRows('acme.walls', 'Acme walls', [{ file: 'python/perimeter.py', label: 'Perimeter "walls"', icon: 'square', group: 'Acme', code: 'print(1)\n' }], 'now');
    expect(row).toMatchObject({ id: 'acme.walls/python/perimeter.py', name: 'Acme walls', file: 'perimeter.py', at: 'now' });
    expect(row.text).toBe('# lapin: tool="Perimeter \\"walls\\"", icon="square", panel="Acme"\nprint(1)\n');
  });

  it('keeps a file that has its own tool header as it is', () => {
    const code = '# lapin: tool="Mine", run="go"\ndef go(): pass\n';
    expect(pythonRows('a.b', 'A', [{ file: 'python/x.py', label: 'Other', code }])[0].text).toBe(code);
  });

  it('finds an extension\'s rows by their id prefix', () => {
    const rows = pythonRows('a.b', 'A', [{ file: 'python/x.py', label: 'X', code: '' }]);
    expect(rowsOf(rows, 'a.b')).toHaveLength(1);
    expect(rowsOf(rows, 'a.bc')).toHaveLength(0);
  });
});
