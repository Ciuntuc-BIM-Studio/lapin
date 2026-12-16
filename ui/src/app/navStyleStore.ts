/** The navigation style in force (app/navStyle.ts), from the user's preferences: read now, or followed by a component. */

import { dragMovesFirst, navStyleOf, type Mods, type NavStyle, type NavStyleId } from './navStyle';
import { setPrefs, usePrefs } from './prefs';

/** The preference "Click adds to the selection": read now, or followed by a component (it counts in the AutoCAD-like style only). */
export const clickAddsNow = (): boolean => usePrefs.getState().clickAdds;
/** The preference "Drag moves an element without selecting it first" (reports #275 and #313), with the style's own convention: read now. */
export const dragMovesNow = (mods: Mods): boolean => dragMovesFirst(currentNavStyle(), usePrefs.getState().dragMoves, mods);
export const useClickAdds = (): boolean => usePrefs((s) => s.clickAdds);
export const currentNavStyle = (): NavStyle => navStyleOf(usePrefs.getState().navStyle);
export const useNavStyle = (): NavStyle => navStyleOf(usePrefs((s) => s.navStyle));
export const setNavStyle = (id: NavStyleId): void => setPrefs({ navStyle: id });
