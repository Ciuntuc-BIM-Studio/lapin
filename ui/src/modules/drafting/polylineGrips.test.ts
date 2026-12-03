/** A drafted polyline's grips, stage 3 of decision 998: Make arc / Make straight on a side, fillet and chamfer on a corner; JOIN's tolerance typed. */

import { describe, expect, it } from 'vitest';
import type { Grip, GripStep } from '../../platform/module';
import type { Shape } from '../../viewport/cad/shapes';
import { bendBulge, withBendsAndCorners } from './polylineGrips';
import { joinToleranceOf } from './joinTolerance';

type Poly = Extract<Shape, { type: 'polyline' }>;
const P = (x: number, y: number) => ({ x, y });
const save = (next: Shape): GripStep => ({ command: 'drafting.updateDraft', args: { shape: next } });
const gripsOf = (s: Poly): Grip[] => [
  ...s.pts.map((q, i) => ({ key: `p${i}`, kind: 'vertex' as const, at: q })),
  ...s.pts.slice(0, s.closed ? s.pts.length : s.pts.length - 1).map((q, i) => ({ key: `e${i}`, kind: 'edgeMid' as const, at: q })),
];

describe('a polyline\'s sides and corners on their grips', () => {
  const open: Poly = { type: 'polyline', pts: [P(0, 0), P(2, 0), P(2, 2)], closed: false };

  it('bends a straight side by a quarter bulge, out of a closed ring, and straightens an arc side', () => {
    const g = withBendsAndCorners(gripsOf(open), open, 'd1', save);
    const e0 = g.find((x) => x.key === 'e0')!;
    expect((e0.bend!()!.args.shape as Poly).bulges).toEqual([0.25, 0, 0]);
    expect(e0.straighten).toBeUndefined();
    const bent: Poly = { ...open, bulges: [0, 1, 0] };
    const e1 = withBendsAndCorners(gripsOf(bent), bent, 'd1', save).find((x) => x.key === 'e1')!;
    expect(e1.bend).toBeUndefined();
    expect((e1.straighten!()!.args.shape as Poly).bulges).toEqual([0, 0, 0]);
    // Anticlockwise ring: out is to the right, a positive bulge; clockwise: negative.
    expect(bendBulge({ type: 'polyline', pts: [P(0, 0), P(1, 0), P(1, 1)], closed: true })).toBe(0.25);
    expect(bendBulge({ type: 'polyline', pts: [P(0, 0), P(1, 1), P(1, 0)], closed: true })).toBe(-0.25);
  });

  it('fillets and chamfers a corner through the two sides that meet there; an open polyline\'s ends are no corners', () => {
    const g = withBendsAndCorners(gripsOf(open), open, 'd1', save);
    expect(g.find((x) => x.key === 'p0')!.corner).toBeUndefined();
    expect(g.find((x) => x.key === 'p2')!.corner).toBeUndefined();
    const c = g.find((x) => x.key === 'p1')!.corner!;
    expect(c.fillet(0.5)).toEqual({ command: 'drafting.fillet', args: { a: 'd1', atA: [1, 0], b: 'd1', atB: [2, 1], radius: 0.5 } });
    expect(c.chamfer(0.2)).toEqual({ command: 'drafting.chamfer', args: { a: 'd1', atA: [1, 0], b: 'd1', atB: [2, 1], d1: 0.2, d2: 0.2 } });
    // A closed one's first vertex is a corner: between its last side and its first.
    const ring: Poly = { type: 'polyline', pts: [P(0, 0), P(2, 0), P(2, 2), P(0, 2)], closed: true };
    const v0 = withBendsAndCorners(gripsOf(ring).map((x) => (x.kind === 'vertex' ? { ...x, key: x.key.replace('p', 'v') } : x)), ring, 'd2', save).find((x) => x.key === 'v0')!;
    expect(v0.corner!.fillet(1)!.args).toMatchObject({ atA: [0, 1], atB: [1, 0] });
  });
});

describe('JOIN\'s tolerance typed', () => {
  const parse = (s: string) => (/^[\d.]+ ?mm$/.test(s) ? Number(s.replace(/ ?mm/, '')) / 1000 : Number.isFinite(Number(s)) ? Number(s) / 1000 : null);
  it('is the engine\'s default when empty, 0 or auto; a length otherwise; bad when it does not read', () => {
    expect(joinToleranceOf('', parse)).toBeNull();
    expect(joinToleranceOf('  auto ', parse)).toBeNull();
    expect(joinToleranceOf('0', parse)).toBeNull();
    expect(joinToleranceOf('2', parse)).toBeCloseTo(0.002, 12);
    expect(joinToleranceOf('0.05 mm', parse)).toBeCloseTo(0.00005, 12);
    expect(joinToleranceOf('far', parse)).toBe('bad');
    expect(joinToleranceOf('-1', parse)).toBe('bad');
  });
});
