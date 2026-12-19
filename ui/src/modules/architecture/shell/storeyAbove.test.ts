import { describe, expect, it } from 'vitest';
import { SHELL_TAB, useShell } from './tool';
import type { ShellRead } from './read';

/** The Shell tab's Storey group (decision 3885): Add storey above, and Remove top storey for one this session made. */
describe('the Shell tab\'s storey tools', () => {
  const group = SHELL_TAB.groups.find((g) => g.label === 'Storey')!;
  const tool = (id: string) => group.tools.find((x) => x.id === id)!;
  const read = (...ids: string[]) => ({ storeys: ids.map((storeyId) => ({ storeyId, own: false })) }) as unknown as ShellRead;

  it('has Add storey above first, then Remove top storey, then Reset to below', () => {
    expect(group.tools.map((x) => x.id)).toEqual(['architecture.shell.addStorey', 'architecture.shell.removeStorey', 'architecture.shell.reset']);
    expect(tool('architecture.shell.addStorey').label).toBe('Add storey above');
  });

  it('adds a storey once the shell has one, and removes the top one only when this session made it', () => {
    useShell.setState({ read: null, added: [] });
    expect(tool('architecture.shell.addStorey').enabled!()).toBe(false);
    useShell.setState({ read: read('g'), added: [] });
    expect(tool('architecture.shell.addStorey').enabled!()).toBe(true);
    expect(tool('architecture.shell.removeStorey').enabled!()).toBe(false);
    useShell.setState({ read: read('g', 'l1'), added: [{ id: 'l1', name: 'Level 1', elevation: 3, height: 3 }] });
    expect(tool('architecture.shell.removeStorey').enabled!()).toBe(true);
    useShell.setState({ read: read('g', 'l1'), added: [] });
    expect(tool('architecture.shell.removeStorey').enabled!()).toBe(false);
  });
});
