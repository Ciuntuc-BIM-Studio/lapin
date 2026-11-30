/**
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
