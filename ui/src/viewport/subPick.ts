/**
 * Faces, edges and boundaries as a selection in the 3D view (docs/plan-direct-3d-modelling.md, stage 2, in-app idea #297,
 * decision 3222; vertices and lines across faces, docs/plan-studio-move-edges.md S3): the selection filter (four modes, each on
 * or off by itself, objects always selectable), Ctrl's hover
 * when the user chose it, what lies under the cursor and what was picked. The overlay that lights and picks them is
 * Studio's (modules/studio/SubPick3D.tsx); this is its state and its rules.
 */

import { create } from 'zustand';

export interface SubFilter {
  faces: boolean;
  edges: boolean;
  /** A solid's corners (docs/plan-studio-move-edges.md S3): within a few pixels they win over its edges, then faces. */
  vertices: boolean;
  boundaries: boolean;
  /** Ctrl/⌘ held while hovering picks the face or edge under the cursor (off by default: Ctrl-click adds to the selection). */
  ctrl: boolean;
  /** The filter's bar shown over the 3D view. */
  open: boolean;
}

/** A face, an edge or a closed region of 2D outlines, under the cursor or picked. */
export type SubPick =
  | { kind: 'face'; id: string; name: string; point: number[]; normal: number[]; outline: number[][]; side: string; region?: boolean }
  | { kind: 'edge'; id: string; name: string; point: number[]; normal: number[]; a: number[]; b: number[]; length: number; moveRefused?: string }
  /** A solid's corner, and the normals of the faces meeting there. */
  | { kind: 'vertex'; id: string; name: string; point: number[]; normal: number[]; normals: number[][]; moveRefused?: string }
  /**
   * A line drawn on a face (`draftId`), picked as an edge: its segment nearest the pick (a, b) and its points; `across`: it runs from
   * edge to edge of the face, so moved off it, it becomes an edge of the solid.
   */
  | { kind: 'line'; id: string; name: string; point: number[]; normal: number[]; draftId: string; a: number[]; b: number[]; points: number[][]; across: boolean; length: number; moveRefused?: string }
  | { kind: 'boundary'; viewId: string; outline: number[][]; holes: number[][][]; normal: number[]; storeyId?: string | null; area: number };

export const FILTER_OFF: SubFilter = { faces: false, edges: false, vertices: false, boundaries: false, ctrl: false, open: false };
const KEY = 'lapin.subPick';

/** The filter as kept on this computer (anything unreadable: all off). */
export function readFilter(raw: unknown): SubFilter {
  const o = raw && typeof raw === 'object' ? raw as Record<string, unknown> : {};
  const b = (k: keyof SubFilter) => o[k] === true;
  return { faces: b('faces'), edges: b('edges'), vertices: b('vertices'), boundaries: b('boundaries'), ctrl: b('ctrl'), open: b('open') };
}

function stored(): SubFilter {
  try { return readFilter(JSON.parse(localStorage.getItem(KEY) ?? 'null')); } catch { return { ...FILTER_OFF }; }
}

/** `moveNext`: MOVEEDGE / MOVEVERTEX waiting for a pick, the move begun as soon as an edge, a corner or a line is picked. */
export const useSubPick = create<{ filter: SubFilter; hover: SubPick | null; picked: SubPick | null; moveNext?: boolean }>(() => ({ filter: stored(), hover: null, picked: null }));

/**
 * How the 3D view's MOVE and MOVEEDGE begin a move of what is picked (an edge, a corner, a line across a face): Studio's, set when
 * its module loads (modules/studio/subMoveStore.ts), so the command line does not depend on a module.
 */
export const subMoveHook: { start: ((p: SubPick) => Promise<boolean>) | null } = { start: null };

export function setFilter(change: Partial<SubFilter>): void {
  const filter = { ...useSubPick.getState().filter, ...change };
  // What was lit is looked for again at the next move, by the new modes.
  useSubPick.setState({ filter, hover: null });
  try { localStorage.setItem(KEY, JSON.stringify(filter)); } catch { /* kept for this session only */ }
}

/** The filter's bar closed: every mode off with it (Ctrl's choice kept), and what was picked let go. */
export function closeFilter(): void {
  setFilter({ faces: false, edges: false, vertices: false, boundaries: false, open: false });
  useSubPick.setState({ hover: null, picked: null, moveNext: false });
}

