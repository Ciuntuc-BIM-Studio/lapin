/** A project entered (opened, new, recovered) starts with nothing hidden or isolated for now: found by isolating in one project and opening another (02.01.2027). */
import { describe, expect, it } from 'vitest';
import { enter } from './files';
import { temporaryOn, useTemporary } from '../viewport/temporary';

describe('entering a project', () => {
  it('drops the previous project\'s temporary Hide and Isolate', async () => {
    useTemporary.setState({ hidden: new Set(['w1']), isolated: new Set(['w2', 'w3']) });
    expect(temporaryOn(useTemporary.getState())).toBe(true);
    enter();
    await new Promise((r) => setTimeout(r, 20));
    expect(useTemporary.getState().hidden.size).toBe(0);
    expect(useTemporary.getState().isolated).toBeNull();
    expect(temporaryOn(useTemporary.getState())).toBe(false);
  });
});
