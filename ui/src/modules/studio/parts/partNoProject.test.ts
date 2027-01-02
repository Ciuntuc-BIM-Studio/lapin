/**
 * A part with no project (docs/plan-parts-editor-window.md §3, stage P6): File → Open and the start screen send a `.lapinpart` to the
 * Parts editor window (`part.open` by its path, the project left as it is, nothing asked about the project's unsaved changes), a
 * project still opens as a project; the part window's ribbon has the part's tabs only; Load waits for a project.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest';

const { engine, useSession } = await import('../../../engine/session');
const { openProject, openFilters, isPartFileName } = await import('../../../engine/files');
const { canLoad, isPartFile, partFileRequest, PART_FILE_EXTENSIONS } = await import('./partWindow');
const { PART_WINDOW_TABS, tabsForWindow } = await import('../../../shell/partWindowTabs');

const calls: { method: string; params: unknown }[] = [];
beforeEach(() => {
  calls.length = 0;
  vi.spyOn(engine, 'call').mockImplementation((async (method: string, params?: unknown) => {
    calls.push({ method, params });
    if (method === 'part.open') return { document: 'part:1', name: 'Table', typeId: 'T', instanceId: 'I', storeyId: 'S', existing: false };
    return null;
  }) as typeof engine.call);
});

describe('File → Open with a part (P6)', () => {
  it('opens a .lapinpart in the Parts editor by its path, the project untouched and nothing asked', async () => {
    // Unsaved changes in the project: a part never replaces it, so nothing is asked.
    useSession.setState({ doc: { ...(useSession.getState().doc ?? {}), dirty: true } as never });
    const opened: string[] = [];
    vi.stubGlobal('window', { location: { href: 'http://localhost:5180/' }, open: (url: string) => { opened.push(url); return null; } });
    try { await openProject('/parts/Table.lapinpart'); } finally { vi.unstubAllGlobals(); }
    // Its window asked for, on the document.
    expect(opened[0]).toContain('document=part%3A1');
    expect(calls.map((c) => c.method)).toEqual(['part.open', 'part.list']);
    expect(calls[0].params).toEqual({ path: '/parts/Table.lapinpart' });
  });

  it('still opens a project as a project', async () => {
    useSession.setState({ doc: { ...(useSession.getState().doc ?? {}), dirty: false } as never });
    await openProject('/projects/house.lapin');
    expect(calls.map((c) => c.method)).toEqual(['project.openElsewhere', 'project.open']);
  });

  it('tells part files by their name, older families too', () => {
    for (const n of ['Table.lapinpart', 'C:\\x\\Chair.LAPINPART', 'Old.lapinfamily']) { expect(isPartFileName(n)).toBe(true); expect(isPartFile(n)).toBe(true); }
    for (const n of ['house.lapin', 'plan.dxf', 'Table.lapinpart.bak']) expect(isPartFileName(n)).toBe(false);
    expect(PART_FILE_EXTENSIONS).toEqual(['lapinpart', 'lapinfamily']);
  });

  it('offers part files in the Open dialog where the Parts editor is', () => {
    expect(openFilters(true)[0].extensions).toContain('lapinpart');
    expect(openFilters(true).some((f) => f.name === 'Lapin part')).toBe(true);
    expect(openFilters(false).flatMap((f) => f.extensions)).not.toContain('lapinpart');
  });

  it('asks part.open by path on the desktop, by text in a browser', () => {
    expect(partFileRequest({ path: '/p/T.lapinpart' })).toEqual({ path: '/p/T.lapinpart' });
    expect(partFileRequest({ name: 'T.lapinpart', text: '{}' })).toEqual({ text: '{}', name: 'T.lapinpart' });
  });
});

describe('the part window (P6)', () => {
  it('shows the part’s tabs only, whatever the workspace', () => {
    const tabs = ['draft', 'architecture', 'interior', 'structure', 'wood', 'steel', 'rebar', 'site', 'mep', 'studio', 'annotate', 'manage', 'construction', 'render', 'view'].map((id) => ({ id }));
    expect(tabsForWindow(tabs, true).map((t) => t.id)).toEqual(['draft', 'architecture', 'interior', 'structure', 'studio', 'annotate', 'manage', 'view']);
    expect(tabsForWindow(tabs, false)).toHaveLength(tabs.length);
    for (const gone of ['site', 'mep', 'construction', 'render', 'steel', 'wood', 'rebar']) expect(PART_WINDOW_TABS).not.toContain(gone);
  });

  it('loads only once a project is open', () => {
    expect(canLoad({ open: false, name: null })).toBe(false);
    expect(canLoad({ open: true, name: 'House' })).toBe(true);
    // Not asked yet: the button stays, the engine says why if there is none.
    expect(canLoad(null)).toBe(true);
  });
});
