import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { ownerHistoryOf, ownerHistoryRequest } from './ifcOwnerHistory';

const project = (props: Record<string, unknown>) => new Map<string, NodeDto>([['p', { id: 'p', type: 'IfcProject', name: 'P', parentId: null, px: 0, py: 0, props, editable: true, module: null, storeyId: null } as NodeDto]]);

describe('the IFC owner history setting', () => {
  it("reads the project's setting, off by default", () => {
    expect(ownerHistoryOf(new Map())).toBe(false);
    expect(ownerHistoryOf(project({}))).toBe(false);
    expect(ownerHistoryOf(project({ ifcOwnerHistory: true }))).toBe(true);
    expect(ownerHistoryOf(project({ ifcOwnerHistory: 'yes' }))).toBe(false);
  });

  it('always tells the export, and saves the choice only when it changed', () => {
    expect(ownerHistoryRequest(true, false)).toEqual({ args: { ownerHistory: true }, save: true });
    expect(ownerHistoryRequest(true, true)).toEqual({ args: { ownerHistory: true }, save: false });
    expect(ownerHistoryRequest(false, true)).toEqual({ args: { ownerHistory: false }, save: true });
    expect(ownerHistoryRequest(false, false)).toEqual({ args: { ownerHistory: false }, save: false });
  });
});
