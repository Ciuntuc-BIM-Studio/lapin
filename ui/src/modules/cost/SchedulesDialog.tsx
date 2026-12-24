/**
 * Quantities → Schedules…: every kind of schedule this edition makes (the engine's list), one click making it and
 * opening it; the quantity takeoff first (decision 287, the tester's report #75).
 */

import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { useEffect, useState } from 'react';
import { DialogFrame } from '../../shell/DialogFrame';
import { useDialogFrames } from '../../shell/dialogFrameState';
import { FileUp, X } from 'lucide-react';
import { openImportTable } from '../core/tables/tables';
import { useUi } from '../../app/store';
import { query, useSession } from '../../engine/session';
import { newSchedule, openSchedule, type ScheduleKind } from './schedules';

export function SchedulesDialog() {
  const [kinds, setKinds] = useState<ScheduleKind[]>([]);
  const nodes = useSession((s) => s.nodes);
  useEffect(() => { void query<ScheduleKind[]>('schedule.kinds').then((r) => setKinds(r ?? [])); }, []);
  const close = () => useUi.setState({ dialog: null });
  const frameOn = useDialogFrames((st) => st.newFrame);
  const made = [...nodes.values()].filter((n) => n.type === 'LapinSchedule');
  const ordered = [...kinds.filter((k) => k.kind === 'quantities'), ...kinds.filter((k) => k.kind !== 'quantities')];
  const inner = (<>
          <p className="muted small">A schedule lists the model's quantities as they are now and follows every change. Open it to group, sort and export it (CSV, XLSX), or place it on a sheet to print it.</p>
          <h4 className="eyebrow">New schedule</h4>
          <div className="schedule-kinds">
            {ordered.map((k) => (
              <button type="button" key={k.kind} className={`btn${k.kind === 'quantities' ? ' primary' : ''}`} data-kind={k.kind} onClick={() => void newSchedule(k.kind)}>{k.label}</button>
            ))}
            <button type="button" className="btn" data-kind="template" onClick={() => useUi.setState({ dialog: 'fieldTemplates' })}>From template…</button>
          </div>
          {made.length > 0 && <>
            <h4 className="eyebrow">In the project</h4>
            <ul className="plain-list">
              {made.map((n) => <li key={n.id}><button type="button" className="link" onClick={() => openSchedule(n.id)}>{n.name}</button></li>)}
            </ul>
          </>}
  </>);
  const footer = <DialogFooter mode="live" onClose={close} livePrimary={false} extra={<><button type="button" className="btn" data-field="import-properties" title="Property values from a CSV or Excel file or pasted cells, onto elements by GlobalId, mark or name" onClick={() => openImportTable('core.properties', 'Import property values')}><FileUp size={14} />Import property values…</button></>} />;
  if (frameOn) {
    return <DialogFrame id="schedules" dataDialog="schedules" testId="schedules-dialog" className="dframe-small" title="Schedules" onClose={close} backdropCloses
      centre={<div className="dframe-pad">{inner}</div>} footer={footer} />;
  }
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog" role="dialog" aria-label="Schedules" data-testid="schedules-dialog" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Schedules</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">{inner}</div>
        {footer}
      </div>
    </div>
  );
}
