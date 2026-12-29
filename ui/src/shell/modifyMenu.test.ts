import { describe, expect, it } from 'vitest';
import { modifyToolsFor } from './modifyMenu';

describe('the Modify submenu of the selection menu', () => {
  it('offers everything in a plan for a line that can be offset', () => {
    expect(modifyToolsFor({ view: 'plan', editable: true, offsettable: true })).toEqual(
      ['modify.move', 'modify.copy', 'modify.rotate', 'modify.mirror', 'modify.offset', 'modify.stretch', 'cad.scale', 'modify.array', 'modify.delete']);
  });
  it('leaves Offset out for what has no line to offset', () => {
    expect(modifyToolsFor({ view: 'plan', editable: true, offsettable: false })).not.toContain('modify.offset');
  });
  it('leaves Offset and Stretch out of 3D and of drawings', () => {
    for (const view of ['3d', 'drawing']) {
      const ids = modifyToolsFor({ view, editable: true, offsettable: true });
      expect(ids).not.toContain('modify.offset');
      expect(ids).not.toContain('modify.stretch');
      expect(ids).toContain('modify.move');
    }
  });
  it('offers nothing for a selection that cannot be edited', () => {
    expect(modifyToolsFor({ view: 'plan', editable: false, offsettable: true })).toEqual([]);
  });
});
