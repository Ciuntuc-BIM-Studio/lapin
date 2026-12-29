/**
 * References in the notebook (decision 3504): a cell's Pick and Use selection buttons, the bar shown while picking in the
 * views (Elements, Point, Part; Enter ends, Esc cancels), the name asked when a pick ends, and a reference cell's chips:
 * each reference by its name and what it holds, lit in the views while hovered, red with Re-pick when its element is gone.
 */

import { useEffect, useMemo, useRef, useState } from 'react';
import { Crosshair, MousePointer2, RotateCcw, Spline, SquareDashedMousePointer, X } from 'lucide-react';
import { useSession } from '../../engine/session';
import { t } from '../../i18n';
import type { NotebookCell } from './notebook';
import { parseRefs, type RefLine } from './refs';
import {
  cancelPick, choosePart, clearHighlight, confirmRef, finishPick, highlightRef, setPickMode, startPick, useRefPick, selectionAsRef,
  type PickMode,
} from './refPick';

/** A code or reference cell's buttons: Pick (Ctrl+Shift+R) and Use selection. */
export function PickButtons({ cell }: { cell: NotebookCell }) {
  return (
    <>
      <button type="button" className="btn nb-btn-sm" data-action="nb-pick-ref" onClick={() => startPick(cell.id)}
        title={cell.kind === 'refs' ? 'Pick elements, a point or a part in the plan or the 3D view as a reference (Ctrl+Shift+R)' : 'Pick elements, a point or a part in the plan or the 3D view: its reference goes in at the cursor (Ctrl+Shift+R)'}>
        <Crosshair size={12} /> Pick
      </button>
      <button type="button" className="icon" data-action="nb-ref-selection" onClick={() => selectionAsRef(cell.id)} title="Use selection: the elements selected now become a reference" aria-label="Use selection: the elements selected now become a reference">
        <SquareDashedMousePointer size={13} />
      </button>
    </>
  );
}

const MODES: { mode: PickMode; label: string; icon: typeof Crosshair; hint: string }[] = [
  { mode: 'elements', label: 'Elements', icon: MousePointer2, hint: 'Click elements in the plan or the 3D view (Shift adds), then Enter' },
  { mode: 'point', label: 'Point', icon: Crosshair, hint: 'Click a point: the snaps help' },
  { mode: 'part', label: 'Part', icon: Spline, hint: 'Hover an element: its named part under the cursor lights up; click it' },
];

/** The bar over the notebook while picking; Enter ends and Esc cancels wherever the focus is (but in a field). */
export function RefPickBar() {
  const { active, mode, repick } = useRefPick();
  useEffect(() => {
    if (!active) return;
    const key = (e: KeyboardEvent) => {
      const el = e.target as HTMLElement | null;
      if (el && (el.tagName === 'INPUT' || el.tagName === 'TEXTAREA' || el.isContentEditable)) return;
      if (e.key === 'Escape') { e.preventDefault(); e.stopPropagation(); cancelPick(); }
      else if (e.key === 'Enter' && useRefPick.getState().mode === 'elements') { e.preventDefault(); e.stopPropagation(); finishPick(); }
    };
    window.addEventListener('keydown', key, true);
    return () => window.removeEventListener('keydown', key, true);
  }, [active]);
  if (!active) return null;
  const now = MODES.find((m) => m.mode === mode) ?? MODES[0];
  return (
    <div className="nb-pick-bar" role="toolbar" aria-label="Pick a reference" data-field="nb-pick-bar">
      <b>{repick ? <><span>Re-pick</span> <code data-no-i18n>{repick}</code></> : 'Pick a reference'}</b>
      <span className="nb-pick-modes">
        {MODES.map((m) => (
          <button key={m.mode} type="button" className={`btn nb-btn-sm${m.mode === mode ? ' on' : ''}`} aria-pressed={m.mode === mode} data-action={`nb-pick-${m.mode}`} onClick={() => setPickMode(m.mode)}>
            <m.icon size={12} /> {m.label}
          </button>
        ))}
      </span>
      <span className="muted small nb-pick-hint">{now.hint}</span>
      <span className="grow" />
      {mode === 'elements' && <button type="button" className="btn nb-btn-sm primary" data-action="nb-pick-done" onClick={finishPick} title="Take the elements picked (Enter)">Done</button>}
      <button type="button" className="icon" data-action="nb-pick-cancel" onClick={cancelPick} title="Cancel (Esc)" aria-label="Cancel (Esc)"><X size={13} /></button>
    </div>
  );
}

