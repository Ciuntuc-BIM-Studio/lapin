/**
 * The browser's tab row fits its panel (audit P3, 02.01.2027): icon and word while they fit, icons alone (the word in the
 * tooltip) when the panel is too narrow for the words, measured from the tabs' own widths in the language shown, never from a
 * fixed width.
 */
import { useLayoutEffect, useRef, useState, type RefObject } from 'react';

/** Whether the words no longer fit: the tabs need more than the row has. */
export const tabsCompact = (need: number, avail: number): boolean => avail > 0 && need > avail + 0.5;

export function useCompactTabs(ref: RefObject<HTMLElement | null>, lang: string): boolean {
  const [compact, setCompact] = useState(false);
  const need = useRef({ lang, w: 0 });
  // A new language has other words: measured again with the words on.
  useLayoutEffect(() => { need.current = { lang, w: 0 }; setCompact(false); }, [lang]);
  useLayoutEffect(() => {
    const el = ref.current;
    if (!el) return;
    const update = () => {
      const avail = el.clientWidth;
      if (!compact) need.current.w = [...el.children].reduce((s, c) => s + (c as HTMLElement).offsetWidth, 0);
      if (need.current.w === 0) return;
      const next = tabsCompact(need.current.w, avail);
      if (next !== compact) setCompact(next);
    };
    update();
    const ro = new ResizeObserver(update);
    ro.observe(el);
    return () => ro.disconnect();
  });
  return compact;
}
