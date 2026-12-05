/** The edge palette (forum topic 375, decision 1135): what a click on a side or a corner offers, and the one command each makes. */

import { describe, expect, it } from 'vitest';
import type { Grip, GripStep, Vec2 } from '../platform/module';
import { outlineGrips, pathGrips, tangentRise, withSplit } from './gripKit';
import { edgeItems, paletteAlong, paletteOfGrip, tangentEnd, vertexItems, type PaletteItem } from './edgePalette';
import { arcTangentFrom } from './arc';
import { sideArc, sidesOf } from '../modules/drafting/polylineGrips';
import type { Shape } from './cad/shapes';

const P = (x: number, y: number): Vec2 => ({ x, y });
const close = (a: number, b: number) => expect(a).toBeCloseTo(b, 9);
type Saved = { pts: Vec2[]; arcs?: number[] };
const save = (o: Saved): GripStep => ({ command: 'x.update', args: { points: o.pts.map((p) => [p.x, p.y]), arcs: o.arcs } });
// A 4 × 2 rectangle, anticlockwise, whose edges may be curved.
const square = (): Grip[] => outlineGrips({ pts: [P(0, 0), P(4, 0), P(4, 2), P(0, 2)] }, save, {
  fillet: (index, radius) => ({ command: 'x.roundCorner', args: { index, radius } }),
  chamfer: (index, distance) => ({ command: 'x.chamferCorner', args: { index, distance } }),
}).map((g) => ({ ...g, owner: 's1' }));
const item = (items: PaletteItem[], id: PaletteItem['id']) => items.find((i) => i.id === id)!;
const pointsOf = (s: GripStep | null) => (s!.args.points as number[][]);

describe('tangentRise', () => {
  it('is the arc leaving the start along the direction, as arcTangentFrom makes it', () => {
    for (const dir of [P(1, 0), P(0, 1), P(1, -0.3), P(-0.2, 1)]) {
      const a = P(0, 0), b = P(3, 1);
      const want = arcTangentFrom(a, dir, b)!;
      close(tangentRise(a, b, dir, 'start')!, want.rise);
    }
  });
  it('comes into the end along the direction (the same arc read backwards), 0 along the chord, none straight back', () => {
    // From (0,0) heading east to (1,1) heading north: a quarter circle turning left, bulging to the right of its chord.
    const r = tangentRise(P(0, 0), P(1, 1), P(0, 1), 'end')!;
    close(r, tangentRise(P(0, 0), P(1, 1), P(1, 0), 'start')!);
    expect(r).toBeLessThan(0);
    close(tangentRise(P(0, 0), P(2, 0), P(1, 0), 'start')!, 0);
    expect(tangentRise(P(0, 0), P(2, 0), P(-1, 0), 'start')).toBeNull();
  });
});

