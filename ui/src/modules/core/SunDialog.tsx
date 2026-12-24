/**
 * View → Sun and shadows (docs/plan-visualisation.md, stage 1): the 3D view lit by the
 * sun of the project's place on a day at an hour, with its shadows; the hour
 * slid or played through the day.
 */

import { backdropClose } from '../../shell/Dialog';
import { useEffect, useState } from 'react';
import { Pause, Play, X } from 'lucide-react';
import { useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { SUN_KEPT } from '../../shell/settingsScope';
import { projectProps, sunDefaultsOf } from '../../viewport/view3dLook';
import { applySun, flushSun, hourText, setSun, today, useSun, type SunInfo } from './sun';
import { SkyFields } from './SkyFields';

const year = new Date().getFullYear();
export const SUN_DAYS: [string, string][] = [[`${year}-03-21`, 'Equinox (21 March)'], [`${year}-06-21`, 'Summer solstice (21 June)'], [`${year}-12-21`, 'Winter solstice (21 December)']];

/** The day and hour, and where the sun is then; shared with the urban module's sun study. */
export function SunFields() {
  const st = useSun();
  const [info, setInfo] = useState<SunInfo | null>(null);
  useEffect(() => { void applySun().then(setInfo); }, [st.on, st.date, st.hour]);
  // Playing: a quarter of an hour every eighth of a second, from 6:00 to 20:00, round again; the hours are only drawn, the hour
  // it stops at is kept with the view (one undo step).
  useEffect(() => {
    if (!st.playing) return;
    const t = setInterval(() => { const h = useSun.getState().hour + 0.25; setSun({ hour: h > 20 ? 6 : h }, { keep: false }); }, 125);
    return () => { clearInterval(t); setSun({ hour: useSun.getState().hour }); };
  }, [st.playing]);
  return (
    <>
      <label className="row"><input type="checkbox" checked={st.on} onChange={(e) => { setSun({ on: e.target.checked, playing: e.target.checked && st.playing }); if (e.target.checked) useUi.setState({ view: '3d' }); }} /> The sun lights the 3D view, with its shadows</label>
      <dl className="fields" style={{ marginTop: 8 }}>
        <dt>Day</dt>
        <dd className="row" style={{ flexWrap: 'wrap', gap: 6 }}>
          <input type="date" value={st.date} onChange={(e) => setSun({ date: e.target.value || today() })} style={{ width: 150 }} />
          {SUN_DAYS.map(([d, label]) => <button key={d} type="button" className="btn small" title={label} onClick={() => setSun({ date: d })}>{label.split(' (')[0]}</button>)}
        </dd>
        <dt>Hour</dt>
        <dd className="row">
          <input type="range" min={0} max={23.75} step={0.25} value={st.hour} onChange={(e) => setSun({ hour: Number(e.target.value) })} style={{ flex: 1 }} aria-label="Hour" />
          <span className="num" style={{ width: 48 }}>{hourText(st.hour)}</span>
          <button type="button" className="icon" title={st.playing ? 'Stop' : 'Play the day'} aria-label={st.playing ? 'Stop' : 'Play the day'} onClick={() => setSun({ playing: !st.playing, on: true })}>{st.playing ? <Pause size={14} /> : <Play size={14} />}</button>
        </dd>
        {info && <>
          <dt>The sun</dt>
          <dd>{info.altitude > 0 ? `${info.altitude.toFixed(1)}° above the horizon, ${info.azimuth.toFixed(0)}° from north` : info.altitude > -6 ? 'below the horizon (dusk)' : 'below the horizon (night)'}</dd>
          <dt>Place</dt>
          <dd>{`${info.lat.toFixed(4)}° N, ${info.lon.toFixed(4)}° E`}{!info.placeKnown && <span className="error-text" style={{ display: 'block' }}>Bucharest: the project has no coordinate system and survey point (Manage → Location)</span>}</dd>
          <dt>Time zone</dt>
          <dd>{`UTC${info.utcOffset >= 0 ? '+' : ''}${info.utcOffset}`}</dd>
          {info.summerTime && <><dt>Summer time</dt><dd>the European rule</dd></>}
        </>}
      </dl>
    </>
  );
}

export function SunDialog() {
  const close = () => { flushSun(); useUi.setState({ dialog: null }); };
  const viewName = useUi((s) => s.view3dId);
  const name = useSession((s) => (viewName ? s.nodes.get(viewName)?.name : null)) ?? '3D';
  const asDefaults = () => { const s = useSun.getState(); void execute('project.setSunDefaults', { date: s.date, hour: s.hour }); };
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog" role="dialog" aria-label="Sun and shadows" style={{ width: 'min(620px, 94vw)' }} onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Sun and shadows</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small" data-testid="sun-view"><span>{SUN_KEPT}</span>{' '}<strong data-no-i18n>{name}</strong></p>
          <SunFields />
          <p className="row" style={{ gap: 6, flexWrap: 'wrap' }}>
            <button type="button" className="btn small" data-field="sun-as-defaults" title="New 3D views, and those that never chose, show this day and hour" onClick={asDefaults}>Make these the project’s defaults</button>
            <button type="button" className="btn small" data-field="sun-defaults" onClick={() => useUi.setState({ dialog: 'sunDefaults' })}>Project defaults…</button>
          </p>
          <p className="muted small">The medium and realistic views (View → Display quality) always have a sun: this day and hour.</p>
          <p className="muted small">After sunset they show the night: the sky darkens, the exposure opens and the light fixtures light the rooms.</p>
          <SkyFields />
        </div>
        <footer className="dialog-foot"><span className="grow" /><button type="button" className="btn primary" onClick={close}>Done</button></footer>
      </div>
    </div>
  );
}

