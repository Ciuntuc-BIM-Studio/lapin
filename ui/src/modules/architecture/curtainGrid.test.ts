import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { curtainGridGrips, curtainGridGrips3d, curtainLineArgs, gridLinesOf, gridLock, keptCurtainLine, lineUnlocked, otherSide } from './curtainGrid';
import { dropped, openSegment, unlockKeys } from './CurtainGridDialog';
import { objectSnapsOn, stepped } from '../../viewport/Grips3D';

/** A 6 m curtain wall along +x, 3 m high: lines along at 1.5, 3 (moved to 2.8), 4.5; one transom at 1.5. */
const wall = (curtainGrid?: unknown): NodeDto => ({
  id: 'cw', type: 'IfcCurtainWall', name: 'CW', props: {
    start: [0, 0], end: [6, 0], height: 3,
    gridLines: { u: [[0, '0', 'edge'], [1.5, '1', 'rule'], [2.8, '2', 'moved'], [4.5, '3', 'rule'], [6, '4', 'edge']], v: [[0, '0', 'edge'], [1.5, '1', 'rule'], [3, '2', 'edge']] },
    ...(curtainGrid ? { curtainGrid } : {}),
  },
} as unknown as NodeDto);
const c = { a: { x: 0, y: 0 }, b: { x: 6, y: 0 }, rise: 0 };

describe('the line a curtain wall is drawn on (decision 1174)', () => {
  it('tells addCurtainWall nothing on its centre, the face or the offset otherwise', () => {
    expect(curtainLineArgs({ line: 'centre', offset: 0.3 })).toEqual({});
    expect(curtainLineArgs({ line: 'offset', offset: 0 })).toEqual({});
    expect(curtainLineArgs({ line: 'exteriorFace', offset: 0 })).toEqual({ reference: 'exteriorFace' });
    expect(curtainLineArgs({ line: 'offset', offset: -0.1 })).toEqual({ reference: { kind: 'offset', offset: -0.1 } });
  });
  it('goes to the other side with Space, and reads the line a wall keeps', () => {
    expect(otherSide({ line: 'exteriorFace', offset: 0 }).line).toBe('interiorFace');
    expect(otherSide({ line: 'offset', offset: 0.2 })).toEqual({ line: 'offset', offset: -0.2 });
    expect(keptCurtainLine({ referenceLine: { kind: 'offset', offset: 0.05 } })).toEqual({ line: 'offset', offset: 0.05 });
    expect(keptCurtainLine({})).toEqual({ line: 'centre', offset: 0 });
  });
});

describe('the grid unlocked (decision 1175)', () => {
  it('reads the lines and the lock', () => {
    expect(gridLinesOf(wall().props).u.map((l) => l.at)).toEqual([0, 1.5, 2.8, 4.5, 6]);
    const lock = gridLock({ curtainGrid: { unlock: ['u:2'], gaps: ['mullion:1:0'] } });
    expect(lock).toEqual({ unlocked: false, keys: ['u:2'], edits: true });
    expect(lineUnlocked(lock, 'u', '2')).toBe(true);
    expect(lineUnlocked(lock, 'u', '1')).toBe(false);
    expect(lineUnlocked({ unlocked: false, keys: ['mullion:3'] }, 'u', '3')).toBe(true);
  });

  it('has no grips while locked; unlocked, one per line along in a plan, dropped where the pointer is along the wall', () => {
    expect(curtainGridGrips(wall(), c, 0)).toEqual([]);
    const grips = curtainGridGrips(wall({ unlocked: true }), c, 0);
    expect(grips.map((g) => g.key)).toEqual(['grid:u:1', 'grid:u:2', 'grid:u:3']);
    expect(grips[1].at.x).toBeCloseTo(2.8, 9);
    expect(grips[1].at.y).toBeCloseTo(0, 9);
    expect(grips[1].step!({ x: 2.2, y: 0.4 })).toEqual({ command: 'architecture.moveCurtainGridLine', args: { id: 'cw', dir: 'u', line: '2', at: 2.2 } });
    expect(grips[1].constrain!({ x: 2.2, y: 0.4 }, false)).toEqual({ x: 2.2, y: 0 });
    // A moved line's menu gives it back to its rule.
    expect(grips[1].menu!.map((m) => m.label)).toEqual(['Remove grid line', 'Back to the type\'s rule']);
    // Only the line unlocked alone.
    expect(curtainGridGrips(wall({ unlock: ['u:3'] }), c, 0).map((g) => g.key)).toEqual(['grid:u:3']);
  });

  it('in an elevation moves lines along and up; in 3D too', () => {
    // Looking north at the wall: right = +x, up = +z; the storey at 0.
    const view = { view: 'el', frame: { origin: [0, -5, 0], right: [1, 0, 0], up: [0, 0, 1], dir: [0, 1, 0] }, kind: 'elevation' };
    const grips = curtainGridGrips(wall({ unlocked: true }), c, 0, view);
    expect(grips.map((g) => g.key)).toEqual(['grid:u:1', 'grid:u:2', 'grid:u:3', 'grid:v:1']);
    const up = grips[3];
    expect(up.at).toEqual({ x: 3, y: 1.5 });
    expect(up.step!({ x: 3.4, y: 1.25 })).toEqual({ command: 'architecture.moveCurtainGridLine', args: { id: 'cw', dir: 'v', line: '1', at: 1.25 } });
    expect(grips[0].step!({ x: 1.1, y: 1.5 })!.args.at).toBe(1.1);
    // Seen end on, a line along has no grip.
    const side = { view: 'el2', frame: { origin: [-5, 0, 0], right: [0, -1, 0], up: [0, 0, 1], dir: [1, 0, 0] }, kind: 'elevation' };
    expect(curtainGridGrips(wall({ unlocked: true }), c, 0, side).map((g) => g.key)).toEqual(['grid:v:1']);
    const g3 = curtainGridGrips3d(wall({ unlocked: true }), c, 2);
    expect(g3.map((g) => g.key)).toEqual(['grid:u:1', 'grid:u:2', 'grid:u:3', 'grid:v:1']);
    expect(g3[3].at).toEqual({ x: 3, y: 0, z: 3.5 });
    expect(g3[0].step(0.3)!.args.at).toBe(1.8);
  });

  it('the board drops a line to the millimetre and unlocks the chosen alone', () => {
    expect(dropped(1.5, 30, 80)).toBe(1.875);
    expect(unlockKeys(['panel:1:0'], { dir: 'u', label: '2' })).toEqual(['panel:1:0', 'u:2', 'mullion:2']);
    expect(unlockKeys([], { dir: 'v', label: 'a1' })).toEqual(['v:a1']);
  });
});

