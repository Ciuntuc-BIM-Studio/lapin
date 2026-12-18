/**
 * The joints the seams took away, brought back where their neighbours are hidden (GitHub #263, decision 3916).
 *
 * The engine leaves out an edge where one material's surface goes on, in its own plane, into a neighbour's (a wall's render
 * over the storey above): the surface reads as one. It sends each edge it left out with the neighbours that took it
 * (`RenderItem.joints`). While every one of them is hidden in the 3D view (a storey left out, an element hidden, a look, the
 * section box taking it away wholly), nothing goes on there any more, so the edge is drawn again, as the drawings draw it.
 *
 * The joints shown are one small line set of their own, drawn over the elements and never merged: hiding or showing a storey
 * changes only this set, not the merged drawing's batches of the elements that stay (merged3d.ts, docs/plan-instancing.md).
 */

import * as THREE from 'three';
import type { RenderItem, RenderJoint } from '../engine/protocol';

/** An element with joints, as the 3D view draws it now. */
export interface JointSource {
  joints: readonly RenderJoint[];
  /** The element itself is drawn (not hidden, not taken away wholly by a cut). */
  shown: boolean;
  /** Whether its part (by index in its parts, a copy's in its mesh's) is drawn: the layers mode and the parts' looks. */
  partShown?: (part: number) => boolean;
}

/** The segments to draw again (six numbers each): the joints of the elements shown whose neighbours over them are all hidden. */
export function revealedJoints(sources: Iterable<JointSource>, hidden: (id: string) => boolean): Float32Array {
  const parts: Float32Array[] = [];
  let n = 0;
  for (const s of sources) {
    if (!s.shown) continue;
    for (const j of s.joints) {
      if (!j.by.length || !j.edges.length) continue;
      if (!j.by.every(hidden)) continue;
      if (s.partShown && !s.partShown(j.part)) continue;
      parts.push(j.edges);
      n += j.edges.length;
    }
  }
  const out = new Float32Array(n);
  let at = 0;
  for (const p of parts) { out.set(p, at); at += p.length; }
  return out;
}

/** The elements of a render that carry joints (a few of them, those with a neighbour of the same material). */
export function withJoints(render: ReadonlyMap<string, RenderItem>): RenderItem[] {
  const out: RenderItem[] = [];
  for (const item of render.values()) if (item.joints?.length) out.push(item);
  return out;
}

/** Two segment lists alike, so the line set is not sent to the GPU again for nothing. */
function same(a: Float32Array, b: Float32Array): boolean {
  if (a.length !== b.length) return false;
  for (let i = 0; i < a.length; i++) if (a[i] !== b[i]) return false;
  return true;
}

/**
 * The line set of the joints shown: one `LineSegments` in the element edges' material, picked by nothing, empty (not drawn)
 * while no joint is revealed, which is the common case.
 */
export class JointLayer {
  readonly lines: THREE.LineSegments;
  /** How long the last update took, ms; kept on the line set, which the measuring scripts find in the scene (scripts/perf-3d-view.mjs PERF_PROBE). */
  get ms(): number { return (this.lines.userData.ms as number | undefined) ?? 0; }
  set ms(v: number) { this.lines.userData.ms = v; }
  private shownNow: Float32Array = new Float32Array(0);

  constructor(material: THREE.Material) {
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(new Float32Array(0), 3));
    this.lines = new THREE.LineSegments(g, material);
    this.lines.raycast = () => undefined;
    this.lines.frustumCulled = false;
    this.lines.visible = false;
    this.lines.userData.joints = true;
  }

  /** The joints to draw now; false when they are those already drawn. `edges`: whether the visual style draws edges. */
  set(segments: Float32Array, edges: boolean): boolean {
    const visible = edges && segments.length > 0;
    const changed = !same(segments, this.shownNow);
    if (changed) {
      this.shownNow = segments;
      const g = new THREE.BufferGeometry();
      g.setAttribute('position', new THREE.BufferAttribute(segments, 3));
      this.lines.geometry.dispose();
      this.lines.geometry = g;
    }
    if (this.lines.visible === visible && !changed) return false;
    this.lines.visible = visible;
    return true;
  }

  /** How many segments are drawn (tests, the performance HUD). */
  get count(): number { return this.lines.visible ? this.shownNow.length / 6 : 0; }

  dispose(): void { this.lines.geometry.dispose(); }
}
