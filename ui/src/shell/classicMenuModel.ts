/**
 * The Classic menus' content (docs/plan-archicad-interface.md, A5): File, Edit, View, Design, Document, Options, Window and Help,
 * made of what Lapin already has and nothing of their own: the File actions (shell/fileActions.ts), the top bar's Edit, Project
 * and Tools lists (shell/menus.ts), the ribbon's tabs and groups (platform/modules `ribbonTabs()`, so a product without a module
 * has none of its tools here), and the commands registry (app/commands.ts) for the keys and for what runs. Every command appears
 * in one menu at most: the menus claim in turn, and a command already claimed is left out of the next.
 *
 * Where a tab goes: View → View's groups; Design → each model-making tab (Architecture, Structure, Interior, Studio, MEP, Site…,
 * one submenu per tab, its groups as headings), except its schedules, which go to Document → Schedules; Document → Draft,
 * Annotate, Construction and Manage's files, issue and phase groups; Edit → the Modify and Group tools every tab shares, and View's
 * Select group; Options → Preferences, Interface, Shortcuts, the project's settings and standards, Manage's Settings group;
 * Window → View's Panels group, the workspaces, the layout's choices and the open views. A tab no list names (an extension's) is a
 * design tab. Pure but for the registries it reads; the component is shell/ClassicMenuBar.tsx.
 */

import type { RibbonGroupDef, RibbonTabDef, ToolDef } from '../platform/module';
import { commands, findCommandDef } from '../app/commands';
import { ribbonTabs } from '../platform/modules';
import { useSession } from '../engine/session';
import { fileActions, GUEST_SECTIONS, hostSections } from './fileActions';
import { menuGroups, type MenuItem } from './menus';
import { recentProjects, openProject, projectTitle } from '../engine/files';
import { openTab, tabKey, useUi } from '../app/store';
import { visibleTabIds, useInterface, workspaceIds, workspaceName, isBuiltinWorkspace, chooseWorkspace } from '../app/interface';
import { viewTabLabel } from './viewTabLabel';
import { setMenusInsteadOfRibbon, useClassicMenus } from '../app/classicMenus';
import { layoutPartOn, showLayoutPart, useLayoutStyle, type LayoutPartDef } from '../app/layoutStyle';

export type ClassicMenuId = 'file' | 'edit' | 'view' | 'design' | 'document' | 'options' | 'window' | 'help';

/** The menus in the bar's order. */
export const CLASSIC_MENU_IDS: readonly ClassicMenuId[] = ['file', 'edit', 'view', 'design', 'document', 'options', 'window', 'help'];
/** Their names (English; the i18n tables hold the translations). */
export const CLASSIC_MENU_LABELS: Record<ClassicMenuId, string> = { file: 'File', edit: 'Edit', view: 'View', design: 'Design', document: 'Document', options: 'Options', window: 'Window', help: 'Help' };

/** A leaf or a submenu. A leaf runs a command of the registry or a File action; a few belong to the layout itself. */
export interface ClassicItem {
  id: string;
  label: string;
  /** Where it comes from: a registry command, a File action, the layout's own choices, an open view, or a submenu's own name. */
  source: 'command' | 'file' | 'layout' | 'view' | 'sub';
  /** The command whose first binding is shown beside it. */
  keys?: string;
  run?: () => unknown;
  /** Greyed out while this is false (the command is not available now). */
  enabled?: () => boolean;
  /** A choice: ticked while this is true. */
  checked?: () => boolean;
  /** A submenu's entries, made when it is drawn when given as a function. */
  items?: ClassicEntry[] | (() => ClassicEntry[]);
  /** A name that is not to be translated (a project's). */
  raw?: boolean;
  /** The context a tab's name is translated in (Construction: the schedule, not urbanism). */
  ctx?: string;
}
export type ClassicEntry = ClassicItem | { sep: true } | { head: string };

export interface ClassicMenu { id: ClassicMenuId; label: string; entries: ClassicEntry[]; /** The Help menu is the top bar's own (shell/HelpMenu.tsx), drawn by it. */ custom?: 'help' }

export const isSep = (e: ClassicEntry): e is { sep: true } => 'sep' in e;
export const isHead = (e: ClassicEntry): e is { head: string } => 'head' in e;
export const isItem = (e: ClassicEntry): e is ClassicItem => !isSep(e) && !isHead(e);

/** The entries of a submenu, as they are now. */
export const itemsOf = (i: ClassicItem): ClassicEntry[] => (typeof i.items === 'function' ? i.items() : i.items ?? []);