describe('a segment left out on the grid board (decision 1227)', () => {
  const u = [{ at: 0, label: '0', kind: 'edge' as const }, { at: 1.5, label: '1', kind: 'rule' as const }, { at: 3, label: '2', kind: 'edge' as const }];
  const v = [{ at: 0, label: '0', kind: 'edge' as const }, { at: 1.5, label: '1', kind: 'rule' as const }, { at: 3, label: '2', kind: 'edge' as const }];
  it('lies along its bay at its level for a transom, up its row on its line for a mullion', () => {
    expect(openSegment('transom:1:1', u, v)).toEqual({ x0: 1.5, x1: 3, z0: 1.5, z1: 1.5 });
    expect(openSegment('mullion:1:0', u, v)).toEqual({ x0: 1.5, x1: 1.5, z0: 0, z1: 1.5 });
    expect(openSegment('transom:a7:1', u, v)).toBeNull();
  });
});

describe('grid lines in 3D (forum topic 401)', () => {
  const unlocked = wall({ unlocked: true });
  it('counts the snap step from the line\'s place, gives a right-click menu, and leaves a bend line alone', () => {
    const gs = curtainGridGrips3d(unlocked, c, 0);
    const g = gs.find((x) => x.key === 'grid:u:2')!;
    expect(g.measure).toBe(2.8);
    expect(stepped(0.3, 0.25, g.measure)).toBeCloseTo(0.2, 9);
    expect(stepped(0.33, 0)).toBe(0.33);
    expect(g.menu!.map((m) => m.label)).toEqual(['Remove grid line', 'Back to the type\'s rule']);
    expect(g.menu![0].run()).toEqual({ command: 'architecture.removeCurtainGridLine', args: { id: 'cw', dir: 'u', line: '2' } });
    const bent = wall({ unlocked: true });
    (bent.props.gridLines as { u: unknown[] }).u[1] = [1.5, '1', 'bend'];
    expect(curtainGridGrips3d(bent, c, 0).map((x) => x.key)).not.toContain('grid:u:1');
  });
  it('shows the distances to the lines either side as it moves, each typed to set it', () => {
    const g = curtainGridGrips3d(unlocked, c, 0).find((x) => x.key === 'grid:u:2')!;
    const [before, after] = g.dims!(0.2);
    expect(before.value).toBeCloseTo(1.5, 9);
    expect(after.value).toBeCloseTo(1.5, 9);
    expect(before.a).toEqual({ x: 1.5, y: 0, z: 1.5 });
    expect(before.set!(1.2)).toEqual({ command: 'architecture.moveCurtainGridLine', args: { id: 'cw', dir: 'u', line: '2', at: 2.7 } });
    expect(after.set!(1)).toEqual({ command: 'architecture.moveCurtainGridLine', args: { id: 'cw', dir: 'u', line: '2', at: 3.5 } });
    const t = curtainGridGrips3d(unlocked, c, 0).find((x) => x.key === 'grid:v:1')!;
    expect(t.dims!(0).map((d) => d.value)).toEqual([1.5, 1.5]);
  });
  it('takes no object snap with the snaps off, whatever a one-off snap says', () => {
    expect(objectSnapsOn({ osnap: false, gridOnly: false, snapOverride: null })).toBe(false);
    expect(objectSnapsOn({ osnap: true, gridOnly: false, snapOverride: null })).toBe(true);
    expect(objectSnapsOn({ osnap: true, gridOnly: true, snapOverride: null })).toBe(false);
    expect(objectSnapsOn({ osnap: false, gridOnly: false, snapOverride: 'endpoint' })).toBe(true);
  });
});
