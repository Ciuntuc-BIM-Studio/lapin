import { describe, expect, it, vi } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import type { PartReport } from '../modules/archicad/libraryParts';
import { useUi } from '../app/store';
import { openProfilesFrom, returnFromProfiles, takeMaterialBack, takeProfilesTrip } from '../modules/core/dialogReturn';
import { LANGUAGES, loadLanguage, translate } from '../i18n';

/** The library dialogs in the dialog frame (T2 step 5, decisions 2690-2692): behind the preference, the old ones untouched. */
const part = (name: string, makes: boolean): PartReport => ({ file: `${name}.gsm`, name, kind: makes ? 'door' : 'unread', subtype: null, makes, why: makes ? null : 'Not a door', size: null });

/** The dialogs rendered with the preference as the storage had it when the modules loaded (a server render sees a store's first state). */
async function load(on: boolean) {
  vi.resetModules();
  vi.stubGlobal('localStorage', { getItem: (k: string) => (k === 'lapin.dialogFrame' ? JSON.stringify({ newFrame: on, chosen: true }) : null), setItem: () => undefined, removeItem: () => undefined });
  // A server render sees a store's first state, so the parts dialog's store answers with the report under test.
  vi.doMock('../modules/archicad/libraryParts', async (orig) => {
    const real = await orig<typeof import('../modules/archicad/libraryParts')>();
    const state = { ...real.useLibraryParts.getState(), report: { parts: [part('Door 90', true), part('Lamp', false)], files: 2, makes: 1 }, selected: 'Door 90' };
    return { ...real, useLibraryParts: Object.assign(() => state, real.useLibraryParts) };
  });
  const hatch = await import('../modules/core/HatchPatternsDialog');
  const symbols = await import('../modules/core/symbols/SymbolsDialog');
  const furniture = await import('../modules/furniture/FurnitureLibraryDialog');
  const parts = await import('../modules/archicad/LibraryPartsDialog');
  return {
    hatchPatterns: () => renderToStaticMarkup(<hatch.HatchPatternsDialog />),
    symbols: () => renderToStaticMarkup(<symbols.SymbolsDialog />),
    furnitureLibrary: () => renderToStaticMarkup(<furniture.FurnitureLibraryDialog />),
    archicadParts: () => renderToStaticMarkup(<parts.LibraryPartsDialog />),
  };
}

describe('the library dialogs in the dialog frame', () => {
  for (const id of ['hatchPatterns', 'symbols', 'furnitureLibrary', 'archicadParts'] as const) {
    it(`${id}: the frame with a rail browser when the preference is on, the old dialog when it is off`, async () => {
      const off = (await load(false))[id]();
      expect(off).not.toContain(`data-testid="dframe-${id}"`);
      const on = (await load(true))[id]();
      expect(on).toContain(`data-testid="dframe-${id}"`);
      expect(on).toContain(`data-testid="fb-${id}"`);
      expect(on).toContain('role="listbox"');
    }, 60_000);
  }

  it('library parts: the parts are the browser’s items, the one chosen is selected, what makes a type is grouped', async () => {
    const html = (await load(true)).archicadParts();
    expect(html.match(/role="option"/g)).toHaveLength(2);
    expect(html).toMatch(/aria-selected="true"[^>]*data-item="Door 90"|data-item="Door 90"[^>]*aria-selected="true"/);
    expect(html).toContain('data-action="archicad-parts-load"');
  }, 60_000);

  it('is translated in every language', async () => {
    const words = ['Back to Materials', 'Find a part', 'No part matches.', 'Choose a library part: what it becomes in Lapin, its formulas and why not.', 'Kept in', 'Symbols', 'My furniture', 'Hatch patterns'];
    for (const { id } of LANGUAGES.filter((l) => l.id !== 'en')) {
      await loadLanguage(id);
      for (const w of words) expect(translate(w, id), `${id}: ${w}`).toBeTruthy();
    }
  }, 120_000);
});

describe('Profiles opened from Materials’ rail (decision 2690)', () => {
  it('opens on the profile clicked, remembers the material, and gives it back on return', () => {
    useUi.setState({ dialog: 'materials' });
    openProfilesFrom('materials', 'p1', 'm7');
    expect(useUi.getState().dialog).toBe('profiles');
    const trip = takeProfilesTrip();
    expect(trip).toEqual({ from: 'materials', profile: 'p1', material: 'm7' });
    expect(takeProfilesTrip()).toEqual(trip); // kept until it goes back (a development double render reads it twice)
    returnFromProfiles(trip!);
    expect(takeProfilesTrip()).toBeNull();
    expect(useUi.getState().dialog).toBe('materials');
    expect(takeMaterialBack()).toBe('m7');
    expect(takeMaterialBack()).toBeNull();
  });
});
