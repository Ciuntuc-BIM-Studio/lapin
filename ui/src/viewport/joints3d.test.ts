/**
 * GitHub #263: a storey hidden in the 3D left the walls above it trimmed against it, their bottom edge gone. The joints the
 * seams took away come with the neighbours that took them, and are drawn again while those neighbours are hidden.
 */

import { describe, expect, it } from 'vitest';
import * as THREE from 'three';
import type { RenderItem, RenderJoint } from '../engine/protocol';
import { JointLayer, revealedJoints, withJoints, type JointSource } from './joints3d';

/** A segment along x at height z, 0 to 6 m (a wall's bottom or top edge). */
const along = (z: number, x1 = 6) => Float32Array.from([0, 0, z, x1, 0, z]);
const joint = (by: string[], edges: Float32Array, part = 0): RenderJoint => ({ part, by, edges });

/** Two stacked walls of one material: each one's edge at 3 m taken away by the other. */
const below: JointSource = { joints: [joint(['above'], along(3))], shown: true };
const above: JointSource = { joints: [joint(['below'], along(3))], shown: true };

describe('revealedJoints', () => {
  it('draws no joint while both walls are shown', () => {
    expect(revealedJoints([below, above], () => false).length).toBe(0);
  });

  it('draws the upper wall\'s bottom edge again when the lower wall\'s storey is hidden', () => {
    const hidden = new Set(['below']);
    const out = revealedJoints([{ ...below, shown: false }, above], (id) => hidden.has(id));
    expect(Array.from(out)).toEqual(Array.from(along(3)));
  });

  it('takes it away again when the storey is shown', () => {
    const hidden = new Set<string>(['below']);
    expect(revealedJoints([{ ...below, shown: false }, above], (id) => hidden.has(id)).length).toBe(6);
    hidden.clear();
    expect(revealedJoints([below, above], (id) => hidden.has(id)).length).toBe(0);
  });

  it('draws nothing of a wall itself hidden', () => {
    expect(revealedJoints([{ ...below, shown: false }, { ...above, shown: false }], () => true).length).toBe(0);
  });

  it('keeps a joint two neighbours cover while either of them is shown', () => {
    const corner: JointSource = { joints: [joint(['a', 'b'], along(3))], shown: true };
    expect(revealedJoints([corner], (id) => id === 'a').length).toBe(0);
    expect(revealedJoints([corner], (id) => id === 'a' || id === 'b').length).toBe(6);
  });

  it('leaves out the joints of a part the layers mode or a look hides', () => {
    const wall: JointSource = { joints: [joint(['below'], along(3), 0), joint(['below'], along(3, 4), 2)], shown: true, partShown: (p) => p !== 2 };
    expect(Array.from(revealedJoints([wall], () => true))).toEqual(Array.from(along(3)));
  });

  it('has nothing to bring back for walls of different materials: the engine sent no joint', () => {
    const render = new Map<string, RenderItem>([
      ['below', { nodeId: 'below', joints: null } as unknown as RenderItem],
      ['above', { nodeId: 'above' } as unknown as RenderItem],
    ]);
    expect(withJoints(render)).toEqual([]);
    expect(revealedJoints(withJoints(render).map((i) => ({ joints: i.joints!, shown: true })), () => true).length).toBe(0);
  });
});

describe('JointLayer', () => {
  it('is drawn only with something to draw and edges in the style, and sends the same segments once', () => {
    const layer = new JointLayer(new THREE.LineBasicMaterial());
    expect(layer.lines.visible).toBe(false);
    expect(layer.set(new Float32Array(0), true)).toBe(false);
    const geometry = layer.lines.geometry;
    expect(layer.set(along(3), true)).toBe(true);
    expect(layer.lines.visible).toBe(true);
    expect(layer.count).toBe(1);
    expect(layer.lines.geometry).not.toBe(geometry);
    const now = layer.lines.geometry;
    expect(layer.set(along(3), true)).toBe(false);
    expect(layer.lines.geometry).toBe(now);
    // Shaded (no edges): kept, not drawn.
    expect(layer.set(along(3), false)).toBe(true);
    expect(layer.lines.visible).toBe(false);
    expect(layer.set(new Float32Array(0), true)).toBe(true);
    expect(layer.count).toBe(0);
    // Never picked.
    const hits: THREE.Intersection[] = [];
    layer.lines.raycast(new THREE.Raycaster(), hits);
    expect(hits).toEqual([]);
  });
});
