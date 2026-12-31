/**
 * How much interface stands around the view (View → Interface…, Ctrl+.):
 * three presets, Comfortable (the ribbon with names, a command line of its
 * own, the HUD over the view), Compact (an icon band, one status line for
 * the prompt, the command line and the HUD, the quick tools docked on the
 * view's edge) and Focus (the tabs and a command line; the ribbon drops
 * down from its tab, the panels hide), and each part chosen on its own,
 * which makes the choice Custom; and the workspace (decision 243): the ribbon
 * tabs a discipline works with, in its order (Architecture, Structure & rebar,
 * MEP, Site & site works, Drafting 2D), every tab (All), or the user's own,
 * which a tab shown, hidden or moved makes and which is kept. The project stays
 * one: a hidden tab's tools are still in Commands… and the shortcuts. Kept per
 * user in the browser's storage (the desktop app and the browser apart). The
 * web build starts in Compact on a short window, until the user chooses.
 */

import { create } from 'zustand';

export type InterfacePreset = 'comfortable' | 'compact' | 'focus' | 'flow';

export interface InterfaceParts {
  /** Large tools with their names, icons only, or a band that opens from its tab. */
  ribbon: 'large' | 'icons' | 'dropdown';
  /** The quick tools: floating at the bottom of the view (1–9), docked as a rail at the window's left edge, left of the project browser (the default since decision 358, a rail since decision 2430), or off (the number keys still work). */
  quickTools: 'floating' | 'docked' | 'off';
  /** The general tools (Move, Copy, Rotate, Array…) as a rail at the window's right edge, right of the Properties panel (decision 2430), or off. */
  rightRail: 'shown' | 'off';
  /** The command line under each 2D view, or in the status line. */
  commandLine: 'own' | 'status';
  /** The mode, level, view and snap card: over the view, in the status line, or off. */
  hud: 'over' | 'status' | 'off';
  /** The tool's prompt and its length and angle inputs: a banner over the view, or in the command line. */
  prompt: 'banner' | 'commandLine';
  /** The key plan over the view, or a button that opens it. */
  keyPlan: 'shown' | 'button';
  /** The side panels: docked, the browser folded to a rail, both folded, or both hidden. */
  panels: 'docked' | 'browserRail' | 'bothRail' | 'hidden';
  /** The properties' rows: normal, or dense (22 px). */
  rows: 'normal' | 'dense';
  /** The large tools' shortcut keys: shown while Alt is held (Office's key tips), or always. */
  keyTips: 'alt' | 'always' | 'toggle';
}

export const PRESETS: Record<InterfacePreset, InterfaceParts> = {
  comfortable: { ribbon: 'large', quickTools: 'docked', rightRail: 'shown', commandLine: 'own', hud: 'over', prompt: 'banner', keyPlan: 'shown', panels: 'docked', rows: 'normal', keyTips: 'alt' },
  compact: { ribbon: 'icons', quickTools: 'docked', rightRail: 'shown', commandLine: 'status', hud: 'status', prompt: 'commandLine', keyPlan: 'button', panels: 'browserRail', rows: 'dense', keyTips: 'alt' },
  focus: { ribbon: 'dropdown', quickTools: 'docked', rightRail: 'shown', commandLine: 'status', hud: 'status', prompt: 'commandLine', keyPlan: 'button', panels: 'hidden', rows: 'dense', keyTips: 'alt' },
  flow: { ribbon: 'dropdown', quickTools: 'docked', rightRail: 'shown', commandLine: 'status', hud: 'over', prompt: 'banner', keyPlan: 'button', panels: 'bothRail', rows: 'normal', keyTips: 'alt' },
};

/** Each part's choices, in the order the dialog shows them. */
export const CHOICES: { [K in keyof InterfaceParts]: readonly InterfaceParts[K][] } = {
  ribbon: ['large', 'icons', 'dropdown'],
  quickTools: ['floating', 'docked', 'off'],
  rightRail: ['shown', 'off'],
  commandLine: ['own', 'status'],
  hud: ['over', 'status', 'off'],
  prompt: ['banner', 'commandLine'],
  keyPlan: ['shown', 'button'],
  panels: ['docked', 'browserRail', 'bothRail', 'hidden'],
  rows: ['normal', 'dense'],
  keyTips: ['alt', 'always', 'toggle'],
};

