/**
 * Several regions picked at once (docs/plan-sketch-regions-parts.md §1, stage R1): one picking rule for every command that takes
 * regions (Push/Pull, DME and EXTRUDE's Regions in the model). A click picks a region alone (as before); Shift+click or Ctrl+click
 * (⌘ on a Mac) adds one, or takes it off when it is picked already; Ctrl+Shift+click only takes off; a box with Shift adds the
 * regions wholly inside it, with Ctrl+Shift takes them off; Backspace takes off the last, Clear or Esc all. The engine merges
 * neighbours into one profile and keeps islands as holes unless they are picked too (studio.extrudeRegions). This file holds
 * the rules and the picks' state; RegionPicks3D.tsx draws them and takes the mouse, directTools.ts extrudes them.
 */

import { create } from 'zustand';

/** A region picked: on a view's drafted lines (`viewId`) or on an element's face (`id`), by a point inside it. */
export interface RegionPick {
  viewId?: string;
  id?: string;
  /** The element's name, for a face's region. */
  name?: string;
  /** A point inside the region (the click): what the engine finds it again by. */
  point: number[];
  /** The face's normal as picked (a face's region), else the plane's. */
  normal: number[];
  outline: number[][];
  holes: number[][][];
  area: number;
  storeyId?: string | null;
}

export interface PickMods { shift: boolean; ctrl: boolean }

/** What a click with these keys does: a plain click picks the region alone; Shift or Ctrl toggles it; both only take off. */
export function clickWord(m: PickMods | null | undefined): 'alone' | 'toggle' | 'off' {
  if (m?.shift && m.ctrl) return 'off';
  return m?.shift || m?.ctrl ? 'toggle' : 'alone';
}

const r6 = (v: number) => Math.round(v * 1e5) / 1e5;

/** A region's identity: where it lies (its view, or its element) and its corners, rounded (the same region asked twice is one). */
export function regionKey(p: RegionPick): string {
  const corners = p.outline.map((q) => q.map(r6).join(',')).sort();
  return `${p.viewId ?? `#${p.id}`}|${corners.join(';')}`;
}

export const sameRegion = (a: RegionPick, b: RegionPick): boolean => regionKey(a) === regionKey(b);

/** Whether two picks lie on one plane (parallel normals, and the one's corner on the other's plane): picks are taken on one plane. */
export function samePlane(a: RegionPick, b: RegionPick): boolean {
  const dot = a.normal[0] * b.normal[0] + a.normal[1] * b.normal[1] + a.normal[2] * b.normal[2];
  const la = Math.hypot(a.normal[0], a.normal[1], a.normal[2]), lb = Math.hypot(b.normal[0], b.normal[1], b.normal[2]);
  if (!(la > 0 && lb > 0) || dot / (la * lb) < 1 - 1e-6) return false;
  const o = a.outline[0], q = b.outline[0];
  if (!o || !q) return false;
  const off = ((q[0] - o[0]) * a.normal[0] + (q[1] - o[1]) * a.normal[1] + (q[2] - o[2]) * a.normal[2]) / la;
  return Math.abs(off) < 1e-4;
}

export const ON_ONE_PLANE = 'Regions are picked on one plane: Esc lets go of these first.';

/**
 * A click on a region with these keys: the picks after it, whether the command goes on at once (a plain click with nothing picked
 * before, as before R1), and a word why when the click did nothing (another plane).
 */
export function applyRegionClick(picks: readonly RegionPick[], lit: RegionPick, mods: PickMods | null | undefined): { picks: RegionPick[]; go: boolean; refused?: string } {
  const word = clickWord(mods);
  if (word === 'alone') return { picks: [lit], go: true };
  const has = picks.some((p) => sameRegion(p, lit));
  if (has) return { picks: picks.filter((p) => !sameRegion(p, lit)), go: false };
  if (word === 'off') return { picks: [...picks], go: false };
  if (picks.length && !samePlane(picks[0]!, lit)) return { picks: [...picks], go: false, refused: ON_ONE_PLANE };
  return { picks: [...picks, lit], go: false };
}

/** A box: with Shift the regions wholly inside it added (those on the picks' plane), with Ctrl+Shift taken off. */
export function applyRegionBox(picks: readonly RegionPick[], found: readonly RegionPick[], mods: PickMods): RegionPick[] {
  if (clickWord(mods) === 'off') return picks.filter((p) => !found.some((f) => sameRegion(f, p)));
  const out = [...picks];
  for (const f of found) if (!out.some((p) => sameRegion(p, f)) && (!out.length || samePlane(out[0]!, f))) out.push(f);
  return out;
}

/** What a click on the region under the cursor would do, beside the cursor: + adds, − takes off, none for a plain click. */
export function cursorSign(picks: readonly RegionPick[], lit: RegionPick | null, mods: PickMods | null | undefined): '+' | '−' | null {
  if (!lit) return null;
  const word = clickWord(mods);
  if (word === 'alone') return null;
  const has = picks.some((p) => sameRegion(p, lit));
  if (has) return '−';
  if (word === 'off') return null;
  return !picks.length || samePlane(picks[0]!, lit) ? '+' : null;
}

