/**
 * A texture's projection (GitHub #265, decision 3935): how a material's texture is laid on the faces, by default the box (each face
 * from its nearest side, as every project had it). Set per material (Materials → 3D appearance → Texture projection, `textureProjection`),
 * per wall layer (the inspector's layers) or per element; the engine works the coordinates out for the 3D view and the exports alike.
 */

export type Projection = 'box' | 'flat' | 'cylinder' | 'sphere';
export const PROJECTIONS: Projection[] = ['box', 'flat', 'cylinder', 'sphere'];
export const PROJECTION_LABELS: Record<Projection, string> = { box: 'Box mapping', flat: 'Planar', cylinder: 'Cylindrical', sphere: 'Spherical' };
export const PROJECTION_TIP = 'How the texture is laid on the faces: Box mapping (each face from its nearest side, as before), Planar (one plane for the whole element), Cylindrical (round a vertical axis: columns, curved walls) or Spherical. The same in the 3D view and in the 3D exports';

/** A material's projection as stored (the box when it sets none). */
export function projectionOf(props: Record<string, unknown> | undefined): Projection {
  const p = props?.textureProjection;
  return typeof p === 'string' && (PROJECTIONS as string[]).includes(p) ? (p as Projection) : 'box';
}
