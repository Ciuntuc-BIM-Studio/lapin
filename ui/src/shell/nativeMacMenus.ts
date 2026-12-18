/** Optional native macOS menu for the normal ribbon. The original UI is the failure path, not a second implementation. */

import { useEffect, useLayoutEffect, useRef, useState } from 'react';
import type { Menu, MenuItemOptions, PredefinedMenuItemOptions, SubmenuOptions } from '@tauri-apps/api/menu';
import { setPrefs, usePrefs } from '../app/prefs';
import { notify, useUi } from '../app/store';
import { useSafeMode } from '../app/safeMode';
import { layoutPartOn, useLayoutPart, useLayoutStyle } from '../app/layoutStyle';
import { useSession } from '../engine/session';
import { openProject, projectTitle, recentProjects, RECENT_PROJECTS_EVENT } from '../engine/files';
import { isGuest, useShare } from '../engine/share';
import { useRibbonTick } from '../platform/ribbonTick';
import { t, useLang } from '../i18n';
import { brand } from '../platform/brand';
import { fileActions, hostSections } from './fileActions';
import { MENUS, menuGroups, type MenuId } from './menus';
import { runCommand } from '../app/commands';
import { openLink } from './support';
import {
  nativeMacAvailable, wantsNativeMenus, makeNativeMenu, nativeActions, nativeMenuController, nativeMenuSignature,
  type NativeEntry, type NativeMenu,
} from './nativeMacMenuModel';

type Item = MenuItemOptions | SubmenuOptions | PredefinedMenuItemOptions;
type Dispatch = (id: string) => void;
const reportUnavailable = (error: unknown) => {
  console.warn('Native menu unavailable; using ribbon menus:', error);
  if (usePrefs.getState().nativeMacMenus) {
    setPrefs({ nativeMacMenus: false });
    notify(t('Native menus could not be installed. The ribbon menus are still available.'));
  }
};
const system = (item: PredefinedMenuItemOptions['item']): PredefinedMenuItemOptions => ({ item });

function nativeItem(entry: NativeEntry, dispatch: Dispatch): Item {
  switch (entry.kind) {
    case 'separator': return system('Separator');
    case 'heading': return { text: entry.label, enabled: false };
    case 'submenu': return { id: 'lapin-native:' + entry.id, text: entry.label, items: entry.entries.map((e) => nativeItem(e, dispatch)) };
    case 'action': return { id: 'lapin-native:' + entry.id, text: entry.label, enabled: entry.enabled, action: () => dispatch(entry.id) };
  }
}

interface Spec { model: NativeMenu; dispatch: Dispatch }
async function createNativeMenu({ model, dispatch }: Spec): Promise<Menu> {
  const { Menu } = await import('@tauri-apps/api/menu');
  const items: Item[] = [
    // Keep the system roles of Tauri's default macOS menu. No native accelerators for Lapin commands:
    // those shortcuts (including the user's custom bindings and command sequences) belong to the existing keymap.
    { text: brand.name, items: [system({ About: null }), { text: t('Preferences…'), action: () => dispatch('file:file.preferences') },
      system('Separator'), system('Services'), system('Separator'), system('Hide'), system('HideOthers'), system('ShowAll'),
      system('Separator'), system('Quit')] },
  ];
  for (const m of model) {
    if (m.id === 'edit') {
      // Standard text-editing roles continue to work in text fields, alongside Lapin's model-edit commands.
      items.push({ text: m.label, items: [
        system('Undo'), system('Redo'), system('Separator'), system('Cut'), system('Copy'), system('Paste'),
        system('SelectAll'), system('Separator'),
        { text: t('Model'), items: m.entries.map((e) => nativeItem(e, dispatch)) },
      ] });
    } else items.push(nativeItem(m, dispatch));
    if (m.id === 'edit') items.push({ text: t('View'), items: [system('Fullscreen')] });
  }
  items.push(
    { id: 'lapin-native:window', text: t('Window'), items: [system('Minimize'), system('Maximize'), system('CloseWindow'), system('Separator'), system('BringAllToFront')] },
    { id: 'lapin-native:help', text: t('Help'), items: [
      { text: t('Ask Lapin…'), action: () => dispatch('help:ask') },
      { text: t('User guide'), action: () => dispatch('help:guide') },
      { text: t('Keyboard shortcuts…'), action: () => dispatch('help:shortcuts') },
    ] },
  );
  return Menu.new({ items });
}

const controller = nativeMenuController<Menu, Spec>({
  create: createNativeMenu,
  defaultMenu: async () => (await import('@tauri-apps/api/menu')).Menu.default(),
  swap: async (menu) => {
    const old = await menu.setAsAppMenu();
    // These optional registrations give macOS its window list and help search. The menu is already installed;
    // a failure to register a special role is not a failure to install its commands.
    try {
      const { Submenu } = await import('@tauri-apps/api/menu');
      const win = await menu.get('lapin-native:window');
      if (win instanceof Submenu) { try { await win.setAsWindowsMenuForNSApp(); } finally { await win.close(); } }
      const help = await menu.get('lapin-native:help');
      if (help instanceof Submenu) { try { await help.setAsHelpMenuForNSApp(); } finally { await help.close(); } }
    } catch (error) { console.warn('Native menu roles:', error); }
    return old;
  },
  close: (menu) => menu.close(),
});

