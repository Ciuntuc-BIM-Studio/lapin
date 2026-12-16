/**
 * The names a compound snap (snapCompound.ts) is known by: its kinds, its state and the codes typed for it. They are a file of their
 * own because the CAD store (session.ts) needs them for its state and for the command line, while snapCompound.ts reads the store:
 * kept in snapCompound.ts they made the two import each other.
 */

import type { Vec2 } from '../../platform/module';

export type CompoundKind = 'track' | 'from' | 'mid2' | 'filterX' | 'filterY';
export interface Compound { kind: CompoundKind; pts: Vec2[] }

export const COMPOUND_KINDS: readonly CompoundKind[] = ['track', 'from', 'mid2', 'filterX', 'filterY'];

/** The codes typed at the command line while a point is asked (AutoCAD's TT, FROM, M2P and point filters). */
export const COMPOUND_CODES: Readonly<Record<string, CompoundKind>> = { TT: 'track', FROM: 'from', M2P: 'mid2', '.X': 'filterX', '.Y': 'filterY' };
