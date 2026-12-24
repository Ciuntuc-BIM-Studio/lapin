import { describe, expect, it } from 'vitest';
import { trackPending, usePending } from './pending';

describe('edits on their way (audit P19)', () => {
  it('counts them and lets each land once', () => {
    const a = trackPending(), b = trackPending();
    expect(usePending.getState().n).toBe(2);
    a(); a();
    expect(usePending.getState().n).toBe(1);
    b();
    expect(usePending.getState().n).toBe(0);
  });
});
