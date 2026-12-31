/** What the MEP tools work with: the current system, how new runs are drawn, the run end a Connect is holding. */

import { create } from 'zustand';

export type Plane = 'floor' | 'ceiling' | 'wall';

interface MepPrefs {
  /** The system new nodes and runs go in (null: the first that fits, made if none). */
  systemId: string | null;
  /** New runs: paired or single (null: the system's default). */
  pair: boolean | null;
  /** New runs: the plane they run in (null: the system's default). */
  plane: Plane | null;
  /** New runs: an elevation of their own above the storey (m), over the plane; null: the plane's. */
  elevation: number | null;
  /** Runs drawn with no laying rules to follow keep their legs square to the plan's axes. */
  square: boolean;
  /** New runs go straight from port to port, without dropping to their plane at the ends (forum topic 451). */
  direct: boolean;
  /** Connect: the run end picked first, waiting for what it joins. */
  pending: { runId: string; end: 'start' | 'end' } | null;
  /** A gas main: how far to the left of the line it follows (m; right when negative), and its cover (m). */
  mainOffset: number;
  mainDepth: number;
  /** Service connection: the main picked first, waiting for the meter box. */
  pendingMain: string | null;
  /** Whose open-end marks the plans show (report #285). */
  openMarks: OpenMarks;
  /** The 3D views write each port's name beside it (forum topic 451, item 6). */
  portNames: boolean;
}

export const useMep = create<MepPrefs>(() => ({ systemId: null, pair: null, plane: null, elevation: null, square: true, direct: false, pending: null, mainOffset: 1, mainDepth: 0.9, pendingMain: null, openMarks: readOpenMarks(), portNames: readPortNames() }));

export const setMep = (patch: Partial<MepPrefs>): void => useMep.setState(patch);

/** What a new run takes from the Run tool's bar beyond its heights: paired or single, straight from port to port. */
export const runFlags = (p: Pick<MepPrefs, 'pair' | 'direct'>): { pair?: boolean; direct?: true } => ({
  ...(p.pair != null ? { pair: p.pair } : {}), ...(p.direct ? { direct: true as const } : {}),
});

const MARKS_KEY = 'lapin.mep.openMarks';
/** Whose open-end marks a plan shows (in-app report #285): the system being edited only, or every system in a plan of the MEP discipline. */
export type OpenMarks = 'edited' | 'all';

/** The choice kept on this machine; the edited system's own marks are the default, so other systems' unfinished work does not clutter every plan. */
export function readOpenMarks(): OpenMarks {
  try { return localStorage.getItem(MARKS_KEY) === 'all' ? 'all' : 'edited'; } catch { return 'edited'; }
}
export function writeOpenMarks(m: OpenMarks): void {
  try { localStorage.setItem(MARKS_KEY, m); } catch { /* a convenience only */ }
}

const PORT_NAMES_KEY = 'lapin.mep.portNames';
/** Whether the 3D views write the ports' names, as chosen on this machine (off by default). */
export function readPortNames(): boolean {
  try { return localStorage.getItem(PORT_NAMES_KEY) === '1'; } catch { return false; }
}
export function writePortNames(on: boolean): void {
  try { localStorage.setItem(PORT_NAMES_KEY, on ? '1' : '0'); } catch { /* a convenience only */ }
}

/** Whether a plan draws open-end marks: while a system is edited (its own), or with "all" in a plan of the MEP discipline. */
export function marksShown(marks: OpenMarks, edited: string | null, discipline: unknown): boolean {
  return !!edited || (marks === 'all' && String(discipline ?? '').toLowerCase() === 'mep');
}
