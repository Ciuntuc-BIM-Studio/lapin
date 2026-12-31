/**
 * The top bar's Edit, Project and Tools menus (T4 of docs/plan-ui-consolidation.md, forum topic 439). They hold what is not a
 * drawing tool and are made of what exists: every entry is a command of the registry (`app.*` or a tool's id, so a renamed one
 * fails menus.test.ts) or a File action, named as the registry names it and showing the keys the user has bound. Nothing here
 * has behaviour of its own, so each entry keeps working when its ribbon button is hidden (the ⚙ choice), and an entry whose
 * command the edition lacks is left out. A guest of a shared session sees only the entries marked `guest`.
 */

import { findCommandDef } from '../app/commands';
import { fileActions } from './fileActions';

export type MenuId = 'edit' | 'project' | 'tools';

export interface MenuEntry {
  /** A command of the registry (`app.undo`, `manage.levels`) or, with `file`, a File action (`file.saveTemplate`). */
  id: string;
  file?: boolean;
  /** The entry a guest of a shared session may use (an editor only, with `editor`); the rest is the host's. */
  guest?: boolean | 'editor';
}

/** The entries of each menu, in their groups (a rule between groups). */
export const MENUS: Record<MenuId, { label: string; groups: MenuEntry[][] }> = {
  edit: {
    label: 'Edit',
    groups: [
      [{ id: 'app.undo', guest: 'editor' }, { id: 'app.redo', guest: 'editor' }, { id: 'app.undoHistory', guest: 'editor' }, { id: 'app.redoHistory', guest: 'editor' }, { id: 'app.adjustLast', guest: 'editor' }],
      [{ id: 'app.copy', guest: true }, { id: 'app.paste', guest: 'editor' }, { id: 'app.pasteInPlace', guest: 'editor' }],
      [{ id: 'app.selectAll', guest: true }, { id: 'app.selectSimilar', guest: true }, { id: 'app.previousSelection', guest: true }, { id: 'view.quickSelect', guest: true }],
      [{ id: 'view.findById', guest: true }, { id: 'app.findInBrowser', guest: true }],
      [{ id: 'app.delete', guest: 'editor' }],
      [{ id: 'app.promptHistory', guest: true }, { id: 'app.preferences', guest: true }],
    ],
  },
  project: {
    label: 'Project',
    groups: [
      [{ id: 'manage.projectInfo' }, { id: 'manage.projectSettings' }, { id: 'manage.levels' }, { id: 'manage.location' }, { id: 'architecture.buildingSummary' }],
      [{ id: 'manage.standards' }, { id: 'manage.materials' }, { id: 'manage.profiles' }],
      [{ id: 'manage.links' }, { id: 'manage.versions' }, { id: 'phases.manage' }, { id: 'options.manage' }, { id: 'manage.check' }],
      [{ id: 'file.saveTemplate', file: true }],
    ],
  },
  tools: {
    label: 'Tools',
    groups: [
      [{ id: 'app.palette', guest: true }, { id: 'scripting.panel' }, { id: 'graphs.panel' }],
      [{ id: 'app.myTools' }, { id: 'app.quickTools', guest: true }, { id: 'file.extensions', file: true }],
      [{ id: 'app.interface', guest: true }, { id: 'app.shortcuts', guest: true }],
    ],
  },
};

/** One entry resolved: its name, its binding's command id, what runs it. */
export interface MenuItem { id: string; label: string; keys: string | null; run: () => unknown }

/** Whether this edition has the entry's command (or File action). */
export function entryLabel(e: MenuEntry): string | null {
  if (e.file) return fileActions().get(e.id)?.label ?? null;
  return findCommandDef(e.id)?.label ?? null;
}

/** What an entry runs. */
export function entryRun(e: MenuEntry): (() => unknown) | null {
  if (e.file) return fileActions().get(e.id)?.run ?? null;
  const c = findCommandDef(e.id);
  return c ? c.run : null;
}

/** The menu's groups for this edition and this participant: entries the edition lacks, or a guest may not use, are left out, and so are empty groups. */
export function menuGroups(menu: MenuId, who: 'host' | 'editor' | 'viewer'): MenuItem[][] {
  const out: MenuItem[][] = [];
  for (const g of MENUS[menu].groups) {
    const items: MenuItem[] = [];
    for (const e of g) {
      if (who !== 'host' && !(e.guest === true || (e.guest === 'editor' && who === 'editor'))) continue;
      const label = entryLabel(e), run = entryRun(e);
      if (label && run) items.push({ id: e.id, label, keys: e.file ? (fileActions().get(e.id)?.keys ?? null) : e.id, run });
    }
    if (items.length) out.push(items);
  }
  return out;
}
