/**
 * Host-aware snaps (docs/plan-hosting.md H1, decision 1662; forum topic 413): while an element that has a host is placed or moved
 * (a door, a window or an opening in its wall; a device, a wall cabinet or a mirror on a wall's face), the places along its host
 * where its middle may go, each with why: the host's middle, the middle of the clear span it is in (between the faces of the
 * walls meeting the host, a T-junction splitting the span), the span's ends (its edge on them), the span's divisions, a distance
 * from the span's ends, the neighbouring openings' or devices' edges (its edge against theirs) and the place that makes the gaps
 * either side equal. A free element has no host, so none of these.
 *
 * Pure: positions are metres along the host's axis from its start; `plan` turns one into the plan point the cursor takes.
 */

import { create } from 'zustand';
import type { Vec2 } from '../../platform/module';
import type { OpeningRefs, Side } from '../../modules/architecture/openingDims';

/** What is along the host on one face: its own ends there, the clear spans, what else is hosted on it (middle and width along). */
export interface HostLine {
  length: number;
  ends: [number, number];
  spans: [number, number][];
  neighbours: { id: string; along: number; width: number }[];
}

export type HostReason = 'host: midpoint' | 'host: clear span' | 'host: end' | 'host: division' | 'host: distance' | 'host: neighbour' | 'host: equal gaps';

/** A place for the element's middle along the host, and why. */
export interface HostSnapPoint { s: number; reason: HostReason }

/** The clear spans of one face (OpeningRefs' walls meeting it) between its own ends: the same stretches the engine's HostFrames.ClearSpans gives. */
export function clearSpans(refs: OpeningRefs, side: Side): [number, number][] {
  const ends = refs.ends?.[side];
  const [e0, e1] = ends && ends.length === 2 ? [ends[0], ends[1]] : [0, refs.length ?? 0];
  const cuts = (refs.walls ?? []).filter((w) => w.sides.includes(side) && w[side]?.faces?.length === 2)
    .map((w) => [Math.min(...w[side].faces), Math.max(...w[side].faces)] as [number, number]).sort((a, b) => a[0] - b[0]);
  const out: [number, number][] = [];
  let at = e0;
  for (const [a, b] of cuts) {
    if (b <= at + 1e-6) continue;
    if (a > at + 1e-6 && a < e1 - 1e-6) out.push([at, Math.min(a, e1)]);
    at = Math.max(at, b);
  }
  if (e1 > at + 1e-6) out.push([at, e1]);
  return out;
}

/** The host line of one face from architecture.openingReferences' answer; `neighbours` those hosted beside it (openings, devices), `self` left out. */
export function hostLine(refs: OpeningRefs, side: Side, neighbours: { id: string; along: number; width: number }[] = [], self?: string): HostLine {
  const ends = refs.ends?.[side];
  const length = refs.length ?? 0;
  return {
    length,
    ends: ends && ends.length === 2 ? [ends[0], ends[1]] : [0, length],
    spans: clearSpans(refs, side),
    neighbours: [...(refs.openings ?? []), ...neighbours].filter((n) => n.id !== self && n.id !== refs.opening?.id && n.id !== refs.opening?.fill),
  };
}

/**
 * The places along `line` for the middle of an element `width` wide: each span's middle, ends, divisions (`divisions`: 3 thirds,
 * 4 quarters…) and `distance` from its ends, the host's middle, against each neighbour's edges, and the middle of each gap between
 * neighbours (equal gaps). None that would put the element past its span; the nearer reason kept where two give one place.
 */
