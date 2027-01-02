import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../engine/protocol';
import {
  angleAbout, commandHandles, frameFor, gizmoShown, gizmoUsable, holdAxisOf, holdHandle, holdKeyTaken, inFrame, moveRequest, nextHold, planAngleOf, planeFrame, rayOnPlane, toStep,
  turnRequest, typedValue, upright, worthIt, WORLD,
  typedMark, activeFor, holdOfActive, toggleActive, typedBy, typedTaken, turnedFrame,
} from './gizmoModel';
import { parseLength as parseIn } from '../engine/unitsStore';

const node = (props: Record<string, unknown>): NodeDto => ({ id: 'a', type: 'IfcWall', name: 'W', props } as unknown as NodeDto);
const len = (t: string) => (/^-?\d+(\.\d+)?$/.test(t.trim()) ? Number(t) / 1000 : null);

describe('gizmo3d (in-app idea #322, forum topic 541)', () => {
  it('turns its axes to an element\'s run, a work plane, or keeps the world\'s', () => {
    expect(planAngleOf(node({ start: [0, 0], end: [0, 5] }))).toBeCloseTo(90, 9);
    expect(planAngleOf(node({ rotation: 30 }))).toBe(30);
    const local = frameFor('local', node({ start: [0, 0], end: [0, 5] }), null);
    expect(local.x.x).toBeCloseTo(0, 9); expect(local.x.y).toBeCloseTo(1, 9); expect(local.z.z).toBe(1);
    expect(frameFor('plane', undefined, null)).toBe(WORLD);
    // A wall's face plane facing south: its x runs east, its y up, its z out to the south.
    const f = planeFrame({ right: { x: 1, y: 0, z: 0.2 }, normal: { x: 0, y: -1, z: 0 } });
    expect(f.x.z).toBeCloseTo(0.2 / Math.hypot(1, 0.2), 9);
    expect(f.y.z).toBeGreaterThan(0.9);
  });

  it('measures a turn counter-clockwise seen from the axis\' tip, and a move in the frame', () => {
    const c = { x: 0, y: 0, z: 0 };
    expect(angleAbout(c, { x: 0, y: 0, z: 1 }, { x: 1, y: 0, z: 0 }, { x: 0, y: 2, z: 5 })).toBeCloseTo(90, 9);
    expect(angleAbout(c, { x: 0, y: 0, z: -1 }, { x: 1, y: 0, z: 0 }, { x: 0, y: 2, z: 0 })).toBeCloseTo(-90, 9);
    const by = inFrame(frameFor('local', node({ rotation: 90 }), null), { x: 2, z: 1 });
    expect(by.x).toBeCloseTo(0, 9); expect(by.y).toBeCloseTo(2, 9); expect(by.z).toBe(1);
    expect(rayOnPlane(c, { x: 0, y: 0, z: 1 }, { origin: { x: 1, y: 1, z: 5 }, dir: { x: 0, y: 0, z: -1 } })).toEqual({ x: 1, y: 1, z: 0 });
    expect(rayOnPlane(c, { x: 0, y: 0, z: 1 }, { origin: { x: 1, y: 1, z: 5 }, dir: { x: 0, y: 0, z: 1 } })).toBeNull();
  });

  it('turns about an upright with element.transform, and leaves any other axis to the module', () => {
    const at = { x: 2, y: 3, z: 1 };
    expect(turnRequest(['w'], at, { x: 0, y: 0, z: 1 }, 45, false)).toEqual({ command: 'element.transform', args: { ids: ['w'], op: 'rotate', center: [2, 3], angle: 45 } });
    expect(turnRequest(['w'], at, { x: 0, y: 0, z: -1 }, 45, true)).toEqual({ command: 'element.transform', args: { ids: ['w'], op: 'rotate', center: [2, 3], angle: -45, copy: true } });
    expect(turnRequest(['w'], at, { x: 1, y: 0, z: 0 }, 90, false)).toBeNull();
    expect(upright({ x: 0, y: 0, z: 3 })).toBe(true);
  });

  it('reads typed values: a length, two in a plane, degrees, a factor or a percentage', () => {
    expect(typedValue({ kind: 'move', axis: 'x' }, '250', len)).toBe(0.25);
    expect(typedValue({ kind: 'plane', normal: 'z' }, '1000, -500', len)).toEqual([1, -0.5]);
    expect(typedValue({ kind: 'plane', normal: 'z' }, '1000', len)).toBeNull();
    expect(typedValue({ kind: 'turn', axis: 'y' }, '90°', len)).toBe(90);
    expect(typedValue({ kind: 'scale', axis: 'all' }, '150%', len)).toBe(1.5);
    expect(typedValue({ kind: 'scale', axis: 'x' }, 'x2', len)).toBe(2);
    expect(typedValue({ kind: 'scale', axis: 'x' }, '0', len)).toBeNull();
  });

  it('keeps values to their steps and sends only what changes something', () => {
    expect(toStep(0.237, 0.05)).toBeCloseTo(0.25, 9);
    expect(toStep(37, 15)).toBe(30);
    expect(toStep(0.237, 0)).toBe(0.237);
    expect(worthIt({ kind: 'move', axis: 'x' }, { by: { x: 0.00005, y: 0, z: 0 } })).toBe(false);
    expect(worthIt({ kind: 'turn', axis: 'z' }, { degrees: 15 })).toBe(true);
    expect(worthIt({ kind: 'scale', axis: 'all' }, { factor: 1 })).toBe(false);
  });
});

