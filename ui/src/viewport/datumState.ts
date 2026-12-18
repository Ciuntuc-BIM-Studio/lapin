/** The temporary reference point's state (viewport/datum.ts); apart so the command line can read it without the platform's modules. */

import { create } from 'zustand';
import type { Vec2 } from '../platform/module';

/** How the reference point's offset is typed: as ΔX and ΔY (the key), or as a distance and an angle (the plan's right-click menu, as before). */
export type DatumMode = 'xy' | 'polar';
export const useDatum = create<{ pt: Vec2 | null; mode: DatumMode }>(() => ({ pt: null, mode: 'polar' }));
export const setDatum = (pt: Vec2 | null, mode: DatumMode = 'polar'): void => useDatum.setState({ pt, mode });