describe('a side of an outline', () => {
  it('offers insert, curve, tangent, offset and offset all; each makes the outline\'s own update', () => {
    const all = square();
    const e0 = all.find((g) => g.key === 'e0')!;
    const items = edgeItems(e0, P(1, 0));
    expect(items.map((i) => i.id)).toEqual(['insert', 'curve', 'tangent', 'offset', 'offsetAll']);
    // Insert new node: a corner where it was clicked.
    const ins = item(items, 'insert').action;
    expect(ins.kind === 'run' && pointsOf(ins.step())).toEqual([[0, 0], [1, 0], [4, 0], [4, 2], [0, 2]]);
    // Curve edge: the arc through the cursor (2, -1): a rise of 1 to the right of the edge's way.
    const curve = item(items, 'curve').action;
    expect(curve.kind).toBe('drag');
    if (curve.kind !== 'drag') return;
    close((curve.step!(P(2, -1))!.args.arcs as number[])[0], -1);
    expect(curve.preview!(P(2, -1)).length).toBeGreaterThan(2);
    // Offset edge: kept across the side; moved down by 0.5, its ends sliding along the sides beside it.
    const off = item(items, 'offset').action;
    if (off.kind !== 'drag') throw new Error('drag');
    expect(off.normal).toEqual({ x: -0, y: 1 });
    expect(pointsOf(off.step!(P(1, -0.5)))).toEqual([[0, -0.5], [4, -0.5], [4, 2], [0, 2]]);
    expect(item(items, 'offsetAll').action.kind).toBe('offsetAll');
  });

  it('keeps the arc tangent to the side before or after it, at the end the cursor is nearer', () => {
    const e0 = square().find((g) => g.key === 'e0')!;
    const side = e0.side!;
    // Before: the left side comes down into (0, 0); after: the right side goes up from (4, 0).
    close(side.before!.y, -1);
    close(side.after!.y, 1);
    expect(tangentEnd(side, P(0.5, 0))).toBe('start');
    expect(tangentEnd(side, P(3.5, 0))).toBe('end');
    const tan = item(edgeItems(e0, P(2, 0)), 'tangent').action;
    if (tan.kind !== 'drag') throw new Error('drag');
    // Leaving (0, 0) heading down, to (4, 0): a half circle below, its rise 2 to the right.
    close((tan.step!(P(0.5, 0))!.args.arcs as number[])[0], -2);
    close((tan.step!(P(3.5, 0))!.args.arcs as number[])[0], -2);
  });

  it('offers Make straight on a curved side; an outline that cannot curve offers no curve', () => {
    const bent = outlineGrips({ pts: [P(0, 0), P(4, 0), P(4, 2), P(0, 2)], arcs: [-1, 0, 0, 0] }, save, { fillet: () => null, chamfer: () => null });
    const items = edgeItems(bent.find((g) => g.key === 'e0')!, P(2, -1));
    const st = item(items, 'straight').action;
    expect(st.kind === 'run' && (st.step()!.args.arcs as number[])[0]).toBe(0);
    const plain = outlineGrips({ pts: [P(0, 0), P(4, 0), P(4, 2)] }, save);
    expect(edgeItems(plain.find((g) => g.key === 'e0')!, P(2, 0)).map((i) => i.id)).toEqual(['insert', 'offset', 'offsetAll']);
  });

  it('a click on a curved side\'s round grip is a click on its side, the point on the arc', () => {
    const bent = outlineGrips({ pts: [P(0, 0), P(4, 0), P(4, 2), P(0, 2)], arcs: [-1, 0, 0, 0] }, save, { fillet: () => null, chamfer: () => null }).map((g) => ({ ...g, owner: 's1' }));
    const round = bent.find((g) => g.key === 'a0')!;
    const pal = paletteOfGrip([round], bent)!;
    expect(pal.kind).toBe('edge');
    expect(pal.target.key).toBe('e0');
    close(pal.at.y, -1);
  });

  it('a click along a side, not on a grip: the nearest side within reach, the point clicked on it', () => {
    const all = square();
    const pal = paletteAlong(all, P(3, 1.97), 0.05)!;
    expect(pal.target.key).toBe('e2');
    close(pal.at.x, 3);
    close(pal.at.y, 2);
    expect(paletteAlong(all, P(2, 1), 0.05)).toBeNull();
  });
});

describe('a corner', () => {
  it('offers move, fillet, chamfer, remove and offset all (out along the bisector)', () => {
    const all = square();
    const v1 = all.find((g) => g.key === 'v1')!;
    const items = vertexItems(v1, all);
    expect(items.map((i) => i.id)).toEqual(['move', 'fillet', 'chamfer', 'remove', 'offsetAll']);
    const f = item(items, 'fillet').action;
    expect(f.kind === 'ask' && f.step(0.3)).toEqual({ command: 'x.roundCorner', args: { index: 1, radius: 0.3 } });
    const off = item(items, 'offsetAll').action;
    if (off.kind !== 'offsetAll') throw new Error('offsetAll');
    close(off.grips[0].normal.x, Math.SQRT1_2);
    close(off.grips[0].normal.y, -Math.SQRT1_2);
  });

  it('fillet and chamfer are offered disabled where a side is curved; a grip with only its drag opens no palette', () => {
    const bent = outlineGrips({ pts: [P(0, 0), P(4, 0), P(4, 2), P(0, 2)], arcs: [-1, 0, 0, 0] }, save, { fillet: () => null, chamfer: () => null });
    const items = vertexItems(bent.find((g) => g.key === 'v1')!, bent);
    expect(item(items, 'fillet').disabled).toBe(true);
    const end: Grip = { key: 'start', kind: 'end', at: P(0, 0), step: () => null };
    expect(paletteOfGrip([end], [end])).toBeNull();
  });
});