export function hostSnapPoints(line: HostLine, width: number, o: { divisions?: readonly number[]; distance?: number } = {}): HostSnapPoint[] {
  const out: HostSnapPoint[] = [];
  const half = width / 2;
  const add = (s: number, reason: HostReason, span?: [number, number]) => {
    if (!Number.isFinite(s)) return;
    if (span && (s - half < span[0] - 1e-6 || s + half > span[1] + 1e-6)) return;
    if (out.some((p) => Math.abs(p.s - s) < 1e-6)) return;
    out.push({ s, reason });
  };
  add((line.ends[0] + line.ends[1]) / 2, 'host: midpoint');
  const spans = line.spans.length ? line.spans : [line.ends];
  const neighbours = [...line.neighbours].sort((a, b) => a.along - b.along);
  for (const span of spans) {
    const [a, b] = span;
    add((a + b) / 2, 'host: clear span', span);
    add(a + half, 'host: end', span);
    add(b - half, 'host: end', span);
    for (const n of new Set((o.divisions ?? []).filter((k) => Number.isInteger(k) && k >= 2 && k <= 64)))
      for (let k = 1; k < n; k++) add(a + ((b - a) * k) / n, 'host: division', span);
    const d = o.distance ?? 0;
    if (d > 1e-9) { add(a + d + half, 'host: distance', span); add(b - d - half, 'host: distance', span); }
    // Between the span's ends and what is hosted in it: each gap's middle, the element's edges as far from both sides.
    const inside = neighbours.filter((n) => n.along > a - 1e-6 && n.along < b + 1e-6);
    const edges: [number, number][] = [[a, a], ...inside.map((n) => [n.along - n.width / 2, n.along + n.width / 2] as [number, number]), [b, b]];
    for (let i = 0; i + 1 < edges.length; i++) {
      const [lo, hi] = [edges[i][1], edges[i + 1][0]];
      if (hi - lo < width - 1e-6) continue;
      if (inside.length) add((lo + hi) / 2, 'host: equal gaps', span);
    }
    for (const n of inside) {
      add(n.along - n.width / 2 - half, 'host: neighbour', span);
      add(n.along + n.width / 2 + half, 'host: neighbour', span);
    }
  }
  return out;
}

/** The nearest of the places to `s` within `tol` (m along the host), or null. */
export function nearestHostSnap(points: readonly HostSnapPoint[], s: number, tol: number): HostSnapPoint | null {
  let best: HostSnapPoint | null = null;
  for (const p of points) if (Math.abs(p.s - s) <= tol && (!best || Math.abs(p.s - s) < Math.abs(best.s - s))) best = p;
  return best;
}

/** A straight host's plan frame: its start, its direction, its left normal (the wall's own). */
export interface HostFrame2 { start: Vec2; dir: Vec2 }

/** A place along the host as a plan point, `offset` m to its left (a face, the middle of a piece's depth). */
export const alongToPlan = (f: HostFrame2, s: number, offset: number): Vec2 => ({ x: f.start.x + f.dir.x * s - f.dir.y * offset, y: f.start.y + f.dir.y * s + f.dir.x * offset });

/** A plan point's place along the host. */
export const planToAlong = (f: HostFrame2, p: Vec2): number => (p.x - f.start.x) * f.dir.x + (p.y - f.start.y) * f.dir.y;

/** The place that centres an element in its host's clear span (Center on host), or in the whole host (`whole`). */
export function centreOnHost(line: HostLine, along: number, whole = false): number {
  if (whole) return (line.ends[0] + line.ends[1]) / 2;
  const span = line.spans.find(([a, b]) => along >= a - 1e-6 && along <= b + 1e-6) ?? line.spans[0] ?? line.ends;
  return (span[0] + span[1]) / 2;
}

// ─── The Host snap's live points ────────────────────────────────────────────


/**
 * What the Host snap offers now (docs/plan-hosting.md H1): a tool placing a hosted element sets `placing` (its middle's places,
 * in the plan); a selected hosted element sets `moving` (its middle's places and where its middle is now), which a move or a
 * drag takes from its base point: the cursor's place is the middle's moved by as much as the base is from the middle.
 */
export interface LiveHostSnaps {
  placing: { point: Vec2; reason: HostReason }[] | null;
  moving: { ids: string[]; centre: Vec2; points: { point: Vec2; reason: HostReason }[] } | null;
}
export const useHostSnaps = create<LiveHostSnaps>(() => ({ placing: null, moving: null }));

/**
 * The Host snap's points for the next point: the tool's while one places, else the selection's moved from `base` while it is
 * moved or copied (`moving`: no other tool on, the command line's MOVE or COPY or a drag); none without either.
 */
export function hostPointsFor(base: Vec2 | null | undefined, moving = true, live: LiveHostSnaps = useHostSnaps.getState()): { point: Vec2; reason: string }[] | undefined {
  if (live.placing?.length) return live.placing;
  if (!moving || !live.moving || !base) return undefined;
  const d = { x: base.x - live.moving.centre.x, y: base.y - live.moving.centre.y };
  return live.moving.points.map((p) => ({ point: { x: p.point.x + d.x, y: p.point.y + d.y }, reason: p.reason }));
}
