/**
 * Project → Building summary (docs/plan-building-summary.md, forum topic 200, decision 5011): the building's figures a permit asks
 * for, worked out by the engine on every change (architecture.buildingSummary), each with how it was measured and a value that may
 * be typed over it (marked typed; emptied, the measured one is back); the settings beside them: the switches, which footprint the
 * coverage reads, the reference ground level (a level typed or a door's foot), which roof point the height goes to, the functions
 * not usable and the site. Each change is one undo step (architecture.updateBuildingSummary). The schedule of the same figures
 * goes on a sheet like any other.
 */

import { X } from 'lucide-react';
import { backdropClose, DialogFooter } from '../../shell/Dialog';
import { NumberField } from '../../shell/cells';
import { notify, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { PendingDialog } from '../core/PendingDialog';
import { useBuildingSummary, figureInput, typedValue, type BuildingFigure } from './buildingSummary';

const HEIGHT_TO: Record<string, string> = { ridge: 'the ridge', cornice: 'the cornice', parapet: 'the parapet' };

function FigureRow({ f }: { f: BuildingFigure }) {
  const type = (v: number | null) => void execute('architecture.updateBuildingSummary', { overrides: { [f.key]: typedValue(f, v) } });
  return (
    <tr data-figure={f.key} className={f.typed ? 'typed' : undefined}>
      <td>{f.label}</td>
      <td className="num">
        {f.canType
          ? <NumberField className="narrow" blank placeholder={f.measured == null ? '—' : String(figureInput(f, f.measured))} value={f.typed ? figureInput(f, f.value) : null}
              title="Type a value to put it over the measured one; empty it to measure again" onCommit={type} />
          : <span>{f.text}</span>}
      </td>
      <td>{f.mark}</td>
      <td className="muted small">
        {f.typed ? <><b>Typed</b> · <span>Measured</span> {f.measured == null ? '—' : String(figureInput(f, f.measured))} · </> : null}
        <span>{f.how}</span>
        {f.out?.length ? <div><span>Left out:</span> {f.out.map((x, i) => <span key={x}>{i > 0 ? ', ' : ''}<span>{x}</span></span>)}</div> : null}
        {f.in?.length ? <div><span>With:</span> {f.in.map((x, i) => <span key={x}>{i > 0 ? ', ' : ''}<span>{x}</span></span>)}</div> : null}
      </td>
    </tr>
  );
}

export function BuildingSummaryDialog() {
  const error = useSession((s) => s.error);
  const s = useBuildingSummary();
  const close = () => useUi.setState({ dialog: null });
  if (!s) return <PendingDialog title="Building summary" />;
  const st = s.settings;
  const update = (patch: Record<string, unknown>) => void execute('architecture.updateBuildingSummary', patch);
  const newSchedule = async () => {
    const r = await execute('architecture.createSchedule', { kind: 'buildingSummary' }) as { id?: string } | null;
    if (r?.id) { useUi.setState({ view: 'schedule', scheduleId: r.id, selection: r.id, selected: [r.id] }); close(); notify('Building summary schedule made: it is in the project browser, under Schedules.'); }
  };
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div data-enter="own" className="dialog wide building-summary" role="dialog" aria-label="Building summary" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head">
          <span className="panel-title">Building summary</span>
          <button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button>
        </header>
        <div className="dialog-body">
          <p className="muted small">Worked out from the model on every change. What counts where is yours to set: the rules differ by country, so check them against your own.</p>
          <table className="layer-table" data-testid="building-figures">
            <thead><tr><th>Figure</th><th>Value</th><th /><th>How it is measured</th></tr></thead>
            <tbody>{s.figures.map((f) => <FigureRow key={f.key} f={f} />)}</tbody>
          </table>
          <span className="eyebrow">Gross floor area by storey</span>
          <table className="layer-table">
            <tbody>
              {s.storeys.map((r) => (
                <tr key={r.id} className={r.counted ? undefined : 'muted'}>
                  <td>{r.name}</td>
                  <td className="num">{r.gross.toFixed(2)}</td>
                  <td className="muted small">{r.below ? <span>below ground</span> : null}{r.attic ? <span>attic</span> : null}{r.garage ? <> <span>underground garage</span></> : null}{!r.counted ? <> <span>left out</span></> : null}</td>
                </tr>
              ))}
            </tbody>
          </table>
          <div className="area-totals">
            <span className="eyebrow">What counts</span>
            {s.switches.map((x) => (
              <label key={x.key} className="row" data-switch={x.key}>
                <input type="checkbox" checked={!!st.switches[x.key]} onChange={(e) => update({ switches: { [x.key]: e.target.checked } })} />
                <span>{x.label}</span>
              </label>
            ))}
            <label className="row" title="The footprint the coverage ratio reads">Coverage reads
              <select value={st.footprintFrom} onChange={(e) => update({ footprintFrom: e.target.value })}>
                <option value="projection">the vertical projection (PN-ISO 9836)</option>
                <option value="scheme">the area schemes' footprint</option>
              </select>
            </label>
            <label className="row" title="Rooms of these functions are not usable unless a room's Usable says yes; separate them with commas">Not usable by function
              <input key={st.notUsable.join(',')} defaultValue={st.notUsable.join(', ')}
                onBlur={(e) => { const v = e.target.value.split(',').map((x) => x.trim()).filter(Boolean); if (v.join(',') !== st.notUsable.join(',')) update({ notUsable: v }); }} />
            </label>
          </div>
          <div className="area-totals">
            <span className="eyebrow">Heights</span>
            <label className="row" title="The level heights and the storeys above and below ground are measured from">Reference ground level
              <select value={st.referenceDoor ?? ''} onChange={(e) => update({ referenceDoor: e.target.value || null })}>
                <option value="">a level typed</option>
                {s.doors.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
              </select>
              {!st.referenceDoor && <NumberField className="narrow" suffix="m" value={st.reference} title="From ±0.00 (negative: below it)" onCommit={(v) => update({ reference: v ?? 0 })} />}
            </label>
            <label className="row">The height goes to
              <select value={st.heightTo} onChange={(e) => update({ heightTo: e.target.value })}>
                {Object.entries(HEIGHT_TO).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
              </select>
            </label>
          </div>
          <div className="area-totals">
            <span className="eyebrow">Site</span>
            <label className="row" title="Empty: an area scheme's site, else the project's first parcel">Site area
              <select value={st.site?.parcel ?? ''} onChange={(e) => update({ site: e.target.value ? { parcel: e.target.value } : st.site?.area != null ? { area: st.site.area } : null })}>
                <option value="">typed</option>
                {s.parcels.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}
              </select>
              {!st.site?.parcel && <NumberField className="narrow" blank suffix="m²" value={st.site?.area ?? null} placeholder="—" onCommit={(v) => update({ site: v == null ? null : { area: v } })} />}
            </label>
          </div>
        </div>
        <DialogFooter mode="live" onClose={close} extra={<>
          {error && <p className="error-text" role="alert">{error}</p>}
          <button type="button" className="btn" title="A schedule of these figures, to place on a sheet or export" onClick={() => void newSchedule()}>Building summary schedule</button>
        </>} />
      </div>
    </div>
  );
}
