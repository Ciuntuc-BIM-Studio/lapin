/**
 * The frame's floating picker (T2 of docs/plan-ui-consolidation.md): a search box over a list of what can be picked and, at the
 * bottom, "New…" for what does not exist yet. One shape for every Pick button of a row; the caller says what the items are and
 * what picking and making do. Opens under its button, closes with Escape or a click outside, and is moved with the arrow keys.
 */

import { useEffect, useLayoutEffect, useRef, useState, type ReactNode } from 'react';
import { createPortal } from 'react-dom';
import { Plus, Search } from 'lucide-react';
import { filterPickItems, moveActive, placePopover, type PickItem } from './framePickerState';

export function FramePicker({ anchor, items, current, label, newLabel, onPick, onNew, onClose }: {
  anchor: HTMLElement | null; items: readonly PickItem[]; current?: string | null; label: string;
  /** The words of the bottom entry; with `onNew` it is shown. */
  newLabel?: string; onPick: (id: string) => void; onNew?: () => void; onClose: () => void;
}) {
  const [query, setQuery] = useState('');
  const [active, setActive] = useState(0);
  const box = useRef<HTMLDivElement>(null);
  const [at, setAt] = useState<{ left: number; top: number }>({ left: -9999, top: 0 });
  const shown = filterPickItems(items, query);
  useLayoutEffect(() => {
    const r = anchor?.getBoundingClientRect();
    const size = box.current ? { w: box.current.offsetWidth, h: box.current.offsetHeight } : { w: 260, h: 300 };
    if (r) setAt(placePopover(r, size, { w: window.innerWidth, h: window.innerHeight }));
  }, [anchor, shown.length]);
  useEffect(() => {
    const down = (e: MouseEvent) => { if (!box.current?.contains(e.target as Node) && !anchor?.contains(e.target as Node)) onClose(); };
    document.addEventListener('mousedown', down);
    return () => document.removeEventListener('mousedown', down);
  }, [anchor, onClose]);
  useEffect(() => { box.current?.querySelector('input')?.focus(); }, []);
  useEffect(() => { box.current?.querySelector(`[data-index="${active}"]`)?.scrollIntoView?.({ block: 'nearest' }); }, [active]);
  const onKey = (e: React.KeyboardEvent) => {
    if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); onClose(); return; }
    if (e.key === 'Enter') { const it = shown[active]; if (it) { e.preventDefault(); onPick(it.id); onClose(); } return; }
    const next = moveActive(shown.length, active, e.key);
    if (next !== active && ['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(e.key)) { e.preventDefault(); setActive(next); }
  };
  return createPortal(
    <div ref={box} className="dframe-picker" role="dialog" aria-label={label} style={{ left: at.left, top: at.top }} onKeyDown={onKey} data-testid="frame-picker">
      <label className="dframe-picker-search"><Search size={12} aria-hidden /><input type="search" value={query} placeholder="Search…" aria-label="Search" onChange={(e) => { setQuery(e.target.value); setActive(0); }} /></label>
      <ul className="dframe-picker-list" role="listbox" aria-label={label}>
        {shown.map((it, i) => (
          <li key={it.id} role="option" aria-selected={it.id === current} data-index={i} className={`dframe-picker-item${i === active ? ' active' : ''}${it.id === current ? ' current' : ''}`}
            onMouseEnter={() => setActive(i)} onClick={() => { onPick(it.id); onClose(); }}>
            <span data-no-i18n>{it.label}</span>{it.hint && <span className="muted small"> · {it.hint}</span>}
          </li>
        ))}
        {shown.length === 0 && <li className="muted small dframe-picker-empty">Nothing matches</li>}
      </ul>
      {onNew && <button type="button" className="dframe-picker-new" data-action="picker-new" onClick={() => { onClose(); onNew(); }}><Plus size={12} />{newLabel ?? 'New…'}</button>}
    </div>,
    document.body,
  );
}

/** A Pick button and its picker: the button of a row's fixed column, the popover opened by it. */
export function PickButton({ items, current, label, newLabel, onPick, onNew, title }: {
  items: readonly PickItem[]; current?: string | null; label: string; newLabel?: string; onPick: (id: string) => void; onNew?: () => void; title?: string;
}): ReactNode {
  const [open, setOpen] = useState(false);
  const [button, setButton] = useState<HTMLButtonElement | null>(null);
  return (
    <>
      <button type="button" ref={setButton} className={`icon mini${open ? ' on' : ''}`} data-action="pick" title={title ?? 'Pick…'} aria-label={title ?? 'Pick…'} aria-haspopup="dialog" aria-expanded={open} onClick={() => setOpen(!open)}><Search size={11} /></button>
      {open && <FramePicker anchor={button} items={items} current={current} label={label} newLabel={newLabel} onPick={onPick} onNew={onNew} onClose={() => setOpen(false)} />}
    </>
  );
}
