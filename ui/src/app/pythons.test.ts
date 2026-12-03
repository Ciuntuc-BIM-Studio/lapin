import { describe, expect, it } from 'vitest';
import { chosenRow, shortPath, sourceLabel, type PythonRow } from './pythons';

const row = (path: string, extra: Partial<PythonRow> = {}): PythonRow => ({ path, executable: path, version: '3.11.9', usable: true, source: 'conda', ...extra });

describe('Preferences → Python', () => {
  it('writes the home folder as ~', () => {
    expect(shortPath('/Users/ana/miniconda3/envs/topology/bin/python')).toBe('~/miniconda3/envs/topology/bin/python');
    expect(shortPath('/home/ana/.pyenv/versions/3.12.4/bin/python')).toBe('~/.pyenv/versions/3.12.4/bin/python');
    expect(shortPath('C:\\Users\\ana\\miniconda3\\python.exe')).toBe('~\\miniconda3\\python.exe');
    expect(shortPath('/opt/homebrew/bin/python3')).toBe('/opt/homebrew/bin/python3');
  });

  it('names where each Python was found', () => {
    expect(sourceLabel(row('/a', { env: 'topology' }))).toBe('conda: topology');
    expect(sourceLabel(row('/a', { env: 'base' }))).toBe('conda (base)');
    expect(sourceLabel(row('/a', { source: 'pyenv', env: '3.12.4' }))).toBe('pyenv: 3.12.4');
    expect(sourceLabel(row('/a', { source: 'Homebrew' }))).toBe('Homebrew');
  });

  it('finds the row the preference names, by its path or what it says it is', () => {
    const list = [row('/opt/homebrew/bin/python3', { executable: '/opt/homebrew/opt/python@3.13/bin/python3.13' }), row('/x/envs/t/bin/python')];
    expect(chosenRow(list, null)).toBeNull();
    expect(chosenRow(list, '/x/envs/t/bin/python')).toBe(list[1]);
    expect(chosenRow(list, '/opt/homebrew/opt/python@3.13/bin/python3.13')).toBe(list[0]);
    expect(chosenRow(list, 'python3')).toBeNull();
  });
});
