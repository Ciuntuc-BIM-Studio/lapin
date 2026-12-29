/**
 * Photographed textures out of the box (forum topic 660, item 4; decisions 5083–5084). A material without an image of its own
 * shows the texture set Lapin ships for what it is (brick, concrete, plaster, wood, tiles, stone, metal, earth, roof tiles,
 * gravel, fabric: textureLibrary.ts defaultSetFor) when the project's photographed textures are on (IfcProject `photoTextures`,
 * project.setPhotoTextures; on in a new project, off in one saved before, which keeps its drawn textures), tinted to the
 * material's colour against the set's own mean colour, so a yellow plaster stays yellow. A material that names a set
 * (`textureSet`) without images of its own shows that set as it is, whatever the project's choice: the project keeps the set's
 * name, the maps are the app's. Nothing is copied into the project.
 *
 * The maps are the shipped ones (a few hundred kilobytes a set, there offline); the render takes the library's higher
 * resolution when it can (textureHd.ts). Each map's image is named `photo:<set>:<map>`, so the textures are shared by every
 * material showing the set, and the higher resolution is swapped into them in place.
 */

import * as THREE from 'three';
import type { NodeDto } from '../engine/protocol';
import { defaultSetFor, mapUrl, setOf, type MapName, type TextureSet } from './textureLibrary';
import { imageOf, textureOf, type OwnImage, type Relief } from './textures';

/** Whether the project shows photographed textures for its materials without their own (decision 5083). */
export function photoTexturesOn(nodes: ReadonlyMap<string, NodeDto>): boolean {
  for (const n of nodes.values()) if (n.type === 'IfcProject') return n.props.photoTextures === true;
  return false;
}

/** The image id a set's shipped map is shown under (one texture per set and map, whatever material shows it). */
export const photoImageId = (s: TextureSet, map: MapName): string => `photo:${s.id}:${map}`;

/** The set and map an image id of a photographed texture names, or null for any other image. */
export function photoImageOf(id: string): { set: string; map: MapName } | null {
  const m = /^photo:([^:]+):(color|normal|roughness|ao|height)$/.exec(id);
  return m ? { set: m[1], map: m[2] as MapName } : null;
}

export interface Photo {
  set: TextureSet;
  /** The colour map, laid on as a material's own image is (every face, at the set's size in metres). */
  own: OwnImage;
  relief: Relief;
  /** What the colour map is multiplied by: the material's colour over the set's mean (null: as photographed). */
  tint: THREE.Color | null;
  /** Whether the material names the set itself (else it is the project's default for its kind). */
  named: boolean;
}

/** The tint taking a set's mean colour to the material's, each channel at most twice brighter (a photo is never washed out). */
export function tintFor(materialColour: string, average: string | undefined): THREE.Color | null {
  if (!average) return null;
  const want = new THREE.Color(materialColour), mean = new THREE.Color(average);
  const ch = (w: number, m: number) => Math.min(2, Math.max(0, w / Math.max(m, 0.02)));
  return new THREE.Color(ch(want.r, mean.r), ch(want.g, mean.g), ch(want.b, mean.b));
}

/** The photographed texture a material shows, or null (an image of its own, texture none, photographs off, a kind with no set). */
export function photoOf(material: NodeDto | undefined, nodes: ReadonlyMap<string, NodeDto>, base?: string): Photo | null {
  if (!material || material.type !== 'IfcMaterial') return null;
  if (imageOf(material, nodes as Map<string, NodeDto>) || material.props.texture === 'none') return null;
  const named = setOf(material.props.textureSet);
  const set = named ?? (photoTexturesOn(nodes) ? defaultSetFor(textureOf(material, 'side'), material.name) : undefined);
  if (!set) return null;
  const size = named && Array.isArray(material.props.textureSize) && material.props.textureSize.length === 2 && material.props.textureSize.every((x) => typeof x === 'number' && x > 0)
    ? material.props.textureSize as [number, number] : set.size;
  const img = (map: MapName): OwnImage | null => {
    const url = mapUrl(set, map, base);
    return url ? { id: photoImageId(set, map), url, width: size[0], height: size[1] } : null;
  };
  const colour = typeof material.props.color === 'string' ? material.props.color : null;
  return {
    set, named: !!named,
    own: img('color')!,
    relief: { normal: img('normal'), bump: img('height'), roughness: img('roughness'), ao: img('ao') },
    tint: named || !colour ? null : tintFor(colour, set.average),
  };
}
