/**
 * Purge unused planes (docs/plan-unified-modelling.md §4.2, decision 3801): the reference planes nothing is drawn on, hosted on,
 * locked to or shown on a sheet (`view.unusedPlanes`), listed with a tick each; the ticked ones removed in one undo step
 * (`view.purgePlanes`, which keeps any the model came to use meanwhile). The user's choice only: never offered by itself. The
 * plane drawn on now and the view open in front are left unticked. Manage → Settings, and Studio's Work planes pulldown.
 */

import { useEffect, useState } from 'react';
import { X } from 'lucide-react';
import { backdropClose } from '../../shell/Dialog';
import { notify, useUi } from '../../app/store';
import { execute, query } from '../../engine/session';
import { useWorkPlane } from '../../viewport/sketch/sketch3d';

export interface UnusedPlane { id: string; name: string; onFace?: string }

/** Which planes start ticked: all, but the plane drawn on now and the view open in front. */
export function ticked(planes: readonly UnusedPlane[], keep: readonly (string | null | undefined)[]): Set<string> {
  const k = new Set(keep.filter((x): x is string => !!x));
  return new Set(planes.filter((p) => !k.has(p.id)).map((p) => p.id));
}

export function PurgePlanesDialog() {
  const close = () => useUi.setState({ dialog: null });
  const [planes, setPlanes] = useState<UnusedPlane[] | null>(null);
  const [on, setOn] = useState<Set<string>>(new Set());
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    void query<UnusedPlane[]>('view.unusedPlanes').then((r) => {
      const list = r ?? [];
      setPlanes(list);
      setOn(ticked(list, [useWorkPlane.getState().plane?.planeId, useUi.getState().drawingViewId]));
    });
  }, []);

  const flip = (id: string) => setOn((s) => { const n = new Set(s); if (n.has(id)) n.delete(id); else n.add(id); return n; });
  const purge = async () => {
    setBusy(true);
    try {
      const r = await execute('view.purgePlanes', { ids: [...on] }) as { removed?: string[]; kept?: string[] } | null;
      if (!r) return;
      const n = r.removed?.length ?? 0, kept = r.kept?.length ?? 0;
      notify(kept ? `Reference planes removed: ${n}; kept in use: ${kept}.` : `Reference planes removed: ${n}.`);
      close();
    } finally { setBusy(false); }
  };

  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog" role="dialog" aria-label="Purge unused planes" data-testid="purge-planes" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Purge unused planes</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">Reference planes nothing is drawn on, hosted on or locked to, and no sheet shows. Tick the ones to remove: one undo step brings them back.</p>
          {planes === null && <p className="muted small">Looking for unused planes…</p>}
          {planes?.length === 0 && <p className="small" data-testid="purge-planes-none">Every reference plane is in use: nothing to purge.</p>}
          {!!planes?.length && (
            <ul data-testid="purge-planes-list" style={{ maxHeight: 320, overflow: 'auto', listStyle: 'none', margin: 0, padding: 0 }}>
              {planes.map((p) => (
                <li key={p.id}>
                  <label style={{ display: 'flex', gap: 6, alignItems: 'center', padding: '2px 0' }}>
                    <input type="checkbox" checked={on.has(p.id)} onChange={() => flip(p.id)} />
                    <span data-no-i18n>{p.name}</span>{p.onFace && <span className="muted small"> · <span>on a face</span></span>}
                  </label>
                </li>
              ))}
            </ul>
          )}
        </div>
        <footer className="dialog-foot">
          <span className="grow" />
          <button type="button" className="btn" onClick={close}>Cancel</button>
          <button type="button" className="btn primary" data-testid="purge-planes-go" disabled={busy || on.size === 0} onClick={() => void purge()}><span>Remove ticked</span> <span data-no-i18n>({on.size})</span></button>
        </footer>
      </div>
    </div>
  );
}
