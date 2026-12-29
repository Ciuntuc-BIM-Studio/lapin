/**
 * Terrain from points (TP; in-app report #378): the known points typed or pasted, one a line, or a survey file opened into the
 * same box, read as the engine reads them (surveyPoints.ts); the surveyed elevation of the project's ±0.00, the lowest point
 * rounded down suggested; one undo step (`civil.addTerrain`). Before, TP opened a file picker only, so points known by hand
 * could not be given at all, and a survey whose points are named (P1, ST12) was refused as having no points.
 */

import { useMemo, useState } from 'react';
import { Dialog } from '../../shell/Dialog';
import { notify, useUi } from '../../app/store';
import { execute } from '../../engine/session';
import { formatLength, levelUnit, unitName } from '../../engine/unitsStore';
import { tp } from '../../viewport/cad/prompts';
import { SURVEY, pickText } from './survey';
import { datumOf, hasSpacedDecimalComma, lowestElevation, surveyPoints } from './surveyPoints';

const EXAMPLE = '0 0 100.50\n20 0 101.20\n20 15 102.00\n0 15 100.80';

export function TerrainPointsDialog() {
  const close = () => useUi.setState({ dialog: null });
  const [text, setText] = useState('');
  const [name, setName] = useState('');
  const [datum, setDatum] = useState('');
  const [busy, setBusy] = useState(false);
  const points = useMemo(() => surveyPoints(text), [text]);
  const low = lowestElevation(points);
  const suggested = low == null ? '' : formatLength(low, levelUnit());
  const open = () => void pickText(SURVEY).then((file) => {
    if (!file) return;
    setText(file.text);
    setName(file.name);
  });
  const create = async () => {
    if (points.length < 3 || low == null) return;
    const d = datumOf(datum, low);
    if (d === null) { notify('That elevation does not read: type a number in the project\'s unit (empty: the suggested one).'); return; }
    setBusy(true);
    const storeyId = useUi.getState().storeyId;
    const r = await execute('civil.addTerrain', { text, name: name.trim() || 'Terrain', datum: d, ...(storeyId ? { storeyId } : {}) }) as { points: number } | null;
    setBusy(false);
    if (!r) return;
    notify(`Terrain created from ${r.points} points.`);
    close();
  };
  return (
    <Dialog title="Terrain from points" onClose={close} testId="terrain-points" className="terrain-points"
      footer={<>
        <button type="button" className="btn" onClick={close}>Cancel</button>
        <button type="button" className="btn primary" data-testid="terrain-points-create" disabled={busy || points.length < 3} onClick={() => void create()}>Create terrain</button>
      </>}>
      <p className="muted small">One point a line, in metres: x y z, or a survey&apos;s number (or name) northing easting elevation. Type them, paste them from a spreadsheet, or open a survey file (.csv, .txt, .xyz, .pts).</p>
      <textarea rows={10} style={{ width: '100%', fontFamily: 'monospace' }} value={text} placeholder={EXAMPLE} spellCheck={false}
        data-testid="terrain-points-text" aria-label="Points" onChange={(e) => setText(e.target.value)} autoFocus />
      <div className="row" style={{ justifyContent: 'space-between', alignItems: 'center', gap: 8 }}>
        <button type="button" className="btn" data-testid="terrain-points-file" onClick={open}>Open a survey file…</button>
        <span className="muted small" data-testid="terrain-points-count">
          {points.length === 0 ? 'No points read yet.' : points.length < 3 ? 'A terrain needs at least three points.' : tp('{0} points read', String(points.length))}
        </span>
      </div>
      {hasSpacedDecimalComma(text) && <p className="muted small" role="alert" data-testid="terrain-points-comma">A comma between digits with spaces around (like 0 0 100,50) is read as two numbers. Use a point for decimals, or put ; between the fields.</p>}
      <dl className="fields">
        <dt>Name</dt>
        <dd><input type="text" value={name} placeholder="Terrain" onChange={(e) => setName(e.target.value)} data-testid="terrain-points-name" /></dd>
        <dt title="The elevation of the survey that is the project's ±0.00; empty: the lowest point rounded down to the metre">{tp('Elevation of ±0.00 ({0})', unitName(levelUnit()))}</dt>
        <dd><input type="text" value={datum} placeholder={suggested} onChange={(e) => setDatum(e.target.value)} data-testid="terrain-points-datum" /></dd>
      </dl>
    </Dialog>
  );
}