/** The picks' area together (m²). */
export const picksArea = (picks: readonly RegionPick[]): number => picks.reduce((s, p) => s + p.area, 0);

/** The chip's words: `3 regions, 12.40 m²`. */
export function picksLabel(picks: readonly RegionPick[]): string {
  const a = (Math.round(picksArea(picks) * 100) / 100).toFixed(2);
  return `${picks.length} ${picks.length === 1 ? 'region' : 'regions'}, ${a} m²`;
}

/** studio.extrudeRegions' picks: each by its view and point, or its element, point and normal. */
export function regionPickArgs(picks: readonly RegionPick[]): Record<string, unknown>[] {
  return picks.map((p) => (p.id ? { id: p.id, point: p.point, normal: p.normal } : { viewId: p.viewId, point: p.point }));
}

export type RegionMode = 'new' | 'each' | 'join' | 'cut' | 'intersect' | 'auto';

/** The bar's words for what the picks become, and their keywords (the same in the model and the Parts editor). */
export const REGION_MODES: { value: RegionMode; label: string; key: string }[] = [
  { value: 'join', label: 'Join', key: 'J' },
  { value: 'cut', label: 'Cut', key: 'CUT' },
  { value: 'intersect', label: 'Intersect', key: 'INT' },
  { value: 'new', label: 'New solid', key: 'NEW' },
  { value: 'each', label: 'A solid each', key: 'EACH' },
];

/**
 * The choices offered for the picks: New solid and A solid each always; Join, Cut and Intersect when there is a solid to work on
 * (the element the face regions lie on, or one selected); Push/Pull on a face first offers its own way (out adds, in cuts).
 */
export function regionChoices(picks: readonly RegionPick[], selectedTarget: string | null, tool: 'pushPull' | 'dme' | 'extrude'): { values: { value: RegionMode; label: string }[]; value: RegionMode; keys: Record<string, RegionMode> } {
  const target = picks.find((p) => p.id)?.id ?? selectedTarget;
  const modes = REGION_MODES.filter((m) => target || (m.value !== 'join' && m.value !== 'cut' && m.value !== 'intersect'));
  const values: { value: RegionMode; label: string }[] = modes.map((m) => ({ value: m.value, label: m.label }));
  const onFace = picks.some((p) => p.id);
  if (tool === 'pushPull' && onFace) values.unshift({ value: 'auto', label: 'Out adds, in cuts' });
  const keys = Object.fromEntries(modes.map((m) => [m.key, m.value])) as Record<string, RegionMode>;
  return { values, value: tool === 'pushPull' && onFace ? 'auto' : 'new', keys };
}

/** The keyword typed for a choice (J, CUT, INT, NEW, EACH; any case), or null. */
export function choiceOfWord(text: string, keys: Record<string, string>): string | null {
  const w = text.trim().toUpperCase();
  return w && w in keys ? keys[w]! : null;
}

/** The regions picked now, and the command they are for (Push/Pull, DME, EXTRUDE's Regions). */
export const useRegionPicks = create<{ picks: RegionPick[]; tool: 'pushPull' | 'dme' | 'extrude' | null }>(() => ({ picks: [], tool: null }));

export function setRegionPicks(picks: RegionPick[], tool: 'pushPull' | 'dme' | 'extrude' | null): void {
  useRegionPicks.setState({ picks, tool: picks.length ? tool : null });
}

export function clearRegionPicks(): void {
  if (useRegionPicks.getState().picks.length) useRegionPicks.setState({ picks: [], tool: null });
}

/** Backspace: the last region picked taken off. */
export function dropLastRegion(): void {
  const { picks, tool } = useRegionPicks.getState();
  if (picks.length) setRegionPicks(picks.slice(0, -1), tool);
}

/** The point where a ray meets a region's plane (the point a region found by a ray is picked by again), or null. */
export function rayOnPlane(ray: { origin: number[]; dir: number[] }, normal: number[], on: number[]): number[] | null {
  const den = ray.dir[0] * normal[0] + ray.dir[1] * normal[1] + ray.dir[2] * normal[2];
  if (Math.abs(den) < 1e-12) return null;
  const t = ((on[0] - ray.origin[0]) * normal[0] + (on[1] - ray.origin[1]) * normal[1] + (on[2] - ray.origin[2]) * normal[2]) / den;
  if (t < 0) return null;
  return [0, 1, 2].map((k) => ray.origin[k] + ray.dir[k] * t);
}

/** Shift and Ctrl/⌘ held now, for steps of the command line whose clicks carry no keys (EXTRUDE's Regions). */
const held: PickMods = { shift: false, ctrl: false };
export const heldMods = (): PickMods => ({ ...held });
if (typeof window !== 'undefined') {
  const set = (e: KeyboardEvent) => { held.shift = e.shiftKey; held.ctrl = e.ctrlKey || e.metaKey; };
  window.addEventListener('keydown', set, true);
  window.addEventListener('keyup', set, true);
  window.addEventListener('pointerdown', (e) => { held.shift = e.shiftKey; held.ctrl = e.ctrlKey || e.metaKey; }, true);
  window.addEventListener('blur', () => { held.shift = false; held.ctrl = false; });
}
