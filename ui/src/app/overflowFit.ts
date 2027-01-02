/**
 * Which items of a bar do not fit (audit P5, 02.01.2027): the bar keeps the items that are used most and puts the rest in a
 * "More" menu when the space runs out. Decided from the measured widths, never from a fixed width.
 *
 * `widths` are the items' own widths, `ranks` how much each is worth keeping (the lowest goes first; the later one among equals),
 * `avail` the room the row has, `gap` the space between items, `moreW` the "More" button's width (counted once anything goes).
 * Returns the indices that go into the menu, in bar order.
 */
export function fitItems(widths: readonly number[], ranks: readonly number[], avail: number, gap: number, moreW: number): number[] {
  const shown = widths.map((_, i) => i);
  const total = (ids: number[], more: boolean) => ids.reduce((s, i) => s + widths[i], 0) + gap * Math.max(0, ids.length - 1 + (more ? 1 : 0)) + (more ? moreW : 0);
  if (total(shown, false) <= avail) return [];
  const hidden: number[] = [];
  while (shown.length > 0 && total(shown, true) > avail) {
    // The lowest rank goes; among equals the later one (the bar's right end is the plan's corner, what is nearest the drawing stays last).
    let drop = 0;
    for (let k = 1; k < shown.length; k++) if (ranks[shown[k]] <= ranks[shown[drop]]) drop = k;
    hidden.push(shown[drop]);
    shown.splice(drop, 1);
  }
  return hidden.sort((a, b) => a - b);
}
