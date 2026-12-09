import { beforeEach, describe, expect, it } from 'vitest';
import { useUi } from '../../app/store';
import { toolMenuItems } from './toolMenu';

describe('the running tool\'s right-click menu (in-app report #262)', () => {
  beforeEach(() => useUi.setState({ tool: null }));

  it('is empty while nothing runs', () => {
    expect(toolMenuItems()).toEqual([]);
  });

  it('offers Cancel (Esc) and Switch to selection while a tool runs, and the second one leaves the tool', () => {
    useUi.setState({ tool: 'architecture.wall' });
    const items = toolMenuItems();
    expect(items.map((i) => i.label)).toEqual(['Cancel', 'Switch to selection']);
    expect(items[0].shortcut).toBe('Esc');
    items[1].onSelect();
    expect(useUi.getState().tool).toBeNull();
  });
});
