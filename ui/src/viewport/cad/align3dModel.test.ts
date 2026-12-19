import { describe, expect, it } from 'vitest';
import { alignFacesArgs, parallel3, planeOfPick, upright, type FacePick } from './align3dModel';

/** Align in 3D (forum topic 421, item 4; decision 4041): the pick model. */
describe('align3d pick model', () => {
  it('takes the named face\'s normal, turned the way the triangle faces, and the point clicked', () => {
    const p = planeOfPick({ point: [0.15, 2, 1.2], normal: [0.999, 0.01, 0] }, { normal: [-1, 0, 0], outline: [] });
    expect(p).toEqual({ point: [0.15, 2, 1.2], normal: [1, 0, 0] });
  });

  it('falls back to the triangle\'s normal for a mesh, and refuses a curved face or an edge', () => {
    const p = planeOfPick({ point: [1, 2, 3], normal: [0, 0, 2] }, null);
    expect(p).toEqual({ point: [1, 2, 3], normal: [0, 0, 1] });
    expect(planeOfPick({ point: [1, 2, 3], normal: [1, 0, 0] }, { curve: true })).toBe('curved');
    expect(planeOfPick({ point: [1, 2, 3], normal: [1, 0, 0] }, { edge: true, normal: [1, 0, 0] })).toBe('curved');
    expect(planeOfPick({ point: [1, 2, 3] }, null)).toBeNull();
  });

  it('parallel either way, upright within 0.1°', () => {
    expect(parallel3({ point: [0, 0, 0], normal: [1, 0, 0] }, { point: [5, 0, 0], normal: [-1, 0, 0] })).toBe(true);
    const half = 0.5 * Math.PI / 180;
    expect(parallel3({ point: [0, 0, 0], normal: [1, 0, 0] }, { point: [5, 0, 0], normal: [Math.cos(half), Math.sin(half), 0] })).toBe(false);
    expect(upright({ point: [0, 0, 0], normal: [0, 1, 1e-5] })).toBe(true);
    expect(upright({ point: [0, 0, 0], normal: [0, 0, 1] })).toBe(false);
  });

  const wallFace: FacePick = { id: 'w', point: [0.15, 2, 1.2], normal: [1, 0, 0] };

  it('a hardscape\'s edge face onto a wall\'s face: the planes, with no turn', () => {
    const r = alignFacesArgs(wallFace, 'h', { point: [5, 1.5, 0.05], normal: [-1, 0, 0] });
    expect(r).toEqual({ args: { ids: ['h'], referenceId: 'w', referencePlane: { point: [0.15, 2, 1.2], normal: [1, 0, 0] }, plane: { point: [5, 1.5, 0.05], normal: [-1, 0, 0] } } });
  });

  it('two upright faces not parallel turn; a top onto a side is refused; the reference itself is refused', () => {
    const s = Math.sqrt(0.5);
    const r = alignFacesArgs(wallFace, 'v', { point: [3, 3, 1], normal: [-s, s, 0] });
    expect('args' in r && r.args.rotate).toBe(true);
    expect(alignFacesArgs(wallFace, 'slab', { point: [2, 2, 0], normal: [0, 0, 1] })).toHaveProperty('error');
    expect(alignFacesArgs(wallFace, 'w', { point: [0, 0, 0], normal: [1, 0, 0] })).toHaveProperty('error');
    const lock = alignFacesArgs(wallFace, 'h', { point: [5, 0, 0], normal: [1, 0, 0] }, { lock: true });
    expect('args' in lock && lock.args.lock).toBe(true);
  });
});
