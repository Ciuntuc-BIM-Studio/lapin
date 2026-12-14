/**
 * A long engine call shown while it runs (an IFC read or imported): what it
 * does, its stage, a bar when the engine says how far along it is (moving
 * on its own when it does not: the browser's engine runs in one go), and the
 * time so far, and Cancel (or Esc) when the call can be stopped (an SDNF import, until
 * it builds the bodies), else a note on how to stop it. Over everything, so nothing is clicked meanwhile.
 */

import { useEffect, useState } from 'react';
import { t } from '../i18n';
import { cancellable, end, listenProgress, OTHERS_SILENCE_MS, useIfcImport } from '../engine/ifcImport';

const seconds = (ms: number) => (ms < 60_000 ? `${Math.floor(ms / 1000)} s` : `${Math.floor(ms / 60_000)} min ${Math.floor((ms % 60_000) / 1000)} s`);

export function BusyOverlay() {
  const busy = useIfcImport((s) => s.busy);
  const [now, setNow] = useState(Date.now());
  // Another connection's batch shows here too (a script's, decision 3402): listened to from the start.
  useEffect(() => listenProgress(), []);
  useEffect(() => {
    if (!busy) return;
    const t = setInterval(() => {
      setNow(Date.now());
      const b = useIfcImport.getState().busy;
      if (b?.others && Date.now() - (b.heard ?? 0) > OTHERS_SILENCE_MS) end();
    }, 250);
    return () => clearInterval(t);
  }, [busy]);
  // Esc cancels as the button does (report #148, decision 1301: a key to break a long read), while it can be cancelled.
  const canCancel = !!busy && cancellable(busy);
  useEffect(() => {
    if (!canCancel) return;
    const onKey = (e: KeyboardEvent) => {
      if (e.key !== 'Escape') return;
      e.preventDefault();
      e.stopPropagation();
      useIfcImport.getState().busy?.cancel?.();
    };
    window.addEventListener('keydown', onKey, true);
    return () => window.removeEventListener('keydown', onKey, true);
  }, [canCancel]);
  if (!busy) return null;
  const known = busy.total > 0;
  const share = known ? Math.min(1, busy.done / busy.total) : null;
  return (
    <div className="busy-backdrop" role="alertdialog" aria-live="polite" aria-label="Working">
      <div className="busy-card" data-testid="busy">
        <div className="busy-title" data-no-i18n>{busy.others ? t(busy.title) : busy.title}</div>
        <div className="busy-stage">
          <span>{busy.stage}</span>
          {known && <span className="num muted" data-no-i18n> {busy.done.toLocaleString()} / {busy.total.toLocaleString()}</span>}
        </div>
        <div className={`busy-bar${known ? '' : ' indeterminate'}`}>
          <span style={share != null ? { width: `${Math.round(share * 100)}%` } : undefined} />
        </div>
        <div className="busy-time muted small" data-no-i18n>{seconds(Math.max(0, now - busy.started))}</div>
        {busy.note && <div className="busy-note muted small" data-field="busy-note">{busy.note}</div>}
        {cancellable(busy) && <div className="row"><span className="muted small" data-no-i18n>Esc</span><span className="grow" /><button type="button" className="btn" data-action="busy-cancel" title="Cancel (Esc)" onClick={busy.cancel}>Cancel</button></div>}
      </div>
    </div>
  );
}