/** The tabs that are not model-making: where each goes. Any other tab is a design tab. */
const VIEW_TAB = 'view';
/** The Render tab (forum topic 660, decision 5043): its shortcuts as View → Render, taken before the View tab's own groups. */
const RENDER_TAB = 'render';
const DOCUMENT_TABS = ['draft', 'annotate', 'construction'];
const MANAGE_TAB = 'manage';
/** The ribbon groups other menus take whole (by tab, then group). */
const SELECT_GROUP = 'Select', PANELS_GROUP = 'Panels', INTERFACE_GROUP = 'Interface', SETTINGS_GROUP = 'Settings';
/** A tool whose id says it is a schedule goes to Document → Schedules. */
const SCHEDULE = /schedule/i;
/** The commands the Options menu names first. */
const OPTIONS_FIRST = ['app.preferences', 'app.interface', 'app.shortcuts'];
/** Commands of the registry the View menu adds to the View tab's own groups (zoom and the display's switches), by id. */
const VIEW_ZOOM = ['app.zoomIn', 'app.zoomOut', 'app.zoomSelection', 'app.zoomFit', 'app.zoomRegion', 'app.zoomPrevious'];
const VIEW_DISPLAY = ['app.grid', 'app.thinLines', 'app.trace', 'app.traceCycle', 'app.twoPoint'];

type Who = 'host' | 'editor' | 'viewer';

interface Ctx {
  who: Who;
  claimed: Set<string>;
  /** Schedules found while a menu is made (Design's), for Document. */
  schedules: ClassicEntry[] | null;
}

/** A command as a menu item (with what the registry knows of it), or null when the edition has no such command. */
function commandItem(id: string, c: Ctx, label?: string, extra: Partial<ClassicItem> = {}): ClassicItem | null {
  if (c.claimed.has(id)) return null;
  const def = findCommandDef(id);
  if (!def) return null;
  c.claimed.add(id);
  return { id, label: label ?? def.label, source: 'command', keys: id, run: def.run, ...extra };
}

/** A ribbon tool (and, for a pulldown, its list) as a menu item; null when claimed, or when nothing of it can run. */
function toolItem(tl: ToolDef, c: Ctx): ClassicItem | null {
  if (c.claimed.has(tl.id)) return null;
  let item: ClassicItem | null;
  if (tl.items?.length) {
    const kids = tl.items.map((x) => toolItem(x, c)).filter((x): x is ClassicItem => !!x);
    c.claimed.add(tl.id);
    item = kids.length ? { id: tl.id, label: tl.label, source: 'sub', items: kids } : null;
  } else {
    const def = findCommandDef(tl.id);
    if (!def) return null;
    c.claimed.add(tl.id);
    item = { id: tl.id, label: tl.label, source: 'command', keys: tl.id, run: def.run, enabled: () => c.who !== 'viewer' && (tl.enabled ? tl.enabled() : true) };
  }
  if (item && c.schedules && SCHEDULE.test(tl.id)) { c.schedules.push(item); return null; }
  return item;
}

/** A group's tools, as menu items. */
const groupItems = (g: RibbonGroupDef, c: Ctx): ClassicItem[] =>
  (g.shown?.() ?? true) ? [...g.tools, ...(g.small ?? [])].map((t) => toolItem(t, c)).filter((x): x is ClassicItem => !!x) : [];

/** Groups with a heading each and a rule between them. */
function headed(groups: readonly RibbonGroupDef[], c: Ctx): ClassicEntry[] {
  const out: ClassicEntry[] = [];
  for (const g of groups) {
    const items = groupItems(g, c);
    if (!items.length) continue;
    if (out.length) out.push({ sep: true });
    out.push({ head: g.label }, ...items);
  }
  return out;
}

/** A tab as a submenu of its groups; null when it leaves nothing. */
function tabSub(tab: RibbonTabDef, c: Ctx, groups: readonly RibbonGroupDef[] = tab.groups): ClassicItem | null {
  const items = headed(groups, c);
  return items.length ? { id: `sub:${tab.id}`, label: tab.label, source: 'sub', items, ctx: tab.i18nCtx } : null;
}

