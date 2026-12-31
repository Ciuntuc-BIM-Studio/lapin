/** Move to storey takes a group (an imported mesh's, classed or not), which goes as its members (forum topics 602, 657). */

import { describe, expect, it } from 'vitest';
import { movable } from './MoveToStoreyDialog';
import type { NodeDto, RelationDto } from '../../engine/protocol';

const node = (id: string, type: string, storeyId: string | null) =>
  ({ id, type, name: id, parentId: null, px: 0, py: 0, props: {}, editable: true, module: 'core', storeyId }) as unknown as NodeDto;

describe('MoveToStoreyDialog', () => {
  it('takes a selected group, on its members storey, and leaves out what stands on none', () => {
    const nodes = new Map<string, NodeDto>([
      ['f', node('f', 'IfcBuildingStorey', null)],
      ['grp', node('grp', 'IfcGroup', null)],
      ['m', node('m', 'IfcBuildingElementProxy', 'f')],
      ['note', node('note', 'IfcAnnotation', null)],
    ]);
    const rel: RelationDto = { id: 'r', class: 'IfcRelAssignsToGroup', relating: 'grp', related: ['m'] };
    const { ids, current } = movable(['grp', 'note'], nodes, new Map([['r', rel]]));
    expect(ids).toEqual(['grp']);
    expect([...current]).toEqual(['f']);
  });
});
