/**
 * The Beam tool's top offset and the Column tool's base offset (a tester's report #185).
 *
 * The Beam tool's top offset (a tester's report #185): where the beam's top stands from the top of its level (the level
 * above starts there), set before placing and sent with the beam as the Properties panel's "Top offset" keeps it (0 puts
 * the top there, a negative value lowers it). Kept on this computer like the strip footing's choice.
 */

import { create } from 'zustand';
import { LengthCell } from '../../shell/cells';

const KEY = 'lapin.beam.topOffset';

function read(): number {
  try { const v = JSON.parse(localStorage.getItem(KEY) ?? 'null'); if (typeof v === 'number' && Number.isFinite(v)) return v; } catch { /* the default */ }
  return 0;
}

export const useBeamPrefs = create<{ topOffset: number }>(() => ({ topOffset: read() }));

export function setBeamTopOffset(metres: number | null): void {
  const v = typeof metres === 'number' && Number.isFinite(metres) ? metres : 0;
  try { localStorage.setItem(KEY, JSON.stringify(v)); } catch { /* kept for this session only */ }
  useBeamPrefs.setState({ topOffset: v });
}

/** What addBeam is asked besides the points: the top offset when it is not 0. */
export const beamArgs = (): Record<string, unknown> => { const { topOffset } = useBeamPrefs.getState(); return topOffset ? { topOffset } : {}; };

/** The field in the Beam tool's bar. */
export function BeamOffsetOption() {
  const { topOffset } = useBeamPrefs();
  return (
    <label className={`cad-layer${topOffset ? ' on' : ''}`} style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
      title="Where the top of the beam stands from the top of its level (where the level above starts): 0 puts it there, a negative offset lowers it. The same as the Top offset in Properties, set before placing.">
      <span>Top offset</span>
      <LengthCell metres={topOffset} onCommit={setBeamTopOffset} />
    </label>
  );
}

const COLUMN_KEY = 'lapin.column.baseOffset';

function readColumn(): number {
  try { const v = JSON.parse(localStorage.getItem(COLUMN_KEY) ?? 'null'); if (typeof v === 'number' && Number.isFinite(v)) return v; } catch { /* the default */ }
  return 0;
}

/**
 * The Column tool's base offset: where the column's base stands from its level, as the Properties panel's "Base offset"
 * keeps it (0 stands it on the level, a negative value lowers it). Kept on this computer like the beam's.
 */
export const useColumnPrefs = create<{ baseOffset: number }>(() => ({ baseOffset: readColumn() }));

export function setColumnBaseOffset(metres: number | null): void {
  const v = typeof metres === 'number' && Number.isFinite(metres) ? metres : 0;
  try { localStorage.setItem(COLUMN_KEY, JSON.stringify(v)); } catch { /* kept for this session only */ }
  useColumnPrefs.setState({ baseOffset: v });
}

/** What addColumn is asked besides the point: the base offset when it is not 0. */
export const columnArgs = (): Record<string, unknown> => { const { baseOffset } = useColumnPrefs.getState(); return baseOffset ? { baseOffset } : {}; };

/** The field in the Column tool's bar. */
export function ColumnOffsetOption() {
  const { baseOffset } = useColumnPrefs();
  return (
    <label className={`cad-layer${baseOffset ? ' on' : ''}`} style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
      title="Where the base of the column stands from its level: 0 stands it on the level, a negative offset lowers it. The same as the Base offset in Properties, set before placing.">
      <span>Base offset</span>
      <LengthCell metres={baseOffset} onCommit={setColumnBaseOffset} />
    </label>
  );
}
