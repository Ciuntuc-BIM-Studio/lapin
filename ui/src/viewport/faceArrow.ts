/**
 * A face tool's arrow in the 3D view (Panel grain's edge, decision 3188; Rotate grain's grain, decision 2880): the engine gives it as
 * segments (a shaft from tail to tip, then the head's two strokes back from the tip); it is drawn as a thick shaft and a filled head,
 * a bright core over a dark halo so it reads on the light and the dark themes and over any panel's colour, through the faces (no
 * depth hiding), the head a steady size on screen whatever the zoom, the shaft as long as the engine says on the model.
 */

import * as THREE from 'three';
import { LineSegments2 } from 'three/examples/jsm/lines/LineSegments2.js';
import { LineSegmentsGeometry } from 'three/examples/jsm/lines/LineSegmentsGeometry.js';
import { LineMaterial } from 'three/examples/jsm/lines/LineMaterial.js';

/** Its look: an amber core over a near-black halo (screen pixels). */
export const FACE_ARROW = { core: '#ffc21a', halo: '#121417', linePx: 4, haloPx: 8, headMinPx: 12, headMaxPx: 16 } as const;

/** Drawn after everything, the ghosts too (ghostLines.ts draws at 10). */
export const FACE_ARROW_ORDER = 20;

type V3 = [number, number, number];

/** The arrow's frame from the engine's segments: its tail and tip, its way along, and the way across it on the face (from the head's strokes). */
export function arrowFrame(arrow: readonly (readonly (readonly number[])[])[]): { tail: V3; tip: V3; along: V3; across: V3; length: number } | null {
  const shaft = arrow[0];
  if (!shaft || shaft.length < 2) return null;
  const tail = shaft[0].slice(0, 3) as V3, tip = shaft[1].slice(0, 3) as V3;
  const d: V3 = [tip[0] - tail[0], tip[1] - tail[1], tip[2] - tail[2]];
  const length = Math.hypot(...d);
  if (length < 1e-9) return null;
  const along = d.map((v) => v / length) as V3;
  // Across: from one head stroke's end to the other's, square to the shaft; any square way when there is no head.
  let across: V3 | null = null;
  const a = arrow[1]?.[1], b = arrow[2]?.[1];
  if (a && b) {
    const w: V3 = [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
    const k = w[0] * along[0] + w[1] * along[1] + w[2] * along[2];
    const s: V3 = [w[0] - along[0] * k, w[1] - along[1] * k, w[2] - along[2] * k];
    const n = Math.hypot(...s);
    if (n > 1e-9) across = s.map((v) => v / n) as V3;
  }
  if (!across) {
    const seed: V3 = Math.abs(along[2]) < 0.9 ? [0, 0, 1] : [1, 0, 0];
    const c: V3 = [along[1] * seed[2] - along[2] * seed[1], along[2] * seed[0] - along[0] * seed[2], along[0] * seed[1] - along[1] * seed[0]];
    const n = Math.hypot(...c);
    across = c.map((v) => v / n) as V3;
  }
  return { tail, tip, along, across, length };
}

/** The head's length on screen (px) for a shaft so many pixels long: a third of it, kept between 12 and 16 px. */
export function headPixels(shaftPx: number): number {
  return Math.min(FACE_ARROW.headMaxPx, Math.max(FACE_ARROW.headMinPx, shaftPx / 3));
}

/**
 * The head's triangles in its own frame, a unit its length (x forward to the tip at 0, y across): the core, and the halo round it
 * (a little ahead of the tip and wider), so the halo shows as a rim of about 2–3 px at 12–16 px.
 */
export function arrowHead(): { core: [number, number][]; halo: [number, number][] } {
  return {
    core: [[0, 0], [-1, 0.45], [-1, -0.45]],
    halo: [[0.25, 0], [-1.2, 0.65], [-1.2, -0.65]],
  };
}

/** How long a screen pixel is on the model at a point (metres): a perspective camera's at that depth, an orthographic one's anywhere. */
export function worldPerPixel(cam: THREE.Camera, at: THREE.Vector3, heightPx: number): number {
  const h = Math.max(1, heightPx);
  const o = cam as THREE.OrthographicCamera;
  if (o.isOrthographicCamera) return (o.top - o.bottom) / (o.zoom || 1) / h;
  const p = cam as THREE.PerspectiveCamera;
  const forward = new THREE.Vector3();
  cam.getWorldDirection(forward);
  const camPos = new THREE.Vector3().setFromMatrixPosition(cam.matrixWorld);
  const depth = Math.max(1e-6, at.clone().sub(camPos).dot(forward));
  return (2 * depth * Math.tan(THREE.MathUtils.degToRad((p.fov ?? 50) / 2))) / (p.zoom || 1) / h;
}

const size = new THREE.Vector2();

/** The arrow drawn: a thick shaft and a filled head, each a core over a halo, lifted off the face by `lift` (metres along `normal`). */
export function faceArrow(arrow: readonly (readonly (readonly number[])[])[], normal: THREE.Vector3, lift = 0.006): THREE.Object3D | null {
  const f = arrowFrame(arrow);
  if (!f) return null;
  const n = normal.clone().normalize();
  const off = (p: V3) => new THREE.Vector3(p[0], p[1], p[2]).addScaledVector(n, lift);
  const tail = off(f.tail), tip = off(f.tip);
  const group = new THREE.Group();
  group.name = 'face-arrow';
  const flat = <M extends THREE.Material>(m: M): M => Object.assign(m, { depthTest: false, depthWrite: false, toneMapped: false, fog: false });

  // The shaft: a line so many pixels wide, the halo under the core.
  [[FACE_ARROW.halo, FACE_ARROW.haloPx], [FACE_ARROW.core, FACE_ARROW.linePx]].forEach(([colour, px], i) => {
    const mat = flat(new LineMaterial({ color: new THREE.Color(colour as string).getHex(), linewidth: px as number }));
    const line = new LineSegments2(new LineSegmentsGeometry().setPositions([tail.x, tail.y, tail.z, tip.x, tip.y, tip.z]), mat);
    line.renderOrder = FACE_ARROW_ORDER + i;
    line.raycast = () => undefined;
    line.onBeforeRender = (renderer) => { renderer.getSize(mat.resolution); };
    group.add(line);
  });

  // The head: filled, the same size on screen at any zoom (12–16 px, by the shaft's length there).
  const along = new THREE.Vector3(...f.along), across = new THREE.Vector3(...f.across);
  const up = new THREE.Vector3().crossVectors(along, across);
  const basis = new THREE.Matrix4().makeBasis(along, across, up);
  const head = arrowHead();
  [[FACE_ARROW.halo, head.halo], [FACE_ARROW.core, head.core]].forEach(([colour, pts], i) => {
    const g = new THREE.BufferGeometry().setFromPoints((pts as [number, number][]).map(([x, y]) => new THREE.Vector3(x, y, 0)));
    const mesh = new THREE.Mesh(g, flat(new THREE.MeshBasicMaterial({ color: colour as string, side: THREE.DoubleSide })));
    mesh.renderOrder = FACE_ARROW_ORDER + 2 + i;
    mesh.matrixAutoUpdate = false;
    mesh.raycast = () => undefined;
    mesh.frustumCulled = false;
    mesh.onBeforeRender = (renderer, _scene, cam) => {
      renderer.getSize(size);
      const wpp = worldPerPixel(cam, tip, size.y);
      const s = headPixels(f.length / wpp) * wpp;
      mesh.matrixWorld.copy(basis).scale(new THREE.Vector3(s, s, s)).setPosition(tip);
    };
    group.add(mesh);
  });
  return group;
}
