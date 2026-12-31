/**
 * Interface styles (issue #112): one choice, offered once at the first start and again from File → Preferences →
 * Interface style…, that sets the pieces Lapin already has to the way of working of the program a user comes from:
 * the interface preset (Flow, Comfortable…), the workspace (the ribbon tabs), the shortcut preset and whether typed
 * letters start a tool or go to the command line, the mouse navigation style and the Flow extras. Each piece stays
 * changeable on its own afterwards; the style is only where they start. Beginner is the first choice offered: few tabs
 * (the Beginner workspace), the view first, the tips on. Skipping keeps everything as it is.
 */

import { withPreset, setInterface, useInterface, type InterfacePreset, type WorkspaceId } from './interface';
import { setKeymap, useKeymap, type PresetId } from './shortcuts';
import { setPrefs, turnOffFlowExtras, turnOnFlowExtras, usePrefs, type InterfaceStyleId } from './prefs';
import type { NavStyleId } from './navStyle';
import { useSafeMode } from './safeMode';

export interface InterfaceStyle {
  id: InterfaceStyleId;
  /** The card's name and one line of what it sets (English; the i18n tables hold the translations). */
  title: string;
  note: string;
  preset: InterfacePreset;
  workspace: WorkspaceId;
  keys: PresetId;
  /** Typed letters start a tool (WA, L); false: they go to the command line, run with Enter, as AutoCAD's. */
  letters: boolean;
  nav: NavStyleId;
  /** The Flow extras (the ViewCube, tips, the selection toolbar…) on or off. */
  flowExtras: boolean;
}

export const INTERFACE_STYLES: readonly InterfaceStyle[] = [
  { id: 'beginner', title: 'Beginner', note: 'Few tabs, the view first and tips along the way: the simplest start.',
    preset: 'flow', workspace: 'beginner', keys: 'revit', letters: true, nav: 'lapin', flowExtras: true },
  { id: 'revit', title: 'Revit-like', note: 'The Architecture tabs, two-letter shortcuts (WA, DR, WN) and Revit\'s mouse.',
    preset: 'comfortable', workspace: 'architecture', keys: 'revit', letters: true, nav: 'revit', flowExtras: false },
  { id: 'autocad', title: 'AutoCAD-like', note: 'Every tab, commands typed into the command line (L, C, TR and Enter) and AutoCAD\'s mouse.',
    preset: 'comfortable', workspace: 'all', keys: 'classic', letters: false, nav: 'autocad', flowExtras: false },
  { id: 'sketchup', title: 'SketchUp-like', note: 'Few tabs, the view first, one-letter tools (L, R, P, M, Q) and SketchUp\'s mouse.',
    preset: 'flow', workspace: 'beginner', keys: 'sketchup', letters: true, nav: 'sketchup', flowExtras: true },
];

export const styleOf = (id: InterfaceStyleId): InterfaceStyle => INTERFACE_STYLES.find((s) => s.id === id) ?? INTERFACE_STYLES[0];

/**
 * Whether the window is too small for the Comfortable layout (audit P28: the reports come from 1302×710 and 1526×782
 * screens): under 820 px of height or 1400 px of width, after the page's own scaling.
 */
export function smallWindow(w: number, h: number): boolean { return h < 820 || w < 1400; }

/**
 * Sets every piece to the style's, keeping the user's own tab set, shortcut changes and aliases; one choice, kept.
 * `compact` takes the Compact layout where the style would use Comfortable (the Flow styles are sparse already).
 */
export function applyInterfaceStyle(id: InterfaceStyleId, opts: { compact?: boolean } = {}): void {
  const style = styleOf(id);
  const ui = useInterface.getState();
  const preset: InterfacePreset = opts.compact && style.preset === 'comfortable' ? 'compact' : style.preset;
  setInterface({ ...withPreset(preset, ui), workspace: style.workspace });
  setKeymap({ ...useKeymap.getState(), preset: style.keys, letters: style.letters });
  if (style.flowExtras) turnOnFlowExtras(); else turnOffFlowExtras();
  setPrefs({ navStyle: style.nav, interfaceStyle: id, styleAsked: true });
}

/** The first-start choice put away without a style: everything stays as it is, and it is not offered again at start. */
export const skipInterfaceStyle = (): void => setPrefs({ styleAsked: true });

/**
 * Whether the start screen offers the choice now: once, on a profile that has not seen it, never in safe mode (its
 * preferences are the defaults for one run) nor in a browser driven by automation (the guide's scenes, the films and
 * the performance scripts start from a fresh profile; navigator.webdriver is how such a browser says so).
 */
export function shouldAskInterfaceStyle(env: { webdriver?: boolean } = typeof navigator !== 'undefined' ? navigator : {}): boolean {
  return !usePrefs.getState().styleAsked && !useSafeMode.getState().on && env.webdriver !== true;
}