/** MenuItems of the top bar's lists as classic entries, a rule between groups, minus what the caller leaves to a later menu. */
function listEntries(groups: MenuItem[][], c: Ctx, skip: ReadonlySet<string> = new Set()): ClassicEntry[] {
  const out: ClassicEntry[] = [];
  for (const g of groups) {
    const items: ClassicItem[] = [];
    for (const m of g) {
      if (skip.has(m.id) || c.claimed.has(m.id)) continue;
      c.claimed.add(m.id);
      const file = m.id.startsWith('file.');
      items.push({
        id: m.id, label: m.label, source: file ? 'file' : 'command', keys: m.keys ?? undefined, run: m.run,
        enabled: m.id === 'app.undo' || m.id === 'app.undoHistory' ? () => !!useSession.getState().doc?.canUndo : m.id === 'app.redo' || m.id === 'app.redoHistory' ? () => !!useSession.getState().doc?.canRedo : m.id === 'app.adjustLast' ? () => !!useSession.getState().doc?.adjust?.params.length : undefined,
      });
    }
    if (items.length) { if (out.length) out.push({ sep: true }); out.push(...items); }
  }
  return out;
}

const findGroup = (tabs: readonly RibbonTabDef[], tab: string, label: string): RibbonGroupDef | undefined => tabs.find((t) => t.id === tab)?.groups.find((g) => g.label === label);

/** The File menu: the product's sections (or a guest's), each action as the File menu lists it. */
function fileMenu(c: Ctx, guest: boolean): ClassicEntry[] {
  const actions = fileActions();
  const action = (id: string): ClassicItem | null => {
    const a = actions.get(id);
    if (!a || !(a.shown?.() ?? true) || c.claimed.has(id)) return null;
    c.claimed.add(id);
    return { id, label: a.label, source: 'file', keys: a.keys, run: a.run };
  };
  const out: ClassicEntry[] = [];
  (guest ? GUEST_SECTIONS : hostSections()).forEach((sec) => {
    const entries: ClassicEntry[] = [];
    for (const e of sec.ids) {
      if (typeof e === 'string') { const a = action(e); if (a) entries.push(a); continue; }
      if (e.recent) {
        entries.push({ id: 'sub:file.recent', label: e.sub, source: 'sub', items: () => {
          const paths = recentProjects();
          if (!paths.length) return [{ id: 'recent:none', label: 'No recent projects', source: 'file' as const, run: () => undefined, enabled: () => false }];
          return paths.map((p) => ({ id: `recent:${p}`, label: projectTitle(p), raw: true, source: 'file' as const, run: () => openProject(p) }));
        } });
        continue;
      }
      const kids = (e.ids ?? []).map(action).filter((x): x is ClassicItem => !!x);
      // A submenu with nothing shown here (Collaborate for a guest, Speckle in the browser) is left out.
      if (kids.length) entries.push({ id: `sub:file.${e.sub}`, label: e.sub, source: 'sub', items: kids });
    }
    if (!entries.length) return;
    if (out.length) out.push({ sep: true });
    if (sec.head) out.push({ head: sec.head });
    out.push(...entries);
  });
  return out;
}

/** Window → the workspaces the switcher offers, each a command of the registry. */
function workspaceItems(c: Ctx): ClassicItem[] {
  const all = ribbonTabs();
  const s = useInterface.getState();
  const items: ClassicItem[] = [];
  for (const w of workspaceIds(s)) {
    if (isBuiltinWorkspace(w) && w !== 'all' && visibleTabIds({ ...s, workspace: w }, all).length <= 1) continue;
    const it = commandItem(`app.workspace.${w}`, c, undefined, { checked: () => useInterface.getState().workspace === w, run: () => chooseWorkspace(w) });
    if (it) { it.label = it.label.replace(/^Workspace: /, ''); items.push(it); }
    else if (!isBuiltinWorkspace(w)) items.push({ id: `workspace:${w}`, label: workspaceName(s, w), source: 'view', raw: true, checked: () => useInterface.getState().workspace === w, run: () => chooseWorkspace(w) });
  }
  return items;
}

/** Window → the views open in the workspace, the one in front ticked. */
function openViews(): ClassicEntry[] {
  const s = useUi.getState();
  const nodes = useSession.getState().nodes;
  const mine = tabKey({ ...s.panes[s.pane], storeyId: s.panes[s.pane]?.view === 'plan' ? s.storeyId : null });
  return s.viewTabs.map((t) => ({
    id: `view:${tabKey(t)}`, label: viewTabLabel(t, nodes), raw: true, source: 'view' as const,
    checked: () => tabKey(t) === mine, run: () => openTab(useUi.getState().pane, t),
  }));
}

