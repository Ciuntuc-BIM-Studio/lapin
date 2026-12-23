/**
 * Linked elements picked near the cursor (docs/plan-federation-chunks.md §10, decision 4490). A plan, a section or an elevation
 * draws a link held apart but sends none of its elements' pick marks (one each made the drawing grow with every link: 2,312 in
 * the coordination benchmark's first-level plan); the view asks the engine for the marks near the cursor (`link.pickNear {view, at, radius}`), in a
 * selection box (`box`) and of the elements selected or tagged (`ids`), answered from an index each source drawing builds once.
 * The marks come back as the drawing's own were (`linkId#GlobalId`, `pick`, `data.linked`), so the plan's and the section's
 * picking takes them as before: the plain selection's click, hover and box, and the tag tool. Other tools never get them
 * (decision 4491): a view hands them only to what selects or tags, the engine refusing the rest besides.
 */

import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import type { NodeDto } from '../engine/protocol';
import { query } from '../engine/session';
import type { MarkDto, Vec2 } from '../platform/module';

/** Whether `id` is a linked element's key: `linkId#GlobalId` of a link held apart. */
export function isLinkedKey(id: string | null | undefined, nodes: ReadonlyMap<string, NodeDto>): boolean {
  if (!id) return false;
  const at = id.indexOf('#');
  if (at <= 0 || at === id.length - 1) return false;
  const link = nodes.get(id.slice(0, at));
  return link?.type === 'LapinLink' && (link.props.options as { separate?: unknown } | undefined)?.separate === true;
}

/** Whether the project holds a link apart: only then has a view linked elements to ask for. */
export function holdsLinks(nodes: ReadonlyMap<string, NodeDto>): boolean {
  for (const n of nodes.values()) if (n.type === 'LapinLink' && (n.props.options as { separate?: unknown } | undefined)?.separate === true) return true;
  return false;
}

/** What one ask near a point covers: its centre and radius (drawing metres). */
export type NearAsk = { at: Vec2; radius: number };

/** Whether an ask still answers a pick within `tol` of `p`: the pick's reach lies inside the ask's circle. */
export function covers(ask: NearAsk | null | undefined, p: Vec2, tol: number): boolean {
  return !!ask && Math.hypot(p.x - ask.at.x, p.y - ask.at.y) + tol <= ask.radius;
}

/** The marks of several lists, an id's from the first list that has it (an element's several marks, its cut and seen lines, kept together). */
export function mergeMarks(...lists: (readonly MarkDto[] | undefined)[]): MarkDto[] {
  const out: MarkDto[] = [];
  const before = new Set<string>();
  for (const l of lists) {
    const here = new Set<string>();
    for (const m of l ?? []) { if (before.has(m.id)) continue; out.push(m); here.add(m.id); }
    for (const id of here) before.add(id);
  }
  return out;
}

/** A view's drawing marks with the linked ones beside them, the same array when there are none (memos keep their inputs). */
export const withLinked = (marks: MarkDto[] | undefined, linked: readonly MarkDto[]): MarkDto[] | undefined =>
  linked.length ? [...(marks ?? []), ...linked] : marks;

/** How far an ask reaches round the cursor (screen pixels): asked again only when the cursor nears its edge. */
export const NEAR_PX = 48;
/** The widest reach of what takes a linked mark (a click's 6 px, the hover's, Tab's). */
export const PICK_PX = 8;

type Answer = { marks?: MarkDto[] } | null;

const ask = (view: string, args: Record<string, unknown>): Promise<MarkDto[]> =>
  query<Answer>('link.pickNear', { view, ...args }).then((r) => r?.marks ?? []).catch(() => []);

/**
 * The linked elements' pick marks of a view: those near the cursor (`near(p)` on each move: asked again only when the cursor
 * leaves what the last ask covered, one ask at a time) and those of `keys` (the selection's and the selected tags' targets, to
 * be lit wherever the cursor is). Nothing is asked while the project holds no link apart. `inBox` asks a selection box's.
 */
export function useLinkedPicks(viewId: string | null, drawing: unknown, nodes: ReadonlyMap<string, NodeDto>, scale: number, keys: readonly string[]) {
  const held = holdsLinks(nodes);
  const [near, setNear] = useState<(NearAsk & { marks: MarkDto[] }) | null>(null);
  const [named, setNamed] = useState<MarkDto[]>([]);
  const nearRef = useRef(near);
  nearRef.current = near;
  const flight = useRef<NearAsk | null>(null);
  const pending = useRef<Vec2 | null>(null);
  // A new drawing (the links moved, shown, hidden) or another view: what was asked before is dropped.
  const gen = useRef(0);
  const scaleRef = useRef(scale);
  scaleRef.current = scale;
  useEffect(() => { gen.current++; flight.current = null; pending.current = null; setNear(null); }, [viewId, drawing, held]);

  const nearFn = useCallback(function go(p: Vec2 | null | undefined): void {
    if (!held || !viewId || !p) return;
    const tol = PICK_PX / scaleRef.current;
    if (covers(nearRef.current, p, tol) || covers(flight.current, p, tol)) return;
    if (flight.current) { pending.current = p; return; }
    const g = gen.current, radius = NEAR_PX / scaleRef.current;
    flight.current = { at: p, radius };
    void ask(viewId, { at: [p.x, p.y], radius }).then((marks) => {
      if (g !== gen.current) return;
      flight.current = null;
      const next = { at: p, radius, marks };
      nearRef.current = next;
      setNear(next);
      const later = pending.current;
      pending.current = null;
      if (later) go(later);
    });
  }, [held, viewId]);

  const linkedKeys = keys.filter((k) => isLinkedKey(k, nodes)).sort().join('\n');
  useEffect(() => {
    if (!held || !viewId || !linkedKeys) { setNamed([]); return; }
    let live = true;
    void ask(viewId, { ids: linkedKeys.split('\n') }).then((marks) => { if (live) setNamed(marks); });
    return () => { live = false; };
  }, [held, viewId, drawing, linkedKeys]);

  const inBox = useCallback(async (lo: Vec2, hi: Vec2): Promise<MarkDto[]> =>
    held && viewId ? ask(viewId, { box: [Math.min(lo.x, hi.x), Math.min(lo.y, hi.y), Math.max(lo.x, hi.x), Math.max(lo.y, hi.y)] }) : [], [held, viewId]);

  const marks = useMemo(() => mergeMarks(near?.marks, named), [near, named]);
  return { marks, near: nearFn, inBox, held };
}
