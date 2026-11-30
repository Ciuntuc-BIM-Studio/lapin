import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { candidateViews, parseGlobalIds, resolveIds } from './findById';

const node = (id: string, type: string, storeyId: string | null = null): NodeDto =>
  ({ id, type, name: id, parentId: storeyId, px: 0, py: 0, props: {}, editable: true, module: null, storeyId });

describe('Find by GlobalId (issue #160)', () => {
  it('reads ids separated by lines, commas, semicolons or spaces, each once, quotes dropped', () => {
    expect(parseGlobalIds('3cUkl32yn9qRSPvBJVyWYp\n"0p$a1b2c3d4e5f6g7h8i9"; 3cUkl32yn9qRSPvBJVyWYp, \r\n  X1 X2\n\n')).toEqual(
      ['3cUkl32yn9qRSPvBJVyWYp', '0p$a1b2c3d4e5f6g7h8i9', 'X1', 'X2']);
    expect(parseGlobalIds('  \n ')).toEqual([]);
  });
  it('tells the elements of the project from the ids it does not know (storeys and types are not elements to select)', () => {
    const nodes = new Map([node('a', 'IfcWall', 's1'), node('b', 'IfcColumn', 's1'), node('s1', 'IfcBuildingStorey')].map((n) => [n.id, n]));
    expect(resolveIds(['a', 'zz', 'b', 'qq'], nodes)).toEqual({ found: ['a', 'b'], unknown: ['zz', 'qq'] });
  });
  it('tries the plan of the element\'s storey first, then 3D, then the other storeys', () => {
    const nodes = new Map([node('a', 'IfcWall', 's2'), node('s1', 'IfcBuildingStorey'), node('s2', 'IfcBuildingStorey')].map((n) => [n.id, n]));
    expect(candidateViews(nodes, ['a'], '3d').map((v) => v.kind === 'plan' ? `plan:${v.storeyId}` : '3d')).toEqual(['plan:s2', '3d', 'plan:s1']);
  });
});
