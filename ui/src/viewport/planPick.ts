/**
 * What a plan's click and selection box take: annotations first (a grid's
 * axis on its own, as grid#tag), then the element whose line or face lies
 * under the point, by the line's kind (a hit area or a symbol before a cut,
 * a cut before an outline, overhead lines last). The drawing's pick lines
 * (an element's cut and seen lines, for sections) count only for what has no
 * plan lines of its own (a room's finishes), after them: a wall's pick lines
 * never take a click from the door in it. A tag gives way to the element it
 * marks where that element is under the point (a door's marker across its
 * opening). Drafting sent behind the model gives way to the element over it.
 */

import { hitsLabel } from '../platform/labelParts';
import type { NodeDto, RenderItem } from '../engine/protocol';
import type { Vec2 } from '../platform/module';
import { boxTest, segsOf, type RegionTest, type Seg } from './selectBox';
import { distToSegment, pairs, pointInPolygon } from './snap';

/** A drawing's marks: their ids and segments (x1, y1, x2, y2, …); pick: an element's own pick lines from the drawing (never drawn); data.of: the element a tag marks. */
export type Mark = { id: string; segments: number[]; pick?: boolean; behind?: boolean; data?: Record<string, unknown>; hit?: MarkHit };
/** The area a click inside takes (a hatch): even-odd loops (x, y, …); solid: opaque, so it wins over the model drawn under it. */
export type MarkHit = { solid: boolean; loops: number[][] };

/** Whether a point lies inside a mark's area (even-odd across its loops) and that area's size, to take the smallest of several. */
export function insideHit(p: Vec2, hit: MarkHit): number | null {
  let inside = false, area = 0;
  for (const l of hit.loops) {
    const poly = pairs(l);
    if (pointInPolygon(p, poly)) inside = !inside;
    let a = 0;
    for (let i = 0; i < poly.length; i++) { const q = poly[(i + 1) % poly.length]; a += poly[i].x * q.y - q.x * poly[i].y; }
    area = Math.max(area, Math.abs(a) / 2);
  }
  return inside ? area : null;
}

/** The class of a picture laid on a view; its mark is a hairline round its four corners, with no area of its own. */
const VIEW_IMAGE = 'LapinViewImage';

/**
 * The area a click inside a mark takes: its own `hit`, or for a placed picture the quadrilateral its hairline makes (a pattern's
 * kind: lines, elements and hatches over it win, it is the last fallback), so a click inside it selects it, not only its edge.
 */
export function markHit(m: { id: string; segments: number[]; hit?: MarkHit }, nodes: Map<string, NodeDto>): MarkHit | undefined {
  if (m.hit) return m.hit;
  const s = m.segments;
  if (s.length !== 16 || nodes.get(m.id)?.type !== VIEW_IMAGE) return undefined;
  return { solid: false, loops: [[s[0], s[1], s[2], s[3], s[6], s[7], s[10], s[11]]] };
}

/**
 * The element a mark belongs to when its id is not an element's: a grid's axis is `grid#tag` (selected on its own, as that id),
 * a part drawn for an element is `${owner}:key` (a type's stirrups on a beam, a bar seen in another view: a click takes the owner).
 */
export function markOwner(id: string, nodes: Map<string, NodeDto>): { owner: NodeDto; pick: string } | null {
  const own = nodes.get(id);
  if (own) return { owner: own, pick: id };
  const hash = id.indexOf('#');
  if (hash > 0) { const o = nodes.get(id.slice(0, hash)); return o ? { owner: o, pick: id } : null; }
  const colon = id.indexOf(':');
  if (colon > 0) { const o = nodes.get(id.slice(0, colon)); return o ? { owner: o, pick: o.id } : null; }
  return null;
}

/**
 * A linked element's pick mark (docs/plan-federation-chunks.md, S2b): a link held apart picks its source's elements under their
 * keys (`linkId#GlobalId`), their class and name in the mark's data, asked of the engine near the cursor (`link.pickNear`,
 * decision 4490); as a node the plain selection, the tag tool and Properties take (read-only, in no store of the project's),
 * never another tool (decision 4491). Null for any other mark.
 */
