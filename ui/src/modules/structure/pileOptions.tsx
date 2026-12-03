/**
 * The pile tools' choices (decision 1018), kept on this computer like the beam's top offset: the Pile tool's top offset (used
 * only where no footing is over the point), the Pile cap tool's piles along × across and its depth, and the pattern Piles
 * under footings last put under each footing.
 */

import { create } from 'zustand';
import { LengthCell, NumberField } from '../../shell/cells';
import { pileCapArgs, type CapPrefs } from './piles';

const KEY = 'lapin.piles';

interface PilePrefs extends CapPrefs { topOffset: number; underColumns: number; underRows: number }
const DEFAULTS: PilePrefs = { topOffset: 0, columns: 2, rows: 2, depth: 0.8, underColumns: 1, underRows: 1 };

function read(): PilePrefs {
  try {
    const v = JSON.parse(localStorage.getItem(KEY) ?? 'null') as Partial<PilePrefs> | null;
    if (v && typeof v === 'object') {
      const o = { ...DEFAULTS };
      for (const k of Object.keys(DEFAULTS) as (keyof PilePrefs)[]) if (typeof v[k] === 'number' && Number.isFinite(v[k])) o[k] = v[k]!;
      return o;
    }
  } catch { /* the defaults */ }
  return { ...DEFAULTS };
}

export const usePilePrefs = create<PilePrefs>(() => read());

export function setPilePrefs(p: Partial<PilePrefs>): void {
  usePilePrefs.setState(p);
  try { localStorage.setItem(KEY, JSON.stringify(usePilePrefs.getState())); } catch { /* kept for this session only */ }
}

/** What addPile is asked besides the point: the top offset when it is not 0. */
export const pileArgs = (): Record<string, unknown> => { const { topOffset } = usePilePrefs.getState(); return topOffset ? { topOffset } : {}; };
/** What addPileCap is asked besides the point. */
export const capArgs = (): Record<string, unknown> => pileCapArgs(usePilePrefs.getState());

/** The Pile tool's top offset. */
export function PileOffsetOption() {
  const { topOffset } = usePilePrefs();
  return (
    <label className={`cad-layer${topOffset ? ' on' : ''}`} style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
      title="A pile under a footing carries it: its head goes into the footing. Where no footing is over the point, its top stands this far from its level.">
      <span>Top offset (no footing)</span>
      <LengthCell metres={topOffset} onCommit={(m) => setPilePrefs({ topOffset: m ?? 0 })} />
    </label>
  );
}

/** The Pile cap tool's piles along × across and the cap's depth. */
export function PileCapOption() {
  const { columns, rows, depth } = usePilePrefs();
  return (
    <>
      <label className="cad-layer on" style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }} title="Piles along the cap × across it">
        <span>Piles</span>
        <NumberField value={columns} min={1} max={20} integer testId="pile-cap-columns" style={{ width: 40 }} onCommit={(n) => { if (n != null) setPilePrefs({ columns: n }); }} />
        <span>×</span>
        <NumberField value={rows} min={1} max={20} integer testId="pile-cap-rows" style={{ width: 40 }} onCommit={(n) => { if (n != null) setPilePrefs({ rows: n }); }} />
      </label>
      <label className="cad-layer on" style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }} title="The pile cap's depth, its top on the level">
        <span>Cap depth</span>
        <LengthCell metres={depth} onCommit={(m) => { if (m != null && m > 0) setPilePrefs({ depth: m }); }} />
      </label>
    </>
  );
}
