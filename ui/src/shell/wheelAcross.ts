/**
 * A band wider than the window scrolls across with the mouse wheel too, not only by its scrollbar (a tester's wish, #89): the
 * wheel's turn (vertical) moves it sideways while it has somewhere to go; a trackpad's sideways swipe works as it did.
 * Every band does it, the My tools tabs' too (forum topic 478: the wheel did nothing there).
 */

/** How far a wheel turn moves a band sideways: its vertical delta, or 0 when the band fits or the turn is mostly sideways. */
export function wheelAcrossBy(scrollWidth: number, clientWidth: number, deltaX: number, deltaY: number): number {
  if (scrollWidth <= clientWidth + 1 || Math.abs(deltaY) <= Math.abs(deltaX)) return 0;
  return deltaY;
}

export function wheelAcross(e: React.WheelEvent<HTMLElement>): void {
  const el = e.currentTarget;
  // The band does not scroll up and down, so nothing else takes the wheel (React's wheel listener is passive: no preventDefault).
  el.scrollLeft += wheelAcrossBy(el.scrollWidth, el.clientWidth, e.deltaX, e.deltaY);
}