/** The name asked when a pick ends (proposed from what was picked), and for a part the part, chosen among the element's. */
export function RefNameAsk() {
  const pending = useRefPick((s) => s.pending);
  const target = useRefPick((s) => s.target);
  const [name, setName] = useState('');
  const [error, setError] = useState<string | null>(null);
  const edited = useRef(false);
  useEffect(() => { if (pending && !edited.current) setName(pending.proposed); if (!pending) { edited.current = false; setError(null); } }, [pending]);
  if (!pending) return null;
  const e = pending.entry;
  const what = e.kind === 'point'
    ? `(${e.point!.map((v) => v.toFixed(3)).join(', ')})${e.storey ? `, ${e.storey}` : ''}`
    : e.kind === 'elements' ? `${e.ids.length} × ${[...new Set(pending.classes)].join(', ')}` : `${pending.classes[0] ?? ''} · ${e.part}`;
  const ok = () => { const err = confirmRef(name); setError(err); };
  return (
    <div className="script-trust nb-ref-ask" role="dialog" aria-label="Name the reference" data-field="nb-ref-name">
      <p><b>{target?.into === 'cursor' ? 'A reference at the cursor' : 'A reference in the references cell'}</b> <span className="muted small" data-no-i18n>{what}</span></p>
      {pending.parts && pending.parts.length > 0 && (
        <label className="nb-ref-row"><span>Part</span>
          <select value={e.part} data-field="nb-ref-part" onChange={(ev) => { choosePart(ev.target.value); edited.current = false; }}>
            {pending.parts.map((p) => <option key={p.name} value={p.name} data-no-i18n>{`${p.name}${p.label && p.label !== p.name ? ` — ${p.label}` : ''}${p.fragile ? ' (fragile)' : ''}`}</option>)}
          </select>
        </label>
      )}
      <label className="nb-ref-row"><span>Name</span>
        <input autoFocus data-no-i18n data-field="nb-ref-name-input" value={name} spellCheck={false}
          onChange={(ev) => { edited.current = true; setName(ev.target.value); }}
          onKeyDown={(ev) => { if (ev.key === 'Enter') { ev.preventDefault(); ok(); } else if (ev.key === 'Escape') { ev.preventDefault(); cancelPick(); } }} />
      </label>
      {error && <p className="error-text small">{error}</p>}
      <div className="script-trust-actions">
        <button type="button" className="btn" data-action="nb-ref-cancel" onClick={cancelPick}>Cancel</button>
        <button type="button" className="btn primary" data-action="nb-ref-ok" onClick={ok}>Insert</button>
      </div>
    </div>
  );
}

function Chip({ r, cellId, has }: { r: RefLine; cellId: string; has: (id: string) => boolean }) {
  const nodes = useSession((s) => s.nodes);
  const gone = r.ids.filter((id) => !has(id));
  const types = [...new Set(r.ids.map((id) => nodes.get(id)?.type).filter(Boolean))] as string[];
  const what = r.kind === 'point' ? t('point') : r.kind === 'elements' ? `${r.ids.length} × ${types.join(', ') || '?'}` : `${types[0] ?? '?'} · ${r.part}`;
  const title = gone.length
    ? t('An element of this reference is no longer in the model')
    : r.kind === 'elements' ? r.ids.map((id) => nodes.get(id)?.name || id).join(', ') : r.kind === 'point' ? (r.point ?? []).map((v) => v.toFixed(3)).join(', ') : `${r.part}`;
  return (
    <span className={`nb-ref-chip${gone.length ? ' missing' : ''}`} data-ref={r.name} data-ref-kind={r.kind} title={title}
      onMouseEnter={() => void highlightRef(r)} onMouseLeave={clearHighlight}>
      <code data-no-i18n>{r.name}</code> <span className="muted small" data-no-i18n>{what}</span>
      {gone.length > 0 && (
        <button type="button" className="btn nb-btn-sm" data-action="nb-ref-repick" onClick={() => startPick(cellId, r.name)} title="Pick it again under the same name">
          <RotateCcw size={11} /> Re-pick
        </button>
      )}
    </span>
  );
}

/** A reference cell's references as chips. */
export function RefChips({ cell }: { cell: NotebookCell }) {
  const refs = useMemo(() => parseRefs(cell.source), [cell.source]);
  const nodes = useSession((s) => s.nodes);
  useEffect(() => clearHighlight, []);
  if (!refs.length) return <p className="muted small nb-ref-empty">No references yet: Pick, or select elements and Use selection.</p>;
  return (
    <div className="nb-ref-chips" data-field="nb-ref-chips">
      {refs.map((r) => <Chip key={`${r.name}:${r.line}`} r={r} cellId={cell.id} has={(id) => nodes.has(id)} />)}
    </div>
  );
}