/** A built-in workspace: the tabs of a discipline, or every tab. */
export type BuiltinWorkspaceId = 'all' | 'beginner' | 'architecture' | 'structure' | 'mep' | 'site' | 'drafting';
/** A workspace's id: a built-in one, or the user's own (`mine` for the one kept before there could be several, else `ws-…`). */
export type WorkspaceId = string;
export const WORKSPACE_IDS: readonly BuiltinWorkspaceId[] = ['all', 'beginner', 'architecture', 'structure', 'mep', 'site', 'drafting'];
export const WORKSPACE_LABELS: Record<BuiltinWorkspaceId, string> = {
  all: 'All', beginner: 'Beginner', architecture: 'Architecture', structure: 'Structure & rebar', mep: 'MEP', site: 'Site & site works', drafting: 'Drafting 2D',
};
export const isBuiltinWorkspace = (id: string): id is BuiltinWorkspaceId => (WORKSPACE_IDS as readonly string[]).includes(id);
/** The id the workspace kept before there could be several keeps (its quick tools, ribbon place and floating toolbar are filed under it). */
export const LEGACY_WORKSPACE = 'mine';
/** The most workspaces of the user's own. */
export const MAX_WORKSPACES = 24;

/** Each discipline's tabs in its order; a tab the edition lacks is left out (Wood, Steel, Urban and Rail come with their modules). */
export const WORKSPACE_TABS: Record<Exclude<BuiltinWorkspaceId, 'all'>, readonly string[]> = {
  // A first project's tabs (issue #112): walls, doors, rooms and roofs, the interior, Studio's shapes, dimensions and sheets.
  beginner: ['architecture', 'interior', 'studio', 'annotate', 'view'],
  architecture: ['draft', 'architecture', 'interior', 'studio', 'annotate', 'manage', 'construction', 'view'],
  structure: ['draft', 'structure', 'rebar', 'wood', 'steel', 'annotate', 'manage', 'construction', 'view'],
  mep: ['draft', 'mep', 'annotate', 'manage', 'construction', 'view'],
  site: ['draft', 'site', 'urban', 'rail', 'studio', 'annotate', 'manage', 'construction', 'view'],
  drafting: ['draft', 'annotate', 'manage', 'view'],
};

/** Tabs merged into others (decision 367): an old id, kept in a user's own workspace, and the tab it went into. */
export const MERGED_TABS: Record<string, string> = { finishes: 'interior', furniture: 'interior', sitework: 'site', planning: 'construction', cost: 'construction', quantities: 'construction' };
const mergedIds = (ids: string[]): string[] => ids.map((id) => MERGED_TABS[id] ?? id).filter((id, i, a) => a.indexOf(id) === i);

/** A workspace of the user's own: its tabs in order (null: every tab but the hidden ones, as kept before workspaces) and its name. */
export interface CustomWorkspace { id: string; name: string; tabs: string[] | null; hidden: string[] }

export interface InterfaceSettings {
  preset: InterfacePreset | 'custom';
  parts: InterfaceParts;
  /** The user chose (a preset or a part): no default by the window's size any more. */
  chosen: boolean;
  /** The tabs shown: a discipline's, all of them, or one of the user's own workspaces. */
  workspace: WorkspaceId;
  /** The user's own workspaces, in the order they are listed after the built-in ones. */
  workspaces: CustomWorkspace[];
}

type WorkspaceView = Pick<InterfaceSettings, 'workspace' | 'workspaces'>;

/**
 * The settings' revision: before 2 the quick tools floated by default, so a floating bar kept from then is docked once (decision 358).
 * Before 3 Focus and Flow had the right rail off; the Modify group left the ribbon tabs for it (decision 2450), so those two presets, kept
 * exactly as they were, get it on once (a rail hidden by hand in any other combination is left alone).
 * Before 4 Flow floated the quick tools and was the first start's default; now every preset docks them and the first start is Comfortable
 * (decision 2620), so Flow kept exactly as it was (the user chose it: a start nobody chose is never kept) gets the rail docked once.
 * The floating bar stays a part the user can pick; a part chosen by hand (any other combination) is left alone.
 */
export const INTERFACE_REV = 4;

/** A tab as the ribbon has it: its id and its place among the others. */
export interface TabRef { id: string; order: number }

/** Tabs that stay whatever is hidden: the Interface dialog lives in View. */
export const ALWAYS_SHOWN_TABS = ['view'];