describe('the gizmo\'s mode and where it shows (docs/plan-gizmo-universal.md, stage 1)', () => {
  const none = { studioTab: false, studioSelection: false, subPick: false };
  it('is never in off, always in always, and in studio only with the Studio tab, Studio solids selected or a Studio sub-pick', () => {
    expect(gizmoShown('off', { studioTab: true, studioSelection: true, subPick: true })).toBe(false);
    expect(gizmoShown('always', none)).toBe(true);
    expect(gizmoShown('studio', none)).toBe(false);
    expect(gizmoShown('studio', { ...none, studioTab: true })).toBe(true);
    expect(gizmoShown('studio', { ...none, studioSelection: true })).toBe(true);
    expect(gizmoShown('studio', { ...none, subPick: true })).toBe(true);
  });
  it('stands on editable, unpinned elements only, never on the structure above them', () => {
    const n = (type: string, extra: Partial<NodeDto> = {}, props: Record<string, unknown> = {}) => ({ id: 'a', type, name: 'N', editable: true, props, ...extra } as unknown as NodeDto);
    expect(gizmoUsable([n('IfcWall')], 1)).toBe(true);
    expect(gizmoUsable([], 0)).toBe(false);
    expect(gizmoUsable([n('IfcWall')], 2)).toBe(false);
    expect(gizmoUsable([n('IfcWall', { editable: false })], 1)).toBe(false);
    expect(gizmoUsable([n('IfcWall', {}, { pinned: true })], 1)).toBe(false);
    expect(gizmoUsable([n('IfcBuildingStorey')], 1)).toBe(false);
  });
});

