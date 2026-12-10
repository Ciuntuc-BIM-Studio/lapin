import { useLayoutEffect, type RefObject } from 'react';

/**
 * Keeps an element a view lays over its top (the key plan, its button, the tool's banner) just under the view's toolbar, whatever the
 * toolbar's height: in a narrow pane the toolbar wraps onto a second row, and these used to cover its zoom, refresh and DXF buttons.
 * Never higher than the place the stylesheet gives the element; without a toolbar it is left to CSS.
 */
export function useBelowToolbar(ref: RefObject<HTMLElement | null>, active = true): void {
  useLayoutEffect(() => {
    const el = ref.current;
    const area = el?.closest('.view-area');
    const bar = area?.querySelector<HTMLElement>('.view-toolbar');
    if (!el || !area || !bar || !active || typeof ResizeObserver === 'undefined') return;
    const apply = () => {
      el.style.top = '';
      const base = parseFloat(getComputedStyle(el).top) || 0;
      const a = area.getBoundingClientRect(), b = bar.getBoundingClientRect();
      if (b.height > 0) el.style.top = `${Math.max(base, Math.round(b.bottom - a.top + 6))}px`;
    };
    apply();
    const ro = new ResizeObserver(apply);
    ro.observe(bar); ro.observe(area);
    return () => { ro.disconnect(); el.style.top = ''; };
  });
}