export function linkedNodeOf(m: Mark): NodeDto | null {
  const l = m.data?.linked as { type?: unknown; name?: unknown; link?: unknown } | undefined;
  if (!l || typeof l.type !== 'string' || !m.id.includes('#')) return null;
  return { id: m.id, type: l.type, name: typeof l.name === 'string' ? l.name : '', parentId: null, px: 0, py: 0, props: typeof l.link === 'string' ? { linkId: l.link } : {}, editable: false, module: null, storeyId: null };
}

/** Whether a mark is drawn as selected: its own id is, or its owner's (a part's). */
export const markSelected = (id: string, selected: string[]): boolean => selected.includes(id) || (id.includes(':') && !id.includes('#') && selected.includes(id.slice(0, id.indexOf(':'))));

/**
 * over: an area an element lays over another (a platform over its terrain, issue #306): a click inside takes it before anything
 * of what lies under it, whose lines (the platform's outline the terrain draws) would otherwise tie with it; Tab goes on to the other.
 */
const PICK_PRIORITY: Record<string, number> = { over: -1, hit: 0, symbol: 0, heavy: 0, cut: 1, room: 1.5, outline: 2, overhead: 8, roomIsland: 9 };
/**
 * A ceiling's area in a ceiling plan (a plan seen from below, in-app idea #303): the whole area is the ceiling's, after what is cut or
 * drawn over it (walls, fixtures, columns) but before a room's area or a slab's outline, which lie in the same place seen from below.
 */
const CEILING_PRIORITY = 1.4;
const CEILING_CLASS = 'LapinCeiling';

/** The priority of a plan line when the pick is made: a ceiling's area in a ceiling plan is its own. */
const priorityOf = (it: { kind: string }, e: NodeDto, ceilingPlan: boolean): number =>
  ceilingPlan && it.kind === 'overhead' && e.type === CEILING_CLASS ? CEILING_PRIORITY : PICK_PRIORITY[it.kind] ?? 9;

/** Whether a plan item is an area a click takes but no plan draws ('hit', 'over'), drawn only round the selection. */
export const isPickArea = (kind: string): boolean => kind === 'hit' || kind === 'over';
/** A drawing's pick line, for an element with no plan lines of its own: as a cut, after the plan lines on a tie. */
const PICK_MARK_PRIORITY = 1;

const near = (p: Vec2, s: number[], tol: number): boolean => {
  for (let k = 0; k + 3 < s.length; k += 4) if (distToSegment(p, { x: s[k], y: s[k + 1] }, { x: s[k + 2], y: s[k + 3] }) < tol) return true;
  return false;
};
const drawsInPlan = (r: RenderItem): boolean => r.plan.some((it) => it.kind !== 'label' && it.kind !== 'grid');

/** What lies under `p` within `tol` (metres); with `types`, only elements of those classes (annotations then are not picked). */
/** The nearest element of `types` within `tol` of the point, by its plan lines (inside a closed outline: nearest of all). */
export function nearestOf(p: Vec2, tol: number, items: readonly RenderItem[], nodes: Map<string, NodeDto>, types: string[]): NodeDto | null {
  let best: NodeDto | null = null, least = tol;
  for (const r of items) {
    const e = nodes.get(r.nodeId);
    if (!e || !(types.includes('*') || types.includes(e.type))) continue;
    for (const it of r.plan) {
      if (it.kind === 'label' || it.kind === 'grid' || it.kind === 'reach') continue;
      const poly = pairs(it.points);
      let d = it.closed && pointInPolygon(p, poly) ? 0 : Infinity;
      const n = it.closed ? poly.length : poly.length - 1;
      for (let i = 0; i < n && d > 0; i++) d = Math.min(d, distToSegment(p, poly[i], poly[(i + 1) % poly.length]));
      if (d < least || (d === 0 && !best)) { least = d; best = e; }
    }
  }
  return best;
}

