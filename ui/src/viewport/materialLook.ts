/**
 * A material's look as three.js draws it (report #76): roughness, metalness,
 * see-through and glass, a light's glow, from look.ts. Metals and glossy faces
 * reflect a soft room (three's RoomEnvironment, made once per renderer), since
 * without something to reflect a metal shows black; the rest keep the scene's
 * own lights; in a room, the medium and realistic views give the opaque ones
 * the room's own reflection instead (its probe, probes3d.ts). Glass is see-through (its opacity) in the drawing and medium
 * views, and lets light through (its transmission and index of refraction)
 * in the realistic one (render3d.ts), switched in place on its materials.
 */

import * as THREE from 'three';
import { RoomEnvironment } from 'three/examples/jsm/environments/RoomEnvironment.js';
import type { Look } from './look';

/**
 * The soft room each renderer drew (one each: a texture a renderer drew is an empty one in another renderer's context, so a
 * room made by an earlier 3D view, by a type's or a window's preview, or by React's second mount in development read black:
 * metals and glossy faces outside the rooms' probes reflected nothing), and the 3D view's, which materials made without a
 * renderer take.
 */
const rooms = new WeakMap<THREE.WebGLRenderer, THREE.Texture>();
let viewRoom: THREE.Texture | null = null;

/** The room metals reflect: a renderer's own, made once for it; without a renderer, the 3D view's (null before one). */
export function reflections(renderer?: THREE.WebGLRenderer): THREE.Texture | null {
  if (!renderer) return viewRoom;
  let room = rooms.get(renderer);
  if (!room) {
    const pmrem = new THREE.PMREMGenerator(renderer);
    room = pmrem.fromScene(new RoomEnvironment(), 0.04).texture;
    room.userData.shared = true;
    pmrem.dispose();
    rooms.set(renderer, room);
  }
  return room;
}

/** The 3D view's renderer: its room is the one the materials made from now on reflect (materials of a view before are let go with it). */
export function viewReflections(renderer: THREE.WebGLRenderer): THREE.Texture | null {
  viewRoom = reflections(renderer);
  return viewRoom;
}

/**
 * How strongly the soft room is reflected: the share of the sky's light the night leaves (render3d.ts skyLightShare), set by
 * the 3D view as the sun moves. At full strength at night, under the opened exposure, a window's glass and a polished plate
 * outside glowed white. One uniform every material reflecting the room reads (its shader hook, `roomCompile`, which the
 * merged drawing's copies carry too), so no material's values change and nothing is merged again; the reflection probes copy
 * the room into their layer 0 at this strength (probes3d.ts).
 */
export const ROOM_SHARE = { value: 1 };
export function setRoomShare(share: number): void { ROOM_SHARE.value = Math.max(0, Math.min(1, share)); }

const ROOM_PARS = THREE.ShaderChunk.envmap_physical_pars_fragment.replaceAll('* envMapIntensity', '* envMapIntensity * lapinRoomShare');

/** The shader hook of a material reflecting the soft room: its reflection times the room's strength now. */
export const roomCompile = (shader: THREE.WebGLProgramParametersWithUniforms): void => {
  shader.uniforms.lapinRoomShare = ROOM_SHARE;
  shader.fragmentShader = shader.fragmentShader
    .replace('#include <envmap_common_pars_fragment>', '#include <envmap_common_pars_fragment>\nuniform float lapinRoomShare;')
    .replace('#include <envmap_physical_pars_fragment>', ROOM_PARS);
};
export const roomKey = (): string => 'lapin-room';

/** Whether a look reflects its surroundings enough to want them. */
export const reflects = (l: Look): boolean => l.metalness > 0.3 || l.roughness < 0.3;

/** The opacity a look draws at (1 opaque). */
export const opacityOf = (l: Look): number => Math.max(0.05, Math.min(1, 1 - l.transparency));

/**
 * A face's material in a look: its colour or texture, how rough and metallic it is, its opacity (kept in userData so a
 * phase's fading multiplies it), its glow (kept so a selection's highlight gives it back). A drawing of its own renderer (a
 * preview) passes `envMap` null and gives its scene the room of its renderer.
 */
