/**
 * A calculation cell (docs/plan-python-notebook-2.md §5.1, stage 7, decision 3506): its lines written as plain text, one
 * assignment per line (`L = 6.0 m`, `M = q·L²/8 | kNm`), and shown as the engine evaluated them, each with its values put in
 * (`M = q·L²/8 = 12 kN/m · (6.0 m)² / 8 = 54.0 kNm`): names in italics with their subscripts, exponents raised, a failing
 * line in red with why. The Note view shows the same lines (CalcLines).
 */

import { useState } from 'react';
import { t, useLang } from '../../i18n';
import type { NotebookCell } from './notebook';
import { nameParts, type CalcLine, type CalcPart } from './calc';
import { runCalcCell, updateCell } from './store';

function Part({ p }: { p: CalcPart }) {
  switch (p.t) {
    case 'name': {
      const { base, sub } = nameParts(p.s);
      return <i>{base}{sub && <sub>{sub}</sub>}</i>;
    }
    case 'sup': return <sup>{p.s}</sup>;
    default: return <span className={`nb-calc-${p.t}`}>{p.s}</span>;
  }
}

function Line({ l }: { l: CalcLine }) {
  switch (l.kind) {
    case 'blank': return <div className="nb-calc-gap" />;
    case 'text': return <p className="nb-calc-note" data-no-i18n>{l.text}</p>;
    case 'error':
      return (
        <div className="nb-calc-line nb-calc-failed" data-calc-line={l.line}>
          <code data-no-i18n>{l.text}</code>
          <span className="nb-calc-error"><span>{l.error?.message}</span> <span data-no-i18n>({l.line}:{l.error?.column})</span></span>
        </div>
      );
    default:
      return (
        <div className="nb-calc-line" data-calc-line={l.line} title={l.display}>
          <span className="nb-calc-math" data-no-i18n>{(l.parts ?? [{ t: 'text', s: l.text }]).map((p, i) => <Part key={i} p={p} />)}</span>
          {l.comment && <span className="nb-calc-comment" data-no-i18n>— {l.comment}</span>}
        </div>
      );
  }
}

/** A calc cell's lines as evaluated, else its source waiting to be run. */
export function CalcLines({ cell }: { cell: NotebookCell }) {
  if (!cell.calc) {
    return cell.source.trim()
      ? <pre className="nb-calc-pending" data-no-i18n>{cell.source}</pre>
      : <p className="muted small">Double-click to write a calculation…</p>;
  }
  return <>{cell.calc.lines.map((l) => <Line key={l.line} l={l} />)}</>;
}

/** The cell's body: the lines as text while editing, else as evaluated (double-click to edit). */
export function CalcBody({ cell }: { cell: NotebookCell }) {
  useLang((x) => x.lang);
  const [editing, setEditing] = useState(!cell.source.trim());
  if (editing) {
    return (
      <textarea
        className="nb-calc-input"
        rows={Math.max(3, cell.source.split('\n').length + 1)}
        value={cell.source}
        spellCheck={false}
        data-no-i18n
        placeholder={t('One per line: L = 6.0 m, q = 12 kN/m, M = q·L²/8 | kNm; # a note')}
        onChange={(e) => updateCell(cell.id, e.target.value)}
        onKeyDown={(e) => {
          if (e.key === 'Enter' && (e.shiftKey || e.metaKey || e.ctrlKey)) { e.preventDefault(); setEditing(false); void runCalcCell(cell.id); }
          if (e.key === 'Escape') { e.preventDefault(); setEditing(false); }
        }}
        onBlur={() => { if (cell.source.trim()) setEditing(false); }}
        autoFocus
      />
    );
  }
  return (
    <div className="nb-calc" data-field="calc-lines" onDoubleClick={() => setEditing(true)} title={t('Double-click to edit')}>
      {cell.stale && cell.calc && <p className="muted small">Edited since it was computed: Run to compute it again.</p>}
      <CalcLines cell={cell} />
    </div>
  );
}
