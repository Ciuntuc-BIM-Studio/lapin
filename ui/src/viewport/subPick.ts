/**
 * Faces, edges and boundaries as a selection in the 3D view (docs/plan-direct-3d-modelling.md, stage 2, in-app idea #297,
 * decision 3222): the selection filter (three modes, each on or off by itself, objects always selectable), Ctrl's hover
 * when the user chose it, what lies under the cursor and what was picked. The overlay that lights and picks them is
 * Studio's (modules/studio/SubPick3D.tsx); this is its state and its rules.
 */

import { create } from 'zustand';

export interface SubFilter {
  faces: boolean;
  edges: boolean;
  boundaries: boolean;
  /** Ctrl/⌘ held while hovering picks the face or edge under the cursor (off by default: Ctrl-click adds to the selection). */
  ctrl: boolean;
  /** The filter's bar shown over the 3D view. */
  open: boolean;
}

/** A face, an edge or a closed region of 2D outlines, under the cursor or picked. */
export type SubPick =
  | { kind: 'face'; id: string; name: string; point: number[]; normal: number[]; outline: number[][]; side: string; region?: boolean }
  | { kind: 'edge'; id: string; name: string; point: number[]; normal: number[]; a: number[]; b: number[]; length: number }
  | { kind: 'boundary'; viewId: string; outline: number[][]; holes: number[][][]; normal: number[]; storeyId?: string | null; area: number };

export const FILTER_OFF: SubFilter = { faces: false, edges: false, boundaries: false, ctrl: false, open: false };
const KEY = 'lapin.subPick';

/** The filter as kept on this computer (anything unreadable: all off). */
export function readFilter(raw: unknown): SubFilter {
  const o = raw && typeof raw === 'object' ? raw as Record<string, unknown> : {};
  const b = (k: keyof SubFilter) => o[k] === true;
  return { faces: b('faces'), edges: b('edges'), boundaries: b('boundaries'), ctrl: b('ctrl'), open: b('open') };
}

function stored(): SubFilter {
  try { return readFilter(JSON.parse(localStorage.getItem(KEY) ?? 'null')); } catch { return { ...FILTER_OFF }; }
}

export const useSubPick = create<{ filter: SubFilter; hover: SubPick | null; picked: SubPick | null }>(() => ({ filter: stored(), hover: null, picked: null }));

export function setFilter(change: Partial<SubFilter>): void {
  const filter = { ...useSubPick.getState().filter, ...change };
  // What was lit is looked for again at the next move, by the new modes.
  useSubPick.setState({ filter, hover: null });
  try { localStorage.setItem(KEY, JSON.stringify(filter)); } catch { /* kept for this session only */ }
}

/** The filter's bar closed: every mode off with it (Ctrl's choice kept), and what was picked let go. */
export function closeFilter(): void {
  setFilter({ faces: false, edges: false, boundaries: false, open: false });
  useSubPick.setState({ hover: null, picked: null });
}

/**
 * What the hover looks for now: the modes switched on, or, with none on, faces and edges while Ctrl/⌘ is held when the
 * user chose Ctrl's hover; null: nothing (the view picks whole objects, as always).
 */
export function wanted(f: SubFilter, ctrlHeld: boolean): { faces: boolean; edges: boolean; boundaries: boolean } | null {
  if (f.faces || f.edges || f.boundaries) return { faces: f.faces, edges: f.edges, boundaries: f.boundaries };
  return f.ctrl && ctrlHeld ? { faces: true, edges: true, boundaries: false } : null;
}

/** How far (m) from the point an edge is taken: a few pixels on the screen, from how many pixels a metre is there. */
export const edgeReach = (pxPerMetre: number, px = 8): number => (pxPerMetre > 1e-9 ? px / pxPerMetre : 0.05);

/** What the chip says beside the kind (Face, Edge, Region): the element's name (an edge's length after it), a region's area. */
export function subLabel(p: SubPick, area?: (m2: number) => string, length?: (m: number) => string): string {
  if (p.kind === 'face') return p.name;
  if (p.kind === 'edge') return length ? `${p.name} · ${length(p.length)}` : p.name;
  return area ? area(p.area) : '';
}

/** The same face, edge or region (a hover that did not change is not redrawn). */
export function samePick(a: SubPick | null, b: SubPick | null): boolean {
  if (!a || !b) return a === b;
  if (a.kind !== b.kind) return false;
  const key = (p: SubPick) => p.kind === 'edge' ? `${p.id}|${p.a.join(',')}|${p.b.join(',')}` : p.kind === 'face' ? `${p.id}|${p.normal.join(',')}|${p.outline.flat().join(',')}` : `${p.viewId}|${p.outline.flat().join(',')}`;
  return key(a) === key(b);
}