const same = (a: InterfaceParts, b: InterfaceParts) => (Object.keys(CHOICES) as (keyof InterfaceParts)[]).every((k) => a[k] === b[k]);

/** The preset these parts are, or custom. */
export function presetOf(parts: InterfaceParts): InterfacePreset | 'custom' {
  return (Object.keys(PRESETS) as InterfacePreset[]).find((p) => same(PRESETS[p], parts)) ?? 'custom';
}

export const withPreset = (preset: InterfacePreset, from?: WorkspaceView): InterfaceSettings =>
  ({ preset, parts: { ...PRESETS[preset] }, chosen: true, workspace: from?.workspace ?? 'all', workspaces: from?.workspaces ?? [] });

export function withPart<K extends keyof InterfaceParts>(s: InterfaceSettings, key: K, value: InterfaceParts[K]): InterfaceSettings {
  const parts = { ...s.parts, [key]: value };
  return { ...s, preset: presetOf(parts), parts, chosen: true };
}

/** The user's own workspace of that id, if there is one. */
export const customWorkspace = (s: Pick<InterfaceSettings, 'workspaces'>, id: string): CustomWorkspace | undefined => s.workspaces.find((w) => w.id === id);

/** Every workspace's id: the built-in ones, then the user's own in their order. */
export const workspaceIds = (s: Pick<InterfaceSettings, 'workspaces'>): string[] => [...WORKSPACE_IDS, ...s.workspaces.map((w) => w.id)];

/** A workspace's name as listed. */
export const workspaceName = (s: Pick<InterfaceSettings, 'workspaces'>, id: string): string =>
  isBuiltinWorkspace(id) ? WORKSPACE_LABELS[id] : customWorkspace(s, id)?.name ?? id;

/** A workspace's name as the interface shows it, following a rename. */
export const useWorkspaceName = (id: string): string => useInterface((s) => workspaceName(s, id));

/** The tabs a workspace shows, in its order, among those the edition has; View always (Interface… is there). */
export function visibleTabIds(s: WorkspaceView, available: readonly TabRef[]): string[] {
  const byOrder = [...available].sort((a, b) => a.order - b.order).map((t) => t.id);
  const has = new Set(byOrder);
  const own = isBuiltinWorkspace(s.workspace) ? undefined : customWorkspace(s, s.workspace);
  const wanted = s.workspace === 'all' ? byOrder
    : own ? (own.tabs ?? byOrder.filter((id) => !own.hidden.includes(id)))
    : s.workspace in WORKSPACE_TABS ? WORKSPACE_TABS[s.workspace as keyof typeof WORKSPACE_TABS] : byOrder;
  const ids = wanted.filter((id, i) => has.has(id) && wanted.indexOf(id) === i);
  for (const id of ALWAYS_SHOWN_TABS) if (has.has(id) && !ids.includes(id)) ids.push(id);
  return ids;
}

export const withWorkspace = (s: InterfaceSettings, workspace: WorkspaceId): InterfaceSettings =>
  (isBuiltinWorkspace(workspace) || customWorkspace(s, workspace) ? { ...s, workspace } : s);

/** A name no other workspace has (compared without case): `name`, else `name 2`, `name 3`… */
export function uniqueWorkspaceName(s: Pick<InterfaceSettings, 'workspaces'>, name: string, except?: string): string {
  const base = name.trim().slice(0, 60) || 'New workspace';
  const used = new Set([...Object.values(WORKSPACE_LABELS), ...s.workspaces.filter((w) => w.id !== except).map((w) => w.name)].map((n) => n.toLowerCase()));
  if (!used.has(base.toLowerCase())) return base;
  for (let n = 2; ; n++) { const c = `${base} ${n}`; if (!used.has(c.toLowerCase())) return c; }
}

let counter = 0;
const newWorkspaceId = (s: Pick<InterfaceSettings, 'workspaces'>): string => {
  for (;;) {
    const id = `ws-${Date.now().toString(36)}${(counter++).toString(36)}${Math.random().toString(36).slice(2, 5)}`;
    if (!s.workspaces.some((w) => w.id === id)) return id;
  }
};

