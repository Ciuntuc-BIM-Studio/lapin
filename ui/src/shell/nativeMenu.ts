/**
 * The macOS menu bar's description (forum topic 573, decision 3945), made from the same menus the in-app bar is made of
 * (shell/classicMenuModel.ts `buildClassicMenus`: File, Edit, View, Design, Document, Options, Window; and the Help menu's own
 * entries below), so there is one list of commands. Pure but for what it is given: the labels are translated by `tr`, the keys
 * come from `accelOf`, and what an item does is kept by id in `runs` (the shell sends only ids to the menu bar and gets the id of
 * the one clicked back). The Tauri side is desktop/src-tauri/src/native_menu.rs; the part that sends this and listens is
 * shell/nativeMenuSync.ts.
 *
 * Accelerators: only a chord with Cmd (Ctrl in the bindings) or a function key becomes one, and not the system's text editing
 * (Cmd+A, C, X, V, Z, Shift+Z, which a text field takes) nor the application menu's (Cmd+Q, H, M, comma); the first item
 * with a chord keeps it. A binding the menu does not take (a letter alone, an Option chord, a sequence) still works from the keyboard
 * as before: the window's own handler runs it. A heading of the in-app menus is a greyed line.
 */

import { isSequence } from '../app/shortcuts';
import { isHead, isSep, itemsOf, type ClassicEntry, type ClassicItem, type ClassicMenu } from './classicMenuModel';

export type NativeEntry =
  | { kind: 'sep' }
  | { kind: 'item'; id: string; label: string; accel?: string; enabled: boolean; checked?: boolean }
  | { kind: 'sub'; label: string; items: NativeEntry[] };

export interface NativeTopMenu { role: 'edit' | 'window' | 'help' | null; label: string; items: NativeEntry[] }

export interface NativeMenuSpec {
  appName: string;
  app: { about: string; preferences: string; preferencesAccel?: string; services: string; hide: string; hideOthers: string; showAll: string; quit: string };
  menus: NativeTopMenu[];
  minimize: string;
  zoom: string;
  cut: string;
  copy: string;
  paste: string;
}

/** What the Help menu does (shell/HelpMenu.tsx's entries); the shell supplies each. */
export interface HelpActions {
  ask: () => unknown; missions: () => unknown; guide: () => unknown; shortcuts: () => unknown; report: () => unknown;
  messages?: () => unknown; forum: () => unknown; forumTopic: () => unknown; community: () => unknown; site: () => unknown;
  agent: () => unknown; updates: () => unknown;
  languages: { id: string; name: string }[]; language: string; setLanguage: (id: string) => unknown;
  safeOn: boolean; safeToggle: () => unknown; resetPreferences: () => unknown;
}

export interface NativeDeps {
  appName: string;
  /** A phrase in the language shown (`ctx` picks a meaning). */
  tr: (text: string, ctx?: string) => string;
  /** A command's first binding as the keymap holds it ("Ctrl+Shift+Z"), or undefined. */
  bindingOf: (command: string) => string | undefined;
  help: HelpActions;
  /** The application menu's About, and Quit (the window is asked to close). */
  about: () => unknown;
  preferences: () => unknown;
  quit: () => unknown;
}

