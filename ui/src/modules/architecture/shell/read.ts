/**
 * The shell (Anvelopă, docs/plan-shell-volume.md, decisions 3668–3676): what the engine reads of one (`architecture.readShell`),
 * and the pure helpers its edit mode draws and edits with: the transformation stack, a side's push snapped to the axes and the
 * module, a side found under the pointer, the shell an element was built by.
 */

import type { NodeDto } from '../../../engine/protocol';

export type XY = [number, number];
export type Facing = 'N' | 'S' | 'E' | 'W';

export interface ShellRing { points: XY[]; hole: boolean; area: number }
export interface ShellSegment { id: string; a: XY; b: XY; length: number; facing: Facing | null; hole: boolean; axis: string | null }
export interface ShellStorey {
  /** The footprint's stable id: shellId/storeyId. */
  id: string;
  storeyId: string;
  name: string;
  elevation: number;
  height: number;
  cut: number;
  /** Edits of its own; else "as below", taking those of `from`. */
  own: boolean;
  from: string | null;
  edits: unknown[];
  orthogonal: boolean;
  base: ShellRing[];
  rings: ShellRing[];
  area: number;
  segments: ShellSegment[];
  terraces: ShellRing[];
  cantilevers: ShellRing[];
  problems: string[];
  /** What the last build made here: its rooms, floors and each side's walls. */
  built?: { rooms: string[]; floors: string[]; walls: Record<string, string[]> };
}
export interface ShellParam { key: string; label: string; kind: string; value: number | null; derived: boolean; project: boolean; own: boolean }
export interface ShellSpec { source: Record<string, unknown>; storeys?: Record<string, { edits: unknown[] }>; rules?: Record<string, unknown> }
export interface ShellRead {
  id: string | null;
  name: string;
  ok: boolean;
  problems: string[];
  spec: ShellSpec;
  params: ShellParam[];
  axes: { x: { name: string; at: number }[]; y: { name: string; at: number }[] };
  storeys: ShellStorey[];
  layout: string | null;
  builtCount: number;
  upToDate: boolean;
}

/** The class a shell is kept in (the engine's `ShellModel.Class`). */
export const SHELL_CLASS = 'LapinShell';

/** The steps of the transformation stack (§2.6a), in order, and the stage that brings each; `live`: working in this build. */
export const STACK = [
  { id: 'body', label: 'Body', stage: 1, live: true },
  { id: 'knives', label: 'Knives', stage: 3, live: false },
  { id: 'rooms', label: 'Rooms', stage: 4, live: false },
  { id: 'adjust', label: 'Adjust', stage: 4, live: false },
  { id: 'style', label: 'Style', stage: 5, live: false },
  { id: 'build', label: 'Build', stage: 2, live: true },
  { id: 'roof', label: 'Roof', stage: 7, live: false },
] as const;
export type StackStep = typeof STACK[number]['id'];

/** The shell a built element came from (its `spaceLayout.layout` is `shell:<id>`), or null. */
export function shellOf(node: NodeDto | null | undefined): string | null {
  const layout = (node?.props.spaceLayout as { layout?: unknown } | undefined)?.layout;
  return typeof layout === 'string' && layout.startsWith('shell:') ? layout.slice(6) : null;
}

/** A side's outward normal (the building on its left). */
export function outward(s: Pick<ShellSegment, 'a' | 'b'>): XY {
  const dx = s.b[0] - s.a[0], dy = s.b[1] - s.a[1];
  const l = Math.hypot(dx, dy) || 1;
  return [dy / l, -dx / l];
}

/** The side nearest to a point within `reach` (m), on a storey; null when none is. */
export function segmentAt(storey: ShellStorey, p: { x: number; y: number }, reach: number): ShellSegment | null {
  let best: ShellSegment | null = null;
  let bestD = reach;
  for (const s of storey.segments) {
    const [ax, ay] = s.a, [bx, by] = s.b;
    const dx = bx - ax, dy = by - ay;
    const l2 = dx * dx + dy * dy || 1;
    const t = Math.max(0, Math.min(1, ((p.x - ax) * dx + (p.y - ay) * dy) / l2));
    const d = Math.hypot(p.x - (ax + t * dx), p.y - (ay + t * dy));
    if (d <= bestD) { bestD = d; best = s; }
  }
  return best;
}

/**
 * A side dragged to a point: how far it moves along its outward normal (positive out), its line snapped to a grid axis within
 * `reach` (m) and else to the module. `at` is the line's new coordinate (x for a side facing E or W, else y).
 */
export function pushTo(seg: ShellSegment, p: { x: number; y: number }, axes: ShellRead['axes'], module = 0.1, reach = 0.3): { by: number; at: number; axis: string | null } {
  const [nx, ny] = outward(seg);
  const alongX = Math.abs(nx) > Math.abs(ny);
  const from = alongX ? seg.a[0] : seg.a[1];
  const raw = alongX ? p.x : p.y;
  const lines = alongX ? axes.x : axes.y;
  let at = Math.round(raw / module) * module;
  let axis: string | null = null;
  let best = reach;
  for (const ax of lines) if (Math.abs(ax.at - raw) <= best) { best = Math.abs(ax.at - raw); at = ax.at; axis = ax.name; }
  at = Math.round(at * 1e6) / 1e6;
  const sign = alongX ? Math.sign(nx) : Math.sign(ny);
  return { by: Math.round((at - from) * sign * 1e6) / 1e6, at, axis };
}

/** What a storey's tab says of where its footprint comes from: its own edits, as below (and from which storey), or the body alone. */
export function inheritance(read: ShellRead, i: number): { kind: 'own' | 'below' | 'body'; from?: string } {
  const s = read.storeys[i];
  if (!s) return { kind: 'body' };
  if (s.own) return { kind: 'own' };
  if (s.from) return { kind: 'below', from: read.storeys.find((x) => x.storeyId === s.from)?.name ?? '' };
  return { kind: i === 0 ? 'body' : 'below' };
}

/** Whether the draft differs from what the shell holds (edit mode applies it on leaving). */
export const changed = (draft: ShellSpec | null, kept: string): boolean => !!draft && JSON.stringify(draft) !== kept;
