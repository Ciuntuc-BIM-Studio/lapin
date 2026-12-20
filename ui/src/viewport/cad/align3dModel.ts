/**
 * Align in the 3D view (forum topic 421, item 4; decision 4041): the pick model. A face of anything is the reference, then a
 * face of the element to move; the engine's element.align takes the two as planes (decision 4040). Kept apart from the tool so
 * it is tested without a view.
 */

/** The 3D tool's id: AL in the 3D view starts it (align.tsx). */
export const ALIGN3D_TOOL = 'modify.align3d';

/** A plane: a point on it and its unit normal (model x, y; z up). */
export interface Plane3 { point: number[]; normal: number[] }

/**
 * A face picked: its element, its plane, its outline for the highlight (the named face's from core.faceAt, else a mesh face's
 * from the triangle's coplanar neighbours), and the named face's role, which a Lock keeps (stage A3).
 */
export interface FacePick extends Plane3 { id: string; outline?: number[][]; role?: string }

/** What core.faceAt answers, as far as the pick needs it. */
export interface NamedFace { role?: string; normal?: number[]; outline?: number[][]; edge?: boolean; curve?: boolean }

/** How far from parallel (radians) two faces may be and still align: the engine's ElementAlign.AngleTolerance. */
export const ALIGN3D_TOLERANCE = 0.1 * Math.PI / 180;

const len = (v: number[]) => Math.hypot(v[0] ?? 0, v[1] ?? 0, v[2] ?? 0);
const unit = (v: number[]): number[] | null => { const l = len(v); return l > 1e-12 ? [v[0] / l, v[1] / l, (v[2] ?? 0) / l] : null; };
const dot = (a: number[], b: number[]) => a[0] * b[0] + a[1] * b[1] + (a[2] ?? 0) * (b[2] ?? 0);
const cross = (a: number[], b: number[]) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];

/**
 * The plane a click on a face gives: the point clicked, and the named face's normal when the engine names one (exact, from the
 * element's attributes), else the triangle's (a mesh's flat face). 'curved' for a curved face or an edge, which has no one plane;
 * null when the click gave no normal.
 */
export function planeOfPick(hit: { point: number[]; normal?: number[] }, named: NamedFace | null): Plane3 | 'curved' | null {
  if (named && (named.curve || named.edge)) return 'curved';
  const tri = hit.normal ? unit(hit.normal) : null;
  const n = (named?.normal ? unit(named.normal) : null) ?? tri;
  if (!n || hit.point.length < 3) return null;
  // The named face's normal turned the way the triangle faces, so the plane faces the viewer as the face lit did.
  const s = tri && dot(n, tri) < 0 ? -1 : 1;
  return { point: [...hit.point], normal: n.map((x) => x * s + 0) };
}

/** Whether two planes are parallel (either sense), within the tolerance. */
export function parallel3(a: Plane3, b: Plane3): boolean {
  return len(cross(a.normal, b.normal)) <= Math.sin(ALIGN3D_TOLERANCE);
}

/** Whether a face stands upright (its normal level): it aligns as the plan's line it stands on, and may be turned. */
export const upright = (p: Plane3): boolean => Math.abs(p.normal[2] ?? 0) <= Math.sin(ALIGN3D_TOLERANCE);

/**
 * Whether an alignment to this reference face can be locked: a grid axis or a reference plane (`lockable`, as in plan), or a
 * named face of an element (it has a role: a wall's side, a slab's top), which the element then follows (stage A3). A mesh's
 * face has no role: nothing keeps it.
 */
export function faceLockable(ref: FacePick, lockableId: (id: string) => boolean): boolean {
  return lockableId(ref.id) || !!ref.role;
}

/** Ctrl or Shift held on the pick keeps the reference for the next element, as Multiple does (and Ctrl does in plan). */
export const keepsReference = (multiple: boolean, mods?: { shift?: boolean; ctrl?: boolean }): boolean => multiple || !!mods?.ctrl || !!mods?.shift;

/**
 * element.align's arguments for the face picked on the element to move, or why not: the same element as the reference; faces not
 * parallel where one is not upright (an element is never tipped over); `rotate` when both stand upright and are not parallel
 * (turned about the point picked, as in plan); `lock` only when asked and the reference can keep it (a grid axis, a reference
 * plane, a named face: then `referenceFace`, its role).
 */
export function alignFacesArgs(ref: FacePick, id: string, plane: Plane3, opts: { lock?: boolean } = {}):
  { args: Record<string, unknown> } | { error: string } {
  if (id === ref.id) return { error: 'Pick a face of another element: the reference stays where it is.' };
  const turn = !parallel3(ref, plane);
  if (turn && !(upright(ref) && upright(plane))) return { error: 'Not parallel to the reference: Align turns an element only about the vertical, so pick a parallel face or two upright ones.' };
  return {
    args: {
      ids: [id], referenceId: ref.id,
      referencePlane: { point: ref.point, normal: ref.normal }, plane: { point: plane.point, normal: plane.normal },
      ...(turn ? { rotate: true } : {}), ...(opts.lock ? { lock: true, ...(ref.role ? { referenceFace: ref.role } : {}) } : {}),
    },
  };
}
