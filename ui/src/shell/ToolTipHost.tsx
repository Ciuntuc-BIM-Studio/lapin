/**
 * The one tooltip of the tool buttons (forum topic 478): after a pause on a button that carries `data-tip-tool` (the ribbon's,
 * My tools', the ribbon rail's, both tool rails'), a small card with the tool's name and keys and a line saying what it is for.
 * It listens to the pointer entering a button, once, and works nothing out while the pointer rests: no cost per frame. The
 * button's native title is taken off while the card can show (and put back when the pointer leaves), so two tooltips never
 * stand together; a button the card has nothing for keeps its title. With Rich tooltips on (Preferences) the animated card
 * of the large buttons is the one shown.
 */

import { useEffect, useLayoutEffect, useRef, useState } from 'react';
import { bindingText } from '../app/commands';
import { usePrefs } from '../app/prefs';
import { findTool } from '../platform/modules';
import { TIP_DELAY_MS, tipContent, tipPosition, type TipContent } from './toolTip';

interface Shown { content: TipContent; rect: DOMRect }

export function ToolTipHost() {
  const [shown, setShown] = useState<Shown | null>(null);
  const card = useRef<HTMLDivElement>(null);
  const [at, setAt] = useState<{ left: number; top: number } | null>(null);

  useEffect(() => {
    let timer = 0;
    let current: HTMLElement | null = null;
    const saved = new WeakMap<HTMLElement, string>();
    const restore = () => {
      if (!current) return;
      const t = saved.get(current);
      if (t != null && !current.hasAttribute('title')) current.setAttribute('title', t);
      saved.delete(current);
      current = null;
    };
    const stop = () => { window.clearTimeout(timer); setShown(null); setAt(null); };
    const over = (e: MouseEvent) => {
      const el = (e.target as Element | null)?.closest?.<HTMLElement>('[data-tip-tool]') ?? null;
      if (el === current) return;
      restore();
      stop();
      if (!el || usePrefs.getState().precisionTools) return;
      current = el;
      // The native title would show beside the card: it waits, off, until the pointer leaves.
      const title = el.getAttribute('title');
      if (title != null) { saved.set(el, title); el.removeAttribute('title'); }
      timer = window.setTimeout(() => {
        const tool = findTool(el.dataset.tipTool ?? null);
        if (!tool || !el.isConnected) return;
        setShown({ content: tipContent(tool, bindingText(tool.id), el.dataset.tipExtra), rect: el.getBoundingClientRect() });
      }, TIP_DELAY_MS);
    };
    const hide = () => { restore(); stop(); };
    document.addEventListener('mouseover', over);
    document.addEventListener('mousedown', hide, true);
    document.addEventListener('keydown', hide, true);
    document.addEventListener('wheel', hide, { passive: true, capture: true });
    document.addEventListener('dragstart', hide, true);
    window.addEventListener('blur', hide);
    return () => {
      window.clearTimeout(timer);
      restore();
      document.removeEventListener('mouseover', over);
      document.removeEventListener('mousedown', hide, true);
      document.removeEventListener('keydown', hide, true);
      document.removeEventListener('wheel', hide, true);
      document.removeEventListener('dragstart', hide, true);
      window.removeEventListener('blur', hide);
    };
  }, []);

  useLayoutEffect(() => {
    if (!shown || !card.current) return;
    const b = card.current.getBoundingClientRect();
    setAt(tipPosition(shown.rect, { w: b.width, h: b.height }, { w: window.innerWidth, h: window.innerHeight }));
  }, [shown]);

  if (!shown) return null;
  const { name, keys, description, extra } = shown.content;
  return (
    <div className="tool-tip" role="tooltip" ref={card} data-testid="tool-tip" style={{ left: at?.left ?? shown.rect.left, top: at?.top ?? shown.rect.bottom + 6, visibility: at ? 'visible' : 'hidden' }}>
      <div className="tool-tip-head"><b>{name}</b>{keys && <kbd data-no-i18n>{keys}</kbd>}</div>
      {description && <p className="tool-tip-text">{description}</p>}
      {extra && <p className="tool-tip-text muted" data-no-i18n>{extra}</p>}
    </div>
  );
}
