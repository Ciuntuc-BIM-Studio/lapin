/**
 * Keeps the macOS menu bar as the interface's menus are now (forum topic 573, decision 3945): made again, a moment after the
 * state it reads changes (the document, the views, the layout, the keys, the language, the preferences), and sent to the shell
 * (`set_native_menu`, desktop/src-tauri/src/native_menu.rs) only when it differs from what the shell has. A click comes back as
 * the event `native-menu` with an id, which runs what the last description made of that id. Nothing here runs outside the macOS
 * desktop app, and with the preference off the shell's default menu is put back and the in-app menus show again.
 */

import { current, runCommand } from '../app/commands';
import { useInterface } from '../app/interface';
import { useLayoutStyle } from '../app/layoutStyle';
import { useClassicMenus } from '../app/classicMenus';
import { setPrefs, usePrefs } from '../app/prefs';
import { resetPreferences, restartInSafeMode, restartNormally, useSafeMode } from '../app/safeMode';
import { checkForUpdates } from '../app/updates';
import { openOnboarding } from '../app/onboarding';
import { notify, useUi } from '../app/store';
import { useKeymap } from '../app/shortcuts';
import { useSession } from '../engine/session';
import { isGuest, useShare } from '../engine/share';
import { LANGUAGES, setLang, t, useLang } from '../i18n';
import { ribbonTabs } from '../platform/modules';
import { useExtraTools } from '../platform/extraTools';
import { buildClassicMenus } from './classicMenuModel';
import { builtLayoutParts } from './layoutBuilt';
import { openForumTopic, openLink } from './support';
import { useReplies } from './replies';
import { confirmAction } from './prompts';
import { RESET_QUESTION } from './SafeModeBand';
import { askHelp, macDesktop, useNativeMenu } from './nativeMenuState';
import { buildNativeMenu, type NativeDeps } from './nativeMenu';
import { brand } from '../platform/brand';

type Invoke = (cmd: string, args?: Record<string, unknown>) => Promise<unknown>;

/** The shell's side, as the menu bar is made from the interface's state now. */
export function currentNativeMenu() {
  const role = useShare.getState().welcome?.role;
  const who = isGuest() ? (role === 'editor' ? 'editor' : 'viewer') : 'host';
  const menus = buildClassicMenus(who, ribbonTabs(), builtLayoutParts());
  const hasKey = useReplies.getState().settings !== null && !isGuest();
  const deps: NativeDeps = {
    appName: brand.name,
    tr: t,
    bindingOf: (id) => current().bindings[id]?.[0],
    about: () => askHelp('about'),
    preferences: () => runCommand('app.preferences'),
    quit: () => { void import('@tauri-apps/api/window').then((m) => m.getCurrentWindow().close()); },
    help: {
      ask: () => askHelp('ask'), missions: () => openOnboarding('role'), guide: () => openLink('guide'), shortcuts: () => runCommand('app.shortcuts'),
      report: () => askHelp('report'), messages: hasKey ? () => askHelp('messages') : undefined,
      forum: () => openLink('forum'), forumTopic: () => openForumTopic(), community: () => openLink('community'), site: () => openLink('site'),
      agent: () => askHelp('agent'), updates: () => { void checkForUpdates(true); },
      languages: LANGUAGES, language: useLang.getState().lang, setLanguage: (id) => { void setLang(id as never); },
      safeOn: useSafeMode.getState().on,
      safeToggle: () => { void (useSafeMode.getState().on ? restartNormally() : restartInSafeMode()); },
      resetPreferences: async () => { if (await confirmAction(RESET_QUESTION)) void resetPreferences(); },
    },
  };
  return buildNativeMenu(menus, deps);
}

/** What the user is told when the shell could not make the menu bar (translated by the notice's display). */
export const NATIVE_MENU_FAILED = "The macOS menu bar could not be set up; Lapin's menus stay in the window. You can try again in Preferences.";

/**
 * The shell could not make the menu bar: the in-app menus stay, the preference is turned off so the next start does not try again,
 * and the user is told once (the preference was on, so a second failure after it is off says nothing).
 */
export function nativeMenuFailed(e: unknown): void {
  console.warn('Native menu:', e);
  useNativeMenu.setState({ active: false });
  if (!usePrefs.getState().nativeMenu) return;
  setPrefs({ nativeMenu: false });
  notify(NATIVE_MENU_FAILED);
}

let started = false;

/** Starts keeping the menu bar (the project's window and the Parts editor windows of the macOS desktop app). */
export function startNativeMenu(): void {
  if (started || !macDesktop()) return;
  started = true;
  let runs = new Map<string, () => unknown>();
  let sent: string | null = null; // the description the shell has ('' = none, its default menu)
  let timer: ReturnType<typeof setTimeout> | null = null;
  let invoke: Invoke | null = null;

  const apply = async () => {
    timer = null;
    // The menu bar is the window in front's (the project's, or a Parts editor window: its clicks go to the window that made it
    // last, desktop/src-tauri/src/native_menu.rs): a window behind never makes it, and makes it again when it comes forward.
    if (!document.hasFocus()) return;
    invoke ??= (await import('@tauri-apps/api/core')).invoke as Invoke;
    try {
      if (!usePrefs.getState().nativeMenu) {
        if (sent !== null && sent !== '') await invoke('set_native_menu', { spec: null });
        sent = '';
        useNativeMenu.setState({ active: false });
        return;
      }
      const built = currentNativeMenu();
      const text = JSON.stringify(built.spec);
      runs = built.runs;
      if (text !== sent) { await invoke('set_native_menu', { spec: built.spec }); sent = text; }
      useNativeMenu.setState({ active: true });
    } catch (e) {
      nativeMenuFailed(e);
    }
  };
  const later = () => { if (!timer) timer = setTimeout(() => void apply(), 150); };

  window.addEventListener('focus', () => { sent = null; later(); });
  for (const store of [useSession, useUi, usePrefs, useInterface, useLayoutStyle, useClassicMenus, useKeymap, useLang, useExtraTools, useReplies, useSafeMode, useShare]) {
    (store as unknown as { subscribe: (f: () => void) => unknown }).subscribe(later);
  }
  void (async () => {
    const { listen } = await import('@tauri-apps/api/event');
    await listen<string>('native-menu', (e) => {
      const run = runs.get(e.payload);
      if (run) Promise.resolve().then(run).catch((err) => console.warn('Native menu item:', err));
    });
  })();
  later();
}
