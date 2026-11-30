import { beforeEach, describe, expect, it } from 'vitest';
const store = new Map<string, string>();
(globalThis as { localStorage?: unknown }).localStorage = { getItem: (k: string) => store.get(k) ?? null, setItem: (k: string, v: string) => void store.set(k, v), clear: () => store.clear() };
import { beamArgs, setBeamTopOffset, useBeamPrefs } from './beamOptions';

describe('The Beam tool\'s top offset (report #185)', () => {
  beforeEach(() => { store.clear(); useBeamPrefs.setState({ topOffset: 0 }); });
  it('sends nothing at 0 (a beam as before) and the offset when one is set, as the Properties panel keeps it', () => {
    expect(beamArgs()).toEqual({});
    setBeamTopOffset(-0.3);
    expect(beamArgs()).toEqual({ topOffset: -0.3 });
  });
  it('is remembered on this computer and never a number that is not finite', () => {
    setBeamTopOffset(0.15);
    expect(JSON.parse(localStorage.getItem('lapin.beam.topOffset') ?? 'null')).toBe(0.15);
    setBeamTopOffset(Number.NaN);
    expect(useBeamPrefs.getState().topOffset).toBe(0);
  });
});
