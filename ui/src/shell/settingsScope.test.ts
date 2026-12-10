import { describe, expect, it } from 'vitest';
import { DIALOG_SCOPE, SCOPE_NOTE, scopeNote } from './settingsScope';
import { TEMP_DIM_DIALOG } from '../viewport/tempDimProps';

const SHELL = ['interface', 'interfaceStyle', 'quickTools', 'myTools', 'ribbonTools', 'shortcuts'];

describe('where a settings dialog keeps its values', () => {
  it('says one sentence per scope, and none for Preferences and Project settings (their own footers)', () => {
    expect(scopeNote('standards')).toBe(SCOPE_NOTE.projectExchange);
    expect(scopeNote('location')).toBe('Kept in this project.');
    expect(scopeNote('interface')).toBe('Kept on this computer, for every project.');
    expect(scopeNote('displayQuality')).toBe(SCOPE_NOTE.quality);
    expect(scopeNote('preferences')).toBeNull();
    expect(scopeNote('projectSettings')).toBeNull();
    expect(scopeNote(null)).toBeNull();
  });
  it('names the Temporary dimensions dialog by its real id', () => {
    expect(DIALOG_SCOPE[TEMP_DIM_DIALOG]).toBe('computer');
  });
  it('names only dialogs that exist', async () => {
    const { dialog } = await import('../platform/modules');
    const missing = Object.keys(DIALOG_SCOPE).filter((id) => !SHELL.includes(id) && !dialog(id));
    expect(missing).toEqual([]);
  }, 120_000);
});
