/**
 * Whether the menus are in the macOS menu bar (forum topic 573, decision 3945). Only the macOS desktop app can have them there;
 * `active` is set by shell/nativeMenuSync.ts once the shell has made the menu bar, and the in-app menu strips (File, Edit,
 * Project and Tools, the Classic menus) are not drawn while it is true. Anywhere else (Windows, Linux, the browser, a window
 * of detached views) it stays false and nothing changes.
 */

import { create } from 'zustand';

/** A Mac running the desktop app (the Tauri shell), not the browser. */
export function macDesktop(nav: { platform?: string } | undefined = typeof navigator !== 'undefined' ? navigator : undefined, win: object | undefined = typeof window !== 'undefined' ? window : undefined): boolean {
  return !!win && '__TAURI_INTERNALS__' in win && /Mac/.test(nav?.platform ?? '');
}

export const useNativeMenu = create<{ active: boolean }>(() => ({ active: false }));

/** Whether the native menu bar stands in for the in-app menus now, as a React hook. */
export const useNativeMenuActive = (): boolean => useNativeMenu((s) => s.active);

/** A window event the Help menu's dialogs (Ask Lapin, report an issue, messages, AI agent, About) are opened by from the menu bar. */
export const NATIVE_HELP_EVENT = 'lapin-native-help';
export type NativeHelpAction = 'ask' | 'report' | 'messages' | 'agent' | 'about';
export const askHelp = (action: NativeHelpAction): void => { window.dispatchEvent(new CustomEvent(NATIVE_HELP_EVENT, { detail: action })); };