/** A workspace of the user's own added with these tabs (none: the shown tabs of the current workspace); no more than MAX_WORKSPACES. */
export function withNewWorkspace(s: InterfaceSettings, name: string, tabs: string[], id?: string): { s: InterfaceSettings; id: string | null } {
  if (s.workspaces.length >= MAX_WORKSPACES) return { s, id: null };
  const wid = id && !isBuiltinWorkspace(id) && !customWorkspace(s, id) ? id : newWorkspaceId(s);
  const ws: CustomWorkspace = { id: wid, name: uniqueWorkspaceName(s, name), tabs: [...tabs], hidden: [] };
  return { s: { ...s, workspaces: [...s.workspaces, ws] }, id: wid };
}

/** A workspace's name changed (an empty name leaves the old one); only the user's own can be. */
export function withWorkspaceRenamed(s: InterfaceSettings, id: string, name: string): InterfaceSettings {
  if (!customWorkspace(s, id) || !name.trim()) return s;
  return { ...s, workspaces: s.workspaces.map((w) => (w.id === id ? { ...w, name: uniqueWorkspaceName(s, name, id) } : w)) };
}

/** A copy of a workspace (a built-in one too) as one of the user's own, its tabs as they show in the edition. */
export function withWorkspaceCopied(s: InterfaceSettings, id: string, available: readonly TabRef[], name?: string): { s: InterfaceSettings; id: string | null } {
  const tabs = visibleTabIds({ workspace: id, workspaces: s.workspaces }, available);
  return withNewWorkspace(s, name ?? `${workspaceName(s, id)} copy`, tabs);
}

/** A workspace of the user's own deleted; when it was the current one, All takes its place. */
export function withWorkspaceDeleted(s: InterfaceSettings, id: string): InterfaceSettings {
  if (!customWorkspace(s, id)) return s;
  return { ...s, workspace: s.workspace === id ? 'all' : s.workspace, workspaces: s.workspaces.filter((w) => w.id !== id) };
}

/** A workspace of the user's own moved one place earlier (-1) or later (1) among them. */
export function withWorkspaceMoved(s: InterfaceSettings, id: string, by: -1 | 1): InterfaceSettings {
  const i = s.workspaces.findIndex((w) => w.id === id), j = i + by;
  if (i < 0 || j < 0 || j >= s.workspaces.length) return s;
  const workspaces = [...s.workspaces];
  [workspaces[i], workspaces[j]] = [workspaces[j], workspaces[i]];
  return { ...s, workspaces };
}

/**
 * The tabs of a workspace changed by `f` (given the tabs it shows now, in order). A workspace of the user's own is changed in place;
 * a built-in one becomes the user's own first (the one kept before there could be several, else a new one) and is chosen.
 */
function editTabs(s: InterfaceSettings, id: string, available: readonly TabRef[], f: (now: string[]) => string[]): InterfaceSettings {
  const now = visibleTabIds({ workspace: id, workspaces: s.workspaces }, available);
  const next = f(now);
  if (next === now) return s;
  if (customWorkspace(s, id)) return { ...s, workspaces: s.workspaces.map((w) => (w.id === id ? { ...w, tabs: next, hidden: [] } : w)) };
  if (!isBuiltinWorkspace(id)) return s;
  const made = withNewWorkspace(s, s.workspaces.some((w) => w.id === LEGACY_WORKSPACE) ? `${workspaceName(s, id)} (mine)` : 'My workspace', next, s.workspaces.some((w) => w.id === LEGACY_WORKSPACE) ? undefined : LEGACY_WORKSPACE);
  return made.id ? { ...made.s, workspace: s.workspace === id ? made.id : s.workspace } : s;
}

/** A tab shown or hidden in a workspace (the current one: kept for it; a built-in one becomes the user's own); a tab that always shows stays. */
export function withTab(s: InterfaceSettings, tab: string, shown: boolean, available: readonly TabRef[], id = s.workspace): InterfaceSettings {
  if (ALWAYS_SHOWN_TABS.includes(tab)) return s;
  const order = new Map(available.map((t) => [t.id, t.order]));
  return editTabs(s, id, available, (now) => {
    if (shown === now.includes(tab)) return now;
    if (!shown) return now.filter((x) => x !== tab);
    const o = order.get(tab) ?? Infinity;
    const at = now.findIndex((x) => (order.get(x) ?? Infinity) > o);
    return at < 0 ? [...now, tab] : [...now.slice(0, at), tab, ...now.slice(at)];
  });
}

