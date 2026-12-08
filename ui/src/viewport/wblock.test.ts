/** WBLOCK (in-app report #238, decisions 1212–1213): the command line's prompts and the place the file goes. */

import { afterEach, describe, expect, it, vi } from 'vitest';

const call = vi.fn((_m: string, _p?: unknown, _o?: unknown): Promise<unknown> => Promise.resolve({}));
vi.mock('../engine/session', async (orig) => ({ ...(await orig<typeof import('../engine/session')>()), engine: { call: (m: string, p?: unknown, o?: unknown) => call(m, p, o) } }));
const desktop = { on: true };
const chooseTarget = vi.fn((name: string): Promise<{ name: string; handle: null } | null> => Promise.resolve({ name, handle: null }));
const writeTarget = vi.fn((_t: unknown, _b: Uint8Array, _m?: string) => Promise.resolve());
vi.mock('../engine/files', async (orig) => ({
  ...(await orig<typeof import('../engine/files')>()),
  isDesktop: () => desktop.on,
  chooseTarget: (name: string) => chooseTarget(name),
  writeTarget: (t: unknown, b: Uint8Array, m?: string) => writeTarget(t, b, m),
}));
const folderPicked = vi.fn((): Promise<string | null> => Promise.resolve('/Users/me/Exports'));
vi.mock('@tauri-apps/plugin-dialog', () => ({ open: () => folderPicked() }));

import { useUi } from '../app/store';
import { findCommand, type Step } from './cad/session';
import { exportSelection, formatStep, joinPath, resolveTarget, wblockCommand, withExtension } from './wblock';

// The IFC export's options a selection takes by default (issue #197): the same as File → Export IFC's.
const IFC = { schema: 'IFC4', detail: 'group', geometry: 'brep', ownerHistory: false };

const suggestion = (folder: string | null, name = 'House_Export_003.ifc') => (m: string, p?: unknown) =>
  Promise.resolve(m === 'project.exportSelectionName' ? { name: name.replace(/\.\w+$/, `.${(p as { format: string }).format}`), folder: (p as { folder?: string }).folder ?? folder } : { notes: [] });

afterEach(() => { call.mockReset(); call.mockImplementation(() => Promise.resolve({})); chooseTarget.mockClear(); writeTarget.mockClear(); folderPicked.mockClear(); desktop.on = true; useUi.setState({ selected: [] }); });

