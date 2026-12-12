import { describe, expect, it } from 'vitest';
import * as THREE from 'three';
import { applyTwoPoint, clearTwoPoint, twoPointShift, TWO_POINT_MAX_PITCH } from './twoPoint';

/** Two-point perspective (forum topic 488, decision 3132): verticals stay vertical, the target stays in the middle. */
describe('two-point perspective', () => {
  const camera = () => {
    const c = new THREE.PerspectiveCamera(45, 16 / 9, 0.1, 5000);
    c.up.set(0, 0, 1);
    c.position.set(-6, -8, 12);
    return c;
  };
  const target = new THREE.Vector3(4, 3, 1.5);
  const ndc = (c: THREE.PerspectiveCamera, p: THREE.Vector3) => p.clone().project(c);
  // A vertical edge 4 m to the side of the target: its two ends on the screen.
  const edge = [new THREE.Vector3(8, -1, 0), new THREE.Vector3(8, -1, 6)];

  it('keeps the target in the middle and vertical edges vertical', () => {
    const c = camera();
    c.lookAt(target);
    c.updateMatrixWorld();
    // The ordinary perspective, looking down: the edge leans toward a third vanishing point.
    const [a3, b3] = edge.map((p) => ndc(c, p));
    expect(Math.abs(a3.x - b3.x)).toBeGreaterThan(0.01);
    applyTwoPoint(c, target);
    const t = ndc(c, target);
    expect(t.x).toBeCloseTo(0, 9);
    expect(t.y).toBeCloseTo(0, 9);
    const [a, b] = edge.map((p) => ndc(c, p));
    expect(a.x).toBeCloseTo(b.x, 9);
    // The camera looks level and stands where it stood.
    const dir = c.getWorldDirection(new THREE.Vector3());
    expect(dir.z).toBeCloseTo(0, 9);
    expect(c.position.toArray()).toEqual([-6, -8, 12]);
    // A pick through the middle of the screen still goes through the target (the inverse projection follows the shift).
    const ray = new THREE.Raycaster();
    ray.setFromCamera(new THREE.Vector2(0, 0), c);
    expect(ray.ray.distanceToPoint(target)).toBeLessThan(1e-6);
  });

  it('applied again (every frame) stays the same, and cleared is the ordinary perspective again', () => {
    const c = camera();
    c.lookAt(target);
    applyTwoPoint(c, target);
    const once = c.projectionMatrix.clone();
    applyTwoPoint(c, target);
    expect(c.projectionMatrix.equals(once)).toBe(true);
    clearTwoPoint(c, target);
    expect(c.projectionMatrix.elements[9]).toBeCloseTo(0, 12);
    const t = ndc(c, target);
    expect(t.x).toBeCloseTo(0, 9);
    expect(t.y).toBeCloseTo(0, 9);
  });

  it('shifts no more than for 60°, and not at all looking level', () => {
    const scale = 1 / Math.tan(Math.PI / 8);
    expect(twoPointShift(0, scale)).toBe(0);
    expect(twoPointShift(-1.4, scale)).toBeCloseTo(Math.tan(-TWO_POINT_MAX_PITCH) * scale, 12);
    expect(twoPointShift(0.3, scale)).toBeCloseTo(Math.tan(0.3) * scale, 12);
  });

  it('leaves a camera right above its target as it is', () => {
    const c = camera();
    c.position.set(4, 3, 20);
    c.lookAt(target);
    c.updateMatrixWorld();
    const before = c.quaternion.clone();
    applyTwoPoint(c, target);
    expect(c.quaternion.equals(before)).toBe(true);
  });
});
