/** The compound snap kinds and the codes typed for them; apart from `snapCompound.ts` so the CAD session can import them without a cycle. */

import type { Vec2 } from '../../platform/module';

export type CompoundKind = 'track' | 'from' | 'mid2' | 'filterX' | 'filterY';
export interface Compound { kind: CompoundKind; pts: Vec2[] }

/** The codes typed at the command line while a point is asked (AutoCAD's TT, FROM, M2P and point filters). */
export const COMPOUND_CODES: Readonly<Record<string, CompoundKind>> = { TT: 'track', FROM: 'from', M2P: 'mid2', '.X': 'filterX', '.Y': 'filterY' };
