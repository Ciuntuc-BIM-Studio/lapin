/**
 * The project map's window (docs/plan-archicad-interface.md, A4): shown or hidden at any time (View → Panels, the command
 * "Project map", the Interface dialog), a floating panel the user moves and resizes; its place and its folded groups are
 * kept in the browser's storage, a convenience for this computer.
 */

import { create } from 'zustand';
import { clampFloat, type FloatRect } from '../app/panels';
import { layoutPartOn, useLayoutStyle } from '../app/layoutStyle';

export interface ProjectMapState {
  /** Shown (true), hidden (false), or null: as the optional layout says (its Project map part, on by default there). */
  open: boolean | null;
  rect: FloatRect;
  /** Keys of the folded nodes (`MapNode.key`). */
  folded: string[];
}

const KEY = 'lapin.projectMap';
const DEFAULT_RECT: FloatRect = { x: 80, y: 130, w: 300, h: 480 };
const win = () => (typeof window === 'undefined' ? { w: 1600, h: 900 } : { w: window.innerWidth, h: window.innerHeight });

function load(): ProjectMapState {
  try {
    const p = JSON.parse(localStorage.getItem(KEY) ?? 'null') as Partial<ProjectMapState> | null;
    const r = p?.rect;
    const ok = r && [r.x, r.y, r.w, r.h].every((n) => typeof n === 'number' && Number.isFinite(n));
    return {
      open: typeof p?.open === 'boolean' ? p.open : null,
      rect: clampFloat(ok ? (r as FloatRect) : DEFAULT_RECT, win()),
      folded: Array.isArray(p?.folded) ? p.folded.filter((k): k is string => typeof k === 'string') : [],
    };
  } catch { return { open: null, rect: DEFAULT_RECT, folded: [] }; }
}

export const useProjectMap = create<ProjectMapState>(() => load());

function save(): void {
  const { open, rect, folded } = useProjectMap.getState();
  try { localStorage.setItem(KEY, JSON.stringify({ open, rect, folded })); } catch { /* a convenience only */ }
}

/** Whether the window is shown: the user's own choice, else what the optional layout's Project map part says. */
export const mapVisible = (open: boolean | null, layoutOn: boolean): boolean => open ?? layoutOn;

/** The same, from the stores now. */
export const projectMapShown = (): boolean => mapVisible(useProjectMap.getState().open, layoutPartOn(useLayoutStyle.getState(), 'projectMap'));

/** As a React hook. */
export function useProjectMapShown(): boolean {
  const open = useProjectMap((s) => s.open);
  const layout = useLayoutStyle((s) => layoutPartOn(s, 'projectMap'));
  return mapVisible(open, layout);
}

export function setProjectMapOpen(open: boolean): void { useProjectMap.setState({ open }); save(); }
export function toggleProjectMap(): void { setProjectMapOpen(!projectMapShown()); }
export function setProjectMapRect(rect: FloatRect): void { useProjectMap.setState({ rect: clampFloat(rect, win()) }); save(); }
export function toggleMapFold(key: string): void {
  const f = useProjectMap.getState().folded;
  useProjectMap.setState({ folded: f.includes(key) ? f.filter((k) => k !== key) : [...f, key] });
  save();
}