describe('Move, Copy and Rotate through the gizmo (docs/plan-gizmo-universal.md, stage 2)', () => {
  it('shows only the command\'s handles: arrows and squares to move or copy, rings to rotate, everything when no command asks', () => {
    expect(commandHandles('move')).toEqual({ arrows: true, planes: true, rings: false, scale: false });
    expect(commandHandles('copy')).toEqual(commandHandles('move'));
    expect(commandHandles('rotate')).toEqual({ arrows: false, planes: false, rings: true, scale: false });
    expect(commandHandles(null)).toEqual({ arrows: true, planes: true, rings: true, scale: true });
  });
  it('reads X, Y and Z in either case and nothing else', () => {
    expect(['x', 'Y', 'z', 'X'].map(holdAxisOf)).toEqual(['x', 'y', 'z', 'x']);
    expect(['a', 'c', 'Enter', '5', '*'].map(holdAxisOf)).toEqual([null, null, null, null, null]);
  });
  it('holds the world axis, then the Local one, then lets go; another key or Shift starts again', () => {
    const x1 = nextHold(null, 'x', false, 'move');
    expect(x1).toEqual({ axis: 'x', plane: false, local: false });
    const x2 = nextHold(x1, 'x', false, 'move');
    expect(x2).toEqual({ axis: 'x', plane: false, local: true });
    expect(nextHold(x2, 'x', false, 'move')).toBeNull();
    // Another axis holds that one in the world's frame.
    expect(nextHold(x2, 'y', false, 'move')).toEqual({ axis: 'y', plane: false, local: false });
    // Shift: the plane without that axis; the same key with Shift again is its Local one, a third time lets go.
    const p1 = nextHold(x1, 'x', true, 'copy');
    expect(p1).toEqual({ axis: 'x', plane: true, local: false });
    expect(nextHold(p1, 'x', true, 'copy')).toEqual({ axis: 'x', plane: true, local: true });
    expect(nextHold(nextHold(p1, 'x', true, 'copy'), 'x', true, 'copy')).toBeNull();
    // A turn has no plane: Shift changes nothing.
    expect(nextHold(null, 'z', true, 'rotate')).toEqual({ axis: 'z', plane: false, local: false });
    expect(nextHold(nextHold(null, 'z', true, 'rotate'), 'z', false, 'rotate')).toEqual({ axis: 'z', plane: false, local: true });
  });
  it('turns a hold into the handle it stands for: an arrow, the square across the axis left out, a ring', () => {
    expect(holdHandle({ axis: 'y', plane: false, local: false }, 'move')).toEqual({ kind: 'move', axis: 'y' });
    expect(holdHandle({ axis: 'z', plane: true, local: false }, 'copy')).toEqual({ kind: 'plane', normal: 'z' });
    expect(holdHandle({ axis: 'x', plane: false, local: true }, 'rotate')).toEqual({ kind: 'turn', axis: 'x' });
  });
  it('takes a key only while the input box and the command line are empty and no Ctrl, Cmd or Alt is held', () => {
    const plain = { ctrlKey: false, metaKey: false, altKey: false };
    expect(holdKeyTaken(plain, '', '')).toBe(true);
    expect(holdKeyTaken(plain, '5', '')).toBe(false);
    expect(holdKeyTaken(plain, '', 'CO')).toBe(false);
    expect(holdKeyTaken({ ...plain, ctrlKey: true }, '', '')).toBe(false);
    expect(holdKeyTaken({ ...plain, metaKey: true }, '', '')).toBe(false);
    expect(holdKeyTaken({ ...plain, altKey: true }, '', '')).toBe(false);
  });
  it('sends the engine what the click path sends: one element.transform (one undo step), the same arguments Adjust last reads', () => {
    expect(moveRequest(['w'], { x: 2, y: 0, z: 0 }, false)).toEqual({ command: 'element.transform', args: { ids: ['w'], op: 'move', by: [2, 0] } });
    expect(moveRequest(['w'], { x: 0, y: 1, z: 0.5 }, true)).toEqual({ command: 'element.transform', args: { ids: ['w'], op: 'copy', by: [0, 1], up: 0.5 } });
    expect(turnRequest(['w'], { x: 1, y: 2, z: 0 }, { x: 0, y: 0, z: 1 }, 30, false)).toEqual({ command: 'element.transform', args: { ids: ['w'], op: 'rotate', center: [1, 2], angle: 30 } });
  });
});

