/**
 * The part's own reference planes as the Parts editor shows them (docs/plan-parts-editor-window.md §4.2, stage P2): what
 * `studio.partTree` answers of them (`partPlanes`), the planes a sketch may stand on, and the arguments of the plane commands.
 * Pure, tested in partPlanesModel.test.ts.
 */

import type { PartPlane } from './partTreeModel';

/** A plane of the part's definition, where it stands for the object's values. */
export interface PartRefPlane {
  id: string; name: string; plane: PartPlane; offset: number | string; from?: string; locked?: boolean; role?: string;
  /** Its distance from its origin plane now, its whole formula, the parameter of its labelled dimension; a problem when it does not read. */
  at?: number; formula?: string; label?: string; problem?: string;
}

/** The origin planes as the part's views name them (Revit's family templates), as the engine's PartPlanes.OriginName. */
export const ORIGIN_NAMES: Record<PartPlane, string> = { xy: 'Ref. Level', xz: 'Center (Front/Back)', yz: 'Center (Left/Right)' };

/** What a plane is parallel to, as the browser says it. */
export const PARALLEL_LABELS: Record<PartPlane, string> = { xy: 'Level (xy)', xz: 'Front (xz)', yz: 'Side (yz)' };

/** The planes a sketch may be put on: the three origin planes, then the part's own, each with the origin plane it is parallel to. */
export function sketchPlaneChoices(planes: readonly PartRefPlane[]): { value: string; kind: PartPlane; named: boolean }[] {
  return [
    ...(['xy', 'xz', 'yz'] as PartPlane[]).map((p) => ({ value: p, kind: p, named: false })),
    ...planes.map((p) => ({ value: p.name, kind: p.plane, named: true })),
  ];
}

/** The origin plane a sketch's plane is parallel to: itself, or the named plane's kind (xy when it is not known). */
export function kindOf(plane: string, planes: readonly PartRefPlane[]): PartPlane {
  if (plane === 'xy' || plane === 'xz' || plane === 'yz') return plane;
  return planes.find((p) => p.name.toLowerCase() === plane.toLowerCase())?.plane ?? 'xy';
}

/** The planes a plane may be measured from: its origin plane, and the part's others parallel to it that are not measured from it. */
export function fromChoices(plane: PartRefPlane, planes: readonly PartRefPlane[]): { value: string; label: string }[] {
  const standsOn = (p: PartRefPlane): boolean => {
    const seen = new Set<string>();
    for (let at: PartRefPlane | undefined = p; at && !seen.has(at.name); at = planes.find((x) => x.name === at!.from)) {
      if (at.name === plane.name) return true;
      seen.add(at.name);
    }
    return false;
  };
  return [
    { value: '', label: ORIGIN_NAMES[plane.plane] },
    ...planes.filter((p) => p.name !== plane.name && p.plane === plane.plane && !standsOn(p)).map((p) => ({ value: p.name, label: p.name })),
  ];
}

/** Whether a plane's dimension is labelled (its offset a formula): it moves by its parameter, not by hand. */
export const isLabelled = (p: PartRefPlane): boolean => typeof p.offset === 'string';

/** The offset a plane takes when it is measured from another plane instead, staying where it is. */
export function offsetFrom(plane: PartRefPlane, from: string, planes: readonly PartRefPlane[]): number {
  const base = from ? planes.find((p) => p.name === from)?.at ?? 0 : 0;
  return Math.round(((plane.at ?? 0) - base) * 1e9) / 1e9;
}

/** `studio.labelPartPlanes`'s arguments: the dimension from the plane's `from` (or its origin plane) to it, labelled `param`. */
export function labelArgs(partId: string, plane: PartRefPlane, param: string, create: boolean): Record<string, unknown> {
  return { partId, from: plane.from ?? plane.plane, to: plane.name, param, ...(create ? { create: true } : {}) };
}