/**
 * What the hover looks for now: the modes switched on, or, with none on, faces and edges while Ctrl/⌘ is held when the
 * user chose Ctrl's hover; null: nothing (the view picks whole objects, as always).
 */
export function wanted(f: SubFilter, ctrlHeld: boolean): { faces: boolean; edges: boolean; vertices: boolean; boundaries: boolean } | null {
  if (f.faces || f.edges || f.vertices || f.boundaries) return { faces: f.faces, edges: f.edges, vertices: f.vertices, boundaries: f.boundaries };
  return f.ctrl && ctrlHeld ? { faces: true, edges: true, vertices: true, boundaries: false } : null;
}

/** Whether a pick is moved by Move (an edge, a corner, a line across a face), its faces following. */
export const movable = (p: SubPick | null): p is Extract<SubPick, { kind: 'edge' | 'vertex' | 'line' }> => !!p && (p.kind === 'edge' || p.kind === 'vertex' || p.kind === 'line');

/** How far (m) from the point an edge is taken: a few pixels on the screen, from how many pixels a metre is there. */
export const edgeReach = (pxPerMetre: number, px = 8): number => (pxPerMetre > 1e-9 ? px / pxPerMetre : 0.05);

/** What the chip says beside the kind (Face, Edge, Region): the element's name (an edge's length after it), a region's area. */
export function subLabel(p: SubPick, area?: (m2: number) => string, length?: (m: number) => string): string {
  if (p.kind === 'face') return p.name;
  if (p.kind === 'edge' || p.kind === 'line') return length ? `${p.name} · ${length(p.length)}` : p.name;
  if (p.kind === 'vertex') return p.name;
  return area ? area(p.area) : '';
}

/** The same face, edge or region (a hover that did not change is not redrawn). */
export function samePick(a: SubPick | null, b: SubPick | null): boolean {
  if (!a || !b) return a === b;
  if (a.kind !== b.kind) return false;
  const key = (p: SubPick) => p.kind === 'edge' ? `${p.id}|${p.a.join(',')}|${p.b.join(',')}` : p.kind === 'vertex' ? `${p.id}|${p.point.join(',')}`
    : p.kind === 'line' ? `${p.id}|${p.draftId}|${p.a.join(',')}` : p.kind === 'face' ? `${p.id}|${p.normal.join(',')}|${p.outline.flat().join(',')}` : `${p.viewId}|${p.outline.flat().join(',')}`;
  return key(a) === key(b);
}

/** What `studio.subAt` answers: a corner, an edge, a line drawn across the face, or the face (or its region). */
export interface SubAtAnswer {
  kind: 'vertex' | 'edge' | 'line' | 'face';
  point?: number[]; normals?: number[][]; a?: number[]; b?: number[]; normal: number[]; length?: number; outline?: number[][]; side?: string; region?: boolean;
  draftId?: string; points?: number[][]; across?: boolean; moveRefused?: string;
}

/** The pick an answer of `studio.subAt` makes on an element hit at `hit` (null: nothing to light). */
export function pickOf(r: SubAtAnswer | null, node: { id: string; name: string }, hit: { point: number[]; normal: number[] }): SubPick | null {
  if (!r) return null;
  const base = { id: node.id, name: node.name, point: hit.point, ...(r.moveRefused ? { moveRefused: r.moveRefused } : {}) };
  if (r.kind === 'vertex' && r.point) return { ...base, kind: 'vertex', point: r.point, normal: r.normal ?? hit.normal, normals: r.normals ?? [] };
  if (r.kind === 'line' && r.draftId && r.a && r.b) return { ...base, kind: 'line', normal: r.normal, draftId: r.draftId, a: r.a, b: r.b, points: r.points ?? [r.a, r.b], across: !!r.across, length: r.length ?? 0 };
  if (r.kind === 'edge' && r.a && r.b) return { ...base, kind: 'edge', normal: r.normal, a: r.a, b: r.b, length: r.length ?? 0 };
  if (r.kind === 'face' && r.outline) return { kind: 'face', id: node.id, name: node.name, point: hit.point, normal: r.normal, outline: r.outline, side: r.side ?? 'face', region: r.region };
  return null;
}

/** How far (m) a corner is taken from the pick: a few pixels more than an edge, so corners win where both are near. */
export const vertexReach = (pxPerMetre: number): number => edgeReach(pxPerMetre, 12);
