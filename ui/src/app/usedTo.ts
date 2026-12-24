/**
 * "Used to…" (audit P37): on the start screen, under the role cards, one choice of the program a user comes from. It sets
 * three pieces Lapin already has, each still changeable on its own afterwards: the mouse navigation style, the shortcut
 * preset (the key sets of app/shortcuts.ts) and whether typed letters start a tool, and it names the program whose words
 * (app/commandAliases.ts) the command palette ranks first. The layout (Comfortable) and the workspace stay as they are:
 * the interface styles of app/interfaceStyle.ts are the choice that moves those. Vectorworks has no mouse style of its own
 * here: its press-and-drag moves (`dragMoves`) is what its users asked for (reports #275 and #313) on Lapin's mouse.
 */

import { setKeymap, useKeymap, DEFAULT_PRESET, type PresetId } from './shortcuts';
import { setPrefs, type UsedToId } from './prefs';
import type { NavStyleId } from './navStyle';

export interface UsedTo {
  id: UsedToId | 'none';
  /** The chip's name: the program's own, a plain label (no mark). */
  label: string;
  nav: NavStyleId;
  keys: PresetId;
  /** Typed letters start a tool (WA, L); false: they go to the command line, run with Enter, as AutoCAD's. */
  letters: boolean;
  dragMoves: boolean;
}

export const USED_TO: readonly UsedTo[] = [
  { id: 'revit', label: 'Revit', nav: 'revit', keys: 'revit', letters: true, dragMoves: false },
  { id: 'archicad', label: 'Archicad', nav: 'archicad', keys: 'archicad', letters: true, dragMoves: false },
  { id: 'autocad', label: 'AutoCAD', nav: 'autocad', keys: 'classic', letters: false, dragMoves: false },
  { id: 'sketchup', label: 'SketchUp', nav: 'sketchup', keys: 'sketchup', letters: true, dragMoves: false },
  { id: 'vectorworks', label: 'Vectorworks', nav: 'lapin', keys: 'classic', letters: true, dragMoves: true },
  { id: 'none', label: 'none', nav: 'lapin', keys: DEFAULT_PRESET, letters: true, dragMoves: false },
];

export const usedToOf = (id: UsedToId | 'none' | null): UsedTo => USED_TO.find((u) => u.id === (id ?? 'none')) ?? USED_TO[USED_TO.length - 1];

/** One choice: the mouse, the keys and the palette's words as that program has them; "none" puts Lapin's own back. The user's own key changes and aliases stay. */
export function applyUsedTo(id: UsedToId | 'none'): void {
  const u = usedToOf(id);
  setKeymap({ ...useKeymap.getState(), preset: u.keys, letters: u.letters });
  setPrefs({ usedTo: u.id === 'none' ? null : u.id, navStyle: u.nav, dragMoves: u.dragMoves });
}
