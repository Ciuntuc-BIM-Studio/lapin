/** A ceiling's grid moved or turned, its outline staying (report 184, decision 1271). */

import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { ceilingGridGrips, gridFrame, gridSpecOf, normTurn, turnTowards } from './ceilingGrid';

const ceiling = (props: Record<string, unknown> = {}): NodeDto =>
  ({ id: 'c', type: 'LapinCeiling', name: 'Ceiling', props: { contour: [[0, 0], [6, 0], [6, 4], [0, 4]], ...props } }) as unknown as NodeDto;
const spec = { tileWidth: 0.6, tileLength: 0.6, rotation: 0 };

describe('the ceiling grid', () => {
  it('starts, by default, half a cell short of the outline\'s middle, as the engine lays it', () => {
    const f = gridFrame(ceiling(), spec);
    expect(f.own).toBe(false);
    expect(f.origin.x).toBeCloseTo(2.7);
    expect(f.origin.y).toBeCloseTo(1.7);
  });
  it('takes the ceiling\'s own origin and turn', () => {
    const f = gridFrame(ceiling({ origin: [1, 2], gridRotation: 30 }), { ...spec, rotation: 15 });
    expect(f).toMatchObject({ origin: { x: 1, y: 2 }, own: true, turn: 30, angle: 45 });
  });
  it('reads the type\'s spec, the engine\'s defaults where it says nothing', () => {
    expect(gridSpecOf({ props: { spec: { tileWidth: 1.2, rotation: 90 } } } as unknown as NodeDto)).toEqual({ tileWidth: 1.2, tileLength: 0.6, rotation: 90 });
    expect(gridSpecOf(null)).toEqual(spec);
  });
  it('keeps a turn between −180 and 180, to a tenth of a degree', () => {
    expect(normTurn(370)).toBe(10);
    expect(normTurn(-190.04)).toBe(170);
    expect(normTurn(180)).toBe(180);
    expect(turnTowards({ x: 0, y: 0 }, { x: 1, y: 1 }, { ...spec, rotation: 15 })).toBe(30);
  });
  it('moves the origin by its grip, the outline left alone', () => {
    const [origin] = ceilingGridGrips(ceiling(), spec);
    expect(origin.key).toBe('gridOrigin');
    expect(origin.step!({ x: 1.25, y: 0.5 })).toEqual({ command: 'architecture.updateCeiling', args: { id: 'c', origin: [1.25, 0.5] } });
  });
  it('turns the grid about the origin shown, keeping a default origin where it was', () => {
    const turn = ceilingGridGrips(ceiling(), spec)[1];
    expect(turn.key).toBe('gridTurn');
    const r = turn.step!({ x: 2.7, y: 5 })!;
    expect(r.command).toBe('architecture.updateCeiling');
    expect(r.args.gridRotation).toBe(90);
    expect((r.args.origin as number[])[0]).toBeCloseTo(2.7);
    // Its own origin: only the turn.
    expect(ceilingGridGrips(ceiling({ origin: [0, 0] }), spec)[1].step!({ x: 0, y: -1 })!.args).toEqual({ id: 'c', gridRotation: -90 });
  });
  it('has no grips without an outline', () => {
    expect(ceilingGridGrips(ceiling({ contour: [] }), spec)).toEqual([]);
  });
});