/** What the layout offers from the Window menu: the menus instead of the ribbon, and each other part shown or hidden. */
function layoutItems(parts: readonly LayoutPartDef[]): ClassicItem[] {
  const out: ClassicItem[] = [{
    id: 'layout.menusInstead', label: 'Menus instead of the ribbon', source: 'layout',
    checked: () => useClassicMenus.getState().insteadOfRibbon, run: () => setMenusInsteadOfRibbon(!useClassicMenus.getState().insteadOfRibbon),
  }];
  for (const p of parts) {
    if (p.id === 'classicMenus') continue;
    out.push({ id: `layout.part.${p.id}`, label: p.label, source: 'layout', checked: () => layoutPartOn(useLayoutStyle.getState(), p.id), run: () => showLayoutPart(p.id, !layoutPartOn(useLayoutStyle.getState(), p.id)) });
  }
  return out;
}

/**
 * The menus for this participant. `tabs` are the ribbon's (the edition's own), `parts` the layout parts built (for Window's choices).
 * A menu with nothing in it is left out (Design in an edition with no model-making module); Help is always there.
 */
export function buildClassicMenus(who: Who, tabs: readonly RibbonTabDef[] = ribbonTabs(), parts: readonly LayoutPartDef[] = []): ClassicMenu[] {
  const c: Ctx = { who, claimed: new Set(), schedules: null };
  const real = tabs.filter((t) => !t.contextual);
  const tab = (id: string) => real.find((t) => t.id === id);
  const sub = (id: string, label: string, items: ClassicEntry[]): ClassicItem[] => (items.length ? [{ id: `sub:${id}`, label, source: 'sub', items }] : []);

  const file = fileMenu(c, who !== 'host');

  // Edit: the top bar's Edit list, the shared Modify and Group tools, View's Select group.
  const editList = listEntries(menuGroups('edit', who), c, new Set(OPTIONS_FIRST));
  const shared = new Map<string, ToolDef[]>();
  for (const t of real) for (const g of t.groups) {
    const own = [...g.tools, ...(g.small ?? [])].filter((x) => x.id.startsWith('modify.'));
    if (own.length) shared.set(g.label, [...(shared.get(g.label) ?? []), ...own]);
  }
  const editSubs: ClassicEntry[] = [];
  for (const [label, tools] of shared) {
    const items = tools.map((x) => toolItem(x, c)).filter((x): x is ClassicItem => !!x);
    if (items.length) editSubs.push({ id: `sub:edit.${label}`, label, source: 'sub', items });
  }
  const select = findGroup(real, VIEW_TAB, SELECT_GROUP);
  const selectItems = select ? groupItems(select, c) : [];
  if (selectItems.length) editSubs.push({ id: 'sub:edit.select', label: select!.label, source: 'sub', items: selectItems });
  const edit: ClassicEntry[] = [...editList, ...(editList.length && editSubs.length ? [{ sep: true } as const] : []), ...editSubs];

  // Options: Preferences, Interface and Shortcuts first, then the project's settings and standards, the registry's tools lists, Manage's Settings.
  const first: ClassicItem[] = [];
  for (const id of OPTIONS_FIRST) { const it = commandItem(id, c); if (it) first.push(it); }
  const optList = listEntries([...menuGroups('project', who), ...menuGroups('tools', who)], c);
  const settings = findGroup(real, MANAGE_TAB, SETTINGS_GROUP);
  const settingsItems = settings ? groupItems(settings, c) : [];
  const interfaceGroup = findGroup(real, VIEW_TAB, INTERFACE_GROUP);
  const interfaceItems = interfaceGroup ? groupItems(interfaceGroup, c) : [];
  const options: ClassicEntry[] = [
    ...first, ...(first.length && interfaceItems.length ? interfaceItems : []),
    ...(first.length && optList.length ? [{ sep: true } as const] : []), ...optList,
    ...(settingsItems.length ? [{ sep: true } as const, { id: 'sub:options.settings', label: settings!.label, source: 'sub', items: settingsItems } as ClassicItem] : []),
  ];

  // Window: View's Panels group and the registry's panels, the workspaces, the layout's choices, the open views.
  const panelsGroup = findGroup(real, VIEW_TAB, PANELS_GROUP);
  const panels: ClassicItem[] = [
    ...(panelsGroup ? groupItems(panelsGroup, c) : []),
    ...commands().filter((d) => d.category === 'Panels').map((d) => commandItem(d.id, c)).filter((x): x is ClassicItem => !!x),
  ];
  const workspaces = workspaceItems(c);
  const tabKeys = ['app.nextTab', 'app.previousTab'].map((id) => commandItem(id, c)).filter((x): x is ClassicItem => !!x);
  const windowEntries: ClassicEntry[] = [
    ...panels,
    ...(workspaces.length ? [{ sep: true } as const, { id: 'sub:window.workspaces', label: 'Workspaces', source: 'sub', items: workspaces } as ClassicItem] : []),
    { sep: true }, { head: 'Layout' }, ...layoutItems(parts),
    { sep: true }, { id: 'sub:window.views', label: 'Open views', source: 'sub', items: openViews } as ClassicItem, ...tabKeys,
  ];

  // View: View's own groups, then the zoom and the display's switches of the registry.
  const viewTab = tab(VIEW_TAB);
  const renderTab = tab(RENDER_TAB);
  const renderSub = renderTab ? tabSub(renderTab, c) : null;
  const viewEntries: ClassicEntry[] = viewTab ? headed(viewTab.groups, c) : [];
  if (renderSub) viewEntries.push(...(viewEntries.length ? [{ sep: true } as const] : []), renderSub);
  const zoom = VIEW_ZOOM.map((id) => commandItem(id, c)).filter((x): x is ClassicItem => !!x);
  const display = VIEW_DISPLAY.map((id) => commandItem(id, c)).filter((x): x is ClassicItem => !!x);
  if (zoom.length) viewEntries.push(...(viewEntries.length ? [{ sep: true } as const] : []), { head: 'Zoom' }, ...zoom);
  if (display.length) viewEntries.push(...(viewEntries.length ? [{ sep: true } as const] : []), { head: 'Display' }, ...display);

  // Design: one submenu per model-making tab; its schedules are Document's.
  c.schedules = [];
  const design: ClassicEntry[] = [];
  for (const t of real) {
    if (t.id === VIEW_TAB || t.id === RENDER_TAB || t.id === MANAGE_TAB || DOCUMENT_TABS.includes(t.id)) continue;
    const s = tabSub(t, c);
    if (s) design.push(s);
  }
  const schedules = c.schedules;
  c.schedules = null;

  // Document: Draft, Annotate and Construction, Manage's other groups, the schedules found in Design.
  const doc: ClassicEntry[] = [];
  for (const id of DOCUMENT_TABS) { const t = tab(id); const s = t && tabSub(t, c); if (s) doc.push(s); }
  const manage = tab(MANAGE_TAB);
  const manageSub = manage ? tabSub(manage, c, manage.groups.filter((g) => g.label !== SETTINGS_GROUP)) : null;
  if (manageSub) doc.push(manageSub);
  doc.push(...sub('document.schedules', 'Schedules', schedules));

  const menus: ClassicMenu[] = [
    { id: 'file', label: CLASSIC_MENU_LABELS.file, entries: file },
    { id: 'edit', label: CLASSIC_MENU_LABELS.edit, entries: edit },
    { id: 'view', label: CLASSIC_MENU_LABELS.view, entries: viewEntries },
    { id: 'design', label: CLASSIC_MENU_LABELS.design, entries: design },
    { id: 'document', label: CLASSIC_MENU_LABELS.document, entries: doc },
    { id: 'options', label: CLASSIC_MENU_LABELS.options, entries: options },
    { id: 'window', label: CLASSIC_MENU_LABELS.window, entries: windowEntries },
    { id: 'help', label: CLASSIC_MENU_LABELS.help, entries: [], custom: 'help' },
  ];
  return menus.filter((m) => m.custom || m.entries.some(isItem));
}

/** Every leaf (not a submenu) of a menu, the submenus opened. */
export function leavesOf(entries: readonly ClassicEntry[]): ClassicItem[] {
  return entries.flatMap((e) => (!isItem(e) ? [] : e.items ? leavesOf(itemsOf(e)) : [e]));
}

/**
 * The key each menu opens on with Alt: a letter of its name (as shown, in the language), the first that no earlier menu has and
 * that `blocked` does not hold (an Alt chord a command already has). A name with no free letter has none. `at` is the letter's place in the name.
 */
export function mnemonics(names: readonly string[], blocked: (key: string) => boolean = () => false): ({ key: string; at: number } | null)[] {
  const used = new Set<string>();
  return names.map((name) => {
    const chars = [...name];
    for (let at = 0; at < chars.length; at++) {
      if (!/\p{L}/u.test(chars[at])) continue;
      const key = chars[at].toLocaleUpperCase();
      if (used.has(key) || blocked(key)) continue;
      used.add(key);
      return { key, at };
    }
    return null;
  });
}
