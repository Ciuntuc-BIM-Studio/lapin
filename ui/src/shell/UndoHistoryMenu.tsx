/**
 * The Undo and Redo lists (forum topic 555, decision PLACEHOLDER-UNDOHIST): the steps by name, most recent first, read from the
 * engine when the list opens; the pointer on a row marks it and every step above it, and a click undoes (or does again) them
 * all in one call. Opened by the arrow beside the quick-access Undo and Redo, or Edit → Undo history….
 */

import { useEffect, useRef, useState } from 'react';
import { ChevronDown } from 'lucide-react';
import { engine, redoSteps, undoSteps, useSession } from '../engine/session';
import { closeUndoMenu, LISTED_STEPS, openUndoMenu, readHistory, stepsText, useUndoMenu, type UndoDir, type UndoHistory } from '../app/undoHistory';

/** The arrow beside the quick-access Undo or Redo. */
export function UndoArrow({ dir, disabled }: { dir: UndoDir; disabled: boolean }) {
  const open = useUndoMenu((s) => s.open?.dir === dir);
  return (
    <button type="button" className="qa-btn qa-arrow" data-undo-arrow={dir} disabled={disabled} aria-haspopup="menu" aria-expanded={open}
      title={dir === 'undo' ? 'Undo history' : 'Redo history'} aria-label={dir === 'undo' ? 'Undo history' : 'Redo history'}
      onClick={(e) => { if (open) closeUndoMenu(); else openUndoMenu(dir, e.currentTarget); }}>
      <ChevronDown size={10} strokeWidth={2} aria-hidden />
    </button>
  );
}

/** The list itself, wherever it was opened; nothing while closed. */
export function UndoHistoryMenu() {
  const open = useUndoMenu((s) => s.open);
  const version = useSession((s) => s.version);
  const [history, setHistory] = useState<UndoHistory | null>(null);
  const [hover, setHover] = useState(-1);
  const ref = useRef<HTMLDivElement>(null);
  const dir = open?.dir;

  // Read when it opens, and again when the model changes under it (a guest's edit, an undo by the keys).
  useEffect(() => {
    if (!dir) { setHistory(null); return; }
    let live = true;
    engine.call('doc.history', { max: LISTED_STEPS }).then((r) => { if (live) setHistory(readHistory(r)); }, () => { if (live) setHistory(readHistory(null)); });
    return () => { live = false; };
  }, [dir, version]);

  useEffect(() => {
    if (!dir) return;
    setHover(-1);
    const away = (e: PointerEvent) => {
      const t = e.target as Element | null;
      if (ref.current?.contains(t) || t?.closest?.('[data-undo-arrow]')) return;
      closeUndoMenu();
    };
    const key = (e: KeyboardEvent) => { if (e.key === 'Escape') closeUndoMenu(); };
    window.addEventListener('pointerdown', away, true);
    window.addEventListener('keydown', key);
    return () => { window.removeEventListener('pointerdown', away, true); window.removeEventListener('keydown', key); };
  }, [dir]);

  if (!open || !dir) return null;
  const steps = history ? (dir === 'undo' ? history.undo : history.redo) : [];
  const total = history ? (dir === 'undo' ? history.undoCount : history.redoCount) : 0;
  const pick = (i: number) => { closeUndoMenu(); void (dir === 'undo' ? undoSteps(i + 1) : redoSteps(i + 1)); };
  return (
    <div className="menu undo-history" role="menu" ref={ref} data-undo-history={dir} aria-label={dir === 'undo' ? 'Undo history' : 'Redo history'}
      style={{ position: 'fixed', left: open.x, top: open.y }} onMouseLeave={() => setHover(-1)}>
      <div className="menu-head">{dir === 'undo' ? 'Undo history' : 'Redo history'}</div>
      {history && steps.length === 0 && <div className="menu-empty muted small">{dir === 'undo' ? 'Nothing to undo' : 'Nothing to redo'}</div>}
      {steps.map((s, i) => (
        <button type="button" role="menuitem" key={i} className={i <= hover ? 'on' : undefined} data-undo-step={i}
          onMouseEnter={() => setHover(i)} onFocus={() => setHover(i)} onClick={() => pick(i)}
          title={s.at ? new Date(s.at).toLocaleTimeString() : undefined}>
          <span>{s.label}</span>
        </button>
      ))}
      {total > steps.length && <div className="menu-empty muted small"><span>Older steps not listed</span><span data-no-i18n>: {total - steps.length}</span></div>}
      {steps.length > 0 && <div className="undo-history-foot muted small" aria-live="polite">{hover >= 0 ? <><span>{stepsText(dir)}</span><span data-no-i18n>: {hover + 1}</span></> : dir === 'undo' ? 'Click a step to undo it and every step after it' : 'Click a step to redo it and every step before it'}</div>}
    </div>
  );
}
