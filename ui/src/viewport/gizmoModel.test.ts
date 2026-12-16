import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../engine/protocol';
import { angleAbout, frameFor, inFrame, planAngleOf, planeFrame, rayOnPlane, toStep, turnRequest, typedValue, upright, worthIt, WORLD } from './gizmoModel';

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