const IDS: MenuId[] = ['edit', 'project', 'tools'];
function makeModel(): NativeMenu {
  const doc = useSession.getState().doc;
  return makeNativeMenu({
    sections: hostSections(), actions: fileActions(),
    groups: IDS.map((id) => ({
      id, label: MENUS[id].label, groups: menuGroups(id, 'host').map((group) => group.map((a) => ({
        ...a,
        enabled: (a.id === 'app.undo' || a.id === 'app.undoHistory') ? !!doc?.canUndo :
          (a.id === 'app.redo' || a.id === 'app.redoHistory') ? !!doc?.canRedo : true,
      }))),
    })),
    recent: recentProjects().map((path) => ({ path, label: projectTitle(path), run: () => openProject(path) })),
    t,
  });
}

/** A detached view is not the main window. Restore the normal app menu while it has focus, rather than run actions in the wrong view. */
function useMainFocus(enabled: boolean): boolean {
  const [focused, setFocused] = useState(false);
  useEffect(() => {
    if (!enabled) { setFocused(false); return; }
    let cancelled = false;
    let unlisten: (() => void) | undefined;
    void import('@tauri-apps/api/window').then(async ({ getCurrentWindow }) => {
      const win = getCurrentWindow();
      if (win.label !== 'main' || cancelled) return;
      unlisten = await win.onFocusChanged(({ payload }) => { if (!cancelled) setFocused(payload); });
      if (cancelled) { unlisten(); return; }
      const initial = await win.isFocused();
      if (!cancelled) setFocused(initial);
    }).catch((error) => { if (!cancelled) { setFocused(false); reportUnavailable(error); } });
    return () => { cancelled = true; unlisten?.(); };
  }, [enabled]);
  return enabled && focused;
}

/** Returns true only while a matching native menu has been successfully installed. Called in Ribbon, not in detached views. */
export function useNativeMacMenus(): boolean {
  const chosen = usePrefs((s) => s.nativeMacMenus);
  const main = useUi((s) => s.windowRole === 'main');
  const safe = useSafeMode((s) => s.on);
  const classic = useLayoutPart('classicMenus');
  const platformAndChoice = nativeMacAvailable() && chosen;
  useShare((s) => platformAndChoice ? s.welcome : null);
  const guest = isGuest();
  const eligible = platformAndChoice && main && !safe && !classic && !guest;
  useLang((s) => eligible ? s.lang : null);
  useSession((s) => eligible ? s.doc : null);
  useRibbonTick((s) => eligible ? s.tick : 0);
  const [, setRecentTick] = useState(0);
  const focused = useMainFocus(eligible);
  const wanted = wantsNativeMenus({ macDesktop: nativeMacAvailable(), chosen, main, safe, classic, guest, focused });
  useEffect(() => {
    if (!eligible) return;
    const refresh = () => setRecentTick((n) => n + 1);
    window.addEventListener(RECENT_PROJECTS_EVENT, refresh);
    return () => window.removeEventListener(RECENT_PROJECTS_EVENT, refresh);
  }, [eligible]);

  const model = wanted ? makeModel() : null;
  const key = model ? nativeMenuSignature(model) : null;
  const latest = useRef<{ key: string | null; model: NativeMenu | null }>({ key: null, model: null });
  useLayoutEffect(() => {
    latest.current = { key, model };
  });
  const [installed, setInstalled] = useState<string | null>(null);
  useEffect(() => {
    let cancelled = false;
    const dispatch: Dispatch = (id) => {
      // The macOS menu is application-wide. Check again at click time: a stale menu must not mutate the wrong project,
      // call a now-hidden command, or start a command over a Lapin modal.
      void import('@tauri-apps/api/window').then(async ({ getCurrentWindow }) => {
        const win = getCurrentWindow();
        if (win.label !== 'main' || !await win.isFocused() || latest.current.key !== key ||
          !usePrefs.getState().nativeMacMenus || isGuest() || useSafeMode.getState().on || layoutPartOn(useLayoutStyle.getState(), 'classicMenus') ||
          useUi.getState().screen !== 'workspace' || useUi.getState().dialog ||
          document.querySelector('.dialog-backdrop, [role="dialog"][aria-modal="true"]')) return;
        if (id === 'help:ask') runCommand('app.askLapin');
        else if (id === 'help:guide') openLink('guide');
        else if (id === 'help:shortcuts') runCommand('app.shortcuts');
        else {
          const action = nativeActions(makeModel()).get(id);
          if (action?.enabled) await action.run();
        }
      }).catch((error) => console.warn('Native menu action:', error));
    };
    const spec = latest.current.model ? { model: latest.current.model, dispatch } : null;
    void controller.request(spec).then((ok) => { if (!cancelled) setInstalled(ok ? key : null); })
      .catch((error) => { if (!cancelled) { setInstalled(null); if (key !== null) reportUnavailable(error); else console.warn('Native menu restore:', error); } });
    return () => { cancelled = true; };
  }, [key]);
  useEffect(() => () => { void controller.request(null).catch((error) => console.warn('Native menu restore:', error)); }, []);
  return key !== null && installed === key;
}
