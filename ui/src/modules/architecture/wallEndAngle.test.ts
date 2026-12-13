import { describe, expect, it } from 'vitest';
import type { NodeDto, RelationDto } from '../../engine/protocol';
import type { Arc } from '../../viewport/arc';
import { endAngleGrips, endAngleOf, endAngleThrough, endCutPoint, endJoined } from './wallEndAngle';

/** In-app report #307 (decision 3340): a wall's free end bevelled by its grip in plan. */
describe('wall end angle', () => {
  // A 200 mm wall along x, 4 m long, its axis in the middle.
  const c: Arc = { a: { x: 0, y: 0 }, b: { x: 4, y: 0 }, rise: 0 };
  const faces = { left: 0.1, right: -0.1 };

  it('puts the grip on the cut line at the left face: 45° at the end is 100 mm on past it', () => {
    const p = endCutPoint(c, 'end', 45, 0.1)!;
    expect(p.x).toBeCloseTo(4.1, 9);
    expect(p.y).toBeCloseTo(0.1, 9);
    // At the start the way out is −x: the left face 100 mm before it.
    const s = endCutPoint(c, 'start', 45, 0.1)!;
    expect(s.x).toBeCloseTo(-0.1, 9);
  });

  it('reads the angle back from where the grip is dropped, held within 80°', () => {
    expect(endAngleThrough(c, 'end', { x: 4.1, y: 0.1 })).toBeCloseTo(45, 6);
    expect(endAngleThrough(c, 'end', { x: 3.9, y: 0.1 })).toBeCloseTo(-45, 6);
    expect(endAngleThrough(c, 'end', { x: 4, y: 0.5 })).toBeCloseTo(0, 6);
    expect(endAngleThrough(c, 'end', { x: 9, y: 0.1 })).toBe(80);
    expect(endAngleThrough(c, 'end', { x: 5, y: 0 })).toBeNull();
    // Dropped on the right face's side the same line gives the same angle.
    expect(endAngleThrough(c, 'end', { x: 3.9, y: -0.1 })).toBeCloseTo(45, 6);
  });

  it('offers a grip per free end, one command each, and squares a bevelled end from its menu', () => {
    const grips = endAngleGrips('w', c, { endAngle: 30 }, faces, (end) => end === 'end');
    expect(grips.map((g) => g.key)).toEqual(['angle:end']);
    expect(grips[0].at.x).toBeCloseTo(4 + 0.1 * Math.tan(Math.PI / 6), 9);
    expect(grips[0].step!({ x: 4.1, y: 0.1 })).toEqual({ command: 'architecture.setWallEndAngle', args: { ids: ['w'], end: 'end', angle: 45 } });
    expect(grips[0].menu![0].run()).toEqual({ command: 'architecture.setWallEndAngle', args: { ids: ['w'], end: 'end', angle: 0 } });
    expect(endAngleOf({ endAngle: 30 }, 'start')).toBe(0);
    // A curved wall has none.
    expect(endAngleGrips('w', { ...c, rise: 0.5 }, {}, faces, () => true)).toEqual([]);
  });

  it('knows an end joined to another wall', () => {
    const node = (id: string, start: number[], end: number[]) => ({ id, type: 'IfcWall', props: { start, end } }) as unknown as NodeDto;
    const nodes = new Map([['w', node('w', [0, 0], [4, 0])], ['t', node('t', [4, -2], [4, 2])]]);
    const rels: RelationDto[] = [{ id: 'r', class: 'IfcRelConnectsPathElements', relating: 'w', related: ['t'] }];
    const axis = (n: NodeDto): Arc => ({ a: { x: (n.props.start as number[])[0], y: (n.props.start as number[])[1] }, b: { x: (n.props.end as number[])[0], y: (n.props.end as number[])[1] }, rise: 0 });
    expect(endJoined('w', c, 'end', nodes, rels, () => 0.2, axis)).toBe(true);
    expect(endJoined('w', c, 'start', nodes, rels, () => 0.2, axis)).toBe(false);
  });
});
