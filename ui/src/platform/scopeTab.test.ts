import { describe, expect, it } from 'vitest';
import { useUi } from '../app/store';
import { enterScope, exitScope, useScope } from './scope';

/** A scope's contextual ribbon tab (decision 3676): current while the scope is on, the tab before back when it closes. */
describe('a scope\'s contextual tab', () => {
  it('becomes the current tab on entering and gives the one before back on leaving, applied or not', async () => {
    useUi.setState({ tab: 'architecture' });
    const tab = { id: 'shell-edit', label: 'Shell', order: 10_000, groups: [], contextual: true };
    let done = 0;
    enterScope({ id: 'shell:1', kind: 'Shell', label: 'Shell 1', includes: () => false, tab, onDone: () => { done++; } });
    expect(useUi.getState().tab).toBe('shell-edit');
    expect(useScope.getState().scope?.tab?.id).toBe('shell-edit');
    await exitScope(true);
    expect(done).toBe(1);
    expect(useUi.getState().tab).toBe('architecture');
    enterScope({ id: 'shell:1', kind: 'Shell', label: 'Shell 1', includes: () => false, tab, onDone: () => { done++; } });
    await exitScope(false);
    expect(done).toBe(1);
    expect(useUi.getState().tab).toBe('architecture');
    // A tab the user picked meanwhile is kept.
    enterScope({ id: 'shell:1', kind: 'Shell', label: 'Shell 1', includes: () => false, tab });
    useUi.setState({ tab: 'view' });
    await exitScope(false);
    expect(useUi.getState().tab).toBe('view');
  });
});