describe('a wall or a beam (a path)', () => {
  const update = (s: Vec2, e: Vec2, rise: number): GripStep => ({ command: 'architecture.updateWall', args: { x1: s.x, y1: s.y, x2: e.x, y2: e.y, arc: rise } });
  it('Insert new node splits it there; Curve edge bends it through the cursor; Offset edge moves it whole', () => {
    const grips = withSplit(pathGrips({ a: P(0, 0), b: P(6, 0), rise: 0 }, update), 'w1');
    const pal = paletteOfGrip([grips.find((g) => g.key === 'arc')!], grips)!;
    expect(pal.items.map((i) => i.id)).toEqual(['insert', 'curve', 'offset']);
    const ins = item(edgeItems(pal.target, P(2, 0)), 'insert').action;
    expect(ins.kind === 'run' && ins.step()).toEqual({ command: 'element.split', args: { id: 'w1', at: [2, 0] } });
    const curve = item(pal.items, 'curve').action;
    if (curve.kind !== 'drag') throw new Error('drag');
    close(curve.step!(P(3, 1))!.args.arc as number, 1);
    const off = item(pal.items, 'offset').action;
    if (off.kind !== 'drag') throw new Error('drag');
    expect(off.step!(P(3, 0.4))!.args).toMatchObject({ x1: 0, y1: 0.4, x2: 6, y2: 0.4, arc: 0 });
  });
});

describe('a drafted polyline\'s sides', () => {
  type Poly = Extract<Shape, { type: 'polyline' }>;
  const saveShape = (next: Shape): GripStep => ({ command: 'drafting.updateDraft', args: { shape: next } });
  it('bends a side to a bulge (tan θ/4, to the right when positive) and back', () => {
    const s: Poly = { type: 'polyline', pts: [P(0, 0), P(4, 0), P(4, 2)], closed: false };
    const { sides, offsetAll } = sidesOf(s, saveShape);
    expect(offsetAll).toBeUndefined();
    expect(sides[0].before).toBeUndefined();
    close(sides[0].after!.y, 1);
    // A rise of 2 to the right of a 4 m side: a half circle, bulge 1.
    expect((sides[0].bendTo!(-2)!.args.shape as Poly).bulges).toEqual([1, 0, 0]);
    close(sideArc(P(0, 0), P(4, 0), 1).rise, -2);
  });
  it('puts a node on an arc side, each part turning its share; offsets a closed one whole', () => {
    const s: Poly = { type: 'polyline', pts: [P(0, 0), P(4, 0), P(4, 2), P(0, 2)], closed: true, bulges: [1, 0, 0, 0] };
    const { sides, offsetAll } = sidesOf(s, saveShape);
    // The half circle below (0,0)–(4,0) split at its lowest point: two quarter circles, tan(π/8) each.
    const next = sides[0].insertAt!(P(2, -3))!.args.shape as Poly;
    close(next.pts[1].x, 2);
    close(next.pts[1].y, -2);
    close(next.bulges![0], Math.tan(Math.PI / 8));
    close(next.bulges![1], Math.tan(Math.PI / 8));
    expect(next.bulges!.length).toBe(5);
    const g = offsetAll!(1);
    close(g.normal.x, 1);
    close(g.outline.arcs![0], -2);
    const back = g.save({ pts: [P(0, 0), P(4, 0), P(4, 2), P(0, 2)], arcs: [-2, 0, 0, 0] })!.args.shape as Poly;
    close(back.bulges![0], 1);
  });
});
