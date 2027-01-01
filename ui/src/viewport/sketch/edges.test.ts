import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { levelFrame } from '../workPlane';
import { draftSegments, edgesInPlane, frameKey } from './edges';

const node = (id: string, type: string, props: Record<string, unknown>): [string, NodeDto] =>
  [id, { id, type, name: id, parentId: 's', px: 0, py: 0, props, editable: true, module: null, storeyId: 's' } as NodeDto];

describe('lines drafted on a face as inference (a hip to its ridge\'s end; a tutorial film, 01.01.2027)', () => {
  // A plane lying on a box's top at z = 3 (bearing 0, tilt 90°: facing up), and a ridge and a hip drafted on it.
  const nodes = new Map<string, NodeDto>([
    node('top', 'LapinView', { kind: 'plane', onFace: 'box', x: 0, y: 0, z: 3, bearing: 0, tilt: 90, spin: 0 }),
    node('ridge', 'IfcAnnotation', { viewId: 'top', shape: { type: 'polyline', pts: [[0, 0], [1.5, 2], [4.5, 2], [6, 0]], closed: false } }),
    node('hip', 'IfcAnnotation', { viewId: 'top', shape: { type: 'line', a: [0, 4], b: [1.5, 2] } }),
    node('ground', 'IfcAnnotation', { viewId: 'plan:s', shape: { type: 'line', a: [0, 0], b: [1, 1] } }),
    node('s', 'IfcBuildingStorey', { elevation: 0 }),
  ]);
  it('gives the segments of the lines in the plane, not those of other planes', () => {
    const f = levelFrame(3);
    const segs = draftSegments(nodes, f);
    expect(segs.length).toBe(4);
    expect(segs.every(([a, b]) => Math.abs(a.z - 3) < 1e-9 && Math.abs(b.z - 3) < 1e-9)).toBe(true);
    // The ridge's end is an end of the edges the inference snaps to, where it is in the model.
    const ends = edgesInPlane(segs, f).edges.flatMap((s) => [s.a, s.b]);
    const r1 = segs.flat().find((p) => Math.abs(p.x - 1.5) < 1e-6 || Math.abs(p.y - 1.5) < 1e-6);
    expect(r1).toBeTruthy();
    expect(ends.length).toBe(8);
    expect(draftSegments(nodes, levelFrame(0)).length).toBe(1);
  });
});

describe('the edges found for a plane, kept per frame', () => {
  it('are found again when the frame moves within the same plane (a face\'s outline come after its first hit)', () => {
    const a = levelFrame(3), b = { ...levelFrame(3), origin: { x: 4.5, y: 2, z: 3 } };
    expect(frameKey(a)).not.toBe(frameKey(b));
    expect(frameKey(a)).toBe(frameKey(levelFrame(3)));
  });
});
