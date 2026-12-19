import { describe, expect, it } from 'vitest';
import { LANGUAGES, loadAllLanguages, translate } from '../i18n';
import { MENUS, menuGroups, type MenuId } from './menus';

await loadAllLanguages();

const ids = Object.keys(MENUS) as MenuId[];
const entries = ids.flatMap((m) => MENUS[m].groups.flat());

/** Entries that only some editions have (a module the default product may not carry); the others must exist everywhere. */
const OPTIONAL = new Set(['scripting.panel', 'graphs.panel', 'phases.manage', 'options.manage']);

describe('the Edit, Project and Tools menus', () => {
  it('name only commands, tools and File actions that exist, so a renamed one fails here', async () => {
    const { findCommandDef } = await import('../app/commands');
    const { fileActions } = await import('./fileActions');
    for (const e of entries) {
      if (OPTIONAL.has(e.id)) continue;
      if (e.file) expect(fileActions().get(e.id), e.id).toBeTruthy();
      else expect(findCommandDef(e.id), e.id).toBeTruthy();
    }
  }, 120_000);

  it('lists each command once and keeps every group non-empty', () => {
    const seen = new Set<string>();
    for (const e of entries) { expect(seen.has(e.id), e.id).toBe(false); seen.add(e.id); }
    for (const m of ids) for (const g of MENUS[m].groups) expect(g.length, m).toBeGreaterThan(0);
  });

  it('shows the host everything the edition has, and a guest only what is marked for guests', () => {
    const host = menuGroups('edit', 'host').flat().map((i) => i.id);
    expect(host).toEqual(expect.arrayContaining(['app.undo', 'app.selectAll', 'app.delete', 'app.preferences']));
    const viewer = menuGroups('edit', 'viewer').flat().map((i) => i.id);
    expect(viewer).toContain('app.selectAll');
    expect(viewer).not.toContain('app.delete');
    expect(viewer).not.toContain('app.undo');
    expect(menuGroups('edit', 'editor').flat().map((i) => i.id)).toEqual(expect.arrayContaining(['app.undo', 'app.delete']));
    expect(menuGroups('project', 'viewer')).toEqual([]);
    expect(menuGroups('project', 'editor')).toEqual([]);
  }, 120_000);

  it('works with every ribbon tool hidden (the ⚙ choice): the entries come from the registry, not the ribbon', async () => {
    const { useHiddenTools } = await import('../app/hiddenTools');
    const before = menuGroups('project', 'host').flat().map((i) => i.id);
    useHiddenTools.setState({ ids: before });
    expect(menuGroups('project', 'host').flat().map((i) => i.id)).toEqual(before);
    useHiddenTools.setState({ ids: [] });
  }, 120_000);

  it('has its names and entries translated in every language', async () => {
    const { menuGroups: mg } = await import('./menus');
    const names = [...ids.map((m) => MENUS[m].label), 'Keyboard shortcuts…', ...ids.flatMap((m) => mg(m, 'host').flat().map((i) => i.label))];
    const missing: string[] = [];
    for (const l of LANGUAGES) if (l.id !== 'en') for (const n of names) if (translate(n, l.id) === null) missing.push(`${l.id}: ${n}`);
    expect(missing).toEqual([]);
  }, 120_000);
});
