/**
 * Daylight studies (docs/plan-visualisation.md §5; GitHub #11 and #12; decisions 1430–1433): the project's studies, one edited at
 * a time (what it computes, when, on which rooms or picked faces, its grid and its target), Run (the engine's, stoppable), its
 * figures per room, Show in 3D, CSV. Anchored at the right so the model stays in sight. Each change is one daylight.setStudy.
 */

import { useEffect, useState } from 'react';
import { Download, Eye, EyeOff, Play, Trash2, X } from 'lucide-react';
import { notify, useUi } from '../../app/store';
import { activeStorey, query, useSession } from '../../engine/session';
import { saveFile } from '../../engine/files';
import { DialogFooter } from '../../shell/Dialog';
import {
  MODE_LABEL, NOTICE, addStudy, clock, deleteStudy, figure, loadShown, parseClock, presets, runStudy, setStudy, studies, useDaylight,
  type Mode, type OwnerDto, type PresetDto, type StudyDto, type StudySettings,
} from './daylight';

export function DaylightDialog() {
  const nodes = useSession((s) => s.nodes);
  const [list, setList] = useState<StudyDto[] | null>(null);
  const [pre, setPre] = useState<PresetDto[]>([]);
  const [id, setId] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const shown = useDaylight((s) => s.shown);
  const close = () => useUi.setState({ dialog: null });

  useEffect(() => { void presets().then((p) => setPre(p ?? [])); }, []);
  useEffect(() => {
    let live = true;
    void studies().then((r) => {
      if (!live || !r) return;
      setList(r.studies);
      setId((was) => (was && r.studies.some((s) => s.id === was) ? was : r.studies[0]?.id ?? null));
    });
    return () => { live = false; };
  }, [nodes]);

  const study = list?.find((s) => s.id === id) ?? null;
  const make = async (preset: string) => {
    const storeyId = activeStorey()?.id ?? null;
    const r = await addStudy({ preset, storeyId });
    if (r?.id) setId(r.id);
  };
  const run = async () => {
    if (!study) return;
    setBusy(true);
    const r = await runStudy(study.id) as { cells?: number; seconds?: number } | null;
    setBusy(false);
    if (r) {
      notify(`${r.cells ?? 0} cells in ${r.seconds ?? 0} s.`);
      useDaylight.setState({ shown: study.id });
      void loadShown();
    }
  };
  const csv = async () => {
    if (!study) return;
    const r = await query<{ name: string; text: string }>('daylight.csv', { id: study.id });
    if (r) await saveFile(new TextEncoder().encode(r.text), r.name, 'text/csv');
  };
  const toggle3d = () => {
    if (!study) return;
    useDaylight.setState({ shown: shown === study.id ? null : study.id, data: null });
    void loadShown();
  };

  return (
    <div className="dialog-backdrop daylight-backdrop">
      <div className="dialog daylight-dialog" role="dialog" aria-label="Daylight studies" data-testid="daylight-dialog" onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Daylight studies</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body daylight-body">
          <p className="muted small" role="note" data-testid="daylight-notice">{NOTICE}</p>
          <div className="row">
            <select value={id ?? ''} aria-label="Daylight study" data-testid="daylight-study" onChange={(e) => setId(e.target.value)}>
              {!list?.length && <option value="">No study yet</option>}
              {list?.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
            </select>
            <select value="" aria-label="New study" data-testid="daylight-new" onChange={(e) => { if (e.target.value) void make(e.target.value); }}>
              <option value="">New study…</option>
              {pre.map((p) => <option key={p.key} value={p.key}>{p.label}</option>)}
            </select>
            {study && <button type="button" className="icon" title="Delete the study" aria-label="Delete the study" onClick={() => { void deleteStudy(study.id); if (shown === study.id) useDaylight.setState({ shown: null, data: null }); }}><Trash2 size={14} /></button>}
          </div>
          {!study && <p className="muted">A study computes sun hours, the daylight factor or the illuminance on its rooms' working planes and on faces you pick. Start one from a preset above.</p>}
          {study && <StudyForm key={study.id} study={study} />}
          {study?.result && <Results study={study} />}
        </div>
        <DialogFooter>
          <button type="button" className="btn primary" data-testid="daylight-run" disabled={busy || !study} onClick={() => void run()}><Play size={13} /> Run</button>
          <button type="button" className="btn" data-testid="daylight-show3d" disabled={!study?.result} onClick={toggle3d}>
            {shown && shown === study?.id ? <><EyeOff size={13} /> Hide in 3D</> : <><Eye size={13} /> Show in 3D</>}
          </button>
          <button type="button" className="btn" data-testid="daylight-csv" disabled={!study?.result} onClick={() => void csv()}><Download size={13} /> CSV</button>
          {busy && <span className="muted">Computing…</span>}
          <span className="grow" />
          <button type="button" className="btn" onClick={close}>Done</button>
        </DialogFooter>
      </div>
    </div>
  );
}

/** One setting written at once (one undo step). */
const set = (id: string, args: Partial<Record<keyof StudySettings | 'name', unknown>>) => void setStudy(id, args);

function Num({ id, field, value, min, max, stepBy, label, title, testid }: { id: string; field: keyof StudySettings; value: number; min: number; max: number; stepBy: number; label: string; title?: string; testid?: string }) {
  return (
    <label className="small" title={title}>{label} <input className="num" type="number" min={min} max={max} step={stepBy} defaultValue={value} key={`${field}${value}`} data-testid={testid}
      onBlur={(e) => { const v = Number(e.target.value); if (Number.isFinite(v) && v !== value) set(id, { [field]: v }); }} /></label>
  );
}

function StudyForm({ study }: { study: StudyDto }) {
  const s = study.settings;
  const nodes = useSession((x) => x.nodes);
  const selected = useUi((x) => x.selected);
  const storeys = [...nodes.values()].filter((n) => n.type === 'IfcBuildingStorey');
  const rooms = [...nodes.values()].filter((n) => n.type === 'IfcSpace');
  const scope = s.rooms.length ? 'rooms' : s.storeyId ? 'storey' : s.elements.length ? 'none' : 'all';
  const picked = selected.filter((x) => !x.includes('#'));
  const selectedRooms = picked.filter((x) => rooms.some((r) => r.id === x));
  const selectedOthers = picked.filter((x) => !rooms.some((r) => r.id === x));
  const sun = s.mode !== 'daylightFactor';
  const unit = study.unit;
  return (
    <div className="daylight-form" data-testid="daylight-form">
      <dl className="fields">
        <dt>Name</dt>
        <dd><input style={{ flex: 1 }} defaultValue={study.name} key={study.name} data-no-i18n onBlur={(e) => { if (e.target.value.trim() && e.target.value !== study.name) set(study.id, { name: e.target.value }); }} /></dd>
        <dt>Computes</dt>
        <dd><select value={s.mode} data-testid="daylight-mode" onChange={(e) => set(study.id, { mode: e.target.value as Mode })}>
          {(Object.keys(MODE_LABEL) as Mode[]).map((m) => <option key={m} value={m}>{MODE_LABEL[m]}</option>)}
        </select></dd>
        <dt>Rooms</dt>
        <dd>
          <select value={scope} data-testid="daylight-scope" onChange={(e) => {
            const v = e.target.value;
            if (v === 'all') set(study.id, { rooms: [], storeyId: null });
            else if (v === 'storey') set(study.id, { rooms: [], storeyId: s.storeyId ?? activeStorey()?.id ?? storeys[0]?.id ?? null });
            else if (v === 'rooms') { if (selectedRooms.length) set(study.id, { rooms: selectedRooms, storeyId: null }); else notify('Select the rooms first.'); }
            else set(study.id, { rooms: [], storeyId: null });
          }}>
            {!s.elements.length && <option value="all">Every room of the project</option>}
            <option value="storey">Every room of a storey</option>
            <option value="rooms">The rooms selected</option>
            {s.elements.length > 0 && <option value="none">No room (only the faces)</option>}
          </select>
          {scope === 'storey' && <select value={s.storeyId ?? ''} aria-label="Storey" onChange={(e) => set(study.id, { storeyId: e.target.value })}>
            {storeys.map((x) => <option key={x.id} value={x.id} data-no-i18n>{x.name}</option>)}
          </select>}
          {scope === 'rooms' && <span className="small" data-no-i18n> {s.rooms.length}</span>}
          {scope === 'rooms' && selectedRooms.length > 0 && <button type="button" className="btn small" onClick={() => set(study.id, { rooms: selectedRooms, storeyId: null })}>Use the rooms selected</button>}
        </dd>
        <dt>Faces of</dt>
        <dd>
          <span className="small"><span data-no-i18n>{s.elements.length}</span> <span>elements</span></span>{' '}
          <button type="button" className="btn small" data-testid="daylight-pick" disabled={!selectedOthers.length} onClick={() => set(study.id, { elements: selectedOthers })} title="The faces of the elements selected (a terrain, a facade's walls, a roof), turned up or sideways, each get a grid">Use the selection</button>
          {s.elements.length > 0 && <button type="button" className="btn small" onClick={() => set(study.id, { elements: [] })}>None</button>}
        </dd>
        {sun && <>
          <dt>Day</dt>
          <dd>
            <input type="date" defaultValue={s.date} key={`d${s.date}`} data-testid="daylight-date" onBlur={(e) => { if (e.target.value && e.target.value !== s.date) set(study.id, { date: e.target.value }); }} />
            {s.mode === 'sunHours' && <>
              <span className="small"> to </span>
              <input type="date" defaultValue={s.dateTo ?? ''} key={`t${s.dateTo}`} title="Optional: the last day of a range, each value then the mean of its days" onBlur={(e) => { if ((e.target.value || null) !== s.dateTo) set(study.id, { dateTo: e.target.value || null }); }} />
              {s.dateTo && <Num id={study.id} field="everyDays" value={s.everyDays} min={1} max={31} stepBy={1} label="every (days)" />}
            </>}
          </dd>
          <dt>Hours</dt>
          <dd>
            <input className="num" defaultValue={clock(s.from)} key={`f${s.from}`} aria-label="From" onBlur={(e) => { const v = parseClock(e.target.value); if (v != null && v !== s.from) set(study.id, { from: v }); }} />
            <span className="small"> – </span>
            <input className="num" defaultValue={clock(s.to)} key={`to${s.to}`} aria-label="To" onBlur={(e) => { const v = parseClock(e.target.value); if (v != null && v !== s.to) set(study.id, { to: v }); }} />
            <select value={s.step} aria-label="Step" onChange={(e) => set(study.id, { step: Number(e.target.value) })}>
              {[5, 10, 15].map((m) => <option key={m} value={m}>{`${m} min`}</option>)}
            </select>
          </dd>
        </>}
        <dt>Grid</dt>
        <dd>
          <select value={s.grid} aria-label="Grid" data-testid="daylight-grid" onChange={(e) => set(study.id, { grid: Number(e.target.value) })}>
            {[0.1, 0.25, 0.5, 1].map((g) => <option key={g} value={g}>{`${g * 1000} mm`}</option>)}
          </select>
          <Num id={study.id} field="workPlane" value={s.workPlane} min={0} max={2} stepBy={0.05} label="working plane (m)" title="How high over a room's floor its cells lie" />
        </dd>
        {s.mode === 'sunHours' && <>
          <dt>Glass</dt>
          <dd><label className="check-line"><input type="checkbox" style={{ width: 'auto', marginInlineEnd: 6 }} checked={s.glassBlocks} onChange={(e) => set(study.id, { glassBlocks: e.target.checked })} /> <span>Glass blocks the sun</span></label></dd>
        </>}
        {s.mode !== 'sunHours' && <>
          <dt>Rays</dt>
          <dd><select value={s.rays} aria-label="Rays" onChange={(e) => set(study.id, { rays: Number(e.target.value) })}>
            {[128, 256, 512].map((r) => <option key={r} value={r}>{`${r} per cell`}</option>)}
          </select>
          {s.mode === 'illuminance' && <label className="check-line"><input type="checkbox" style={{ width: 'auto', marginInlineEnd: 6 }} checked={s.directSun} onChange={(e) => set(study.id, { directSun: e.target.checked })} /> <span>Direct sun</span></label>}
          </dd>
          <dt>Reflectances</dt>
          <dd>
            <Num id={study.id} field="ceiling" value={s.ceiling} min={0.05} max={0.9} stepBy={0.05} label="ceiling" />
            <Num id={study.id} field="walls" value={s.walls} min={0.05} max={0.9} stepBy={0.05} label="walls" />
            <Num id={study.id} field="floor" value={s.floor} min={0.05} max={0.9} stepBy={0.05} label="floor" />
          </dd>
        </>}
        <dt>Target</dt>
        <dd>
          <label className="check-line"><input type="checkbox" style={{ width: 'auto', marginInlineEnd: 6 }} checked={s.target != null} data-testid="daylight-target-on"
            onChange={(e) => set(study.id, { target: e.target.checked ? (s.mode === 'illuminance' ? 300 : s.mode === 'daylightFactor' ? 2 : 1.5) : null })} /> <span>Pass or fail</span></label>
          {s.target != null && <>
            <Num id={study.id} field="target" value={s.target} min={0} max={100000} stepBy={s.mode === 'illuminance' ? 50 : 0.25} label={`at least (${unit})`} testid="daylight-target" />
            {s.mode === 'illuminance' && <Num id={study.id} field="timeShare" value={s.timeShare} min={1} max={100} stepBy={5} label="for (% of the daylight hours)" />}
            <Num id={study.id} field="areaShare" value={s.areaShare} min={0} max={100} stepBy={5} label="on (% of the room; 0: anywhere)" />
          </>}
          <p className="muted small">The presets' values are indicative: set your own.</p>
        </dd>
        <dt>Plans</dt>
        <dd><label className="check-line"><input type="checkbox" style={{ width: 'auto', marginInlineEnd: 6 }} checked={s.onPlans} onChange={(e) => set(study.id, { onPlans: e.target.checked })} /> <span>The map on its rooms' plans (and sheets)</span></label></dd>
      </dl>
    </div>
  );
}

function Results({ study }: { study: StudyDto }) {
  const r = study.result!;
  const unit = study.unit;
  const select = (id: string) => useUi.setState({ selected: [id], selection: id });
  return (
    <div data-testid="daylight-results">
      <p className="small muted"><span>Run on</span> <span data-no-i18n>{r.date.slice(0, 10)}</span> · <span data-no-i18n>{r.cells}</span> <span>cells</span> · <span data-no-i18n>{r.seconds}</span> <span>s</span></p>
      {study.stale && <p className="error-text" role="status" data-testid="daylight-stale">Out of date: the model or the study changed since this run. Run it again.</p>}
      {r.notes.map((n) => <p key={n} className="warn-text small">{n}</p>)}
      <div className="table-scroll">
        <table className="standards-table" data-testid="daylight-owners">
          <thead><tr><th>Room or element</th><th>Mean</th><th>Min</th><th>Max</th><th>Uniformity</th><th>Reaching</th><th>Verdict</th></tr></thead>
          <tbody>
            {r.owners.map((o: OwnerDto) => (
              <tr key={o.id} data-testid="daylight-owner-row">
                <td><button type="button" className="link" onClick={() => select(o.id)} data-no-i18n>{o.name}</button>
                  {o.light && <div className="muted small" title="BRE split flux: IRC = τ W / (A (1 − R)) · (39 Rfw + 5 Rcw)" data-no-i18n>{`W ${o.light.windowArea.toFixed(2)} m² · τ ${o.light.vlt.toFixed(2)} · R ${o.light.average.toFixed(2)} · IRC ${o.light.irc.toFixed(2)} %`}</div>}
                </td>
                <td data-no-i18n>{figure(o.mean, unit)}</td><td data-no-i18n>{figure(o.min, unit)}</td><td data-no-i18n>{figure(o.max, unit)}</td>
                <td data-no-i18n>{o.uniformity != null ? o.uniformity.toFixed(2) : '–'}</td>
                <td data-no-i18n>{o.reach != null ? `${o.reach} %` : '–'}</td>
                <td className={o.pass === false ? 'warn-text' : o.pass ? 'cde-ok' : undefined}>{o.pass == null ? '–' : o.pass ? 'Pass' : 'Fail'}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
