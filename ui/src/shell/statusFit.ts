/**
 * The status bar never cuts a chip in the middle of a word (audit P29): when the chips do not fit the width, the ones last in
 * the bar (the least important: the project, then the units and the counts) are left out whole, until the rest fits. The
 * order of the bar is the priority: mode, prompt, switches, level and view, then the project.
 */

/** Which chips to hide, by index: from the end, those not `keep`, until the rest fits `available` (gaps between the shown ones). */
export function chipsToHide(widths: readonly number[], gap: number, available: number, keep: readonly boolean[]): boolean[] {
  const hide = widths.map(() => false);
  const total = () => {
    const shown = widths.filter((_, i) => !hide[i]);
    return shown.reduce((a, b) => a + b, 0) + Math.max(0, shown.length - 1) * gap;
  };
  for (let i = widths.length - 1; i >= 0 && total() > available; i--) if (!keep[i] && widths[i] > 0) hide[i] = true;
  return hide;
}

/** Applies it to a bar's children: measures them whole, hides what does not fit (`data-fit="off"`), keeps `[data-keep]`, `.grow` and `.status-file`. */
export function fitChips(bar: HTMLElement): void {
  const kids = [...bar.children] as HTMLElement[];
  for (const k of kids) k.removeAttribute('data-fit');
  const cs = getComputedStyle(bar);
  const gap = parseFloat(cs.columnGap) || 0;
  const available = bar.clientWidth - parseFloat(cs.paddingLeft) - parseFloat(cs.paddingRight);
  const grow = (k: HTMLElement) => k.classList.contains('grow');
  const widths = kids.map((k) => (grow(k) ? 0 : k.classList.contains('status-file') ? Math.min(k.scrollWidth, 6 * 8) : k.offsetWidth));
  const keep = kids.map((k, i) => i === 0 || k.hasAttribute('data-keep') || grow(k) || k.classList.contains('status-file'));
  chipsToHide(widths, gap, available, keep).forEach((h, i) => { if (h) kids[i].setAttribute('data-fit', 'off'); });
}
