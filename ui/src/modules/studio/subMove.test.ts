import { describe, expect, it } from 'vitest';
import { lineMoves, moveArgs, planeSnap, planeUnderCursor, previewMove, subPivot, type Star, type V3 } from './subMove';
import { dragTarget, redoneBy } from '../../viewport/subDrag';
import { arrowMovable, movable } from '../../viewport/subPick';
import { DRAG_PX, pastClick, picksOf } from './subMoveStore';
import { typedOnArrow } from './SubMove3D';

/**
 * The live preview of a solid's edges and vertices moved (docs/plan-studio-move-edges.md S3): its folds are the kernel's for the S1
 * cases (Lapin.Geometry/SubMove.cs, SubMoveTests), on the box x 0–2, y 0–1, z 0–1 m.
 */
const FACES: Record<string, { outline: number[][]; normal: number[]; side: string }> = {
  top: { outline: [[0, 0, 1], [2, 0, 1], [2, 1, 1], [0, 1, 1]], normal: [0, 0, 1], side: 'top' },
  bottom: { outline: [[0, 0, 0], [0, 1, 0], [2, 1, 0], [2, 0, 0]], normal: [0, 0, -1], side: 'bottom' },
  front: { outline: [[0, 0, 0], [2, 0, 0], [2, 0, 1], [0, 0, 1]], normal: [0, -1, 0], side: 'south' },
  back: { outline: [[2, 1, 0], [0, 1, 0], [0, 1, 1], [2, 1, 1]], normal: [0, 1, 0], side: 'north' },
  east: { outline: [[2, 0, 0], [2, 1, 0], [2, 1, 1], [2, 0, 1]], normal: [1, 0, 0], side: 'east' },
  west: { outline: [[0, 1, 0], [0, 0, 0], [0, 0, 1], [0, 1, 1]], normal: [-1, 0, 0], side: 'west' },
};
const star = (...names: string[]): Star => ({
  id: 'box', vertices: [],
  faces: names.map((n) => ({ ...FACES[n]!, holes: [], curved: false })),
  planes: names.map((n) => ({ point: FACES[n]!.outline[0]!, normal: FACES[n]!.normal, side: FACES[n]!.side })),
});
const sameLine = (a: [V3, V3], b: [V3, V3]) => {
  const eq = (p: V3, q: V3) => Math.hypot(p[0] - q[0], p[1] - q[1], p[2] - q[2]) < 1e-9;
  return (eq(a[0], b[0]) && eq(a[1], b[1])) || (eq(a[0], b[1]) && eq(a[1], b[0]));
};

describe('the preview of a move', () => {
  it('keeps every face flat when the top edge rises straight up: the top one sloping face, the sides trapezoids', () => {
    const p = previewMove(star('top', 'front', 'west', 'east'), [[0, 0, 1], [2, 0, 1]], [0, 0, 0.5]);
    expect(p.refused).toBeNull();
    expect(p.faces).toHaveLength(4);
    expect(p.folded).toBe(0);
    expect(p.folds).toEqual([]);
  });

  it('folds the top at the ear of a corner raised, the two sides it lies in staying one face each (7 faces on the solid)', () => {
    const p = previewMove(star('top', 'back', 'east'), [[2, 1, 1]], [0, 0, 0.5]);
    expect(p.refused).toBeNull();
    // The top's two pieces, the back and the east side whole: the solid's 6 faces become 7, as the kernel's.
    expect(p.faces).toHaveLength(4);
    expect(p.folded).toBe(1);
    expect(p.folds).toHaveLength(1);
    expect(sameLine(p.folds[0]!, [[2, 0, 1], [0, 1, 1]])).toBe(true);
  });

  it('takes the other diagonal with Alt (fold: other)', () => {
    const p = previewMove(star('top', 'back', 'east'), [[2, 1, 1]], [0, 0, 0.5], 'other');
    expect(p.folded).toBe(1);
    expect(sameLine(p.folds[0]!, [[2, 1, 1.5], [0, 0, 1]])).toBe(true);
  });

  it('raises a line across the top into a ridge: the top in two slopes, the ends gables, nothing folded', () => {
    const p = previewMove(star('top', 'front', 'back'), [], [0, 0, 0.5], 'auto', [[[1, 0, 1], [1, 1, 1]]]);
    expect(p.refused).toBeNull();
    // Two slopes and two pentagons.
    expect(p.faces).toHaveLength(4);
    expect(p.folded).toBe(0);
    expect(p.faces.filter((f) => f.loop.length === 5)).toHaveLength(2);
    expect(Math.max(...p.faces.flatMap((f) => f.loop.map((q) => q[2])))).toBeCloseTo(1.5, 9);
  });

  it('slides a corner within the top and the back: the side it leaves folds at its ear', () => {
    const p = previewMove(star('top', 'back', 'east'), [[2, 1, 1]], [0.3, 0, 0]);
    expect(p.refused).toBeNull();
    expect(p.folded).toBe(1);
    expect(p.faces).toHaveLength(4);
  });

  it('refuses a corner brought onto another, and a face turned over, in the kernel\'s words', () => {
    expect(previewMove(star('top', 'front', 'west', 'east'), [[0, 0, 1], [2, 0, 1]], [0, 0, -1]).refused).toMatch(/onto another corner/);
    // The corner pushed far through the bottom turns the east side over.
    const deep = previewMove(star('top', 'back', 'east'), [[2, 1, 1]], [0, -2, 0]);
    expect(deep.refused).not.toBeNull();
    expect(previewMove(star('top', 'back', 'east'), [[2, 1, 1]], [0, 0, 0]).refused).toBeNull();
  });

  it('says whether a line moved slides on its face or rises as an edge', () => {
    expect(lineMoves([0, 0, 1], [0.2, 0, 0])).toBe('slide');
    expect(lineMoves([0, 0, 1], [0, 0, 0.2])).toBe('edge');
  });

  it('rounds what it sends and says the fold only when it is the other', () => {
    expect(moveArgs('b', [{ kind: 'vertex', point: [2, 1, 1] }], [0, 0, 0.1 + 0.2], 'auto')).toEqual({ id: 'b', picks: [{ kind: 'vertex', point: [2, 1, 1] }], by: [0, 0, 0.3] });
    expect(moveArgs('b', [], [0, 0, 1], 'other', true)).toMatchObject({ fold: 'other', dryRun: true });
  });
});

