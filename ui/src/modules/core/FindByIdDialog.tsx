/**
 * Find by GlobalId… (issue #160): one GlobalId or a pasted list (a checker's report), the elements selected and shown. The
 * view in front is asked first (`select.query`, so its crop, hidden elements and temporary hide count); when none is in it
 * the dialog says so and offers the first view where one is: the plan of the element's storey, 3D, the other plans. Ids the
 * project does not hold are listed. From View → Select, and Ask / the command line as "Find by GlobalId".
 */

import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { useState } from 'react';
import { X } from 'lucide-react';
import { useUi } from '../../app/store';
import { runCommand } from '../../app/commands';
import { query, useSession } from '../../engine/session';
import { front2dView, tempArgs, tempOf } from '../../viewport/viewTemporary';
import { candidateViews, parseGlobalIds, resolveIds, type ViewChoice } from './findById';

/** Which of the elements the view shows. */
async function shownIn(viewId: string, ids: string[]): Promise<string[]> {
  const r = await query<{ ids: string[] }>('select.query', { rules: [{ field: 'globalId', op: 'oneOf', values: ids }], match: 'all', viewId, ...tempArgs(tempOf(viewId)) });
  return r?.ids ?? [];
}

const zoomSoon = () => setTimeout(() => runCommand('app.zoomSelection'), 0);

export function FindByIdDialog() {
  const close = () => useUi.setState({ dialog: null });
  const [text, setText] = useState('');
  const [busy, setBusy] = useState(false);
  const [unknown, setUnknown] = useState<string[]>([]);
  const [found, setFound] = useState<string[]>([]);
  const [problem, setProblem] = useState<string | null>(null);
  const [elsewhere, setElsewhere] = useState<{ view: ViewChoice; label: string } | 'nowhere' | null>(null);

  const open = (v: ViewChoice) => {
    useUi.setState(v.kind === 'plan' ? { view: 'plan', storeyId: v.storeyId, planViewId: null } : { view: '3d' });
    close();
    zoomSoon();
  };

  const find = async () => {
    const ids = parseGlobalIds(text);
    if (!ids.length) return;
    setBusy(true);
    try {
      const nodes = useSession.getState().nodes;
      const r = resolveIds(ids, nodes);
      setUnknown(r.unknown); setFound(r.found); setElsewhere(null); setProblem(null);
      if (!r.found.length) return;
      useUi.setState({ selected: r.found, selection: r.found[r.found.length - 1] ?? null });
      const ui = useUi.getState();
      const here = front2dView() ?? (ui.view === '3d' ? ui.view3dId ?? '3d' : null);
      if (here && (await shownIn(here, r.found)).length) {
        if (!r.unknown.length) { close(); zoomSoon(); }
        else zoomSoon();
        return;
      }
      for (const v of candidateViews(nodes, r.found, '3d')) {
        if (v.viewId === here || !(await shownIn(v.viewId, r.found)).length) continue;
        setElsewhere({ view: v, label: v.kind === 'plan' ? nodes.get(v.storeyId)?.name ?? 'Plan' : '3D' });
        return;
      }
      setElsewhere('nowhere');
    } catch (e) {
      setProblem(e instanceof Error ? e.message : String(e));
    } finally { setBusy(false); }
  };

  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog" role="dialog" aria-label="Find by GlobalId" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Find by GlobalId</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">Paste a GlobalId, or several (one a line, or separated by commas). The elements are selected and shown.</p>
          <textarea data-testid="find-id-text" className="mono" rows={6} style={{ width: '100%' }} autoFocus spellCheck={false} placeholder="3cUkl32yn9qRSPvBJVyWYp"
            value={text} onChange={(e) => setText(e.target.value)} />
          {found.length > 0 && <p className="small" data-testid="find-id-found"><span>Selected:</span> <b data-no-i18n>{found.length}</b></p>}
          {unknown.length > 0 && (
            <div className="small" data-testid="find-id-unknown">
              <p>Not in the project:</p>
              <code className="mono" data-no-i18n style={{ whiteSpace: 'pre-wrap' }}>{unknown.join('\n')}</code>
            </div>
          )}
          {elsewhere === 'nowhere' && <p className="small" data-testid="find-id-nowhere">None of them is visible in any view.</p>}
          {elsewhere && elsewhere !== 'nowhere' && (
            <p className="small" data-testid="find-id-elsewhere">
              <span>None of them is visible in the view in front. Visible in</span> <b data-no-i18n>{elsewhere.label}</b>:{' '}
              <button type="button" className="primary" onClick={() => open(elsewhere.view)}>Open it</button>
            </p>
          )}
        </div>
        <DialogFooter>{problem && <p className="error-text" role="alert">{problem}</p>}<span className="grow" />
          <button type="button" onClick={close}>Close</button>
          <button type="button" className="primary" disabled={busy || !parseGlobalIds(text).length} onClick={() => void find()}>Find</button>
        </DialogFooter>
      </div>
    </div>
  );
}
