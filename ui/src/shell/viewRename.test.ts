import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../engine/protocol';
import { canRenameItem, canRenameViewId, readOnlyRole, renameCommit } from './viewRename';

describe('viewRename', () => {
  it('a row with an entity renames, the default 3D and default plans do not', () => {
    expect(canRenameItem({ node: {} as NodeDto }, false)).toBe(true);
    expect(canRenameItem({ node: null }, false)).toBe(false);
    expect(canRenameItem({ node: {} as NodeDto }, true)).toBe(false);
  });
  it('a tab renames when its id is a node', () => {
    const nodes = new Map<string, NodeDto>([['v1', {} as NodeDto]]);
    expect(canRenameViewId('v1', nodes, false)).toBe(true);
    expect(canRenameViewId('3d', nodes, false)).toBe(false);
    expect(canRenameViewId(null, nodes, false)).toBe(false);
    expect(canRenameViewId('v1', nodes, true)).toBe(false);
  });
  it('a typed name is trimmed; empty or unchanged does nothing', () => {
    expect(renameCommit('Front', '  Back  ')).toBe('Back');
    expect(renameCommit('Front', '   ')).toBeNull();
    expect(renameCommit('Front', '')).toBeNull();
    expect(renameCommit('Front', 'Front')).toBeNull();
    expect(renameCommit('Front', ' Front ')).toBeNull();
  });
  it('a viewer guest is read-only; a host and an editor are not', () => {
    expect(readOnlyRole(false, undefined)).toBe(false);
    expect(readOnlyRole(true, 'editor')).toBe(false);
    expect(readOnlyRole(true, 'viewer')).toBe(true);
    expect(readOnlyRole(true, undefined)).toBe(true);
  });
});
