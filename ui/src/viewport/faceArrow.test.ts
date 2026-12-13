import { describe, expect, it } from 'vitest';
import * as THREE from 'three';
import { FACE_ARROW, FACE_ARROW_ORDER, arrowFrame, arrowHead, faceArrow, headPixels, worldPerPixel } from './faceArrow';
import { GHOST_RENDER_ORDER } from './ghostLines';

/** Panel grain's arrow (decision 3188; the film findings of 13.12.2026): a 1 px dark segment was hard to see. */
describe('a face tool\'s arrow in 3D', () => {
  // As studio.panelGrainAt gives it: a shaft 0.2 m along y, the head's strokes 0.06 back with ±0.036 across (x).
  const arrow = [[[0, 0.2, 0.5], [0, 0.4, 0.5]], [[0, 0.4, 0.5], [0.036, 0.34, 0.5]], [[0, 0.4, 0.5], [-0.036, 0.34, 0.5]]];

  it('reads its tail, tip, way along and way across from the engine\'s segments', () => {
    const f = arrowFrame(arrow)!;
    expect(f.tail).toEqual([0, 0.2, 0.5]);
    expect(f.tip).toEqual([0, 0.4, 0.5]);
    expect(f.length).toBeCloseTo(0.2, 9);
    expect(f.along[1]).toBeCloseTo(1, 9);
    expect(Math.abs(f.across[0])).toBeCloseTo(1, 9);
    expect(arrowFrame([[[0, 0, 0], [0, 0, 0]]])).toBeNull();
    expect(arrowFrame([])).toBeNull();
    // A bare shaft still gets a way across, square to it.
    const bare = arrowFrame([[[0, 0, 0], [1, 0, 0]]])!;
    expect(bare.along[0] * bare.across[0] + bare.along[1] * bare.across[1] + bare.along[2] * bare.across[2]).toBeCloseTo(0, 9);
  });

  it('is at least 3 px thick on a wider halo, and its head 12–16 px long whatever the zoom', () => {
    expect(FACE_ARROW.linePx).toBeGreaterThanOrEqual(3);
    expect(FACE_ARROW.haloPx).toBeGreaterThan(FACE_ARROW.linePx);
    expect(headPixels(0)).toBe(12);
    expect(headPixels(10)).toBe(12);
    expect(headPixels(42)).toBe(14);
    expect(headPixels(5000)).toBe(16);
  });

  it('has a real arrowhead: a triangle pointing to the tip, the halo round the core', () => {
    const { core, halo } = arrowHead();
    expect(core[0]).toEqual([0, 0]);
    expect(core[1][0]).toBe(-1);
    expect(core[1][1]).toBeCloseTo(-core[2][1], 9);
    expect(core[1][1] * 2).toBeGreaterThan(0.6);
    expect(halo[0][0]).toBeGreaterThan(core[0][0]);
    expect(halo[1][1]).toBeGreaterThan(core[1][1]);
    expect(halo[1][0]).toBeLessThan(core[1][0]);
  });

  it('measures a pixel on the model for both cameras', () => {
    const o = new THREE.OrthographicCamera(-5, 5, 5, -5, 0.1, 100);
    expect(worldPerPixel(o, new THREE.Vector3(), 1000)).toBeCloseTo(0.01, 9);
    o.zoom = 2;
    expect(worldPerPixel(o, new THREE.Vector3(), 1000)).toBeCloseTo(0.005, 9);
    const p = new THREE.PerspectiveCamera(90, 1, 0.1, 100);
    p.position.set(0, 0, 10);
    p.lookAt(0, 0, 0);
    p.updateMatrixWorld();
    // 10 m away at 90°: 20 m over 1000 px.
    expect(worldPerPixel(p, new THREE.Vector3(0, 0, 0), 1000)).toBeCloseTo(0.02, 6);
  });

  it('is drawn over everything, the ghosts too, untouched by depth, tone mapping and fog, and never picked', () => {
    const g = faceArrow(arrow, new THREE.Vector3(0, 0, 1))!;
    expect(g.children).toHaveLength(4);
    for (const c of g.children) {
      const m = (c as THREE.Mesh).material as THREE.Material;
      expect(m.depthTest).toBe(false);
      expect(m.depthWrite).toBe(false);
      expect(m.toneMapped).toBe(false);
      expect(c.renderOrder).toBeGreaterThan(GHOST_RENDER_ORDER);
      expect(c.renderOrder).toBeGreaterThanOrEqual(FACE_ARROW_ORDER);
    }
    expect(faceArrow([], new THREE.Vector3(0, 0, 1))).toBeNull();
  });
});
