import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { useSession } from '../../engine/session';
import { wallHeightGrip } from './wallHeightGrip';

const node = (id: string, type: string, props: NodeDto['props'], storeyId: string | null = 's0'): NodeDto =>
  ({ id, type, name: id, parentId: null, px: 0, py: 0, props, editable: true, module: null, storeyId });
const south = { origin: [0, -5, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0] };

describe('a wall\'s height grip in Edit layers (forum topic 460, decision 2588)', () => {
  const wall = node('w', 'IfcWall', { start: [0, 0], end: [6, 0], height: 3 });
  useSession.setState({ nodes: new Map([['s0', node('s0', 'IfcBuildingStorey', { elevation: 0, height: 3 }, null)], ['w', wall]]), relations: new Map() });

  it('sits on the middle of the top in an elevation, in its own kind, and raises the height by the drag', () => {
    const [g] = wallHeightGrip(wall, { frame: south, kind: 'elevation' });
    expect(g).toMatchObject({ key: 'wallHeight', kind: 'height', at: { x: 3, y: 3 } });
    // Kept on its vertical line.
    expect(g.constrain!({ x: 9, y: 3.5 }, false)).toEqual({ x: 3, y: 3.5 });
    expect(g.step!({ x: 3, y: 3.5 })).toEqual({ command: 'architecture.setWallTop', args: { ids: ['w'], height: 3.5 } });
    // Never under the least height.
    expect(g.step!({ x: 3, y: -1 })).toBeNull();
  });

  it('is not offered in a plan, in a developed view, or across the wall', () => {
    expect(wallHeightGrip(wall, undefined)).toEqual([]);
    expect(wallHeightGrip(wall, { frame: south, developed: true })).toEqual([]);
    expect(wallHeightGrip(wall, { frame: { origin: [0, 0, 0], right: [0, 1, 0], up: [0, 0, 1], dir: [1, 0, 0] } })).toEqual([]);
  });
});
