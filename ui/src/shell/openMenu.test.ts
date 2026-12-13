import { beforeEach, describe, expect, it } from 'vitest';
import { hoverMenu, pressAt, setMenu, useOpenMenuId } from './openMenu';

const open = () => useOpenMenuId.getState().id;

describe('the top bar menus share one open place', () => {
  beforeEach(() => useOpenMenuId.setState({ id: null }));
  it('opening one closes the other', () => {
    setMenu('file', true);
    expect(open()).toBe('file');
    setMenu('tools', true);
    expect(open()).toBe('tools');
    setMenu('file', false); // a menu closing itself never closes another
    expect(open()).toBe('tools');
    setMenu('tools', false);
    expect(open()).toBeNull();
  });
  it('hovering another menu name takes over only while one is open', () => {
    hoverMenu('edit');
    expect(open()).toBeNull();
    setMenu('file', true);
    hoverMenu('edit');
    expect(open()).toBe('edit');
    hoverMenu('edit');
    expect(open()).toBe('edit');
  });
  it('a press outside the menus closes the open one; a press inside does not', () => {
    setMenu('file', true);
    pressAt({ closest: (sel: string) => (sel === '.menu-host' ? {} : null) } as unknown as Element);
    expect(open()).toBe('file');
    pressAt({ closest: () => null } as unknown as Element);
    expect(open()).toBeNull();
    setMenu('tools', true);
    pressAt(null);
    expect(open()).toBeNull();
  });
});
