import { describe, expect, it } from 'vitest';
import * as THREE from 'three';
import type { NodeDto } from '../engine/protocol';
import { billboardMatrix, faceOf, yawToward } from './billboard';

const n = (id: string, type: string, props: Record<string, unknown>): NodeDto => ({ id, type, name: id, props } as unknown as NodeDto);

describe('billboards (in-app idea #312)', () => {
  it('reads how a figure faces from its picture kind', () => {
    const nodes = new Map([['k', n('k', 'LapinEntourageKind', { face: 'upright' })], ['p', n('p', 'LapinEntourageKind', {})]]);
    expect(faceOf(n('a', 'LapinEntourage', { kind: 'k' }), nodes)).toBe('upright');
    expect(faceOf(n('b', 'LapinEntourage', { kind: 'p' }), nodes)).toBe('none');
    expect(faceOf(n('c', 'LapinEntourage', { kind: 'man' }), nodes)).toBe('none');
  });

  it('turns a figure about its upright until it faces the eye', () => {
    const foot = { x: 0, y: 0, z: 0 };
    // Placed facing −y; the eye to the south: no turn. To the east: a quarter turn counter-clockwise.
    expect(yawToward(foot, { x: 0, y: -10, z: 2 }, 0)).toBeCloseTo(0, 9);
    expect(yawToward(foot, { x: 10, y: 0, z: 2 }, 0)).toBeCloseTo(Math.PI / 2, 9);
    expect(yawToward(foot, { x: 10, y: 0, z: 2 }, 90)).toBeCloseTo(0, 9);
    expect(yawToward(foot, { x: 0, y: 0, z: 9 }, 30)).toBe(0);
  });

  it('brings the card\'s front to the eye, every way with camera', () => {
    const foot = { x: 1, y: 1, z: 0 };
    const eye = { x: 11, y: 1, z: 6 };
    const m = new THREE.Matrix4();
    const front = (mm: THREE.Matrix4) => new THREE.Vector3(0, -1, 0).transformDirection(mm);
    const up = billboardMatrix(m, 'upright', foot, 2, eye, 0);
    expect(front(up).x).toBeCloseTo(1, 9); expect(front(up).z).toBeCloseTo(0, 9);
    // The foot stays where it stands.
    const p = new THREE.Vector3(1, 1, 0).applyMatrix4(up);
    expect(p.x).toBeCloseTo(1, 9); expect(p.y).toBeCloseTo(1, 9);
    const all = billboardMatrix(new THREE.Matrix4(), 'camera', foot, 2, eye, 0);
    const f = front(all);
    const to = new THREE.Vector3(eye.x - 1, eye.y - 1, eye.z - 1).normalize();
    expect(f.dot(to)).toBeCloseTo(1, 9);
    // Leaned about its middle: the middle stays.
    const mid = new THREE.Vector3(1, 1, 1).applyMatrix4(all);
    expect(mid.distanceTo(new THREE.Vector3(1, 1, 1))).toBeCloseTo(0, 9);
    expect(billboardMatrix(new THREE.Matrix4(), 'none', foot, 2, eye, 0).equals(new THREE.Matrix4())).toBe(true);
  });
});
