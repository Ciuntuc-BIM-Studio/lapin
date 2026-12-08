/**
 * A custom coordinate system in the Location dialog (forum topic 427): given by a PROJ string or by its parameters (the
 * projections the engine computes), checked by the engine (what it reads, a known point's eastings and northings, or why it
 * cannot), made the project's (one undo step) and kept in the user's library as a `.lapincrs` file.
 */

import { useEffect, useState } from 'react';
import { execute, query } from '../../engine/session';
import { NumberField } from '../../shell/cells';
import { keepComputerFile } from '../../platform/libraries';
import { notify } from '../../app/store';
import { CRS_EXT, crsFile, ELLIPSOIDS, paramsFromCheck, projFromParams, type CrsCheck, type CrsKind, type CrsParams } from './crs';

const KINDS: [CrsKind, string][] = [
  ['tmerc', 'Transverse Mercator'], ['utm', 'UTM'], ['sterea', 'Oblique Stereographic'], ['lcc', 'Lambert Conic Conformal'], ['merc', 'Mercator'],
];
const SHIFT = ['dx', 'dy', 'dz', 'rx', 'ry', 'rz', 'ds'];
const SHIFT_UNIT = ['m', 'm', 'm', '″', '″', '″', 'ppm'];

export function CustomCrs({ proj, name, place }: { proj: string | null; name: string | null; place: { lat?: number; lon?: number } }) {
  const [by, setBy] = useState<'proj' | 'params'>('proj');
  const [text, setText] = useState(proj ?? '');
  const [label, setLabel] = useState(name ?? '');
  const [p, setP] = useState<CrsParams>({ kind: 'tmerc', ellps: 'GRS80', lat0: 0, lon0: 0, k: 1, x0: 500000, y0: 0 });
  const [shift, setShift] = useState<(number | null)[]>(Array(7).fill(null));
  const [lat, setLat] = useState<number | null>(place.lat ?? null);
  const [lon, setLon] = useState<number | null>(place.lon ?? null);
  const [check, setCheck] = useState<CrsCheck | null>(null);

  // The parameters' shift: three values, seven, or none.
  const given = shift.map((v) => v ?? 0);
  const towgs84 = shift.slice(3).some((v) => v != null) ? given : shift.slice(0, 3).some((v) => v != null) ? given.slice(0, 3) : undefined;
  const current = by === 'proj' ? text.trim() : projFromParams({ ...p, towgs84 });

  useEffect(() => {
    let live = true;
    if (!current) { setCheck(null); return; }
    const t = setTimeout(() => {
      void query<CrsCheck>('geo.crs', { crs: current, ...(lat != null && lon != null ? { lat, lon } : {}) }).then((r) => { if (live) setCheck(r); });
    }, 250);
    return () => { live = false; clearTimeout(t); };
  }, [current, lat, lon]);

  const toParams = () => {
    const back = check && !check.error ? paramsFromCheck(check) : null;
    if (back) {
      setP(back);
      const t = back.towgs84 ?? [];
      setShift(SHIFT.map((_, i) => (t.length ? t[i] ?? 0 : null)));
    }
    setBy('params');
  };
  const ok = !!check && !check.error && !!current;
  const use = () => void execute('project.location', { crs: current, crsName: label.trim() || null });
  const keep = async () => {
    const n = label.trim() || 'Custom coordinate system';
    await keepComputerFile(CRS_EXT, n, crsFile(n, check?.proj ?? current));
    notify('Kept in your library, for every project.');
  };
  const num = (key: keyof CrsParams, labelText: string, suffix?: string) => (
    <label className="row"><span className="muted small loc-label">{labelText}</span>
      <NumberField value={p[key] as number | undefined} suffix={suffix} onCommit={(v) => setP({ ...p, [key]: v ?? undefined })} />
    </label>
  );

  return (
    <div data-field="custom-crs" className="loc-custom">
      <label className="row"><span className="muted small loc-label">Name</span>
        <input type="text" data-field="custom-crs-name" value={label} placeholder="GGRS87 / Greek Grid" onChange={(e) => setLabel(e.target.value)} />
      </label>
      <div className="row small">
        <label><input type="radio" checked={by === 'proj'} onChange={() => setBy('proj')} /> PROJ string</label>
        <label><input type="radio" checked={by === 'params'} onChange={toParams} /> Parameters</label>
      </div>
      {by === 'proj'
        ? <textarea data-field="custom-crs-proj" rows={3} spellCheck={false} value={text} placeholder="+proj=tmerc +lat_0=0 +lon_0=24 +k=0.9996 +x_0=500000 +y_0=0 +ellps=GRS80 +towgs84=-199.87,74.79,246.62,0,0,0,0 +units=m"
            title="The projections Lapin computes: tmerc, utm, sterea, lcc, merc; an ellipsoid; +towgs84 with 3 or 7 values. Grid files (+nadgrids) are not read."
            onChange={(e) => setText(e.target.value)} />
        : <>
          <label className="row"><span className="muted small loc-label">Projection</span>
            <select data-field="custom-crs-kind" value={p.kind} onChange={(e) => setP({ ...p, kind: e.target.value as CrsKind })}>
              {KINDS.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
            </select>
          </label>
          <label className="row"><span className="muted small loc-label">Ellipsoid</span>
            <select data-field="custom-crs-ellps" value={p.ellps} onChange={(e) => setP({ ...p, ellps: e.target.value })}>
              {ELLIPSOIDS.map(([k, l]) => <option key={k} value={k} data-no-i18n>{l}</option>)}
            </select>
          </label>
          {p.kind === 'utm'
            ? <>
              {num('zone', 'Zone')}
              <label className="row"><input type="checkbox" checked={!!p.south} onChange={(e) => setP({ ...p, south: e.target.checked })} /> Southern hemisphere</label>
            </>
            : <>
              {p.kind !== 'merc' && num('lat0', 'Latitude of origin', '°')}
              {num('lon0', 'Central meridian', '°')}
              {p.kind === 'lcc' && <>{num('lat1', 'First standard parallel', '°')}{num('lat2', 'Second standard parallel', '°')}</>}
              {num('k', 'Scale factor')}
              {num('x0', 'False easting', 'm')}
              {num('y0', 'False northing', 'm')}
            </>}
          <p className="muted small">Shift to WGS 84 (3 or 7 values; empty: none)</p>
          <div className="row small" data-field="custom-crs-towgs84">
            {SHIFT.map((k, i) => (
              <label key={k} className="row"><span className="muted small" data-no-i18n>{k}</span>
                <NumberField value={shift[i]} suffix={SHIFT_UNIT[i]} blank onCommit={(v) => setShift(shift.map((s, j) => (j === i ? v : s)))} />
              </label>
            ))}
          </div>
        </>}
      <p className="muted small">Check a known point (WGS 84)</p>
      <div className="row">
        <label className="row"><span className="muted small">Latitude</span><NumberField value={lat} suffix="°" blank onCommit={setLat} /></label>
        <label className="row"><span className="muted small">Longitude</span><NumberField value={lon} suffix="°" blank onCommit={setLon} /></label>
      </div>
      {check?.error && <p className="error-text small" role="alert" data-field="custom-crs-error">{check.error}</p>}
      {ok && <p className="muted small" data-field="custom-crs-check"><span>{check.projection}</span>{check.e != null && check.n != null && <span data-no-i18n>{` · E ${check.e.toFixed(3)} N ${check.n.toFixed(3)}`}</span>}</p>}
      <div className="row">
        <button type="button" className="btn primary" disabled={!ok} onClick={use}>Use for the project</button>
        <button type="button" className="btn" disabled={!ok} onClick={() => void keep()}>Keep in my library</button>
      </div>
    </div>
  );
}

/** Whether the project's system is a custom one (its id a PROJ string). */
export const isCustomCrs = (crs: string | null | undefined): crs is string => !!crs && crs.trim().startsWith('+');
