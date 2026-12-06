import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { useSession } from '../../engine/session';
import { architectureGrips3d } from './grips3d';
import { gripsOf } from '../../platform/modules';
import { edgeMoved, pointAdded, pointMoved, pointRemoved, profileFrame, profileGrips2d, viewOfProfile } from './wallProfileGrips';

const node = (id: string, type: string, props: NodeDto['props'], storeyId: string | null = 's0'): NodeDto =>
  ({ id, type, name: id, parentId: null, px: 0, py: 0, props, editable: true, module: null, storeyId });
const storey = (id: string, elevation: number, height = 3) => node(id, 'IfcBuildingStorey', { elevation, height }, null);
function model(...ns: NodeDto[]) {
  useSession.setState({ nodes: new Map([storey('s0', 0), ...ns].map((n) => [n.id, n])), relations: new Map() });
}
/** An elevation looking north at the wall along x: right = +x, up = +z. */
const south = { origin: [0, -5, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0] };

describe('a wall\'s top edited in place (forum topic 392, decision 1219)', () => {
  const gable: [number, number][] = [[0, 3], [3, 5], [6, 3]];

  it('moves a point between its neighbours in 10 mm steps, its ends only up and down, never under 50 mm', () => {
    expect(pointMoved(gable, 1, 2.004, 5.5)).toEqual([[0, 3], [2, 5.5], [6, 3]]);
    // Kept between its neighbours along the wall.
    expect(pointMoved(gable, 1, 9, 5)[1]).toEqual([6, 5]);
    // An end keeps its place along the wall.
    expect(pointMoved(gable, 0, 1, 4)[0]).toEqual([0, 4]);
    expect(pointMoved(gable, 2, 3, -1)[2]).toEqual([6, 0.05]);
    expect(edgeMoved(gable, 0, 0.5)).toEqual([[0, 3.5], [3, 5.5], [6, 3]]);
    expect(pointAdded(gable, 0, 1.5)).toEqual([[0, 3], [1.5, 4], [3, 5], [6, 3]]);
    expect(pointRemoved(gable, 1)).toEqual([[0, 3], [6, 3]]);
    expect(pointRemoved(gable, 0)).toBeNull();
  });

  it('gives a straight wall its top\'s grips in 3D: a flat one its ends beside its top grip, a profiled one its points and edges', () => {
    const flat = node('w', 'IfcWall', { start: [0, 0], end: [6, 0], height: 3 });
    model(flat);
    const g = architectureGrips3d.IfcWall(flat);
    expect(g.map((x) => x.key)).toEqual(expect.arrayContaining(['top', 'profile:p0', 'profile:p1']));
    // Raising one end makes the wall a monopitch, one command; the preview asks the engine for the wall as it would be.
    const end = g.find((x) => x.key === 'profile:p1')!;
    expect(end.at).toMatchObject({ x: 6, z: 3 });
    expect(end.step(1)).toEqual({ command: 'architecture.setWallProfile', args: { id: 'w', top: [[0, 3], [6, 4]] } });
    expect(end.preview?.(1, 0)).toEqual({ query: 'architecture.previewWallProfile', args: { id: 'w', top: [[0, 3], [6, 4]] } });
    const shaped = node('w', 'IfcWall', { start: [0, 0], end: [6, 0], height: 3, topProfile: gable });
    model(shaped);
    const s = architectureGrips3d.IfcWall(shaped);
    expect(s.find((x) => x.key === 'top')).toBeUndefined();
    const peak = s.find((x) => x.key === 'profile:p1')!;
    // The peak moves on the wall's plane: up, and along the wall (its second way).
    expect(peak.across).toMatchObject({ x: 1, y: 0, z: 0 });
    expect(peak.step(-0.5, 1)).toEqual({ command: 'architecture.setWallProfile', args: { id: 'w', top: [[0, 3], [4, 4.5], [6, 3]] } });
    expect(peak.menu?.[0].run()).toEqual({ command: 'architecture.setWallProfile', args: { id: 'w', top: [[0, 3], [6, 3]] } });
    const edge = s.find((x) => x.key === 'profile:e0')!;
    expect(edge.at).toMatchObject({ x: 1.5, z: 4 });
    expect(edge.menu?.[0].run()).toEqual({ command: 'architecture.setWallProfile', args: { id: 'w', top: [[0, 3], [1.5, 4], [3, 5], [6, 3]] } });
    // A curved wall keeps a flat top: no profile grips.
    const curved = node('c', 'IfcWall', { start: [0, 0], end: [6, 0], height: 3, arc: 1 });
    model(curved);
    expect(architectureGrips3d.IfcWall(curved).some((x) => x.key.startsWith('profile:'))).toBe(false);
  });

  it('shows them in an elevation that sees the wall square on, none in one at an angle or developed', () => {
    const shaped = node('w', 'IfcWall', { start: [0, 0], end: [6, 0], height: 3, topProfile: gable, baseOffset: 0.2 });
    model(shaped);
    const f = profileFrame(shaped, 0.2, 3)!;
    expect(viewOfProfile(f, south)!.at(3, 5)).toEqual({ x: 3, y: 5.2 });
    expect(viewOfProfile(f, { ...south, right: [0.7, 0.7, 0] })).toBeNull();
    expect(viewOfProfile(f, south, true)).toBeNull();
    const grips = gripsOf(shaped, { view: 'v1', frame: south });
    const peak = grips.find((x) => x.key === 'profile:p1')!;
    expect(peak).toMatchObject({ view: 'v1', at: { x: 3, y: 5.2 } });
    expect(peak.step!({ x: 2, y: 4.7 })).toEqual({ command: 'architecture.setWallProfile', args: { id: 'w', top: [[0, 3], [2, 4.5], [6, 3]] } });
    // Shift keeps its height; the outline drawn while dragged runs from the base up over the top and down.
    expect(peak.constrain!({ x: 2, y: 9 }, true)).toEqual({ x: 2, y: 5.2 });
    expect(peak.trace!({ x: 3, y: 5.2 })).toEqual([{ x: 0, y: 0.2 }, { x: 0, y: 3.2 }, { x: 3, y: 5.2 }, { x: 6, y: 3.2 }, { x: 6, y: 0.2 }]);
    const edge = grips.find((x) => x.key === 'profile:e1')!;
    expect(edge.insert!()).toEqual({ command: 'architecture.setWallProfile', args: { id: 'w', top: [[0, 3], [3, 5], [4.5, 4], [6, 3]] } });
    // A flat wall's edge raises its height, as its 3D grip does.
    const flat = node('w', 'IfcWall', { start: [0, 0], end: [6, 0], height: 3 });
    model(flat);
    const top = gripsOf(flat, { view: 'v1', frame: south }).find((x) => x.key === 'profile:e0')!;
    expect(top.step!({ x: 3, y: 3.5 })).toEqual({ command: 'architecture.setWallTop', args: { ids: ['w'], height: 3.5 } });
    // A plan keeps the wall's own grips.
    expect(gripsOf(flat).some((x) => x.key.startsWith('profile:'))).toBe(false);
    expect(profileGrips2d(f, { view: 'v1', frame: { ...south, right: [0, 1, 0] } }, () => null)).toEqual([]);
  });
});
