/** In-app idea #306: a platform picked on its own over its terrain, in plan (its 'over' area) and in 3D (its unseen face). */

import * as THREE from 'three';
import { describe, expect, it } from 'vitest';
import type { NodeDto, PlanItemDto, RenderItem } from '../engine/protocol';
import { isPickArea, pickAllAt, pickAt, regionIds } from './planPick';
import { boxTest } from './selectBox';
import { isPlatformItem, loopsOf, platformFace, PLATFORM_LIFT } from './platformPick';

const node = (id: string, type: string): NodeDto => ({ id, type, name: id } as unknown as NodeDto);
const item = (nodeId: string, plan: PlanItemDto[]): RenderItem => ({ nodeId, plan } as unknown as RenderItem);
const rect = (kind: string, x0: number, y0: number, x1: number, y1: number): PlanItemDto => ({ kind, closed: true, points: [x0, y0, x1, y0, x1, y1, x0, y1] });
const P = (x: number, y: number) => ({ x, y });

// The terrain draws the platform's outline (heavy, closed) and a contour; the platform has its area over it, as the engine sends them.
const terrain = item('t', [rect('heavy', 0, 0, 10, 10), { kind: 'contour', closed: false, points: [-20, 15, 30, 15] }]);
const platform = item('p', [rect('over', 0, 0, 10, 10)]);
const nodes = new Map([node('t', 'IfcGeographicElement'), node('p', 'IfcEarthworksCut')].map((n) => [n.id, n]));

describe('a platform in plan', () => {
  it('a click inside it or on its edge takes the platform, whichever order the items come in', () => {
    for (const items of [[terrain, platform], [platform, terrain]]) {
      expect(pickAt(P(5, 5), 0.05, items, nodes, undefined)?.id).toBe('p');
      expect(pickAt(P(10.01, 5), 0.05, items, nodes, undefined)?.id).toBe('p');
    }
  });

  it('elsewhere the terrain is taken, and Tab goes from the platform on to the terrain under it', () => {
    expect(pickAt(P(5, 15.01), 0.05, [terrain, platform], nodes, undefined)?.id).toBe('t');
    expect(pickAllAt(P(5, 5), 0.05, [terrain, platform], nodes, undefined)).toEqual(['p', 't']);
  });

  it('a tool for the terrain still takes the terrain there', () => {
    expect(pickAt(P(5, 5), 0.05, [terrain, platform], nodes, undefined, ['IfcGeographicElement'])?.id).toBe('t');
  });

  it('its area is a pick area, never drawn, and a selection box takes the platform by it', () => {
    expect(isPickArea('over')).toBe(true);
    expect(isPickArea('hit')).toBe(true);
    expect(isPickArea('heavy')).toBe(false);
    expect(regionIds(boxTest(P(-1, -1), P(11, 11), true), [platform], nodes, undefined)).toEqual(['p']);
  });
});

describe('a platform in 3D', () => {
  // Its outline at 1.0 (four segments, closed) and a hole 4..6 × 4..6, as the engine's lines.
  const loop = (pts: number[][], z: number) => pts.flatMap((p, i) => { const q = pts[(i + 1) % pts.length]; return [p[0], p[1], z, q[0], q[1], z]; });
  const lines = new Float32Array([...loop([[0, 0], [10, 0], [10, 10], [0, 10]], 1), ...loop([[4, 4], [4, 6], [6, 6], [6, 4]], 1)]);

  it('its loops come back from the segments: the outline, then its hole', () => {
    const loops = loopsOf(lines);
    expect(loops.map((l) => l.length)).toEqual([4, 4]);
    expect(loops[1][0].toArray()).toEqual([4, 4, 1]);
    expect(isPlatformItem({ type: 'IfcEarthworksCut', lines })).toBe(true);
    expect(isPlatformItem({ type: 'IfcEarthworksCut', lines: null } as unknown as RenderItem)).toBe(false);
  });

  it('its unseen face lies a hair over the ground, takes a ray from above before the terrain, and leaves the hole to it', () => {
    const g = platformFace(lines)!;
    const face = new THREE.Mesh(g, new THREE.MeshBasicMaterial({ side: THREE.DoubleSide }));
    // The ground levelled at 1.0 under it.
    const ground = new THREE.Mesh(new THREE.PlaneGeometry(40, 40).translate(5, 5, 1), new THREE.MeshBasicMaterial({ side: THREE.DoubleSide }));
    const down = (x: number, y: number) => new THREE.Raycaster(new THREE.Vector3(x, y, 50), new THREE.Vector3(0, 0, -1)).intersectObjects([ground, face]);
    const hits = down(2.3, 1.1);
    expect(hits[0].object).toBe(face);
    expect(hits[0].point.z).toBeCloseTo(1 + PLATFORM_LIFT, 6);
    expect(hits[hits.length - 1].object).toBe(ground);
    // Its area: 10 × 10 less the 2 × 2 hole.
    const pos = g.getAttribute('position');
    const idx = g.getIndex()!;
    let area = 0;
    for (let k = 0; k < idx.count; k += 3) {
      const [a, b, c] = [idx.getX(k), idx.getX(k + 1), idx.getX(k + 2)].map((i) => new THREE.Vector3().fromBufferAttribute(pos, i));
      area += b.clone().sub(a).cross(c.clone().sub(a)).length() / 2;
    }
    expect(area).toBeCloseTo(96, 6);
    expect(down(5, 5)[0].object).toBe(ground);
    expect(down(12, 5)[0].object).toBe(ground);
  });
});