describe('the active direction, Blender\'s way (the owner\'s request of 01.01.2027)', () => {
  const x = { kind: 'move', axis: 'x' } as const;
  const z = { kind: 'move', axis: 'z' } as const;
  const sq = { kind: 'plane', normal: 'z' } as const;
  it('a click on an arrow makes it active; the same arrow again lets it go; another arrow or another target takes its place', () => {
    const a = toggleActive(null, 'w1', x, false);
    expect(a).toEqual({ target: 'w1', handle: x, local: false, text: '' });
    expect(toggleActive(a, 'w1', x, false)).toBeNull();
    expect(toggleActive(a, 'w1', z, false)?.handle).toEqual(z);
    expect(toggleActive(a, 'w2', x, false)?.target).toBe('w2');
    expect(activeFor(a, 'w1')).toBe(a);
    expect(activeFor(a, 'w2')).toBeNull();
    expect(activeFor(null, 'w1')).toBeNull();
  });
  it('Move started with an active arrow holds its axis; a square holds its plane; Local is kept', () => {
    expect(holdOfActive({ target: 't', handle: z, local: false, text: '' })).toEqual({ axis: 'z', plane: false, local: false });
    expect(holdOfActive({ target: 't', handle: sq, local: true, text: '' })).toEqual({ axis: 'z', plane: true, local: true });
  });
  it('takes a value begun with a digit, a sign or a decimal mark, never a letter first (M stays Move)', () => {
    for (const t of ['', '5', '-', '-0.5', '.5', ',5', '+2', '50cm', '1.2 m']) expect(typedTaken(t)).toBe(true);
    for (const t of ['m', 'r', 'x', ' 5']) expect(typedTaken(t)).toBe(false);
  });
  it('a typed value moves along the arrow, signed; in a square along its two axes; in the gizmo\'s own frame', () => {
    const m = (t: string) => parseIn(t, 'm');
    expect(typedBy(z, WORLD, '0.5', m)).toEqual({ x: 0, y: 0, z: 0.5 });
    expect(typedBy(x, WORLD, '-1.25', m)).toEqual({ x: -1.25, y: 0, z: 0 });
    expect(typedBy(sq, WORLD, '1, 2', m)).toEqual({ x: 1, y: 2, z: 0 });
    expect(typedBy(sq, WORLD, '1', m)).toBeNull();
    expect(typedBy(x, WORLD, '', m)).toBeNull();
    expect(typedBy(x, WORLD, 'abc', m)).toBeNull();
    const by = typedBy(x, turnedFrame(90), '2', m)!;
    expect(by.x).toBeCloseTo(0); expect(by.y).toBeCloseTo(2);
  });
  it('reads units as Lapin does, whatever the project\'s unit', () => {
    expect(typedBy(z, WORLD, '50cm', (t) => parseIn(t, 'mm'))!.z).toBeCloseTo(0.5);
    expect(typedBy(z, WORLD, '500', (t) => parseIn(t, 'mm'))!.z).toBeCloseTo(0.5);
    expect(typedBy(z, WORLD, '-1.5 m', (t) => parseIn(t, 'mm'))!.z).toBeCloseTo(-1.5);
    expect(typedBy(z, WORLD, '25 mm', (t) => parseIn(t, 'm'))!.z).toBeCloseTo(0.025);
  });
});

describe('the unit beside a typed gizmo value (audit P4)', () => {
  const mv = { kind: 'move' as const, axis: 'x' as const };
  it('shows the project unit after a bare number', () => {
    expect(typedMark(mv, '1.5', 'm')).toBe('m');
    expect(typedMark(mv, '1500', 'mm')).toBe('mm');
    expect(typedMark(mv, '2', 'ft-in')).toBe('ft');
    expect(typedMark({ kind: 'turn' }, '45', 'mm')).toBe('°');
    expect(typedMark({ kind: 'scale' }, '1.5', 'mm')).toBe('×');
  });
  it('shows nothing once the text has its own unit', () => {
    for (const t of ['1.5m', '150 cm', '1500mm', `2'6"`, '45°', '150%']) expect(typedMark(mv, t, 'mm')).toBe('');
  });
  it('the typed units are read by the project parser', () => {
    expect(typedValue(mv, '1.5m', (t) => parseIn(t, 'mm'))).toBeCloseTo(1.5);
    expect(typedValue(mv, '150 cm', (t) => parseIn(t, 'mm'))).toBeCloseTo(1.5);
    expect(typedValue(mv, '1500mm', (t) => parseIn(t, 'm'))).toBeCloseTo(1.5);
    expect(typedValue(mv, '1.5', (t) => parseIn(t, 'mm'))).toBeCloseTo(0.0015);
    expect(typedValue(mv, `2'6"`, (t) => parseIn(t, 'mm'))).toBeCloseTo(0.762);
  });
});