/** A shown tab moved one place left (-1) or right (1) in a workspace. */
export function withTabMoved(s: InterfaceSettings, tab: string, by: -1 | 1, available: readonly TabRef[], id = s.workspace): InterfaceSettings {
  return editTabs(s, id, available, (now) => {
    const i = now.indexOf(tab), j = i + by;
    if (i < 0 || j < 0 || j >= now.length) return now;
    const next = [...now];
    [next[i], next[j]] = [next[j], next[i]];
    return next;
  });
}

// ---- a workspace as a file

export const WORKSPACE_FORMAT = 'lapin-workspace';

/** What a workspace file holds: its name and tabs, and what is kept for it by its id (the floating toolbar, the ribbon's place, the quick tools). */
export interface WorkspaceFile {
  format: typeof WORKSPACE_FORMAT; version: 1;
  name: string; tabs: string[];
  /** Custom ribbon tabs shown in it, by name (they are matched by name when the file is imported). */
  customTabs?: unknown[];
  /** The things kept per workspace, by what they are: `bar`, `place`, `railPlace`, `hotbar`. */
  kept?: Record<string, unknown>;
}

/** The text of a workspace file. */
export const workspaceFileText = (f: Omit<WorkspaceFile, 'format' | 'version'>): string => JSON.stringify({ format: WORKSPACE_FORMAT, version: 1, ...f }, null, 2);

/** A workspace file read; null when the text is not one. */
export function readWorkspaceFile(text: string): WorkspaceFile | null {
  let v: unknown;
  try { v = JSON.parse(text); } catch { return null; }
  if (!v || typeof v !== 'object') return null;
  const o = v as { format?: unknown; name?: unknown; tabs?: unknown; customTabs?: unknown; kept?: unknown };
  if (o.format !== WORKSPACE_FORMAT || typeof o.name !== 'string' || !Array.isArray(o.tabs)) return null;
  return {
    format: WORKSPACE_FORMAT, version: 1, name: o.name.trim().slice(0, 60) || 'New workspace',
    tabs: mergedIds(o.tabs.filter((t): t is string => typeof t === 'string')),
    ...(Array.isArray(o.customTabs) ? { customTabs: o.customTabs } : {}),
    ...(o.kept && typeof o.kept === 'object' ? { kept: o.kept as Record<string, unknown> } : {}),
  };
}

/** Where Lapin runs (kept for callers; since decision 881 every first start is Comfortable, whatever the window). */
export interface InterfaceEnv { web: boolean; height: number }

/** The user's own workspaces as kept, anything unreadable left out. */
function readWorkspaces(v: unknown): CustomWorkspace[] {
  if (!Array.isArray(v)) return [];
  const out: CustomWorkspace[] = [];
  for (const w of v) {
    if (!w || typeof w !== 'object') continue;
    const x = w as { id?: unknown; name?: unknown; tabs?: unknown; hidden?: unknown };
    if (typeof x.id !== 'string' || !x.id || isBuiltinWorkspace(x.id) || out.some((y) => y.id === x.id) || out.length >= MAX_WORKSPACES) continue;
    const strings = (a: unknown) => (Array.isArray(a) ? mergedIds(a.filter((t): t is string => typeof t === 'string')) : null);
    out.push({ id: x.id, name: typeof x.name === 'string' && x.name.trim() ? x.name.trim().slice(0, 60) : 'My workspace', tabs: strings(x.tabs), hidden: strings(x.hidden) ?? [] });
  }
  return out;
}

