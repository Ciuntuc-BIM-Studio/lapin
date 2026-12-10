/**
 * The silhouettes of curved surfaces in the 3D view (in-app reports #245 and #254, decisions 1568 and 1773;
 * docs/plan-silhouette-lines.md, S1).
 *
 * A curve is made of flats by one rule (Lapin.Geometry/Chords), and the seams between them turn less than the crease, so
 * they are no edges. Where one flat of a seam faces the eye and the other turns away, the seam is the surface's outline:
 * the engine's drawings draw it there (HiddenLines.Draw), and so does the 3D view now. The engine sends each part's soft
 * edges (`RenderPart.soft`: A, B and the two faces' normals, 12 numbers a segment); they are drawn as one line set whose
 * vertex shader keeps a segment only where its two faces turn differently from the camera (perspective too, from the
 * eye to the segment's middle), nothing worked out again when the camera moves. Same colour and depth as the edges.
 */

import * as THREE from 'three';

/** Numbers a soft edge travels as: A, B, the normal of one face, the normal of the other. */
export const SOFT_STRIDE = 12;

const vertexShader = /* glsl */ `
attribute vec3 other;
attribute vec3 nA;
attribute vec3 nB;
#include <common>
#include <batching_pars_vertex>
#include <clipping_planes_pars_vertex>
void main() {
  vec3 p = position, q = other, fa = nA, fb = nB;
  #ifdef USE_BATCHING
  // A copy in the merged instances (decision 2407): its segment and both faces' normals placed by its matrix.
  mat4 batchingMatrix = getBatchingMatrix( getIndirectIndex( gl_DrawID ) );
  p = (batchingMatrix * vec4(position, 1.0)).xyz;
  q = (batchingMatrix * vec4(other, 1.0)).xyz;
  fa = mat3(batchingMatrix) * nA;
  fb = mat3(batchingMatrix) * nB;
  #endif
  vec4 mvPosition = modelViewMatrix * vec4(p, 1.0);
  vec3 mid = (modelViewMatrix * vec4((p + q) * 0.5, 1.0)).xyz;
  vec3 a = normalMatrix * fa;
  vec3 b = normalMatrix * fb;
  // From the eye to the segment: the view's axis in an orthographic view, through its middle in perspective.
  vec3 look = isOrthographic ? vec3(0.0, 0.0, -1.0) : mid;
  gl_Position = projectionMatrix * mvPosition;
  // A face turned to the eye has its normal against the look; edge-on counts as turned away (as the drawings).
  if ((dot(a, look) < 0.0) == (dot(b, look) < 0.0)) gl_Position = vec4(0.0, 0.0, 2.0, 1.0);
  #include <clipping_planes_vertex>
}
`;

const fragmentShader = /* glsl */ `
uniform vec3 diffuse;
#include <common>
#include <clipping_planes_pars_fragment>
void main() {
  #include <clipping_planes_fragment>
  gl_FragColor = vec4(diffuse, 1.0);
  #include <tonemapping_fragment>
  #include <colorspace_fragment>
}
`;

/** The silhouettes' one material, shared by every element, in the edges' colour (`setSilhouetteColour`). */
export const SILHOUETTES = new THREE.ShaderMaterial({
  uniforms: { diffuse: { value: new THREE.Color(0x1e2a3a) } },
  vertexShader,
  fragmentShader,
  clipping: true,
});
SILHOUETTES.userData.shared = true;

/** The silhouettes drawn in the edges' colour (the diagram's light one, the theme's otherwise). */
export function setSilhouetteColour(hex: number): void {
  (SILHOUETTES.uniforms.diffuse.value as THREE.Color).setHex(hex);
}

/**
 * The line set of a part's soft edges: each segment's two vertices carry the other end (its middle for the look) and both
 * faces' normals. Null when there are none.
 */
export function silhouetteGeometry(soft: Float32Array | null | undefined): THREE.BufferGeometry | null {
  if (!soft || soft.length < SOFT_STRIDE) return null;
  const n = Math.floor(soft.length / SOFT_STRIDE);
  const position = new Float32Array(n * 6), other = new Float32Array(n * 6), na = new Float32Array(n * 6), nb = new Float32Array(n * 6);
  for (let i = 0; i < n; i++) {
    const s = i * SOFT_STRIDE, o = i * 6;
    for (let k = 0; k < 3; k++) {
      position[o + k] = soft[s + k]; position[o + 3 + k] = soft[s + 3 + k];
      other[o + k] = soft[s + 3 + k]; other[o + 3 + k] = soft[s + k];
      na[o + k] = na[o + 3 + k] = soft[s + 6 + k];
      nb[o + k] = nb[o + 3 + k] = soft[s + 9 + k];
    }
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(position, 3));
  g.setAttribute('other', new THREE.BufferAttribute(other, 3));
  g.setAttribute('nA', new THREE.BufferAttribute(na, 3));
  g.setAttribute('nB', new THREE.BufferAttribute(nb, 3));
  return g;
}

type V3 = { x: number; y: number; z: number };

/**
 * The shader's test, in world coordinates (for the tests and for anything drawn without the shader): whether the soft edge
 * between faces of normals `na` and `nb` is an outline for a camera at `eye` (perspective: looking from the eye to the
 * edge's middle `mid`) or looking along `dir` (orthographic).
 */
export function isSilhouette(na: V3, nb: V3, mid: V3, camera: { ortho: true; dir: V3 } | { ortho: false; eye: V3 }): boolean {
  const look = camera.ortho ? camera.dir : { x: mid.x - camera.eye.x, y: mid.y - camera.eye.y, z: mid.z - camera.eye.z };
  const fa = na.x * look.x + na.y * look.y + na.z * look.z;
  const fb = nb.x * look.x + nb.y * look.y + nb.z * look.z;
  return (fa < 0) !== (fb < 0);
}
