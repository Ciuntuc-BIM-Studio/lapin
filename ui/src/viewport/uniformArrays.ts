/**
 * Uniform arrays sent to a program only when their values changed (orbiting, step 4; docs/plan-instancing.md).
 *
 * three uploads a material's uniforms at every draw that changes the material or the program, and its arrays without looking
 * at what the program already holds (it keeps a copy for single values only). The realistic view's shaders read several
 * arrays every lit or glossy material shares: the reflection probes' places and boxes (probes3d.ts, 4 × 10 vec4), the lamps'
 * boxes and the bounced light's room table (roomLight3d.ts), three's own light probe grids. Each draw of a merged pool or an
 * instanced shape is another material, so every one of them was sent again at every draw, the same numbers each time.
 *
 * A program keeps its uniforms' values (GL holds them per program), so an array whose values are those it was last given
 * need not be sent: each program's own uniform (three makes one per program) is given a setter that compares the values with
 * what it last sent that program, as three's single values do. Values that change are sent as before, so every draw reads
 * exactly what it read before: the picture cannot change, only the calls that repeat the program's own values go.
 */

import type * as THREE from 'three';

/** The arrays compared before they are sent (their names in the shaders). */
export const CACHED_ARRAYS: ReadonlySet<string> = new Set([
  // Reflection probes (probes3d.ts).
  'probeA', 'probeB', 'probeC', 'probeD',
  // The lamps' boxes and the bounced light's rooms (roomLight3d.ts).
  'lapinPointLo', 'lapinPointHi', 'lapinSpotLo', 'lapinSpotHi', 'lapinRectLo', 'lapinRectHi',
  'lapinRoomLo', 'lapinRoomHi', 'lapinRoomGrid',
  // three's light probe grids (the bounced light's volume).
  'probesMin', 'probesMax', 'probesResolution',
]);

/** Floats per element by the uniform's GL type (float, vec2, vec3, vec4); others are left as three sends them. */
const ITEM: Record<number, number> = { 0x1406: 1, 0x8b50: 2, 0x8b51: 3, 0x8b52: 4 };

/** A program's array uniform as three makes it (PureArrayUniform): its GL type, its length, its setter. */
interface ArrayUniform {
  type: number;
  size: number;
  setValue: (gl: WebGL2RenderingContext, v: unknown, textures?: unknown) => void;
  lapinCached?: true;
}

/** A program as three keeps it (WebGLProgram): its uniforms by name. */
interface ProgramLike { getUniforms(): { map: Record<string, unknown> }; isReady?(): boolean }

type Vec = { x: number; y: number; z?: number; w?: number };

/** The values as floats into `out` (n of them); false when they cannot be read so (the setter then sends them as three does). */
export function flatInto(v: unknown, out: Float32Array, item: number): boolean {
  const n = out.length;
  if (ArrayBuffer.isView(v) || (Array.isArray(v) && typeof v[0] === 'number')) {
    const a = v as ArrayLike<number>;
    if (a.length < n) return false;
    for (let i = 0; i < n; i++) out[i] = a[i];
    return true;
  }
  if (!Array.isArray(v) || v.length * item < n) return false;
  for (let i = 0, k = 0; k < n; i++) {
    const e = v[i] as Vec | undefined;
    if (!e || typeof e.x !== 'number') return false;
    out[k++] = e.x;
    if (item > 1) out[k++] = e.y;
    if (item > 2) out[k++] = e.z ?? 0;
    if (item > 3) out[k++] = e.w ?? 0;
  }
  return true;
}

/** An array uniform's setter wrapped: the values sent only when they differ from those it last sent its program. */
export function cacheArray(u: ArrayUniform): boolean {
  const item = ITEM[u.type];
  if (u.lapinCached || !item || !(u.size > 0)) return false;
  const send = u.setValue;
  const now = new Float32Array(u.size * item);
  const last = new Float32Array(u.size * item);
  let sent = false;
  u.setValue = function (this: ArrayUniform, gl, v, textures) {
    if (!flatInto(v, now, item)) { sent = false; send.call(this, gl, v, textures); return; }
    if (sent) {
      let same = true;
      for (let i = 0; i < now.length; i++) if (now[i] !== last[i]) { same = false; break; }
      if (same) return;
    }
    last.set(now);
    sent = true;
    send.call(this, gl, v, textures);
  };
  u.lapinCached = true;
  return true;
}

const seen = new WeakSet<object>();

/**
 * The renderer's programs looked over once each (after a frame: the new ones three made for it), their shared arrays
 * wrapped (`cacheArray`). A program still linking is looked at again on a later frame (asking for its uniforms would wait
 * for it). Returns how many arrays were wrapped now.
 */
export function cacheUniformArrays(renderer: Pick<THREE.WebGLRenderer, 'info'>): number {
  const programs = (renderer.info as unknown as { programs: ProgramLike[] | null }).programs;
  if (!programs) return 0;
  let n = 0;
  for (const p of programs) {
    if (seen.has(p)) continue;
    if (p.isReady && !p.isReady()) continue;
    seen.add(p);
    const map = p.getUniforms().map;
    for (const name of CACHED_ARRAYS) {
      const u = map[name] as ArrayUniform | undefined;
      if (u && typeof u.setValue === 'function' && cacheArray(u)) n++;
    }
  }
  return n;
}