describe('In the plane of a neighbouring face', () => {
  // A plain axonometric: x to the right, z up, y a little up and right; 100 px a metre.
  const project = (p: V3) => ({ x: p[0] * 100 + p[1] * 30, y: -p[2] * 100 - p[1] * 30 });
  const planes = star('top', 'back', 'east').planes;

  it('brings the corner into the plane of the face it is near, named', () => {
    const s = planeSnap([2, 1, 1], [2.02, 1, 1.5], planes, project);
    expect(s?.sides).toEqual(['east']);
    expect(s!.point[0]).toBeCloseTo(2, 9);
    expect(s!.point[2]).toBeCloseTo(1.5, 9);
  });

  it('takes the line where two planes meet when both are near', () => {
    const s = planeSnap([2, 1, 1], [2.02, 1.03, 1.5], planes, project);
    expect(s?.sides.sort()).toEqual(['east', 'north']);
    expect(s!.point).toEqual([2, 1, 1.5]);
  });

  it('drags the corner on the side the cursor sees more face-on than the level', () => {
    // Looking west at the east side, a little down: the ray meets the plane x = 2 above the corner.
    const on = planeUnderCursor([2, 1, 1], { origin: [10, 1.2, 3], dir: [-1, 0, -0.15] }, planes);
    expect(on?.normal).toEqual([1, 0, 0]);
    expect(on!.point[0]).toBeCloseTo(2, 9);
    expect(on!.point[2]).toBeCloseTo(1.8, 9);
    // From high above, the level wins.
    expect(planeUnderCursor([2, 1, 1], { origin: [3, 1.5, 20], dir: [-0.1, 0, -1] }, planes)).toBeNull();
  });

  it('offers nothing when the target is far from every plane', () => {
    expect(planeSnap([2, 1, 1], [2.5, 1.5, 1.5], planes, project)).toBeNull();
  });
});

describe('the drag shared with the SubD cage', () => {
  const parse = (s: string) => (Number.isFinite(Number(s)) ? Number(s) : null);
  const base = { x: 2, y: 1, z: 1 };

  it('goes a typed distance along the axis held, even with the cursor on the base', () => {
    expect(dragTarget({ base, at: { point: base, kind: 'On face' }, lock: { axis: 'blue' }, text: '0.5' }, parse)).toEqual({ x: 2, y: 1, z: 1.5 });
  });

  it('takes dx,dy,dz typed as the move itself, else the point inferred', () => {
    expect(dragTarget({ base, at: null, lock: null, text: '0.1,0,0.2' }, parse)).toEqual({ x: 2.1, y: 1, z: 1.2 });
    expect(dragTarget({ base, at: { point: { x: 2, y: 1, z: 3 }, kind: 'On blue axis' }, lock: null, text: '' }, parse)).toEqual({ x: 2, y: 1, z: 3 });
  });

  it('makes a move dropped that long instead when a distance is typed after the release', () => {
    expect(redoneBy({ x: 0, y: 0, z: 0.37 }, '0.5', parse)).toEqual({ x: 0, y: 0, z: 0.5 });
    expect(redoneBy({ x: 0, y: 0, z: 0.37 }, '', parse)).toBeNull();
  });
});

