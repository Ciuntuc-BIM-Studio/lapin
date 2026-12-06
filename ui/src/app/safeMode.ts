/**
 * "Break the glass" (report 172, decision 1273), as Archicad's and Revit's: when the app misbehaves after a setting or an
 * extension, a way back that needs nothing of the broken part.
 *
 * - Safe mode, for one run: no extensions (their interface plug-ins here; on the desktop the engine loads no extension
 *   modules either, `--safe`) and Lapin's default workspace and preferences. The user's own settings are not touched: the
 *   keys of the workspace and the preferences read as absent and what is changed goes into memory only, so the next normal
 *   start finds them as they were. A band says so, with Restart normally and Reset preferences.
 * - It comes on by `?safe=1` in the web address, by Help → Restart in safe mode (`lapin.safeNext`, read once), on the desktop
 *   by `--safe` or LAPIN_SAFE=1, and by itself after two starts in a row that did not finish (`lapin.starting`, cleared once a
 *   start has shown the app for a while).
 * - Reset preferences (Help, or the band): the workspace and the preferences back to Lapin's defaults, then a new start. The
 *   user's libraries (title blocks, symbols, patterns, documents, price lists, My tools), the recent projects, the language,
 *   the installed extensions and the accounts are kept.
 *
 * The desktop shell reads the same two keys from the settings file (app/userSettings.ts) before it starts the engine.
 */

import { create } from 'zustand';

/** What Reset preferences takes back to the defaults, and what safe mode reads as absent: the workspace and the preferences. */
export const RESET_KEYS: readonly string[] = [
  'lapin.prefs', 'lapin.panels', 'lapin.interface', 'lapin.bars', 'lapin.hotbar', 'lapin.shortcuts', 'lapin.display', 'lapin.highlight',
  'lapin.diagram', 'lapin.elevationReadout', 'lapin.lod3d', 'lapin.dynRes', 'lapin.merge3d', 'lapin.merge3dTransparent', 'lapin.merge3dWorker',
  'lapin.render3d', 'lapin.render3d.dynRes', 'lapin.render3d.live', 'lapin.render3d.look', 'lapin.browser.collapsed', 'lapin.browser.tab',
  'lapin.props.closed', 'lapin.sketch.hidden', 'lapin.ifcTree.open', 'lapin.catalog.kind', 'lapin.catalog.mode', 'lapin.palette.recent',
  'lapin.placeOnSheet.open', 'lapin.underlay', 'lapin.graphPalette', 'lapin.scriptPalette', 'lapin.scriptPanel.terminalHeight',
  // The tools' remembered options.
  'lapin.wallLine', 'lapin.wallLineLayer', 'lapin.wallLineOffset', 'lapin.wallRememberLine', 'lapin.wallJoinStyle', 'lapin.strip.wall',
  'lapin.curtainLine', 'lapin.curtainLineOffset', 'lapin.column.baseOffset', 'lapin.beam.topOffset', 'lapin.piles', 'lapin.rebar.partition',
  'lapin.dimension.baseline', 'lapin.dimension.continuous', 'lapin.matchProperties', 'lapin.architecture.add_wall', 'lapin.structure.add_column',
];

/** Prefixed keys of the same kind (a palette's place per graph or script). */
const RESET_PREFIXES = ['lapin.graphPalette.', 'lapin.scriptPalette.'];

export const isResetKey = (k: string): boolean => RESET_KEYS.includes(k) || RESET_PREFIXES.some((p) => k.startsWith(p));

/** Help → Restart in safe mode: read once, at the next start. */
export const SAFE_NEXT_KEY = 'lapin.safeNext';
/** How many starts in a row have not finished. */
export const STARTING_KEY = 'lapin.starting';
/** After how many unfinished starts in a row safe mode comes by itself. */
export const FAILED_STARTS = 2;

export type SafeWhy = 'address' | 'asked' | 'desktop' | 'failedStarts';
export const useSafeMode = create<{ on: boolean; why: SafeWhy | null }>(() => ({ on: false, why: null }));

/** Why this start is in safe mode, or null: the address, the user's ask, the desktop's flag, or starts that did not finish. */
export function safeReason(o: { search: string; safeNext: string | null; starting: string | null; desktopFlag?: boolean }): SafeWhy | null {
  if (/[?&]safe=(1|true|yes)\b/i.test(o.search)) return 'address';
  if (o.safeNext === '1') return 'asked';
  if (o.desktopFlag) return 'desktop';
  const n = Number(o.starting);
  if (Number.isFinite(n) && n >= FAILED_STARTS) return 'failedStarts';
  return null;
}

