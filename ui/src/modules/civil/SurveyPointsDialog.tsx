/**
 * Survey points (issue #293, step 3): every point the selected terrain was surveyed by, with its precision, turned off and on by
 * its tick, or all those less precise in height than a limit at once. Each change is one undo step and the surface follows it.
 */

import { useCallback, useEffect, useState } from 'react';
import { Dialog } from '../../shell/Dialog';
import { phrase } from '../../shell/prompts';
import { notify, useUi } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import { pastLimit, rowsInSight, typedNumber, type SurveyTable } from './surveyTable';

const ROW = 24;
const TALL = 380;
const metres = (v: number | undefined) => (v === undefined ? '' : v.toFixed(3));

export function SurveyPointsDialog() {
  const version = useSession((s) => s.version);
  // The terrain Properties showed when it was opened (the last one selected), whatever is selected meanwhile.
  const [id] = useState(() => useUi.getState().selection);
  const [table, setTable] = useState<SurveyTable | null>(null);
  const [limit, setLimit] = useState('');
  const [scrolled, setScrolled] = useState(0);
  // A change goes by the rows' numbers, so none is made on a table not read again since the last one.
  const [writing, setWriting] = useState(false);
  const read = useCallback(() => query<SurveyTable>('civil.surveyPoints', { id }), [id]);
  useEffect(() => {
    let live = true;
    void read().then((r) => { if (live) setTable(r ?? null); });
    return () => { live = false; };
  }, [version, read]);
  const close = () => useUi.setState({ dialog: null });
  const send = async (args: { on?: number[]; off?: number[]; maxSigmaZ?: number }) => {
    setWriting(true);
    try {
      const r = await execute('civil.setSurveyPoints', { id, ...args }) as { held: number } | null;
      if (r && r.held > 0) notify(phrase('Less precise, but on a line that holds the surface, so left in it: {n}.', { n: r.held }));
      setTable(await read() ?? null);
    } finally { setWriting(false); }
  };
  const editable = useSession((s) => (id ? s.nodes.get(id)?.editable : false)) ?? false;
  const points = table?.points ?? [];
  const typed = typedNumber(limit);
  const past = pastLimit(points, typed);
  const ready = editable && table !== null && !writing;
  const turnOff = () => { if (ready && typed !== null && past > 0) void send({ maxSigmaZ: typed }); };
  const { from, to } = rowsInSight(points.length, scrolled, TALL, ROW);
  return (
    <Dialog title="Survey points" onClose={close} testId="survey-points" style={{ width: 760, maxWidth: '95vw' }}
      footer={<button type="button" className="btn primary" onClick={close}>Close</button>}>
      <p className="muted small">The points this terrain was surveyed by. One turned off leaves the surface and stays in this table; turned on again, it comes back as surveyed. The points of a line hold the surface: they change with the line.</p>
      <div className="row" style={{ alignItems: 'center', gap: 8, marginBottom: 6 }}>
        <label style={{ display: 'flex', gap: 6, alignItems: 'center' }}>
          <span>Less precise in height than (m)</span>
          <input type="text" inputMode="decimal" value={limit} disabled={!ready} style={{ width: 70 }} data-field="survey-points-limit" data-enter="own"
            onChange={(e) => setLimit(e.target.value)} onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); e.stopPropagation(); turnOff(); } }} />
        </label>
        <button type="button" className="btn" disabled={!ready || past === 0} data-field="survey-points-limit-off" onClick={turnOff}><span>Turn off</span>{past > 0 && <span data-no-i18n> ({past})</span>}</button>
        <span className="muted small" style={{ marginInlineStart: 'auto' }} data-testid="survey-points-count" data-no-i18n>{table && phrase('{on} of {all} in the surface', { on: points.filter((p) => p.on).length, all: points.length })}</span>
      </div>
      <div style={{ maxHeight: TALL, overflow: 'auto' }} onScroll={(e) => setScrolled(e.currentTarget.scrollTop)}>
        <table style={{ width: '100%', whiteSpace: 'nowrap' }}>
          <thead><tr>
            <th aria-label="In the surface" />
            <th>Point</th><th>Code</th>
            {table?.map === false ? <><th data-no-i18n>X</th><th data-no-i18n>Y</th></> : <><th>Easting</th><th>Northing</th></>}
            <th>Elevation</th><th>Precision in plan (m)</th><th>Precision in height (m)</th>
          </tr></thead>
          <tbody>
            {from > 0 && <tr aria-hidden style={{ height: from * ROW }}><td colSpan={8} /></tr>}
            {points.slice(from, to).map((p) => (
              <tr key={p.index} data-point={p.name} className={p.on ? undefined : 'muted'} style={{ height: ROW }}>
                <td title={p.line === undefined ? undefined : phrase('On the line {line}, which holds the surface', { line: p.line })}>
                  <input type="checkbox" checked={p.on} disabled={!ready || p.line !== undefined} aria-label={p.name} data-no-i18n
                    onChange={() => void send(p.on ? { off: [p.index] } : { on: [p.index] })} />
                </td>
                <td data-no-i18n>{p.name}</td><td data-no-i18n>{p.code}</td>
                <td data-no-i18n>{metres(p.e)}</td><td data-no-i18n>{metres(p.n)}</td>
                <td data-no-i18n title={p.edited === undefined ? undefined : phrase('Changed since the survey: {z} in the surface', { z: metres(p.edited) })}>{metres(p.z)}{p.edited !== undefined && ' *'}</td>
                <td data-no-i18n>{metres(p.sigmaH)}</td>
                <td><span data-no-i18n>{metres(p.sigmaZ)}</span>{p.float && <> <span className="muted small">not fixed</span></>}</td>
              </tr>
            ))}
            {to < points.length && <tr aria-hidden style={{ height: (points.length - to) * ROW }}><td colSpan={8} /></tr>}
          </tbody>
        </table>
      </div>
    </Dialog>
  );
}
