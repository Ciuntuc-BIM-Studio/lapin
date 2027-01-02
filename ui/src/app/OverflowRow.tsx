/**
 * A bar that fits its row (audit P5, decision 5286's canvas-free rule): what does not fit goes into a "More" menu, the least used
 * first, decided from the items' measured widths. Each child must render one element (or nothing); wrap a child in `<Rank n={…}>`
 * to say how much it is worth keeping (default 5; the lowest goes into the menu first). When a child renders several
 * elements the bar shows everything, wrapping as it did before.
 */
import { Children, type HTMLAttributes, Fragment, isValidElement, useLayoutEffect, useRef, useState, type ReactElement, type ReactNode } from 'react';
import { MoreHorizontal } from 'lucide-react';
import { fitItems } from './overflowFit';

/** A marker: how much its children are worth keeping on the bar. It renders them as they are. */
export function Rank({ n, children }: { n: number; children?: ReactNode }) { void n; return <>{children}</>; }

interface Item { key: string; rank: number; node: ReactNode }

function flatten(children: ReactNode, rank = 5, out: Item[] = [], path = ''): Item[] {
  Children.forEach(children, (c, i) => {
    if (c == null || typeof c === 'boolean') return;
    const key = `${path}${isValidElement(c) && c.key != null ? String(c.key) : i}`;
    if (isValidElement(c) && c.type === Rank) flatten((c as ReactElement<{ n: number; children?: ReactNode }>).props.children, (c as ReactElement<{ n: number }>).props.n, out, `${key}/`);
    else if (isValidElement(c) && c.type === Fragment) flatten((c as ReactElement<{ children?: ReactNode }>).props.children, rank, out, `${key}/`);
    else out.push({ key, rank, node: c });
  });
  return out;
}

type RowProps = Omit<HTMLAttributes<HTMLDivElement>, 'children'> & { inset?: number; children: ReactNode };

/** `inset`: the room the row leaves free beside it in its room (px, default 0). The room is the dock's own width when the row stands in the top
 * bar's cell (a stable grid cell), else the view's overlay area: never the row's own parent, whose width follows the row's. */
export function OverflowRow({ className = '', inset = 0, children, ...rest }: RowProps) {
  const rowRef = useRef<HTMLDivElement>(null);
  const widths = useRef(new Map<string, number>());
  const [gone, setGone] = useState<string[]>([]);
  const [room, setRoom] = useState(0);
  const [open, setOpen] = useState(false);
  // The row's real box when its content is wider than it: the room the layout gave it, whatever the estimate from the dock said.
  const [cap, setCap] = useState<number | null>(null);
  const items = flatten(children);
  const goneNow = gone.filter((k) => items.some((it) => it.key === k));
  const inRow = items.filter((it) => !goneNow.includes(it.key));
  const inMenu = items.filter((it) => goneNow.includes(it.key));

  // The room: watched, so a resized window or a panel drag is followed. In the top bar's cell it is what the other things standing
  // there (the zoom buttons) leave; elsewhere the view's overlay area.
  useLayoutEffect(() => {
    const row = rowRef.current;
    if (!row) return;
    const dock = row.closest<HTMLElement>('.odock');
    const inBar = !!dock && dock.dataset.dock === 'tb';
    const box = (inBar ? dock : row.closest<HTMLElement>('.odocks')) ?? row.parentElement;
    if (!box) return;
    const read = () => setRoom((r) => {
      const cs = getComputedStyle(box);
      let w = box.clientWidth - parseFloat(cs.paddingLeft) - parseFloat(cs.paddingRight);
      if (inBar) {
        const gap = parseFloat(cs.columnGap) || 0;
        for (const c of box.children) if (!c.contains(row)) w -= (c as HTMLElement).getBoundingClientRect().width + gap;
      }
      w = Math.floor(w);
      return w === r ? r : w;
    });
    setCap(null); setGone([]);
    read();
    const ro = new ResizeObserver(read);
    ro.observe(box);
    const watch = () => { ro.disconnect(); ro.observe(box); if (inBar) for (const c of box.children) if (!c.contains(row)) ro.observe(c); read(); };
    watch();
    const mo = inBar ? new MutationObserver(watch) : null;
    mo?.observe(box, { childList: true });
    return () => { ro.disconnect(); mo?.disconnect(); };
  }, []);

  // After every draw: the widths of what shows are kept, then the split is decided again from all the widths known.
  useLayoutEffect(() => {
    const row = rowRef.current;
    if (!row || room <= 0) return;
    const shownEls = [...row.children].filter((e) => !(e as HTMLElement).dataset.overflowMenu);
    if (shownEls.length !== inRow.length) { if (goneNow.length) setGone([]); return; } // a child that is not one element: no menu
    shownEls.forEach((e, i) => widths.current.set(inRow[i].key, (e as HTMLElement).getBoundingClientRect().width));
    // Whether the layout gave the row less room than the estimate: its content is wider than its box, and that box is the room then (kept
    // until the room changes; 3 px of tolerance for the rounding of a row that just fits).
    let limit = cap;
    {
      const cs0 = getComputedStyle(row);
      const box = Math.floor(row.clientWidth - parseFloat(cs0.paddingLeft) - parseFloat(cs0.paddingRight));
      if (box > 120 && row.scrollWidth > row.clientWidth + 3 && (cap == null || box < cap - 3)) { limit = box; setCap(box); }
    }
    const known = items.filter((it) => widths.current.has(it.key));
    if (known.length !== items.length) return;
    const gap = parseFloat(getComputedStyle(row).columnGap) || 8;
    const cs = getComputedStyle(row);
    // The room less what the bar leaves free beside it, and its own padding and border.
    const avail = Math.min(limit ?? Infinity, room - inset - (parseFloat(cs.paddingLeft) + parseFloat(cs.paddingRight) + parseFloat(cs.borderLeftWidth) + parseFloat(cs.borderRightWidth)));
    const moreW = 32;
    const hide = fitItems(items.map((it) => widths.current.get(it.key)!), items.map((it) => it.rank), avail, gap, moreW).map((i) => items[i].key);
    if (hide.length !== goneNow.length || hide.some((k, i) => k !== goneNow[i])) setGone(hide);
  });

  useLayoutEffect(() => { if (!goneNow.length) setOpen(false); }, [goneNow.length]);
  useLayoutEffect(() => {
    if (!open) return;
    const down = (e: PointerEvent) => { if (!rowRef.current?.contains(e.target as Node)) setOpen(false); };
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape') setOpen(false); };
    document.addEventListener('pointerdown', down, true);
    document.addEventListener('keydown', key, true);
    return () => { document.removeEventListener('pointerdown', down, true); document.removeEventListener('keydown', key, true); };
  }, [open]);

  const multi = className.includes('view-toolbar');
  return (
    <div ref={rowRef} {...rest} className={`${className} overflow-row`}>
      {inRow.map((it) => <Fragment key={it.key}>{it.node}</Fragment>)}
      {goneNow.length > 0 && (
        <span className="overflow-more" data-overflow-menu="1" data-testid="overflow-more">
          <button type="button" className={`icon${open ? ' on' : ''}`} aria-haspopup="true" aria-expanded={open} title="More" aria-label="More" onClick={() => setOpen(!open)}><MoreHorizontal size={14} /></button>
          {open && <div className={`overflow-panel ${multi ? 'view-toolbar-more' : ''}`} data-testid="overflow-panel">{inMenu.map((it) => <Fragment key={it.key}>{it.node}</Fragment>)}</div>}
        </span>
      )}
    </div>
  );
}
