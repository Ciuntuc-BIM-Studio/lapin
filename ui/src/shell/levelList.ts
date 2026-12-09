/**
 * The project browser's Levels section (forum topic 391, decision 2274): folded like the browser's other sections (kept with
 * them, `lapin.browser.collapsed`, under the key `levels`), and, unfolded with many levels, a list of its own that scrolls so
 * the views, sheets and schedules below stay in reach. The rail's Levels button (the browser opened on its levels alone)
 * always shows them all.
 */

/** The key of the Levels section in the browser's folded sections. */
export const LEVELS_FOLD = 'levels';

/** From this many levels the unfolded list scrolls within about this many rows. */
export const LEVELS_SCROLL_FROM = 13;

/** How the Levels section shows: its rows or not, and whether they scroll in a list of their own. */
export function levelsShown(count: number, folded: boolean, levelsOnly: boolean): { rows: boolean; scroll: boolean } {
  if (levelsOnly) return { rows: true, scroll: false };
  if (folded) return { rows: false, scroll: false };
  return { rows: true, scroll: count >= LEVELS_SCROLL_FROM };
}