export function pickAt(p: Vec2, tol: number, items: readonly RenderItem[], nodes: Map<string, NodeDto>, marks: Mark[] | undefined, types?: string[], ceilingPlan = false): NodeDto | null {
  const takes = (e: NodeDto) => !types || types.includes('*') || types.includes(e.type);
  let best: { e: NodeDto; prio: number } | null = null;
  for (const r of items) {
    const e = nodes.get(r.nodeId);
    if (!e || !takes(e)) continue;
    for (const it of r.plan) {
      // A device's reach (a detector's coverage, a hydrant's hose and jet) is drawn round it, never picked.
      if (it.kind === 'label' || it.kind === 'grid' || it.kind === 'reach') continue;
      const poly = pairs(it.points);
      let hit = it.closed && pointInPolygon(p, poly);
      const n = it.closed ? poly.length : poly.length - 1;
      for (let i = 0; i < n && !hit; i++) if (distToSegment(p, poly[i], poly[(i + 1) % poly.length]) < tol) hit = true;
      if (!hit) continue;
      const prio = priorityOf(it, e, ceilingPlan);
      if (!best || prio <= best.prio) best = { e, prio };
    }
  }
  // Annotations (dimensions, texts, grids, section lines) lie over the model: they are picked first, a tag but where its element is under the point.
  if (!types && marks) {
    // Drafting sent behind the model (decision 339) only where the model has nothing but a room, an outline or overhead lines.
    const under = !best || best.prio >= PICK_PRIORITY.room;
    for (const m of marks) {
      // A label's texts pick it too (a marker's, a void's: decision 292).
      if (m.pick || (m.behind && !under) || !(near(p, m.segments, tol) || hitsLabel(p, m.data, tol))) continue;
      const hit = markOwner(m.id, nodes);
      if (!hit) continue;
      if (typeof m.data?.of === 'string' && m.data.of === best?.e.id) continue;
      if (hit.pick === hit.owner.id) return hit.owner;
      // One axis of a grid (grid#tag), one railing of a stair (stair#railing:left): selected on its own.
      const tag = m.id.slice(m.id.indexOf('#') + 1);
      return { ...hit.owner, id: m.id, name: tag.startsWith('railing:') ? `${hit.owner.name}, ${tag.slice(8)} railing` : `Axis ${tag}` };
    }
  }
  // A click inside a hatch takes it, after every line and outline (report #122): the smallest area first; a solid one lies over the model,
  // a pattern's lines leave what is under them to be clicked, so it is taken only where nothing else is.
  if (!types && marks) {
    const under = !best || best.prio >= PICK_PRIORITY.room;
    let found: { e: NodeDto; area: number } | null = null;
    for (const m of marks) {
      const mh = markHit(m, nodes);
      if (!mh || m.pick || !(mh.solid ? !m.behind || under : !best)) continue;
      const area = insideHit(p, mh);
      const owner = area != null ? nodes.get(m.id) : undefined;
      if (area != null && owner && (!found || area < found.area)) found = { e: owner, area };
    }
    if (found) return found.e;
  }
  // The drawing's pick lines of what draws nothing of its own in the plan.
  if (marks && (!best || best.prio > PICK_MARK_PRIORITY)) {
    const drawn = new Set(items.filter(drawsInPlan).map((r) => r.nodeId));
    for (const m of marks) {
      if (!m.pick || !near(p, m.segments, tol)) continue;
      // A linked element only for the plain selection (and the tag tool, which picks as it does): a tool taking classes never gets one (decision 4491).
      const linked = linkedNodeOf(m);
      if (linked) { if (!types) return linked; continue; }
      const e = markOwner(m.id, nodes)?.owner;
      if (e && !drawn.has(e.id) && takes(e)) return e;
    }
  }
  return best?.e ?? null;
}

/** What a selection box from world corner `p` to `q` takes (see boxTest): elements by their lines, then annotations. */
export function boxIds(p: Vec2, q: Vec2, windowMode: boolean, items: readonly RenderItem[], nodes: Map<string, NodeDto>, marks: Mark[] | undefined): string[] {
  return regionIds(boxTest(p, q, windowMode), items, nodes, marks);
}

