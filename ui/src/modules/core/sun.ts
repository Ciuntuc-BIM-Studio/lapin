/**
 * The project's sun (docs/plan-visualisation.md, stage 1): a day and an hour
 * for its place (Manage → Location), asked of the engine (sun.at), and the 3D
 * view lit by it. View → Sun and shadows turns it on and sets the day and hour; a view
 * rendered with a sun (medium, realistic: render3d.ts) takes the same day and
 * hour when the panel has not turned it on. The urban module's shadow plans
 * use the same state.
 *
 * Since T3 step 4b (decision 2630) the sun is the 3D view's, kept with it in the project (`view.setSun`), as Revit and Archicad
 * keep it per view; a day or hour the view does not say is the project's default (Project settings → Project → Sun defaults),
 * else today at 14:00, the sun off: what every view showed before, when the panel's state lived only in the session. `useSun`
 * is the view in front's, as shown (a drag or the day played is drawn at once and kept a moment after, one undo step).
 */

import { create } from 'zustand';
import type { NodeDto } from '../../engine/protocol';
import { execute, query, useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { VIEW_3D, projectProps, view3dProps, viewSunOf } from '../../viewport/view3dLook';
import { setSunlight } from '../../platform/sunlight';
import { SPECS, useRenderProfile } from '../../viewport/render3d';

export interface SunState { on: boolean; date: string; hour: number; playing: boolean }

export const today = (): string => {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
};

/** The view in front's sun as it keeps it (else the project's default, else off, today at 14:00). */
function keptSun(id: string): { on: boolean; date: string; hour: number } {
  const nodes = useSession.getState().nodes;
  return viewSunOf(view3dProps(nodes, id), projectProps(nodes), today());
}

const activeView = (): string => useUi.getState().view3dId ?? VIEW_3D;

export const useSun = create<SunState>(() => ({ on: false, date: today(), hour: 14, playing: false }));

// A change kept with its view a moment after the last (a drag of the hour: one undo step, not one a quarter of an hour).
let pending: { id: string; change: Partial<Pick<SunState, 'on' | 'date' | 'hour'>> } | null = null;
let timer: ReturnType<typeof setTimeout> | null = null;
const KEEP_MS = 400;

/** Sends what is waiting to its view now. */
export function flushSun(): void {
  if (timer) { clearTimeout(timer); timer = null; }
  const p = pending;
  pending = null;
  if (p) void execute('view.setSun', { id: p.id, ...p.change }).catch(() => null);
}

/**
 * The sun shown changed: drawn at once and, unless `keep` is false (the day being played), kept with the 3D view in front
 * (`view.setSun`, one undo step a moment after the last change). `playing` is never kept.
 */
export const setSun = (patch: Partial<SunState>, options: { keep?: boolean } = {}): void => {
  useSun.setState(patch);
  void applySun();
  if (options.keep === false) return;
  const change: Partial<Pick<SunState, 'on' | 'date' | 'hour'>> = {};
  if (patch.on !== undefined) change.on = patch.on;
  if (patch.date !== undefined) change.date = patch.date;
  if (patch.hour !== undefined) change.hour = patch.hour;
  if (Object.keys(change).length === 0) return;
  const id = activeView();
  if (pending && pending.id !== id) flushSun();
  pending = { id, change: { ...pending?.change, ...change } };
  if (timer) clearTimeout(timer);
  timer = setTimeout(flushSun, KEEP_MS);
};

// The 3D view in front changed, or its sun did (undone, a guest's change, the project's default, another project): shown.
let shownSig = '';
function syncSun(): void {
  const id = activeView();
  const kept = keptSun(id);
  const sig = `${id}|${kept.on}|${kept.date}|${kept.hour}`;
  if (sig === shownSig) return;
  shownSig = sig;
  if (pending && pending.id === id) return; // a change of ours is on its way: what is shown is already it
  useSun.setState(useSun.getState().playing ? { on: kept.on, date: kept.date } : kept);
  void applySun();
}
useUi.subscribe((s, before) => { if (s.view3dId !== before.view3dId) { flushSun(); syncSun(); } });

export interface SunInfo { azimuth: number; altitude: number; dir: [number, number, number]; lon: number; lat: number; placeKnown: boolean; utcOffset: number; summerTime: boolean }

export const sunQuery = (date: string, time: number) => query<SunInfo>('sun.at', { date, time });

export const hourText = (h: number) => `${String(Math.floor(h)).padStart(2, '0')}:${String(Math.round((h % 1) * 60) % 60).padStart(2, '0')}`;

/** Whether the 3D view has a sun now: the panel's, or the profile's. */
export const sunWanted = (): boolean => useSun.getState().on || SPECS[useRenderProfile.getState().profile].sun;

let asked = 0;

/** The 3D view's sun for the state shown: aimed, or given back (the latest answer wins). */
export async function applySun(): Promise<SunInfo | null> {
  const n = ++asked;
  if (!sunWanted()) { setSunlight({ dir: null, label: null }); return null; }
  const { on, date, hour } = useSun.getState();
  const s = await sunQuery(date, hour).catch(() => null);
  if (n !== asked || !s) return s;
  setSunlight({ dir: s.dir, label: on ? `${date} ${hourText(hour)} · ${s.altitude.toFixed(1)}° high, ${s.azimuth.toFixed(0)}° from north` : null });
  return s;
}

// A profile with a sun chosen or left; another project opened, or its place changed: the sun again.
useRenderProfile.subscribe(() => void applySun());
let projectId: string | null = null;
let project: NodeDto | undefined;
useSession.subscribe((s, before) => {
  if (s.nodes === before.nodes) return;
  if (!projectId || !s.nodes.has(projectId)) {
    projectId = null;
    for (const n of s.nodes.values()) if (n.type === 'IfcProject') { projectId = n.id; break; }
  }
  const now = projectId ? s.nodes.get(projectId) : undefined;
  if (now !== project) { project = now; if (now && sunWanted()) void applySun(); }
  syncSun();
});