export function standardMaterial(color: THREE.ColorRepresentation, map: THREE.Texture | null, l: Look, envMap?: THREE.Texture | null): THREE.MeshStandardMaterial {
  const opacity = opacityOf(l);
  const params: THREE.MeshStandardMaterialParameters = {
    color, map, roughness: l.roughness, metalness: l.metalness,
    transparent: opacity < 1, opacity, depthWrite: opacity >= 1, side: opacity < 1 ? THREE.DoubleSide : THREE.FrontSide,
    polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1,
  };
  // Glass: physically based, so the realistic view can let light through it (glassThrough).
  const m = l.transmission > 0 ? new THREE.MeshPhysicalMaterial({ ...params, ior: l.ior, thickness: 0 }) : new THREE.MeshStandardMaterial(params);
  if (l.transmission > 0) { m.userData.glass = { transmission: l.transmission }; lightThrough(m as THREE.MeshPhysicalMaterial, glassOn); }
  // `envMap`: undefined the 3D view's room; null none of its own (a preview with its own renderer: its scene's environment).
  const env = reflects(l) ? (envMap === undefined ? reflections() : envMap) : null;
  if (env) {
    m.envMap = env; m.envMapIntensity = 0.8;
    // Its reflection follows the night (ROOM_SHARE); the probes' hook takes over for the opaque ones in a room (probes3d.ts).
    m.onBeforeCompile = roomCompile;
    m.customProgramCacheKey = roomKey;
  }
  // In a room, the medium and realistic views reflect the room itself instead (probes3d.ts); glass keeps its look.
  if (env && opacity >= 1 && l.transmission <= 0) m.userData.probes = true;
  m.userData.opacity = opacity;
  if (l.emissive) {
    m.emissive = new THREE.Color(l.emissive);
    m.emissiveIntensity = l.emissiveStrength;
    m.userData.emissive = { hex: m.emissive.getHex(), intensity: l.emissiveStrength };
  }
  return m;
}

/** Whether glass lets light through now (the realistic view), for the materials made from here on. */
let glassOn = false;

/** A glass material switched between see-through (its opacity) and letting light through (its transmission). */
function lightThrough(m: THREE.MeshPhysicalMaterial, on: boolean): void {
  const g = m.userData.glass as { transmission: number } | undefined;
  if (!g) return;
  const opacity = (m.userData.opacity as number | undefined) ?? m.opacity;
  m.transmission = on ? g.transmission : 0;
  m.transparent = !on && opacity < 1;
  m.opacity = on ? 1 : opacity;
  m.depthWrite = on || opacity >= 1;
  m.needsUpdate = true;
}

/** Glass through the scene (and the materials made later) letting light through, or see-through again. */
export function glassThrough(root: THREE.Object3D, on: boolean): void {
  glassOn = on;
  root.traverse((o) => {
    const mat = (o as THREE.Mesh).material as THREE.Material | THREE.Material[] | undefined;
    for (const m of Array.isArray(mat) ? mat : mat ? [mat] : []) if (m.userData.glass) lightThrough(m as THREE.MeshPhysicalMaterial, on);
  });
}

/** The preview's material: physically based, glass refracting through its transmission. */
export function previewMaterial(color: THREE.ColorRepresentation, map: THREE.Texture | null, l: Look, env: THREE.Texture | null): THREE.MeshPhysicalMaterial {
  const glass = l.transmission > 0;
  const m = new THREE.MeshPhysicalMaterial({
    color, map, roughness: l.roughness, metalness: l.metalness, envMap: env, envMapIntensity: 1,
    transmission: l.transmission, ior: l.ior, thickness: glass ? 0.4 : 0,
    transparent: !glass && l.transparency > 0, opacity: glass ? 1 : opacityOf(l),
  });
  if (l.emissive) { m.emissive = new THREE.Color(l.emissive); m.emissiveIntensity = l.emissiveStrength; }
  return m;
}
