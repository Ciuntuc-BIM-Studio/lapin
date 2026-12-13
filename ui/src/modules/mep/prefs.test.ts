import { describe, expect, it } from 'vitest';
import { runFlags } from './prefs';

/** What the Run tool's bar gives a new run beyond its heights (forum topic 451: straight from port to port). */
describe('runFlags', () => {
  it('gives only what the bar sets', () => {
    expect(runFlags({ pair: null, direct: false })).toEqual({});
    expect(runFlags({ pair: false, direct: false })).toEqual({ pair: false });
    expect(runFlags({ pair: null, direct: true })).toEqual({ direct: true });
  });
});
