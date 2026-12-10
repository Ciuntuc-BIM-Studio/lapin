/**
 * The command line's suggestions, a list above the line (docs/plan-ui-consolidation.md, T6): what the typed word may be, with
 * its description, its alias or keys and the tab it comes from; on an empty line (when it has all the typing) the commands run
 * before and what the selection offers. The arrows, Tab and Enter act through app/keys.ts; a click on a row runs it.
 */

import { useLayoutEffect, useRef, useState, type RefObject } from 'react';
import { createPortal } from 'react-dom';
import { useCad } from './session';
import { runSuggestion } from './suggestSources';
import { useSuggest } from './cmdline';
import { t } from '../../i18n';

export function CommandSuggest({ anchor }: { anchor: RefObject<HTMLElement | null> }) {
  const list = useSuggest((s) => s.list);
  const chosen = useSuggest((s) => s.chosen);
  const typed = useCad((s) => s.buffer);
  const [at, setAt] = useState<{ left: number; bottom: number; width: number } | null>(null);
  const box = useRef<HTMLUListElement>(null);
  // Standing on the line's top edge, as wide as the line (at most 560 px), whichever way the line is laid out.
  useLayoutEffect(() => {
    const r = anchor.current?.getBoundingClientRect();
    if (r && list.length) setAt({ left: r.left, bottom: window.innerHeight - r.top + 4, width: Math.min(560, Math.max(320, r.width)) });
  }, [anchor, list, typed]);
  useLayoutEffect(() => { box.current?.querySelector('[aria-selected="true"]')?.scrollIntoView({ block: 'nearest' }); }, [chosen]);
  // Only one line shows it: the one its anchor is in (a line that is not on the screen has no size).
  if (!list.length || !at || !anchor.current || anchor.current.getClientRects().length === 0) return null;
  return createPortal(
    <ul ref={box} className="cmd-suggest" role="listbox" aria-label={t('Command suggestions')} data-testid="command-suggest" style={{ left: at.left, bottom: at.bottom, width: at.width }}>
      {typed === '' && <li className="cmd-suggest-head" role="presentation">{t('Recent and suggested')}</li>}
      {list.map((c, i) => (
        <li key={c.key} role="option" aria-selected={i === chosen} className={i === chosen ? 'on' : undefined} onMouseDown={(e) => { e.preventDefault(); runSuggestion(c); }}>
          <span className="cmd-name">{c.label}</span>
          {c.description && <span className="cmd-desc">{c.description}</span>}
          <span className="grow" />
          {(c.aliases[0] || c.shortcut) && <kbd data-no-i18n>{[c.aliases[0], c.shortcut && c.shortcut !== c.aliases[0] ? c.shortcut : ''].filter(Boolean).join(' · ')}</kbd>}
          <span className="cmd-source">{c.source}</span>
        </li>
      ))}
      <li className="cmd-suggest-foot" role="presentation">{t('↑↓ choose · Tab type it · Enter run · Esc leave')}</li>
    </ul>,
    document.body,
  );
}