describe('WBLOCK on the command line', () => {
  it('is a command the line knows', () => {
    expect(findCommand('wblock')?.label).toBe('Export selected objects (WBLOCK)');
  });

  it('asks the format, IFC by default, then the file with the suggested path, and exports there on Enter', async () => {
    call.mockImplementation(suggestion('/Users/me/Projects'));
    useUi.setState({ selected: ['wall-1', 'door-1'] });
    const format = (await wblockCommand()) as Step;
    expect(format.prompt).toBe('Export format [IFC/DXF] <IFC>');
    const file = (await format.enter!()) as Step;
    expect(call).toHaveBeenCalledWith('project.exportSelectionName', { format: 'ifc' }, undefined);
    expect(file.prompt).toBe('File name or path </Users/me/Projects/House_Export_003.ifc>');
    expect(file.want).toBe('text');
    expect(await file.enter!()).toBeNull();
    expect(call).toHaveBeenLastCalledWith('project.exportSelection', { ...IFC, ids: ['wall-1', 'door-1'], format: 'ifc', path: '/Users/me/Projects/House_Export_003.ifc' }, expect.anything());
  });

  it('takes DXF by its keyword and a name typed in the suggested folder', async () => {
    call.mockImplementation(suggestion('/Users/me/Projects'));
    const file = (await formatStep(['wall-1']).keywords!.DXF()) as Step;
    expect(file.prompt).toBe('File name or path </Users/me/Projects/House_Export_003.dxf>');
    await file.text!('Facade');
    expect(call).toHaveBeenLastCalledWith('project.exportSelection', { ids: ['wall-1'], format: 'dxf', path: '/Users/me/Projects/Facade.dxf' }, expect.anything());
  });

  it('asks for a folder first while the project is not saved', async () => {
    call.mockImplementation(suggestion(null));
    const ask = (await formatStep(['wall-1']).enter!()) as Step;
    expect(ask.prompt).toBe('The project is not saved: type a folder for the file [Browse] <Browse>');
    const file = (await ask.enter!()) as Step;
    expect(folderPicked).toHaveBeenCalled();
    expect(call).toHaveBeenCalledWith('project.exportSelectionName', { format: 'ifc', folder: '/Users/me/Exports' }, undefined);
    expect(file.prompt).toBe('File name or path </Users/me/Exports/House_Export_003.ifc>');
    // A folder typed is taken as it is.
    const typed = (await ask.text!('/tmp/out')) as Step;
    expect(typed.prompt).toBe('File name or path </tmp/out/House_Export_003.ifc>');
  });

  it('in the browser shows the name only and downloads the bytes under it', async () => {
    desktop.on = false;
    call.mockImplementation((m: string, p?: unknown) => m === 'project.exportSelection' ? Promise.resolve({ data: new Uint8Array([1, 2]), notes: [] }) : suggestion(null)(m, p));
    const file = (await formatStep(['wall-1']).enter!()) as Step;
    expect(file.prompt).toBe('File name or path <House_Export_003.ifc>');
    await file.enter!();
    expect(chooseTarget).toHaveBeenCalledWith('House_Export_003.ifc');
    expect(call).toHaveBeenLastCalledWith('project.exportSelection', { ...IFC, ids: ['wall-1'], format: 'ifc', name: 'House_Export_003.ifc', binary: true }, expect.anything());
    expect(writeTarget).toHaveBeenCalled();
  });

  it('asks before replacing a file already there: No asks for the name again, Yes writes over it (decision 1560)', async () => {
    call.mockImplementation((m: string, p?: unknown) => m === 'project.exportSelection'
      ? Promise.resolve((p as { overwrite?: boolean }).overwrite ? { notes: [] } : { exists: true, path: (p as { path: string }).path })
      : suggestion('/Users/me/Projects')(m, p));
    const file = (await formatStep(['wall-1']).enter!()) as Step;
    const ask = (await file.text!('Facade')) as Step;
    expect(ask.prompt).toBe('File exists. Overwrite? [Yes/No] <No>');
    expect(call).toHaveBeenLastCalledWith('project.exportSelection', { ...IFC, ids: ['wall-1'], format: 'ifc', path: '/Users/me/Projects/Facade.ifc' }, expect.anything());
    // No (Enter, the default) is the name prompt again, nothing written.
    const again = (await ask.enter!()) as Step;
    expect(again.prompt).toBe('File name or path </Users/me/Projects/House_Export_003.ifc>');
    expect(((await ask.keywords!.NO()) as Step).prompt).toBe(again.prompt);
    expect(call.mock.calls.filter(([, p]) => (p as { overwrite?: boolean })?.overwrite)).toHaveLength(0);
    // Yes writes over it.
    expect(await ask.keywords!.Y()).toBeNull();
    expect(call).toHaveBeenLastCalledWith('project.exportSelection', { ...IFC, ids: ['wall-1'], format: 'ifc', path: '/Users/me/Projects/Facade.ifc', overwrite: true }, expect.anything());
  });

  it('exports nothing with nothing selected', async () => {
    expect(await exportSelection([], 'ifc', { name: 'x.ifc' })).toBe(false);
    expect(call).not.toHaveBeenCalled();
  });
});

describe('where the file goes', () => {
  const s = { name: 'House_Export_001.ifc', folder: '/p' };
  it('adds or swaps the extension', () => {
    expect(withExtension('Facade', 'dxf')).toBe('Facade.dxf');
    expect(withExtension('Facade.ifc', 'dxf')).toBe('Facade.dxf');
    expect(withExtension('Facade.IFC', 'ifc')).toBe('Facade.IFC');
  });
  it('joins with the folder’s own separator', () => {
    expect(joinPath('C:\\Work\\', 'a.ifc')).toBe('C:\\Work\\a.ifc');
    expect(joinPath('/home/me', 'a.ifc')).toBe('/home/me/a.ifc');
  });
  it('takes the suggestion, a name in its folder, or a whole path', () => {
    expect(resolveTarget('', s, 'ifc', true)).toEqual({ path: '/p/House_Export_001.ifc', name: 'House_Export_001.ifc' });
    expect(resolveTarget('Roof', s, 'ifc', true)).toEqual({ path: '/p/Roof.ifc', name: 'Roof.ifc' });
    expect(resolveTarget('"/q/Roof part"', s, 'dxf', true)).toEqual({ path: '/q/Roof part.dxf', name: 'Roof part.dxf' });
    expect(resolveTarget('Roof', s, 'ifc', false)).toEqual({ name: 'Roof.ifc' });
  });
});