/** Chords the system's text fields (or the application menu) own: never an accelerator of an item. */
const RESERVED = new Set(['Ctrl+A', 'Ctrl+C', 'Ctrl+X', 'Ctrl+V', 'Ctrl+Z', 'Ctrl+Shift+Z', 'Ctrl+Q', 'Ctrl+H', 'Ctrl+M', 'Ctrl+,']);
const KEY = /^([A-Z0-9]|F([1-9]|1[0-2])|[,./[\]=;'`-])$/;

/** A binding ("Ctrl+Shift+Z") as the menu bar's accelerator ("CmdOrCtrl+Shift+Z"), or undefined when the menu bar should not take it. */
export function toAccelerator(binding: string | undefined): string | undefined {
  if (!binding || isSequence(binding)) return undefined;
  if (RESERVED.has(binding)) return undefined;
  const parts = binding.split('+');
  const key = parts.pop() ?? '';
  const mods = new Set(parts);
  if (!KEY.test(key)) return undefined;
  const fkey = /^F\d+$/.test(key);
  // Cmd is needed (an Option chord types characters, a bare key is typing) unless it is a function key.
  if (!mods.has('Ctrl') && !fkey) return undefined;
  if (mods.has('Alt') && !mods.has('Ctrl')) return undefined;
  if ([...mods].some((m) => !['Ctrl', 'Alt', 'Shift'].includes(m))) return undefined;
  const out = [mods.has('Ctrl') && 'CmdOrCtrl', mods.has('Alt') && 'Alt', mods.has('Shift') && 'Shift', key].filter(Boolean) as string[];
  return out.join('+');
}

/** Ids for the items, and what each one runs. */
class Registry {
  readonly runs = new Map<string, () => unknown>();
  private n = 0;
  add(run: () => unknown): string { const id = `n${this.n++}`; this.runs.set(id, run); return id; }
}

/** Separators only between entries, none first or last or twice; a submenu with nothing in it is left out. */
export function tidy(entries: NativeEntry[]): NativeEntry[] {
  const out: NativeEntry[] = [];
  for (const e of entries) {
    if (e.kind === 'sub' && e.items.length === 0) continue;
    if (e.kind === 'sep' && (out.length === 0 || out[out.length - 1].kind === 'sep')) continue;
    out.push(e);
  }
  while (out.length && out[out.length - 1].kind === 'sep') out.pop();
  return out;
}

interface Ctx { d: NativeDeps; reg: Registry; accels: Set<string> }

function accelFor(c: Ctx, command: string | undefined): string | undefined {
  const a = command ? toAccelerator(c.d.bindingOf(command)) : undefined;
  if (!a || c.accels.has(a)) return undefined;
  c.accels.add(a);
  return a;
}

function entries(list: readonly ClassicEntry[], c: Ctx, ctx?: string): NativeEntry[] {
  const out: NativeEntry[] = [];
  for (const e of list) {
    if (isSep(e)) { out.push({ kind: 'sep' }); continue; }
    if (isHead(e)) { out.push({ kind: 'item', id: c.reg.add(() => undefined), label: c.d.tr(e.head, ctx), enabled: false }); continue; }
    const item: ClassicItem = e;
    const own = item.ctx ?? ctx;
    const label = item.raw ? item.label : c.d.tr(item.label, own);
    if (item.items) { out.push({ kind: 'sub', label, items: tidy(entries(itemsOf(item), c, own)) }); continue; }
    const run = item.run;
    const checked = item.checked ? !!item.checked() : undefined;
    out.push({ kind: 'item', id: c.reg.add(() => run?.()), label, accel: accelFor(c, item.keys), enabled: !!run && (item.enabled ? !!item.enabled() : true), ...(checked === undefined ? {} : { checked }) });
  }
  return out;
}

/** The Help menu's entries, as HelpMenu.tsx lists them. */
export function helpEntries(h: HelpActions, c: Ctx): NativeEntry[] {
  const leaf = (label: string, run: () => unknown, extra: { checked?: boolean; accel?: string } = {}): NativeEntry =>
    ({ kind: 'item', id: c.reg.add(run), label: c.d.tr(label), enabled: true, ...extra });
  return tidy([
    leaf('Ask Lapin…', h.ask, { accel: accelFor(c, 'app.askLapin') }),
    leaf('Interactive missions…', h.missions),
    leaf('User guide', h.guide),
    leaf('Keyboard shortcuts…', h.shortcuts),
    leaf('Report an issue…', h.report),
    ...(h.messages ? [leaf('Messages…', h.messages)] : []),
    { kind: 'sep' },
    leaf('Forum', h.forum), leaf('Ask on the forum…', h.forumTopic), leaf('Community (Skool)', h.community), leaf('lapinbim.com', h.site),
    { kind: 'sep' },
    leaf('Connect an AI agent…', h.agent), leaf('Check for updates…', h.updates),
    { kind: 'sep' },
    { kind: 'sub', label: c.d.tr('Language'), items: h.languages.map((l) => ({ kind: 'item', id: c.reg.add(() => h.setLanguage(l.id)), label: l.name, enabled: true, checked: l.id === h.language })) },
    { kind: 'sub', label: c.d.tr('Troubleshoot'), items: [
      leaf(h.safeOn ? 'Restart normally' : 'Restart in safe mode', h.safeToggle),
      leaf('Reset preferences…', h.resetPreferences),
    ] },
  ]);
}

/** The whole description of the menu bar, and what each id runs. */
export function buildNativeMenu(menus: readonly ClassicMenu[], d: NativeDeps): { spec: NativeMenuSpec; runs: Map<string, () => unknown> } {
  const c: Ctx = { d, reg: new Registry(), accels: new Set(['CmdOrCtrl+Q', 'CmdOrCtrl+H', 'CmdOrCtrl+M', 'CmdOrCtrl+,']) };
  const prefAccel = toAccelerator(d.bindingOf('app.preferences')) ?? 'CmdOrCtrl+,';
  const tops: NativeTopMenu[] = [];
  for (const m of menus) {
    const role = m.id === 'edit' ? 'edit' : m.id === 'window' ? 'window' : m.id === 'help' ? 'help' : null;
    const items = m.custom === 'help' ? helpEntries(d.help, c) : tidy(entries(m.entries, c));
    // The Edit menu is always there: the system's Cut, Copy and Paste go in it, or a text field takes no paste.
    if (items.length === 0 && role !== 'edit') continue;
    tops.push({ role, label: d.tr(m.label, 'menu'), items });
  }
  if (!tops.some((m) => m.role === 'edit')) tops.splice(Math.min(1, tops.length), 0, { role: 'edit', label: d.tr('Edit', 'menu'), items: [] });
  // The application menu's three own items have fixed ids (native_menu.rs).
  const runs = c.reg.runs;
  runs.set('app:about', d.about);
  runs.set('app:preferences', d.preferences);
  runs.set('app:quit', d.quit);
  const spec: NativeMenuSpec = {
    appName: d.appName,
    app: { about: d.tr('About Lapin'), preferences: d.tr('Preferences…'), preferencesAccel: prefAccel, services: d.tr('Services'), hide: d.tr('Hide Lapin'), hideOthers: d.tr('Hide others'), showAll: d.tr('Show all'), quit: d.tr('Quit Lapin') },
    menus: tops,
    minimize: d.tr('Minimize'), zoom: d.tr('Zoom'),
    cut: d.tr('Cut', 'menu'), copy: d.tr('Copy', 'menu'), paste: d.tr('Paste', 'menu'),
  };
  return { spec, runs };
}

/** Whether an entry is a leaf the user can run (for the tests and for counting). */
export const isLeaf = (e: NativeEntry): e is Extract<NativeEntry, { kind: 'item' }> => e.kind === 'item';