/** The page's storage seen through safe mode: the workspace's keys absent, their changes kept in memory only. */
export function shieldStorage(storage: Storage = localStorage): void {
  const proto = Object.getPrototypeOf(storage) as Storage;
  const get = proto.getItem, set = proto.setItem, remove = proto.removeItem;
  const memory = new Map<string, string>();
  proto.getItem = function (this: Storage, key: string) {
    if (this === storage && isResetKey(key)) return memory.get(key) ?? null;
    return get.call(this, key);
  };
  proto.setItem = function (this: Storage, key: string, value: string) {
    if (this === storage && isResetKey(key)) { memory.set(key, String(value)); return; }
    set.call(this, key, value);
  };
  proto.removeItem = function (this: Storage, key: string) {
    if (this === storage && isResetKey(key)) { memory.delete(key); return; }
    remove.call(this, key);
  };
}

const isDesktop = () => Boolean((window as unknown as { __TAURI_INTERNALS__?: unknown }).__TAURI_INTERNALS__);

/**
 * At the start, before the modules load (main.tsx, after the desktop's settings are back in the page): whether this run is in
 * safe mode, the one-time ask taken off, and this start counted as not finished until `startFinished`.
 */
export async function decideSafeMode(count = true): Promise<boolean> {
  let desktopFlag = false;
  if (isDesktop()) {
    try { const { invoke } = await import('@tauri-apps/api/core'); desktopFlag = (await invoke<boolean>('safe_mode')) === true; } catch { /* an older shell */ }
  }
  let why: SafeWhy | null = null;
  try {
    why = safeReason({ search: location.search, safeNext: localStorage.getItem(SAFE_NEXT_KEY), starting: count ? localStorage.getItem(STARTING_KEY) : null, desktopFlag });
    // A view window of the main one (desktop) follows it: it neither takes the ask nor counts as a start.
    if (!count) { if (why) { shieldStorage(); useSafeMode.setState({ on: true, why }); } return !!why; }
    localStorage.removeItem(SAFE_NEXT_KEY);
    // Counted again from nothing in safe mode, so a safe start that finishes leaves the next one normal.
    const before = why ? 0 : Number(localStorage.getItem(STARTING_KEY)) || 0;
    localStorage.setItem(STARTING_KEY, String(before + 1));
  } catch { /* no storage: a normal start */ }
  if (why) { shieldStorage(); useSafeMode.setState({ on: true, why }); }
  return !!why;
}

/** The start went through (the app shown for a while): the next start is a normal one. */
export function startFinished(): void {
  try { localStorage.removeItem(STARTING_KEY); } catch { /* nothing kept */ }
}

/** A new start of the app: the desktop's process again, or the page loaded again (with or without `?safe=1`). */
async function restart(safe: boolean): Promise<void> {
  if (isDesktop()) {
    try { if (safe) localStorage.setItem(SAFE_NEXT_KEY, '1'); else localStorage.removeItem(SAFE_NEXT_KEY); } catch { /* nothing kept */ }
    // The settings file written before the process goes (the shell reads it before it starts the engine).
    try { const { flushUserSettings } = await import('./userSettings'); await flushUserSettings(); } catch { /* the page's copy */ }
    try { const { relaunch } = await import('@tauri-apps/plugin-process'); await relaunch(); return; } catch { /* fall back to the page */ }
  }
  const url = new URL(location.href);
  if (safe) url.searchParams.set('safe', '1'); else url.searchParams.delete('safe');
  location.replace(url.toString());
}

export const restartInSafeMode = (): Promise<void> => restart(true);
export const restartNormally = (): Promise<void> => restart(false);

/** The workspace and the preferences back to Lapin's defaults (the user's libraries kept); how many settings were taken. */
export function clearPreferences(storage: Storage = localStorage): number {
  const keys: string[] = [];
  for (let i = 0; i < storage.length; i++) { const k = storage.key(i); if (k && isResetKey(k)) keys.push(k); }
  // Never called in safe mode (the shield would only forget its memory): resetPreferences waits for the normal start.
  for (const k of keys) storage.removeItem(k);
  return keys.length;
}

/** Reset preferences, then a new start (normal): what was taken shows at once. */
export async function resetPreferences(): Promise<void> {
  // Safe mode shields the keys: the real ones are gone only with the shield off, so a normal start clears them (SAFE: next).
  if (useSafeMode.getState().on) {
    try { localStorage.setItem('lapin.resetNext', '1'); } catch { /* nothing kept */ }
  } else clearPreferences();
  await restartNormally();
}

/** A reset asked for in safe mode, done at the next (normal) start before anything reads the storage. */
export function resetIfAsked(): void {
  try {
    if (localStorage.getItem('lapin.resetNext') !== '1') return;
    localStorage.removeItem('lapin.resetNext');
    clearPreferences();
  } catch { /* nothing kept */ }
}
