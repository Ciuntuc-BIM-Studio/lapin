/** The design checks as the interface holds them (docs/plan-fem.md §12.7): what analysis.checks and analysis.walls said for the last run, and whether the model is coloured by utilisation. Derived, never saved: a new run asks again. */

import { create } from 'zustand';
import { query } from '../../engine/session';
import { useResults } from './useResults';
import type { RunDto } from './results';
import type { ContoursDto } from './shells';
import type { ChecksDto, WallsDto } from './checks';
import type { OptimisationDto } from './optimisation';

export interface ChecksState {
  /** The model is coloured by the checks (3D and plans): by utilisation, or by the optimisation bands. */
  colour: boolean;
  /** What the colours say: the utilisation (green to red) or the optimisation bands (docs/plan-fem-optimization.md §6). */
  colourBy: 'utilisation' | 'bands';
  /** What analysis.optimisation said for the run: every checked element in its band. */
  optimisation: OptimisationDto | null;
  /** The run these answers are for. */
  forRun: RunDto | null;
  loading: boolean;
  checks: ChecksDto | null;
  walls: WallsDto | null;
  /** The slabs' and walls' meshes (from analysis.contours), to colour them. */
  surfaces: ContoursDto | null;
  /** The engine's refusal (the analysis did not run), as it said it. */
  error: string | null;
}

export const useChecks = create<ChecksState>(() => ({ colour: false, colourBy: 'utilisation', optimisation: null, forRun: null, loading: false, checks: null, walls: null, surfaces: null, error: null }));

let ticket = 0;

/** Asks for the checks of the run now held, once for each run (the newest answer only counts). */
export async function ensureChecks(): Promise<void> {
  const { run, stale } = useResults.getState();
  const s = useChecks.getState();
  if (!run || !run.ok || stale) return;
  if (s.forRun === run) return;
  const mine = ++ticket;
  useChecks.setState({ forRun: run, loading: true, error: null });
  const [checks, walls, surfaces, optimisation] = await Promise.all([
    query<ChecksDto>('analysis.checks'),
    query<WallsDto>('analysis.walls'),
    run.shells ? query<ContoursDto>('analysis.contours', { envelope: 'uls', quantity: 'w' }) : Promise.resolve(null),
    query<OptimisationDto>('analysis.optimisation', { proposals: true }).catch(() => null),
  ]);
  if (mine !== ticket) return;
  useChecks.setState({ loading: false, checks, walls, surfaces, optimisation: optimisation ?? null, error: checks ? null : 'The checks could not be made: run the analysis first.' });
}

/** Colours the model by the checks, or takes the colours off; `by` says what they show (the utilisation unless said). */
export const setColour = (colour: boolean, by?: ChecksState['colourBy']): void => {
  useChecks.setState(by ? { colour, colourBy: by } : { colour });
  if (colour) void ensureChecks();
};

/** A new run, or none: the answers are for the old one. */
export function forgetChecks(): void { ticket++; useChecks.setState({ forRun: null, loading: false, checks: null, walls: null, surfaces: null, optimisation: null, error: null }); }
