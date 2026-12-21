/**
 * The automatic work plane in the 3D view (docs/plan-unified-modelling.md §4.2, stage U2, decision 3801): with no named plane
 * active, a drawing command's first point chooses the plane it draws on, Rhino's auto CPlane and SketchUp's face: the flat
 * face under the cursor (the plane the engine keeps for that face, found again, never made twice: `view.create {reuse}`), else
 * the active storey's level. The plane chosen stays for that command and the commands after it until Esc with no command;
 * Shift held at the first click keeps the previous plane. Draft3D.tsx calls these; the logic is here, without the view.
 */

import { execute, query } from '../engine/session';
import type { NodeDto } from '../engine/protocol';
import type { Vec2 } from '../platform/module';
import { fromJson, nearestOnShape } from './cad/shapes';
import { useCad, type Step } from './cad/session';
import type { Vec3 } from './camera';
import { useWorkPlane } from './sketch/sketch3d';

/** A body's flat face under the cursor: the element, the point on it, the face's own normal and outline. */
export interface FaceUnder { id: string; point: Vec3; normal: Vec3; outline?: Vec3[] }

/** What the cursor met in 3D: an element's triangle (its normal the triangle's), or nothing. */
export interface Hit { nodeId: string; point: Vec3; normal: Vec3 | null }

const dot = (a: Vec3, b: Vec3) => a.x * b.x + a.y * b.y + a.z * b.z;
const unit = (v: Vec3): Vec3 => { const l = Math.hypot(v.x, v.y, v.z) || 1; return { x: v.x / l, y: v.y / l, z: v.z / l }; };
const v3 = (a: unknown): Vec3 | null => (Array.isArray(a) && a.length >= 3 && a.every((x) => typeof x === 'number') ? { x: a[0], y: a[1], z: a[2] } : null);

/**
 * Whether a click chooses the plane: a command waits for its first point (a point step with no base yet), no named plane is
 * active (a reference plane made active or selected), and no plane was chosen by an earlier first point of the chain.
 */
export function choosesPlane(o: { step: Step | null | undefined; named: boolean; chosen: boolean }): boolean {
  return !!o.step && o.step.want === 'point' && !o.step.base && !o.named && !o.chosen;
}

/** What the first point takes: the previous plane (Shift held, one there), the face under it, else the level. */
export type AutoChoice = { kind: 'previous'; planeId: string; name: string } | { kind: 'face'; face: FaceUnder } | { kind: 'level' };

export function autoChoice(o: { face: FaceUnder | null; shift: boolean; previous: { planeId: string; name: string } | null }): AutoChoice {
  if (o.shift && o.previous) return { kind: 'previous', ...o.previous };
  if (o.face) return { kind: 'face', face: o.face };
  return { kind: 'level' };
}

/** The point put on the face's plane (a mesh's rounding taken off), by its outline's first corner. */
export function onFacePlane(face: FaceUnder): Vec3 {
  const o = face.outline?.[0];
  if (!o) return face.point;
  const n = unit(face.normal);
  const off = dot({ x: face.point.x - o.x, y: face.point.y - o.y, z: face.point.z - o.z }, n);
  return Math.abs(off) < 0.01 ? { x: face.point.x - n.x * off, y: face.point.y - n.y * off, z: face.point.z - n.z * off } : face.point;
}

/** `view.create`'s arguments for the face's plane, found again if it was made before. */
export function facePlaneArgs(face: FaceUnder): Record<string, unknown> {
  const p = onFacePlane(face), n = unit(face.normal);
  return { kind: 'plane', reuse: true, elementId: face.id, point: [p.x, p.y, p.z], normal: [n.x, n.y, n.z] };
}

/**
 * The flat face a hit lies on: a body's (Studio's `studio.faceAt`, any flat face), else an element's named face (`core.faceAt`);
 * null for a curved face or an edge (the level is taken there).
 */
export async function flatFaceOf(hit: Hit | null): Promise<FaceUnder | null> {
  if (!hit?.normal) return null;
  const pick = { id: hit.nodeId, point: [hit.point.x, hit.point.y, hit.point.z], normal: [hit.normal.x, hit.normal.y, hit.normal.z] };
  const body = await query<{ normal?: number[]; outline?: number[][] }>('studio.faceAt', pick);
  const named = body?.normal ? null : await query<{ normal?: number[]; outline?: number[][]; edge?: boolean; curve?: boolean }>('core.faceAt', pick);
  const f = body?.normal ? body : named && !named.edge && !named.curve ? named : null;
  const n = v3(f?.normal);
  if (!f || !n) return null;
  const outline = (f.outline ?? []).map(v3).filter((x): x is Vec3 => !!x);
  return { id: hit.nodeId, point: hit.point, normal: n, outline };
}

/** The face's plane, made or found (one undo step when made; none when found): its id and name. */
export async function planeOnFace(face: FaceUnder): Promise<{ id: string; name: string } | null> {
  const r = await execute('view.create', facePlaneArgs(face)) as { id?: string; name?: string } | null;
  return r?.id ? { id: r.id, name: r.name ?? '' } : null;
}

/** The plane a first point over this face would take, by name, for the chip while the cursor passes (null: the level). */
export async function planeNameAt(face: FaceUnder | null): Promise<string | null> {
  if (!face) return null;
  const p = onFacePlane(face);
  const r = await query<{ name?: string }>('view.planeAt', { point: [p.x, p.y, p.z], normal: [face.normal.x, face.normal.y, face.normal.z], elementId: face.id });
  return r?.name ?? null;
}

/** Sets the auto plane: the work plane until Esc with no command. */
export function setAutoPlane(p: { planeId: string; name: string; outline?: Vec3[] }): void {
  const was = useWorkPlane.getState().plane;
  useWorkPlane.setState({ plane: { planeId: p.planeId, name: p.name, outline: p.outline, before: [], auto: true }, previous: was ? { planeId: was.planeId, name: was.name } : useWorkPlane.getState().previous });
}

/** Resolves once the command line draws on this view (the 3D view lends it the plane's host after it re-renders); false after a while. */
export function whenHostIs(viewId: string, ms = 2000): Promise<boolean> {
  if (useCad.getState().host?.viewId === viewId) return Promise.resolve(true);
  return new Promise((resolve) => {
    const stop = useCad.subscribe((s) => { if (s.host?.viewId === viewId) { clearTimeout(t); stop(); resolve(true); } });
    const t = setTimeout(() => { stop(); resolve(false); }, ms);
  });
}

/** A key for what the cursor is over (its element and the way the triangle faces), so the chip asks the engine only when it changes. */
export const hitKey = (h: Hit | null): string => (h?.normal ? `${h.nodeId}|${[h.normal.x, h.normal.y, h.normal.z].map((x) => x.toFixed(2)).join(',')}` : '');

/** Whether a shape drafted on a view lies within reach of a point of its plane. */
export function draftNear(viewId: string, p: Vec2, tol: number, nodes: ReadonlyMap<string, NodeDto>): boolean {
  for (const n of nodes.values()) {
    if (n.props.viewId !== viewId || n.type !== 'IfcAnnotation' || !n.props.shape) continue;
    const s = fromJson(n.props.shape as Parameters<typeof fromJson>[0]);
    if (s && nearestOnShape(s, p).dist <= tol) return true;
  }
  return false;
}
