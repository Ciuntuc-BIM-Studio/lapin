/**
 * The Properties panel's two columns (forum topic 661 item 1.1, topic 571; decision 5180): names at the left, values at the right,
 * one divider for the whole panel, dragged and remembered on this computer. Under a least width the two stack (the name above its
 * value). Pure: the numbers and the keys; the panel draws them (props/ColumnsBar.tsx).
 */

/** The names' share of a row, in percent: the least and the most the divider goes to. */
export const NAME_WIDTH_MIN = 25;
export const NAME_WIDTH_MAX = 65;
/** What a row had before the divider could be moved. */
export const NAME_WIDTH_DEFAULT = 40;
/** Under this panel width (px) a name goes above its value. */
export const STACK_BELOW = 260;

/** The divider's place after a drag of `dx` pixels over a panel `width` pixels wide, from `start` percent. */
export function dragNameWidth(start: number, dx: number, width: number): number {
  if (!(width > 0)) return start;
  return Math.min(NAME_WIDTH_MAX, Math.max(NAME_WIDTH_MIN, Math.round(start + (dx / width) * 100)));
}

/** The divider moved by a key: arrows by 2 points (10 with Shift), Home the default; null for any other key. */
export function nameWidthByKey(current: number, key: string, shift: boolean): number | null {
  const step = shift ? 10 : 2;
  const clamp = (n: number) => Math.min(NAME_WIDTH_MAX, Math.max(NAME_WIDTH_MIN, n));
  if (key === 'ArrowLeft') return clamp(current - step);
  if (key === 'ArrowRight') return clamp(current + step);
  if (key === 'Home') return NAME_WIDTH_DEFAULT;
  return null;
}

/** Whether a panel this wide stacks names over values. */
export const stacked = (width: number): boolean => width > 0 && width < STACK_BELOW;