describe('several picks, a hip ridge and a plateau (S4)', () => {
  it('raises two opposite top edges together: the top stays one face, every side flat', () => {
    const p = previewMove(star('top', 'front', 'back', 'west', 'east'), [[0, 0, 1], [2, 0, 1], [0, 1, 1], [2, 1, 1]], [0, 0, 0.5]);
    expect(p.refused).toBeNull();
    expect(p.faces).toHaveLength(5);
    expect(p.folded).toBe(0);
  });

  it('raises a hip ridge from lines drawn one by one: the top in four flat slopes, nothing folded, as the kernel', () => {
    const r1: number[] = [0.5, 0.5, 1], r2: number[] = [1.5, 0.5, 1];
    const cuts = [[r1, r2], [[0, 1, 1], r1], [r2, [2, 0, 1]], [[0, 0, 1], r1], [[2, 1, 1], r2]];
    const p = previewMove(star('top'), [r1, r2], [0, 0, 0.5], 'auto', [], { cuts });
    expect(p.refused).toBeNull();
    expect(p.faces).toHaveLength(4);
    expect(p.folded).toBe(0);
    expect(p.faces.filter((f) => f.loop.length === 4)).toHaveLength(2);
    expect(p.faces.filter((f) => f.loop.length === 3)).toHaveLength(2);
  });

  it('raises a loop drawn inside the top as a plateau: its top and one side per side of the loop; refused when it leaves the face', () => {
    const loop = [[0.5, 0.25, 1], [1.5, 0.25, 1], [1.5, 0.75, 1], [0.5, 0.75, 1]];
    const p = previewMove(star('top'), [], [0, 0, 0.4], 'auto', [], { loops: [loop] });
    expect(p.refused).toBeNull();
    expect(p.faces).toHaveLength(5);
    expect(Math.max(...p.faces.flatMap((f) => f.loop.map((q) => q[2])))).toBeCloseTo(1.4, 9);
    const out = previewMove(star('top'), [], [0, 0, 0.4], 'auto', [], { loops: [[[1.5, 0.5, 1], [2.5, 0.5, 1], [2.5, 0.8, 1]]] });
    expect(out.refused).toMatch(/inside a face/);
  });
});

describe('the gizmo on a sub-selection (S4)', () => {
  it('stands at the middle of what moves: two top edges, the middle of the top', () => {
    expect(subPivot([[0, 0, 1], [2, 0, 1], [0, 1, 1], [2, 1, 1]])).toEqual({ x: 1, y: 0.5, z: 1 });
    expect(subPivot([])).toBeNull();
  });
});

describe('the gizmo\'s arrows on a line or a face (decision 5314)', () => {
  const face = { kind: 'face' as const, id: 'box', name: 'Box', point: [1, 0.5, 1], normal: [0, 0, 1], outline: FACES.top!.outline, side: 'top' };
  it('a face is moved by the arrows, a region drawn on a view is not, and Move on the chip stays for edges, corners and lines', () => {
    expect(arrowMovable(face)).toBe(true);
    expect(arrowMovable({ ...face, region: true })).toBe(false);
    expect(movable(face)).toBe(false);
  });
  it('a face is sent as its point and normal, moved by its corners, the pivot at its middle', () => {
    const o = picksOf(face);
    expect(o.picks).toEqual([{ kind: 'face', point: [1, 0.5, 1], normal: [0, 0, 1] }]);
    expect(o.kind).toBe('face');
    expect(subPivot(o.corners)).toEqual({ x: 1, y: 0.5, z: 1 });
  });
  it('the top moved along its normal is pushed up, the four sides following flat', () => {
    const out = previewMove(star('top', 'front', 'back', 'east', 'west'), FACES.top!.outline, [0, 0, 0.5]);
    expect(out.refused).toBeNull();
    expect(out.folded).toBe(0);
    expect(out.faces).toHaveLength(5);
  });
  it('a click on the arrow (a wobble of a few pixels) is no drag', () => {
    expect(pastClick({ x: 100, y: 100 }, 101, 102)).toBe(false);
    expect(pastClick({ x: 100, y: 100 }, 100, 100 - DRAG_PX - 1)).toBe(true);
  });
  it('after a click on the blue arrow a distance typed goes up, a negative one down, wherever the pointer drifted', () => {
    const base = { x: 1, y: 0, z: 1 };
    // The pointer drifted below the base on the axis: a drag would go down.
    const at = { point: { x: 1, y: 0, z: 0.98 }, kind: 'On blue axis' } as never;
    const job = { arrow: { x: 0, y: 0, dragged: false }, lock: { axis: 'blue' as const }, text: '0.5', at, base };
    expect(dragTarget(typedOnArrow(job), Number)).toEqual({ x: 1, y: 0, z: 1.5 });
    expect(dragTarget(typedOnArrow({ ...job, text: '-0.5' }), Number)).toEqual({ x: 1, y: 0, z: 0.5 });
    // Dragged: Move's rule, along the drag.
    expect(dragTarget(typedOnArrow({ ...job, arrow: { x: 0, y: 0, dragged: true } }), Number)!.z).toBeCloseTo(0.5, 9);
  });
});
