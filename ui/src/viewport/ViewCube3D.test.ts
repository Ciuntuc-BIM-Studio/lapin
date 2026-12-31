import { describe, expect, it } from 'vitest';
import { STANDARD } from './camera';
import { cubeHotspots, cubePose } from './ViewCube3D';

const close = (a: { azimuth: number; pitch: number }, b: { azimuth: number; pitch: number }) => {
  expect(a.azimuth).toBeCloseTo(b.azimuth, 6);
  expect(a.pitch).toBeCloseTo(b.pitch, 6);
};

describe('the view cube’s faces, edges and corners (forum topic 638)', () => {
  it('a face looks straight at it, as the standard views do', () => {
    close(cubePose([0, 1, 0]), STANDARD.S);
    close(cubePose([0, -1, 0]), STANDARD.N);
    close(cubePose([1, 0, 0]), STANDARD.E);
    close(cubePose([-1, 0, 0]), STANDARD.W);
    close(cubePose([0, 0, 1]), STANDARD.plan);
    expect(cubePose([0, 0, -1]).pitch).toBeGreaterThan(1.5);
  });

  it('an edge looks at 45° between its two faces, a corner gives an isometric view', () => {
    close(cubePose([0, 1, 1]), { azimuth: Math.PI / 2, pitch: -Math.PI / 4 });
    close(cubePose([1, 1, 0]), { azimuth: (3 * Math.PI) / 4, pitch: 0 });
    close(cubePose([0, 1, -1]), { azimuth: Math.PI / 2, pitch: Math.PI / 4 });
    const iso = cubePose([-1, 1, 1]);
    expect(iso.azimuth).toBeCloseTo(STANDARD.SW.azimuth, 6);
    expect(iso.pitch).toBeCloseTo(-Math.asin(1 / Math.sqrt(3)), 6);
  });

  it('splits each facing face three by three, and an edge gives the same view from either face', () => {
    const spots = cubeHotspots(Math.PI / 4, -0.5);
    expect(spots).toHaveLength(27); // three faces seen
    expect(spots.filter((s) => s.kind === 'face').map((s) => s.face).sort()).toEqual(['front', 'left', 'top']);
    const topFront = spots.filter((s) => s.key === '0,1,1');
    expect(topFront.map((s) => s.face).sort()).toEqual(['front', 'top']);
    expect(spots.filter((s) => s.key === '-1,1,1')).toHaveLength(3); // the corner shared by the three faces
    // Straight from the front only its own face is offered, with its four edges and four corners.
    const front = cubeHotspots(Math.PI / 2, 0);
    expect(front).toHaveLength(9);
    expect(front.filter((s) => s.kind === 'edge')).toHaveLength(4);
    expect(front.filter((s) => s.kind === 'corner')).toHaveLength(4);
  });
});
