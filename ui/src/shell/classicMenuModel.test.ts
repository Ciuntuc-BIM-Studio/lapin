import { describe, expect, it } from 'vitest';
import { LANGUAGES, loadAllLanguages, translate } from '../i18n';
import { buildClassicMenus, CLASSIC_MENU_IDS, CLASSIC_MENU_LABELS, isItem, itemsOf, leavesOf, mnemonics, type ClassicEntry, type ClassicItem } from './classicMenuModel';
import { CLASSIC_MENUS_DEFAULT, menusReplaceRibbon, readClassicMenus } from '../app/classicMenus';
import { LAYOUT_STYLE_DEFAULT } from '../app/layoutStyle';

await loadAllLanguages();
// The File menu asks whether this is the desktop app (a Tauri flag on the window); the tests run without a window.
(globalThis as { window?: unknown }).window ??= {};

/** Every submenu and leaf of a list, the submenus opened. */
const walk = (entries: readonly ClassicEntry[]): ClassicItem[] => entries.flatMap((e) => (!isItem(e) ? [] : e.items ? [e, ...walk(itemsOf(e))] : [e]));

describe('the Classic menus: what they are made of', () => {
  it('has the eight menus in their order, Help always, and the others only when they have something', async () => {
    const { ribbonTabs } = await import('../platform/modules');
    const menus = buildClassicMenus('host', ribbonTabs());
    expect(menus.map((m) => m.id)).toEqual([...CLASSIC_MENU_IDS]);
    expect(menus.map((m) => m.label)).toEqual(CLASSIC_MENU_IDS.map((id) => CLASSIC_MENU_LABELS[id]));
    expect(menus.find((m) => m.id === 'help')?.custom).toBe('help');
  }, 120_000);

  it('lists no command twice, in one menu or across them (every ribbon command is in one menu at most)', async () => {
    const { ribbonTabs } = await import('../platform/modules');
    const seen = new Map<string, string>();
    for (const m of buildClassicMenus('host', ribbonTabs())) for (const l of leavesOf(m.entries)) {
      if (l.source === 'view' || l.source === 'layout') continue;
      expect(seen.get(l.id), `${l.id} in ${m.id} and ${seen.get(l.id)}`).toBeUndefined();
      seen.set(l.id, m.id);
    }
    expect(seen.size).toBeGreaterThan(100);
  }, 120_000);

  it('has no entry without a registered command: each leaf is a command of the registry or a File action', async () => {
    const { ribbonTabs } = await import('../platform/modules');
    const { findCommandDef } = await import('../app/commands');
    const { fileActions } = await import('./fileActions');
    for (const m of buildClassicMenus('host', ribbonTabs())) for (const l of walk(m.entries)) {
      // A submenu made when it opens (the recent projects, the open views) may have nothing in a test with no project.
      if (l.items) { if (typeof l.items !== 'function') expect(itemsOf(l).length, l.id).toBeGreaterThan(0); continue; }
      expect(l.run, l.id).toBeTypeOf('function');
      if (l.source === 'command') expect(findCommandDef(l.id), l.id).toBeTruthy();
      if (l.source === 'file' && !l.id.startsWith('recent:')) expect(fileActions().get(l.id) ?? findCommandDef(l.id), l.id).toBeTruthy();
    }
  }, 120_000);

  it('holds every tool the ribbon has: the ribbon is the one list, the menus are another view of it', async () => {
    const { ribbonTabs } = await import('../platform/modules');
    const { findCommandDef } = await import('../app/commands');
    const tabs = ribbonTabs();
    const inMenus = new Set(buildClassicMenus('host', tabs).flatMap((m) => walk(m.entries)).map((l) => l.id));
    const tools = tabs.flatMap((t) => t.groups.filter((g) => g.shown?.() ?? true).flatMap((g) => [...g.tools, ...(g.small ?? [])].flatMap((x) => (x.items?.length ? x.items : [x]))));
    const missing = [...new Set(tools.map((x) => x.id))].filter((id) => findCommandDef(id) && !inMenus.has(id));
    expect(missing).toEqual([]);
  }, 120_000);

  it('puts each tab where it belongs: Design has the model-making tabs, Document the drawing ones, schedules apart', async () => {
    const { ribbonTabs } = await import('../platform/modules');
    const by = Object.fromEntries(buildClassicMenus('host', ribbonTabs()).map((m) => [m.id, m]));
    const subs = (id: string) => by[id].entries.filter(isItem).filter((i) => i.items).map((i) => i.id);
    expect(subs('design')).toEqual(expect.arrayContaining(['sub:architecture', 'sub:structure']));
    expect(subs('design')).not.toContain('sub:annotate');
    expect(subs('document')).toEqual(expect.arrayContaining(['sub:draft', 'sub:annotate', 'sub:document.schedules']));
    const ids = (id: string) => walk(by[id].entries).map((l) => l.id);
    expect(ids('edit')).toEqual(expect.arrayContaining(['app.undo', 'app.redo', 'app.selectAll', 'modify.move']));
    expect(ids('options')).toEqual(expect.arrayContaining(['app.preferences', 'app.interface', 'app.shortcuts', 'manage.standards']));
    expect(ids('view')).toEqual(expect.arrayContaining(['view.3d', 'view.plan', 'app.zoomFit']));
    expect(ids('window')).toEqual(expect.arrayContaining(['layout.menusInstead']));
    expect(ids('file')).toEqual(expect.arrayContaining(['file.new', 'file.open', 'file.save']));
    // Schedules are Document's, not Design's.
    expect(walk(by.design.entries).filter((l) => !l.items && /schedule/i.test(l.id))).toEqual([]);
  }, 120_000);

  it('has no Design or Document entry in an edition without those modules', async () => {
    const { ribbonTabs } = await import('../platform/modules');
    const onlyView = ribbonTabs().filter((t) => t.id === 'view');
    const ids = buildClassicMenus('host', onlyView).map((m) => m.id);
    expect(ids).not.toContain('design');
    expect(ids).not.toContain('document');
    expect(ids).toEqual(expect.arrayContaining(['file', 'edit', 'view', 'options', 'window', 'help']));
    const noArch = ribbonTabs().filter((t) => t.id !== 'architecture');
    const design = buildClassicMenus('host', noArch).find((m) => m.id === 'design')!;
    expect(design.entries.filter(isItem).map((i) => i.id)).not.toContain('sub:architecture');
  }, 120_000);

  it('greys out Undo and Redo while there is nothing to undo, and the tools for a viewer of a shared session', async () => {
    const { ribbonTabs } = await import('../platform/modules');
    const host = buildClassicMenus('host', ribbonTabs());
    const undo = walk(host.find((m) => m.id === 'edit')!.entries).find((l) => l.id === 'app.undo')!;
    expect(undo.enabled!()).toBe(false);
    const viewer = buildClassicMenus('viewer', ribbonTabs());
    const tools = walk(viewer.find((m) => m.id === 'design')!.entries).filter((l) => !l.items);
    expect(tools.length).toBeGreaterThan(0);
    expect(tools.every((l) => l.enabled!() === false)).toBe(true);
    // A guest's File menu is the guest's sections only.
    expect(walk(viewer.find((m) => m.id === 'file')!.entries).map((l) => l.id)).not.toContain('file.new');
  }, 120_000);

  it('puts the Render tab under View as a Render submenu, its shortcuts taken there once (forum topic 660)', async () => {
    const { ribbonTabs } = await import('../platform/modules');
    const menus = buildClassicMenus('host', ribbonTabs());
    const view = menus.find((m) => m.id === 'view')!;
    const render = view.entries.filter(isItem).find((i) => i.id === 'sub:render')!;
    expect(render).toBeTruthy();
    const ids = walk(itemsOf(render)).map((l) => l.id);
    // Materials stays in Options → Settings, where Manage's Settings group puts it first.
    expect(ids).toEqual(expect.arrayContaining(['view.camera', 'view.saveView3d', 'view.sun', 'view.render', 'view.renderSettings', 'view.renderMovie', 'view.renderQueue', 'view.displayQuality']));
    expect(menus.find((m) => m.id === 'design')!.entries.filter(isItem).map((i) => i.id)).not.toContain('sub:render');
  }, 120_000);

  it('names the ribbon groups it takes whole, so a rename fails here', async () => {
    const { ribbonTabs } = await import('../platform/modules');
    const view = ribbonTabs().find((t) => t.id === 'view')!;
    for (const g of ['Select', 'Panels', 'Interface']) expect(view.groups.map((x) => x.label), g).toContain(g);
    expect(ribbonTabs().find((t) => t.id === 'manage')!.groups.map((x) => x.label)).toContain('Settings');
  }, 120_000);

  it('has its new phrases translated in every language', () => {
    for (const l of LANGUAGES) if (l.id !== 'en') for (const n of Object.values(CLASSIC_MENU_LABELS)) expect(translate(n, l.id, 'menu'), `${l.id}: ${n}`).not.toBeNull();
    const names = ['Layout', 'Open views', 'Workspaces', 'Zoom', 'Display', 'Schedules', 'Menus instead of the ribbon', 'Menus',
      'Hides the ribbon\'s tabs and tools: every tool is in the menus. Window → Menus instead of the ribbon brings the ribbon back.'];
    const missing: string[] = [];
    for (const l of LANGUAGES) if (l.id !== 'en') for (const n of names) if (translate(n, l.id) === null) missing.push(`${l.id}: ${n}`);
    expect(missing).toEqual([]);
  });
});

