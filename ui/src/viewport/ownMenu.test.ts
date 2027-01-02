import { describe, expect, it } from 'vitest';
import type { MenuItem } from '../shell/ContextMenu';
import { shortMenu } from './ownMenu';

const item = (label: string, submenu?: string[]): MenuItem => ({ label, onSelect: () => {}, ...(submenu ? { submenu: submenu.map((l) => item(l)) } : {}) });

describe('the short menu of an element with entries of its own', () => {
  const general = [item('Bring to front'), item('Modify', ['Move', 'Copy']), item('Create group')];
  it('puts its own first and keeps every general one a step away', () => {
    const m = shortMenu([item('True north up')], general);
    expect(m.map((i) => i.label)).toEqual(['True north up', 'Modify', 'More']);
    expect(m[2]!.submenu!.map((i) => i.label)).toEqual(['Bring to front', 'Create group']);
  });
  it('leaves the general menu of every other element as it is', () => {
    expect(shortMenu([], general)).toBe(general);
  });
});
