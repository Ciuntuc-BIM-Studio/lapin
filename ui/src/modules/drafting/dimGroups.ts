/**
 * Dimension chains and groups (forum topic 415, D3; docs/plan-dimension-chains.md): what the engine says of a string's group
 * (`drafting.dimensionGroup`: its chains from the reference outward, each line's place across them) read into the temporary
 * dimension a selected chain shows, from the reference (the first chain) or from the chain before, and the move a typed
 * distance makes (`drafting.offsetDimensions`: the chain and those beyond it, the measured points staying).
 */

import type { GripStep } from '../../platform/module';

export interface GroupChain {
  id: string;
  /** Where its dimension line lies across the group (metres along `n`). */
  line: number;
  /** The farthest point it measures across the group (along `n`). */
  ref: number;
  /** Its extent along `u`. */
  lo: number;
  hi: number;
  /** The first's from the reference, another's from the chain before. */
  distance: number;
}

export interface GroupAnswer {
  group: string | null;
  u: [number, number];
  n: [number, number];
  chains: GroupChain[];
}

export interface ChainDim {
  /** Where the temporary dimension measures from and to, along `n`. */
  from: number;
  to: number;
  /** Where along `u` it stands: just past the chain's end. */
  at: number;
  value: number;
  first: boolean;
}

/** The temporary dimension of chain `id`: from the reference or the chain before to its line; null when it is not in the answer. */
export function chainDim(g: GroupAnswer, id: string, past = 0): ChainDim | null {
  const i = g.chains.findIndex((c) => c.id === id);
  if (i < 0) return null;
  const c = g.chains[i];
  const from = i === 0 ? c.ref : g.chains[i - 1].line;
  return { from, to: c.line, at: c.hi + past, value: c.line - from, first: i === 0 };
}

/** The move a typed distance makes: the chain (and those beyond it) by the difference; null when it would not move. */
export function offsetStep(id: string, now: number, typed: number): GripStep | null {
  const by = typed - now;
  if (!Number.isFinite(by) || Math.abs(by) < 1e-9) return null;
  return { command: 'drafting.offsetDimensions', args: { ids: [id], distance: by } };
}