describe('the Alt keys of the menus', () => {
  it('takes for each menu the first letter of its name nobody has taken', () => {
    expect(mnemonics(['File', 'Edit', 'View', 'Design', 'Document', 'Options', 'Window', 'Help']).map((m) => m?.key)).toEqual(['F', 'E', 'V', 'D', 'O', 'P', 'W', 'H']);
  });
  it('skips a letter an Alt shortcut already has, and gives none to a name with no free letter', () => {
    expect(mnemonics(['Options', 'Window'], (k) => k === 'O' || k === 'P').map((m) => m?.key)).toEqual(['T', 'W']);
    expect(mnemonics(['Aa', 'A'])[1]).toBeNull();
    expect(mnemonics(['Fișier', 'Editare'])[1]).toEqual({ key: 'E', at: 0 });
  });
  it('works in other scripts and ignores digits and punctuation', () => {
    expect(mnemonics(['Файл', 'Правка', '1…']).map((m) => m?.key ?? null)).toEqual(['Ф', 'П', null]);
  });
});

describe('Menus instead of the ribbon', () => {
  it('is off by default and from anything unreadable', () => {
    for (const stored of [null, 'x', 3, {}, { insteadOfRibbon: 'yes' }]) expect(readClassicMenus(stored)).toEqual(CLASSIC_MENUS_DEFAULT);
    expect(readClassicMenus({ insteadOfRibbon: true }).insteadOfRibbon).toBe(true);
  });
  it('hides the ribbon only with the layout on, the Classic menus shown and the choice made', () => {
    const on = { insteadOfRibbon: true };
    const layout = (style: 'infoBar' | null, classicMenus?: boolean) => ({ ...LAYOUT_STYLE_DEFAULT, style, parts: classicMenus === undefined ? {} : { classicMenus } });
    expect(menusReplaceRibbon(layout('infoBar', true), on)).toBe(true);
    expect(menusReplaceRibbon(layout('infoBar', true), CLASSIC_MENUS_DEFAULT)).toBe(false);
    // The part off, or the layout off: the ribbon is back whatever was chosen.
    expect(menusReplaceRibbon(layout('infoBar', false), on)).toBe(false);
    expect(menusReplaceRibbon(layout('infoBar'), on)).toBe(false);
    expect(menusReplaceRibbon(layout(null, true), on)).toBe(false);
  });
});
