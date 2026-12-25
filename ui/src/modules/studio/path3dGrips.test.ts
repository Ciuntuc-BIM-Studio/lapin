import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { acrossAt, path3dGrips, path3dGrips3d } from './path3dGrips';

const path = { id: 'p', type: 'LapinPath3D', name: 'p', props: { points: [[0, 0, 0], [4, 0, 1], [4, 3, 2]] } } as unknown as NodeDto;

describe("a 3D path's points as grips (studio.updatePath3d)", () => {
  it('moves a point in plan with its height kept', () => {
    const g = path3dGrips(path);
    expect(g.map((x) => x.kind)).toEqual(['end', 'vertex', 'end']);
    expect(g[1].step!({ x: 5, y: 1 })).toEqual({ command: 'studio.updatePath3d', args: { id: 'p', points: [[0, 0, 0], [5, 1, 1], [4, 3, 2]] } });
  });
  it('moves a point up and across the path in 3D', () => {
    const g = path3dGrips3d(path);
    expect(acrossAt([[0, 0, 0], [4, 0, 1]], 0)).toEqual({ x: 0, y: 1, z: 0 });
    expect(g[0].step(0.5, 2)).toEqual({ command: 'studio.updatePath3d', args: { id: 'p', points: [[0, 2, 0.5], [4, 0, 1], [4, 3, 2]] } });
  });
});
