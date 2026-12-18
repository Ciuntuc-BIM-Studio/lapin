/**
 * A group of Properties that folds and remembers it (in this browser): a section, or a main category and a sub-category of a
 * panel built from descriptor files (forum topic 571). Compact (decision 2660), the dialog frame's group with a one-line summary.
 */

import { useState, type ReactNode } from 'react';
import { ChevronRight } from 'lucide-react';
import { usePrefs } from '../app/prefs';

export const CLOSED_KEY = 'lapin.props.closed';
const readClosed = (): Set<string> => { try { return new Set(JSON.parse(localStorage.getItem(CLOSED_KEY) ?? '[]') as string[]); } catch { return new Set(); } };
export function Group({ id, label, badge, summary, defaultClosed, extra, children }: { id: string; label: string; badge?: string; /** The compact panel's one line when the group is folded. */ summary?: readonly string[]; defaultClosed?: boolean; /** Buttons at the end of its header (a sub-category's picture). */ extra?: ReactNode; children: ReactNode }) {
  const compact = usePrefs((p) => p.compactProps);
  const [open, setOpen] = useState(() => {
    const closed = readClosed();
    return defaultClosed ? closed.has(`!${id}`) : !closed.has(id);
  });
  const toggle = () => {
    const closed = readClosed();
    if (defaultClosed) {
      if (open) closed.delete(`!${id}`); else closed.add(`!${id}`);
    } else {
      if (open) closed.add(id); else closed.delete(id);
    }
    try { localStorage.setItem(CLOSED_KEY, JSON.stringify([...closed])); } catch { /* remembered for this session only */ }
    setOpen(!open);
  };
  if (compact) {
    const line = summary && summary.length > 0 ? summary : badge ? [badge] : [];
    return (
      <section className="sect group-sect props-compact-group dframe-group" data-group={id} data-collapsed={open ? 'false' : 'true'}>
        {withExtra(<button type="button" className="dframe-group-toggle" onClick={toggle} aria-expanded={open}>
          <ChevronRight size={12} className="chev" />
          <span className="dframe-group-title eyebrow">{label}</span>
          {!open && line.length > 0 && <span className="dframe-summary" data-testid={`summary-${id}`}>{line.map((part, i) => <span key={i}>{i > 0 && ' · '}{part}</span>)}</span>}
        </button>, extra)}
        {open && <div className="dframe-group-body">{children}</div>}
      </section>
    );
  }
  return (
    <section className={`sect group-sect${open ? '' : ' closed'}`} data-group={id}>
      {withExtra(<button type="button" className="sect-head" onClick={toggle} aria-expanded={open}>
        <ChevronRight size={12} className="chev" />
        <span className="eyebrow">{label}</span>
        {badge && <span className="group-badge">{badge}</span>}
      </button>, extra)}
      {open && <div className="sect-body">{children}</div>}
    </section>
  );
}

/** The header's toggle, and beside it (never inside: a button holds no button) the group's own buttons when it has some. */
const withExtra = (toggle: ReactNode, extra: ReactNode) => (extra ? <div className="props-group-head">{toggle}<span className="props-group-extra">{extra}</span></div> : toggle);