/** What a selection region (a box or a lasso) takes: elements by their lines, then annotations. */
export function regionIds(takes: RegionTest, items: readonly RenderItem[], nodes: Map<string, NodeDto>, marks: Mark[] | undefined): string[] {
  const ids: string[] = [];
  for (const r of items) {
    const segs: Seg[] = [];
    const hits: Seg[] = [];
    for (const it of r.plan) {
      if (it.kind === 'label' || it.kind === 'grid' || it.kind === 'reach') continue;
      const ps = pairs(it.points);
      const into = isPickArea(it.kind) ? hits : segs;
      for (let i = 0; i + 1 < ps.length + (it.closed ? 1 : 0); i++) into.push([ps[i], ps[(i + 1) % ps.length]]);
    }
    // An element with nothing but its hit area (a wall's bare opening: its gap) is taken by that area's outline; one with lines of its own, by those.
    if (!segs.length) segs.push(...hits);
    if (nodes.get(r.nodeId) && takes(segs)) ids.push(r.nodeId);
  }
  return markIds(takes, nodes, marks, ids);
}

/** The annotations and drafted shapes a region takes (a grid's axis on its own), added to `ids`. */
export function markIds(takes: RegionTest, nodes: Map<string, NodeDto>, marks: Mark[] | undefined, ids: string[] = []): string[] {
  for (const m of marks ?? []) {
    const hit = markOwner(m.id, nodes);
    if (hit && takes(segsOf(m.segments)) && !ids.includes(hit.pick)) ids.push(hit.pick);
  }
  return ids;
}

/**
 * Everything a click at `p` could take, best first (Tab cycles through them: forum topic 105): annotations, then solid hatches,
 * then the elements by their lines' kind (a later line before an earlier one on a tie, as the click takes it), then pattern
 * hatches, then the drawing's pick lines of what draws nothing of its own. An element once; a grid's axis as `grid#tag`.
 */
export function pickAllAt(p: Vec2, tol: number, items: readonly RenderItem[], nodes: Map<string, NodeDto>, marks: Mark[] | undefined, ceilingPlan = false): string[] {
  const found = new Map<string, { rank: number; seq: number }>();
  let seq = 0;
  const add = (id: string, rank: number) => {
    const cur = found.get(id);
    seq++;
    if (!cur || rank < cur.rank || (rank === cur.rank && seq > cur.seq)) found.set(id, { rank, seq });
  };
  let best = Infinity;
  for (const r of items) {
    const e = nodes.get(r.nodeId);
    if (!e) continue;
    for (const it of r.plan) {
      if (it.kind === 'label' || it.kind === 'grid' || it.kind === 'reach') continue;
      const poly = pairs(it.points);
      let hit = it.closed && pointInPolygon(p, poly);
      const n = it.closed ? poly.length : poly.length - 1;
      for (let i = 0; i < n && !hit; i++) if (distToSegment(p, poly[i], poly[(i + 1) % poly.length]) < tol) hit = true;
      if (!hit) continue;
      const prio = priorityOf(it, e, ceilingPlan);
      best = Math.min(best, prio);
      add(e.id, prio);
    }
  }
  if (marks) {
    const under = best >= PICK_PRIORITY.room;
    const drawn = new Set(items.filter(drawsInPlan).map((r) => r.nodeId));
    for (const m of marks) {
      const hit = markOwner(m.id, nodes);
      if (!hit) continue;
      if (m.pick) {
        if (near(p, m.segments, tol) && linkedNodeOf(m)) add(m.id, PICK_MARK_PRIORITY);
        else if (near(p, m.segments, tol) && !drawn.has(hit.owner.id)) add(hit.owner.id, PICK_MARK_PRIORITY);
        continue;
      }
      if ((!m.behind || under) && (near(p, m.segments, tol) || hitsLabel(p, m.data, tol))) {
        if (typeof m.data?.of === 'string' && found.has(m.data.of)) continue;
        add(hit.pick, -3);
      }
      const mh = markHit(m, nodes);
      if (mh) {
        const area = insideHit(p, mh);
        if (area != null && nodes.get(m.id)) add(m.id, mh.solid ? -2 : 9.5);
      }
    }
  }
  return [...found.entries()].sort((a, b) => a[1].rank - b[1].rank || b[1].seq - a[1].seq).map(([id]) => id);
}
