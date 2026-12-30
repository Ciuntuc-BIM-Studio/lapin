import { describe, expect, it, vi } from 'vitest';
import { DRAFTING_VIEW_ONLY_DRAWING, asksForLevel, draftingExecute } from './draftingGuard';

describe('a drafting view holds drawing only', () => {
  it('refuses a command that asks for a level', async () => {
    const run = vi.fn(async () => ({ id: 'x' }));
    const refuse = vi.fn();
    const ex = draftingExecute(run, refuse);
    expect(await ex('wall.create', { storeyId: '', a: [0, 0] })).toBeNull();
    expect(refuse).toHaveBeenCalledWith(DRAFTING_VIEW_ONLY_DRAWING);
    expect(run).not.toHaveBeenCalled();
  });
  it('passes what draws on the view', async () => {
    const run = vi.fn(async () => ({ id: 'x' }));
    const ex = draftingExecute(run, vi.fn());
    await ex('drafting.addText', { viewId: 'v', at: [0, 0] });
    await ex('rebar.add', { viewId: 'v', shape: 'u' });
    expect(run).toHaveBeenCalledTimes(2);
  });
  it('reads a level named as given', () => {
    expect(asksForLevel({ storeyId: 's1' })).toBe(false);
    expect(asksForLevel({ storeyId: '' })).toBe(true);
    expect(asksForLevel({ viewId: 'v' })).toBe(false);
  });
});