/** "14:30" as hours (14.5), to the quarter; null when it is not a time. */
export function hourOfTime(v: string): number | null {
  const m = /^(\d{1,2}):(\d{2})$/.exec(v);
  if (!m) return null;
  const h = Number(m[1]) + Number(m[2]) / 60;
  return h >= 0 && h < 24 ? Math.min(23.75, Math.round(h * 4) / 4) : null;
}

/**
 * Project settings → Project → Sun defaults (T3 step 4b, decision 2631): the day and hour a 3D view shows when it says none,
 * kept in the project (`project.setSunDefaults`, one undo step). Empty: today, at 14:00, as before. The place is the project's
 * location (Manage → Location).
 */
export function SunDefaultsDialog() {
  const close = () => useUi.setState({ dialog: null });
  const d = sunDefaultsOf(useSession((s) => projectProps(s.nodes)));
  const set = (args: Record<string, unknown>) => void execute('project.setSunDefaults', args);
  return (
    <div className="dialog-backdrop" onMouseDown={backdropClose(close)}>
      <div className="dialog" role="dialog" aria-label="Sun defaults" data-testid="sun-defaults" style={{ width: 'min(560px, 94vw)' }} onClick={(e) => e.stopPropagation()}>
        <header className="dialog-head"><span className="panel-title">Sun defaults</span><button type="button" className="icon" onClick={close} title="Close" aria-label="Close"><X size={15} /></button></header>
        <div className="dialog-body">
          <p className="muted small">The day and hour a 3D view shows when it has not chosen its own (View → Sun and shadows). Each 3D view keeps its own sun.</p>
          <dl className="fields">
            <dt>Day</dt>
            <dd className="row" style={{ flexWrap: 'wrap', gap: 6 }}>
              <input type="date" value={d.date ?? ''} onChange={(e) => set({ date: e.target.value || null })} style={{ width: 150 }} aria-label="Day" data-field="sun-default-date" />
              {SUN_DAYS.map(([day, label]) => <button key={day} type="button" className="btn small" title={label} onClick={() => set({ date: day })}>{label.split(' (')[0]}</button>)}
              {d.date && <button type="button" className="btn small" onClick={() => set({ date: null })}>Today</button>}
              {!d.date && <span className="muted small">Today</span>}
            </dd>
            <dt>Hour</dt>
            <dd className="row">
              <input type="time" step={900} value={hourText(d.hour ?? 14)} onChange={(e) => { const h = hourOfTime(e.target.value); if (h != null) set({ hour: h }); }} aria-label="Hour" data-field="sun-default-hour" />
              {d.hour != null && d.hour !== 14 && <button type="button" className="btn small" data-no-i18n onClick={() => set({ hour: null })}>14:00</button>}
            </dd>
          </dl>
          <p className="muted small">The place is the project’s: Manage → Location.</p>
        </div>
        <footer className="dialog-foot"><span className="grow" /><button type="button" className="btn primary" onClick={close}>Done</button></footer>
      </div>
    </div>
  );
}
