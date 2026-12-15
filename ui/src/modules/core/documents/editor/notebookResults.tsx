/**
 * A notebook's results in the document editor (docs/plan-python-notebook-2.md §1.6, decision 3505): Insert → Notebook result…
 * lists every result the project keeps (`scripting.results` without a source: the notebook, the cell that wrote it, when, stale
 * or not), a result block's settings choose what it shows, and Update opens the notebook and runs the cell that writes it (with
 * the trust prompt as for any project script). A document never runs Python by itself; a notebook saved nowhere keeps its
 * results for the session only, so they are listed as unavailable.
 */

import { useEffect, useState } from 'react';
import { RefreshCw, TriangleAlert } from 'lucide-react';
import { notify } from '../../../../app/store';
import { query, useSession } from '../../../../engine/session';
import { t } from '../../../../i18n';
import { hasNotebook, runNotebookCell } from '../../../../platform/notebookBridge';
import { parseResultSource } from '../docModel';
import { resultChoices, whenText, type ResultInfo } from './resultChoices';

export { RESULT_SHOWS, SHOW_LABELS, resultChoices, whenText, type ResultChoice, type ResultInfo } from './resultChoices';

/** The project's results, asked again as the model changes; null while asked, [] without the scripting module. */
export function useProjectResults(): ResultInfo[] | null {
  const version = useSession((s) => s.version);
  const [results, setResults] = useState<ResultInfo[] | null>(null);
  useEffect(() => {
    let live = true;
    void query<ResultInfo[]>('scripting.results', {}).then((r) => { if (live) setResults(r ?? []); }, () => { if (live) setResults([]); });
    return () => { live = false; };
  }, [version]);
  return results;
}

/** Insert → Notebook result…: the project's results; a click inserts a block showing all of it. */
export function ResultPicker({ onPick }: { onPick: (source: string) => void }) {
  const results = useProjectResults();
  if (!results) return <p className="muted small">{t('Reading…')}</p>;
  const choices = resultChoices(results);
  return (
    <div className="doc-picker-list" data-field="doc-result-picker">
      {choices.length === 0 && <p className="muted small">The project keeps no notebook results yet: a notebook saved in the project keeps what its cells write with lapin.out.</p>}
      {choices.map((c) => (
        <button type="button" key={`${c.notebook}#${c.id}`} className="doc-picker-item" disabled={!c.available} data-field={`doc-result-${c.id}`}
          title={c.available ? undefined : t('A notebook saved nowhere keeps its results for this session only: save it in the project first')}
          onMouseDown={(e) => e.preventDefault()} onClick={() => onPick(c.source)}>
          <span className="doc-picker-label"><span data-no-i18n="">{c.script} · {c.id}</span>{c.stale && <span className="doc-result-stale" title={t('Stale')}> <TriangleAlert size={11} /></span>}</span>
          <span className="doc-picker-value muted" data-no-i18n="">{c.cell}{c.at ? ` · ${whenText(c.at)}` : ''}</span>
        </button>
      ))}
    </div>
  );
}

/** Update a result block: its notebook opened and the cell that writes it run there (never in the background). */
export async function updateResult(source: string): Promise<void> {
  const p = parseResultSource(source);
  if (!p) return;
  if (!p.notebook.startsWith('project:')) { notify('A notebook saved nowhere keeps its results for this session only: save it in the project first.'); return; }
  const r = await query<{ cell?: string } | null>('scripting.result', { source: p.notebook, id: p.id }).catch(() => null);
  if (!r?.cell) { notify('The project keeps no such result: run its cell in the notebook.'); return; }
  if (!(await runNotebookCell({ source: p.notebook, cell: r.cell }))) notify('This edition has no Python notebook to make the result again.');
}

/** The Update button of a result block (shown when the product has a notebook). */
export function UpdateResultButton({ source, small = false }: { source: string; small?: boolean }) {
  if (!hasNotebook()) return null;
  return (
    <button type="button" className={small ? 'link small' : 'btn'} data-field="doc-result-update"
      title="Open the notebook and run the cell that writes this result (a document never runs Python by itself)"
      onMouseDown={(e) => e.preventDefault()} onClick={(e) => { e.stopPropagation(); void updateResult(source); }}>
      <RefreshCw size={11} /> <span>Update</span>
    </button>
  );
}
