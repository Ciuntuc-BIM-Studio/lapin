/**
 * A document's formula typed (decision 1064): its body with suggestions as it is typed (the names the engine reads where the
 * cursor is and the functions, `formulas.ts`), its value now worked out by the engine in the repeats around it (an error said
 * plainly), and a short help. Used by Insert → Formula… and by the settings of a formula selected in the text.
 */

import { useEffect, useMemo, useState } from 'react';
import { useSuggest } from '../../../../shell/SuggestPopup';
import { formulaText, type DocScopeArg } from './convert';
import { useDocEditor, useFilled } from './editorStore';
import { formulaResult, formulaSuggest } from './formulas';
import type { ScopeInfo } from './fields';

/** The value a formula gives in the repeats `chain` names, worked out by the engine a moment after the typing stops. */
export function FormulaValue({ expr, chain }: { expr: string; chain: DocScopeArg[] }) {
  const [settled, setSettled] = useState(expr);
  useEffect(() => {
    const t = setTimeout(() => setSettled(expr), 300);
    return () => clearTimeout(t);
  }, [expr]);
  const block = useMemo(() => ({ kind: 'paragraph', text: formulaText(settled) }), [settled]);
  const part = useFilled(block, chain, !settled.trim());
  if (!settled.trim()) return null;
  const r = formulaResult(part?.blocks);
  return (
    <p className={`small doc-formula-value${r.error ? ' error' : ''}`} data-field="doc-formula-value">
      {!part ? <span className="muted">Reading…</span>
        : r.error ? <><span>Does not read:</span> <span data-no-i18n="">{r.error}</span></>
        : <><span className="muted">Value now:</span> <b data-no-i18n="">{r.value || '—'}</b></>}
    </p>
  );
}

/** The body of a formula typed, with suggestions and its value; `onDone` gets it on Enter (when the list is closed) or the button. */
export function FormulaForm({ initial = '', chain, scopes, values, onDone, action = 'Insert', autoFocus = true }: {
  initial?: string; chain: DocScopeArg[]; scopes: ScopeInfo[]; values: Record<string, string>;
  onDone: (expr: string) => void; action?: string; autoFocus?: boolean;
}) {
  const [text, setText] = useState(initial);
  const info = useDocEditor((s) => s.info);
  useEffect(() => setText(initial), [initial]);
  const suggest = useSuggest(async (t, caret) => formulaSuggest(info, scopes, t, caret, values), setText, 60, true);
  const done = () => { if (text.trim()) onDone(text.trim()); };
  return (
    <form className="doc-picker doc-form" onSubmit={(e) => { e.preventDefault(); done(); }} data-field="doc-formula-form">
      <label className="doc-input">
        <span className="small">Formula</span>
        <input autoFocus={autoFocus} value={text} spellCheck={false} placeholder="areas.usable / areas.built | 0.00" data-field="doc-formula-text" data-no-i18n=""
          style={{ fontFamily: 'monospace' }}
          onChange={(e) => { setText(e.target.value); suggest.update(e.target); }}
          onClick={(e) => suggest.update(e.currentTarget)}
          onKeyDown={(e) => { if (suggest.onKeyDown(e)) return; if (e.key === 'Enter') { e.preventDefault(); done(); } }}
          onBlur={() => suggest.close()} />
      </label>
      {suggest.popup}
      <FormulaValue expr={text} chain={chain} />
      <p className="muted small">Fields by their key, an item's inside a repeat (room.area); a collection over all its items inside a function: sum(rooms.area), count(rooms).</p>
      <p className="muted small">After a bar, how the number is written: | 0.00</p>
      <button type="submit" className="btn primary" disabled={!text.trim()} data-field="doc-formula-insert">{action}</button>
    </form>
  );
}
