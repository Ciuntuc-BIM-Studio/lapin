/**
 * The rail's browser of the dialog frame (T2 of docs/plan-ui-consolidation.md): a search, an optional filter row, the items
 * (grouped, each with a swatch, a note and an optional tick), a footer for what makes or imports one, and a live preview of the
 * item under the pointer or the focus, else the chosen one. The preview is the caller's (a material's sphere, a profile's
 * outline: whatever the app already draws for it); the browser only says which item it is for.
 */

import { useState, type KeyboardEvent, type ReactNode } from 'react';
import { Search } from 'lucide-react';
import { filterItems, groupItems, stepItem, type BrowserItem } from './frameBrowserState';

export function FrameBrowser({ id, label, items, selected, onSelect, search, onSearch, searchLabel, filters, footer, preview, ticked, onTick, tickLabel, tickTestId, empty, itemTestId, itemData, itemIdData, onActivate }: {
  id: string; label: string; items: readonly BrowserItem[]; selected: string | null; onSelect: (id: string, e?: { additive: boolean }) => void;
  search: string; onSearch: (q: string) => void; searchLabel: string;
  /** Controls under the search (a category filter). */ filters?: ReactNode;
  /** What the list ends with (new, import). */ footer?: ReactNode;
  /** The live preview of the item, drawn under the list. */ preview?: (itemId: string) => ReactNode;
  /** The ids ticked for a change to several at once, and what a tick says. */ ticked?: readonly string[]; onTick?: (id: string) => void; tickLabel?: string; /** The `data-testid` of each tick, as the old list's checkboxes had (`material-pick`). */ tickTestId?: string;
  empty: string;
  /** Double-click (or Enter on the item) opens it: what the dialog does with the item by default. */ onActivate?: (id: string) => void;
  /** The `data-testid` each item's button carries when the old list had one (scenes and tests count the items by it). */ itemTestId?: string;
  /** A data attribute (its name after `data-`) holding each item's id, as the old list's buttons had (`style`). */ itemIdData?: string;
  /** A data attribute (its name after `data-`) holding each item's label, as the old list's buttons had (`material`, `pattern`). */ itemData?: string;
}) {
  const [hover, setHover] = useState<string | null>(null);
  const shown = filterItems(items, search);
  const ids = shown.map((i) => i.id);
  const focus = hover && ids.includes(hover) ? hover : selected && ids.includes(selected) ? selected : null;
  const tabStop = selected && ids.includes(selected) ? selected : ids[0];
  const onKey = (e: KeyboardEvent<HTMLUListElement>) => {
    const next = stepItem(ids, selected, e.key);
    if (!next) return;
    e.preventDefault();
    onSelect(next);
    const list = e.currentTarget;
    requestAnimationFrame(() => list.querySelector<HTMLElement>(`[data-item="${CSS.escape(next)}"]`)?.focus());
  };
  return (
    <div className="dframe-fb" data-testid={`fb-${id}`} onPointerLeave={() => setHover(null)}>
      <label className="row dframe-fb-search"><Search size={13} aria-hidden /><input type="search" data-field={`fb-${id}-search`} value={search} placeholder={searchLabel} aria-label={searchLabel} onChange={(e) => onSearch(e.target.value)} /></label>
      {filters}
      <ul className="type-list dframe-fb-list" role="listbox" aria-label={label} onKeyDown={onKey}>
        {groupItems(shown).map(({ group, items: part }) => (
          <li key={group ?? ''} role="presentation" className="dframe-fb-group">
            {group && <span className="eyebrow" role="presentation">{group}</span>}
            <ul role="presentation" className="plain">
              {part.map((i) => (
                <li key={i.id} role="presentation" className="dframe-fb-item" onPointerEnter={() => setHover(i.id)}>
                  {onTick && <input type="checkbox" className="dframe-fb-tick" data-testid={tickTestId} aria-label={tickLabel} title={tickLabel} checked={ticked?.includes(i.id) ?? false} onChange={() => onTick(i.id)} />}
                  <button type="button" role="option" aria-selected={i.id === selected} data-item={i.id} data-testid={itemTestId} {...(itemData ? { [`data-${itemData}`]: i.label } : {})} {...(itemIdData ? { [`data-${itemIdData}`]: i.id } : {})} data-label={i.label} tabIndex={i.id === tabStop ? 0 : -1}
                    className={`tree-item dframe-fb-btn${i.id === selected || ticked?.includes(i.id) ? ' on' : ''}`} onFocus={() => setHover(i.id)} onBlur={() => setHover(null)}
                    onClick={(e) => onSelect(i.id, { additive: e.metaKey || e.ctrlKey || e.shiftKey })} onDoubleClick={onActivate ? () => onActivate(i.id) : undefined}>
                    {i.swatch && <span className="swatch" style={{ background: i.swatch }} aria-hidden />}
                    <span data-no-i18n>{i.label}</span>{i.note && <span className="muted small"> · {i.note}</span>}
                  </button>
                </li>
              ))}
            </ul>
          </li>
        ))}
        {shown.length === 0 && <li className="muted small" role="presentation">{empty}</li>}
      </ul>
      {footer}
      {preview && focus && <div className="dframe-fb-preview" data-testid={`fb-${id}-preview`}>{preview(focus)}</div>}
    </div>
  );
}
