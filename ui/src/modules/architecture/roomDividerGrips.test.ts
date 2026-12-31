import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { roomDividerGrips } from './roomDividerGrips';

const divider = (shape: Record<string, unknown>, editable = true): NodeDto =>
  ({ id: 'd', type: 'IfcVirtualElement', name: 'Room separation line', props: { shape }, editable } as unknown as NodeDto);

describe("a room separation line's grips (forum topic 80)", () => {
  it('drags a line\'s end as one updateRoomDivider', () => {
    const g = roomDividerGrips(divider({ type: 'line', a: [0, 0], b: [4, 0] }));
    expect(g.map((x) => x.key)).toEqual(['start', 'end']);
    expect(g[1].step!({ x: 5, y: 0 })).toEqual({ command: 'architecture.updateRoomDivider', args: { id: 'd', shape: { type: 'line', a: [0, 0], b: [5, 0] } } });
  });

  it('moves a polyline\'s corner, takes one out, adds one in a side\'s middle and slides a side', () => {
    const g = roomDividerGrips(divider({ type: 'polyline', pts: [[0, 0], [4, 0], [4, 3]], closed: false }));
    const byKey = Object.fromEntries(g.map((x) => [x.key, x]));
    expect((byKey.p1.step!({ x: 4, y: 1 })!.args.shape as { pts: number[][] }).pts).toEqual([[0, 0], [4, 1], [4, 3]]);
    expect((byKey.p1.remove!()!.args.shape as { pts: number[][] }).pts).toEqual([[0, 0], [4, 3]]);
    expect((byKey.e0.insert!()!.args.shape as { pts: number[][] }).pts).toEqual([[0, 0], [2, 0], [4, 0], [4, 3]]);
    expect((byKey.e1.step!({ x: 5, y: 1.5 })!.args.shape as { pts: number[][] }).pts).toEqual([[0, 0], [5, 0], [5, 3]]);
  });

  it('resizes a circle by its radius, bends an arc through its middle, and gives none to a line it cannot edit', () => {
    const c = roomDividerGrips(divider({ type: 'circle', c: [0, 0], r: 1 }));
    expect((c.find((x) => x.key === 'r')!.step!({ x: 0, y: 2 })!.args.shape as { r: number }).r).toBeCloseTo(2, 9);
    const a = roomDividerGrips(divider({ type: 'arc', c: [0, 0], r: 1, start: 0, end: Math.PI }));
    const bent = a.find((x) => x.key === 'm')!.step!({ x: 0, y: 2 })!.args.shape as { type: string; r: number };
    expect(bent.type).toBe('arc');
    expect(bent.r).toBeGreaterThan(1);
    expect(roomDividerGrips(divider({ type: 'line', a: [0, 0], b: [1, 0] }, false))).toEqual([]);
  });
});
