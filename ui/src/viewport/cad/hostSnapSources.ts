/**
 * Where the Host snap's points come from (docs/plan-hosting.md H1): the selected hosted element (a door, a window or an opening in
 * its wall; a device, a wall cabinet or a mirror on a wall's face), which a move or a drag then takes, and a tool placing an
 * element against a wall (Place furniture). Each asks the engine once for its host's references (architecture.openingReferences:
 * its ends, the walls meeting it, its openings and what is mounted on it) and works the places out here (hostSnaps.ts).
 */

import { useEffect } from 'react';
import type { Vec2 } from '../../platform/module';
import { query, useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { usePrefs } from '../../app/prefs';
import type { OpeningRefs, Side } from '../../modules/architecture/openingDims';
import { alongToPlan, hostLine, hostSnapPoints, planToAlong, useHostSnaps, type HostFrame2 } from './hostSnaps';

/** What host.of says of an element hosted along a wall. */
interface HostOf { id: string; mode: 'free' | 'inside' | 'at' | 'room'; host?: string; hostClass?: string; along?: number; width?: number; depth?: number; face?: string; faceOffset?: number }

type Refs = OpeningRefs & { hosted?: { id: string; name: string; along: number; width: number; face?: string }[] };

/** A straight host's frame from its references; null for a curved one (the Host snap follows straight walls). */
export function frameOf(refs: Refs | null): HostFrame2 | null {
  if (!refs || refs.curved || !refs.start || !refs.dir) return null;
  return { start: { x: refs.start[0], y: refs.start[1] }, dir: { x: refs.dir[0], y: refs.dir[1] } };
}

/**
 * The places for the middle of an element `width` wide along the host, on the line `offset` m to the host's left (a face, a
 * piece's middle off it); `side` the face whose clear spans count, `face` the face whose neighbours are its own.
 */
export function placesOn(refs: Refs, side: Side, offset: number, width: number, self?: string, face?: string): { point: Vec2; reason: ReturnType<typeof hostSnapPoints>[number]['reason'] }[] {
  const f = frameOf(refs);
  if (!f) return [];
  const mine = (refs.hosted ?? []).filter((h) => (face ? h.face === face : true) && h.id !== self);
  const line = hostLine(refs, side, mine, self);
  const p = usePrefs.getState();
  return hostSnapPoints(line, width, { divisions: p.snapDivisions, distance: p.snapDistance }).map((q) => ({ point: alongToPlan(f, q.s, offset), reason: q.reason }));
}

/** The line a piece's middle runs on, `face` a wall's side: its face moved out by half its depth and its offset. */
export function offsetOf(refs: Refs, face: string, depth: number, faceOffset: number): number {
  const faces = refs.faces ?? { left: 0, right: 0 };
  if (face === 'left') return faces.left + depth / 2 + faceOffset;
  if (face === 'right') return faces.right - depth / 2 - faceOffset;
  return ((faces.left + faces.right) / 2) + (face === 'inside' ? faceOffset : 0);
}

/** The selection's host snaps: one element hosted along a straight wall sets them; anything else clears them. */
export function useSelectedHostSnaps(): void {
  const selected = useUi((s) => s.selected);
  const nodes = useSession((s) => s.nodes);
  const one = selected.length === 1 ? selected[0] : null;
  useEffect(() => {
    let live = true;
    if (!one) { useHostSnaps.setState({ moving: null }); return; }
    void (async () => {
      const of = (await query<{ items: HostOf[] }>('host.of', { ids: [one] }))?.items?.[0];
      if (!live) return;
      if (!of?.host || of.along == null || of.width == null || (of.mode !== 'inside' && of.mode !== 'at')) { useHostSnaps.setState({ moving: null }); return; }
      const inside = of.mode === 'inside';
      const refs = await query<Refs>('architecture.openingReferences', inside ? { id: one } : { wallId: of.host }).catch(() => null);
      if (!live || !refs || !frameOf(refs)) { useHostSnaps.setState({ moving: null }); return; }
      const face = of.face ?? 'inside';
      const offset = offsetOf(refs, face, of.depth ?? 0, of.faceOffset ?? 0);
      const side: Side = face === 'right' ? 'right' : 'left';
      const points = placesOn(refs, side, offset, of.width, one, face === 'inside' ? undefined : face);
      useHostSnaps.setState({ moving: { ids: [one], centre: alongToPlan(frameOf(refs)!, of.along, offset), points } });
    })();
    return () => { live = false; };
  }, [one, nodes]);
}

// ─── A tool placing against a wall ──────────────────────────────────────────

const cache = new Map<string, { at: unknown; refs: Refs | null }>();

/** A wall's references, asked once per model change. */
function refsOf(wallId: string): Refs | null | undefined {
  const at = useSession.getState().nodes;
  const c = cache.get(wallId);
  if (c && c.at === at) return c.refs;
  if (!c || c.at !== at) {
    cache.set(wallId, { at, refs: c?.refs ?? null });
    void query<Refs>('architecture.openingReferences', { wallId }).then((r) => { cache.set(wallId, { at, refs: r }); }, () => {});
  }
  return c?.refs;
}

/** The nearest straight wall of the storey within `reach` of a point (by its axis), from the session's walls. */
function wallNear(p: Vec2, reach: number): string | null {
  let best: { id: string; d: number } | null = null;
  const storey = useUi.getState().storeyId;
  for (const n of useSession.getState().nodes.values()) {
    if (n.type !== 'IfcWall' || (storey && n.parentId !== storey)) continue;
    const s = n.props.start as number[] | undefined, e = n.props.end as number[] | undefined;
    if (!Array.isArray(s) || !Array.isArray(e) || n.props.arc) continue;
    const dx = e[0] - s[0], dy = e[1] - s[1], l2 = dx * dx + dy * dy;
    if (l2 < 1e-12) continue;
    const t = Math.max(0, Math.min(1, ((p.x - s[0]) * dx + (p.y - s[1]) * dy) / l2));
    const d = Math.hypot(p.x - (s[0] + dx * t), p.y - (s[1] + dy * t));
    if (d <= reach && (!best || d < best.d)) best = { id: n.id, d };
  }
  return best?.id ?? null;
}

/**
 * The Host snap while a piece `width` × `depth` is placed against a wall (Place furniture with Against walls): the places for its
 * middle along the face of the wall nearest the cursor, on the side the cursor is, its back on the face. Cleared (`null`) away
 * from walls or when the tool stops.
 */
export function placingHostSnaps(at: Vec2 | null, size: { width: number; depth: number } | null): void {
  if (!at || !size) { if (useHostSnaps.getState().placing) useHostSnaps.setState({ placing: null }); return; }
  const wall = wallNear(at, size.depth + 1);
  const refs = wall ? refsOf(wall) : null;
  const f = frameOf(refs ?? null);
  if (!wall || !refs || !f) { if (useHostSnaps.getState().placing) useHostSnaps.setState({ placing: null }); return; }
  const across = -(at.x - f.start.x) * f.dir.y + (at.y - f.start.y) * f.dir.x;
  const side: Side = across >= ((refs.faces?.left ?? 0) + (refs.faces?.right ?? 0)) / 2 ? 'left' : 'right';
  const offset = offsetOf(refs, side, size.depth, 0.002);
  const s = planToAlong(f, at);
  if (s < -size.width || s > (refs.length ?? 0) + size.width) { useHostSnaps.setState({ placing: null }); return; }
  useHostSnaps.setState({ placing: placesOn(refs, side, offset, size.width, undefined, side) });
}