/** The settings from what was kept (anything unreadable left out), else the default for where Lapin runs. */
export function initialSettings(stored: unknown, env: InterfaceEnv): InterfaceSettings {
  const o = stored as { parts?: Record<string, unknown>; chosen?: unknown; hiddenTabs?: unknown; workspace?: unknown; workspaces?: unknown; mine?: unknown; rev?: unknown } | null;
  const hiddenTabs = o && typeof o === 'object' && Array.isArray(o.hiddenTabs) ? mergedIds(o.hiddenTabs.filter((t): t is string => typeof t === 'string' && !ALWAYS_SHOWN_TABS.includes(t))) : [];
  const mine = o && typeof o === 'object' && Array.isArray(o.mine) ? mergedIds(o.mine.filter((t): t is string => typeof t === 'string')) : null;
  const workspaces = readWorkspaces(o && typeof o === 'object' ? o.workspaces : undefined);
  // Kept before there could be several: the one workspace of the user's own (tabs hidden before workspaces were: every tab but those) is the first of them.
  if (!workspaces.some((w) => w.id === LEGACY_WORKSPACE) && (mine !== null || hiddenTabs.length > 0 || (o && typeof o === 'object' && o.workspace === LEGACY_WORKSPACE))) {
    workspaces.unshift({ id: LEGACY_WORKSPACE, name: 'My workspace', tabs: mine, hidden: hiddenTabs });
  }
  const wanted = o && typeof o === 'object' ? o.workspace : undefined;
  const workspace: WorkspaceId = typeof wanted === 'string' && (isBuiltinWorkspace(wanted) || workspaces.some((w) => w.id === wanted)) ? wanted : hiddenTabs.length > 0 ? LEGACY_WORKSPACE : 'all';
  const tabs = { workspace, workspaces };
  if (o && typeof o === 'object' && o.chosen === true && o.parts && typeof o.parts === 'object') {
    const parts = { ...PRESETS.comfortable };
    for (const k of Object.keys(CHOICES) as (keyof InterfaceParts)[]) {
      const v = o.parts[k];
      if ((CHOICES[k] as readonly unknown[]).includes(v)) (parts as Record<string, unknown>)[k] = v;
    }
    const rev = typeof o.rev === 'number' ? o.rev : 0;
    if (rev < 2 && parts.quickTools === 'floating') parts.quickTools = 'docked';
    // Kept before the right rail existed: it comes on, as every preset has it now.
    const hadRail = (CHOICES.rightRail as readonly unknown[]).includes(o.parts.rightRail);
    if (!hadRail) parts.rightRail = 'shown';
    // Kept before revision 3 as the old Focus or Flow, rail off: the preset as it is now, rail on.
    else if (rev < 3 && parts.rightRail === 'off' && (['focus', 'flow'] as const).some((p) => same({ ...PRESETS[p], rightRail: 'off' }, parts))) parts.rightRail = 'shown';
    // Kept before revision 4 as the old Flow, its quick tools floating: the preset as it is now, the rail docked (a floating bar picked by hand in a custom mix stays).
    if (rev < 4 && parts.quickTools === 'floating' && same({ ...PRESETS.flow, quickTools: 'floating' }, parts)) parts.quickTools = 'docked';
    return { preset: presetOf(parts), parts, chosen: true, ...tabs };
  }
  // Until the user chooses, Lapin starts in Comfortable (decision 2620, before it was Flow, decision 881): the full interface with both rails.
  void env;
  return { preset: 'comfortable', parts: { ...PRESETS.comfortable }, chosen: false, ...tabs };
}

const KEY = 'lapin.interface';

function readStored(): unknown {
  try { const raw = localStorage.getItem(KEY); return raw ? JSON.parse(raw) : null; } catch { return null; }
}

/** The window's height and whether this is the web build, read once at start. */
function env(): InterfaceEnv {
  // The web build runs the engine in a worker (engine/session.ts reads the same flag).
  const web = import.meta.env?.VITE_ENGINE === 'worker';
  return { web, height: typeof window !== 'undefined' ? window.innerHeight : 900 };
}

export const useInterface = create<InterfaceSettings>(() => initialSettings(readStored(), env()));

/** Settings chosen by the user: kept, and handed to whoever applies them (the panels). */
const listeners: ((s: InterfaceSettings, before: InterfaceSettings) => void)[] = [];
export const onInterfaceChange = (f: (s: InterfaceSettings, before: InterfaceSettings) => void) => { listeners.push(f); };

export function setInterface(s: InterfaceSettings): void {
  const before = useInterface.getState();
  useInterface.setState(s, true);
  try { localStorage.setItem(KEY, JSON.stringify({ ...s, rev: INTERFACE_REV })); } catch { /* kept for this session */ }
  for (const f of listeners) f(s, before);
}

export const choosePreset = (p: InterfacePreset) => setInterface(withPreset(p, useInterface.getState()));
export const chooseWorkspace = (w: WorkspaceId) => setInterface(withWorkspace(useInterface.getState(), w));
export const showTab = (tab: string, shown: boolean, available: readonly TabRef[], workspace?: string) => setInterface(withTab(useInterface.getState(), tab, shown, available, workspace));
export const moveTab = (tab: string, by: -1 | 1, available: readonly TabRef[], workspace?: string) => setInterface(withTabMoved(useInterface.getState(), tab, by, available, workspace));
export const choosePart = <K extends keyof InterfaceParts>(key: K, value: InterfaceParts[K]) => setInterface(withPart(useInterface.getState(), key, value));
