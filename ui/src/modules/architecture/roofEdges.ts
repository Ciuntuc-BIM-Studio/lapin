/** A roof's edges as the configurator and the inspector edit them: one entry per side of its outline, null for "as the roof". */

import type { NodeDto } from '../../engine/protocol';
import type { Grip, Vec2 } from '../../platform/module';
import { anticlockwise, arcsOf, fromPairs } from '../../viewport/contour';
import { middle } from '../../viewport/arc';
import { useStandards } from '../../engine/unitsStore';
import { degreesToPercent } from '../../shell/slopeInput';

/** An edge's kind; a half-hip is a gable whose top is hipped (decision 4107). */
export type EdgeKind = 'eave' | 'gable' | 'halfhip';
export type Edge = { kind?: EdgeKind; pitch?: number; overhang?: number; gutter?: boolean; hipPitch?: number; hipHeight?: number } | null;

/**
 * The edges with side `i` changed by `patch` (null: back to the roof's own):
 * one entry for each of `count` sides; a field set to undefined goes, and an
 * edge left with no field of its own becomes null.
 */
export function mergeEdge(edges: readonly Edge[], count: number, i: number, patch: Partial<NonNullable<Edge>> | null): Edge[] {
  const next: Edge[] = Array.from({ length: count }, (_, k) => edges[k] ?? null);
  const merged: Record<string, unknown> | null = patch === null ? null : { ...(next[i] ?? {}), ...patch };
  if (merged) for (const key of Object.keys(merged)) if (merged[key] === undefined) delete merged[key];
  next[i] = merged && Object.keys(merged).length ? (merged as NonNullable<Edge>) : null;
  return next;
}

function shedLowEdge(outline: readonly Vec2[], ridgeDirection: string): number {
  const n = outline.length;
  const edgeVec = (i: number) => {
    const a = outline[i], b = outline[(i + 1) % n];
    return { x: b.x - a.x, y: b.y - a.y };
  };
  let best = 0;
  if (ridgeDirection !== 'x' && ridgeDirection !== 'y') {
    let bestLen = -1;
    for (let i = 0; i < n; i++) {
      const d = edgeVec(i);
      const len = Math.hypot(d.x, d.y);
      if (len > bestLen) { bestLen = len; best = i; }
    }
    return best;
  }
  const alongX = ridgeDirection === 'x';
  const along: number[] = [];
  for (let i = 0; i < n; i++) {
    const d = edgeVec(i);
    if (alongX ? Math.abs(d.x) > Math.abs(d.y) : Math.abs(d.y) > Math.abs(d.x)) along.push(i);
  }
  if (!along.length) {
    let bestLen = -1;
    for (let i = 0; i < n; i++) {
      const d = edgeVec(i);
      const len = Math.hypot(d.x, d.y);
      if (len > bestLen) { bestLen = len; best = i; }
    }
    return best;
  }
  const span = (i: number) => Math.abs(alongX ? edgeVec(i).x : edgeVec(i).y);
  const longest = Math.max(...along.map(span));
  const candidates = along.filter((i) => span(i) >= longest - 1e-6);
  let minCoord = Infinity;
  for (const i of candidates) {
    const d = edgeVec(i);
    const midCoord = alongX ? outline[i].y + d.y / 2 : outline[i].x + d.x / 2;
    if (midCoord < minCoord) { minCoord = midCoord; best = i; }
  }
  return best;
}

function acrossEdge(outline: readonly Vec2[], i: number): number {
  const n = outline.length;
  const a = outline[i];
  const next = outline[(i + 1) % n];
  const ux = next.x - a.x, uy = next.y - a.y;
  const uLen = Math.hypot(ux, uy) || 1;
  const nx = ux / uLen, ny = uy / uLen;
  const sin10 = Math.sin((10 * Math.PI) / 180);
  let best = i;
  let far = 1e-6;
  for (let j = 0; j < n; j++) {
    if (j === i) continue;
    const dx = outline[(j + 1) % n].x - outline[j].x;
    const dy = outline[(j + 1) % n].y - outline[j].y;
    const dLen = Math.hypot(dx, dy);
    if (dLen < 1e-9 || Math.abs(nx * (dy / dLen) - ny * (dx / dLen)) > sin10) continue;
    const mx = outline[j].x + dx * 0.5 - a.x;
    const my = outline[j].y + dy * 0.5 - a.y;
    const off = Math.abs(nx * my - ny * mx);
    if (off > far) { far = off; best = j; }
  }
  return best;
}

/**
 * Each edge's automatic kind for the roof's shape, matching the engine's `Roof.Kinds`:
 * hip/mansard -> all eaves; shed -> one low eave, gables elsewhere; gable -> short convex ends; half-hip -> a gable's ends, half-hipped.
 */
export function resolveRoofEdgeKinds(
  shape: string,
  outline: Vec2[],
  ridgeDirection = 'auto',
  lowEdge = -1,
  shedFlip = false,
): EdgeKind[] {
  const n = outline.length;
  const kinds: EdgeKind[] = Array(n).fill('eave');
  if (n < 3) return kinds;
  const len = (i: number) => Math.hypot(outline[(i + 1) % n].x - outline[i].x, outline[(i + 1) % n].y - outline[i].y);
  if (shape === 'shed') {
    let low = lowEdge >= 0 && lowEdge < n ? lowEdge : shedLowEdge(outline, ridgeDirection);
    if (shedFlip) low = acrossEdge(outline, low);
    for (let i = 0; i < n; i++) if (i !== low) kinds[i] = 'gable';
    return kinds;
  }
  if (shape === 'gable' || shape === 'barrel' || shape === 'halfhip') {
    // A half-hip roof's ends are where a gable roof's are, each half-hipped.
    const end: EdgeKind = shape === 'halfhip' ? 'halfhip' : 'gable';
    const ccw = anticlockwise(outline);
    const convex = (v: number) => {
      const a = outline[(v + n - 1) % n], b = outline[v], c = outline[(v + 1) % n];
      return (b.x - a.x) * (c.y - b.y) - (b.y - a.y) * (c.x - b.x) > 0 === ccw;
    };
    if (n === 4 && (ridgeDirection === 'x' || ridgeDirection === 'y')) {
      for (let i = 0; i < n; i++) {
        const d = { x: outline[(i + 1) % n].x - outline[i].x, y: outline[(i + 1) % n].y - outline[i].y };
        const alongY = Math.abs(d.y) > Math.abs(d.x);
        if (alongY === (ridgeDirection === 'x')) kinds[i] = end;
      }
      return kinds;
    }
    for (let i = 0; i < n; i++) {
      if (convex(i) && convex((i + 1) % n) && len(i) <= len((i + n - 1) % n) + 1e-9 && len(i) <= len((i + 1) % n) + 1e-9) {
        kinds[i] = end;
      }
    }
    if (kinds.every((k): boolean => k === end)) for (let i = 1; i < n; i += 2) kinds[i] = 'eave';
  }
  return kinds;
}

/**
 * Next edge kind override when clicking an edge indicator: an end (gable or half-hip) becomes an eave, an eave the roof's own
 * end kind (a gable where the roof has none), returning undefined when back to auto.
 */
export function nextRoofEdgeKind(autoKind: EdgeKind, overrideKind?: EdgeKind): EdgeKind | undefined {
  const current = overrideKind ?? autoKind;
  const target: EdgeKind = current === 'eave' ? (autoKind === 'eave' ? 'gable' : autoKind) : 'eave';
  return target === autoKind ? undefined : target;
}

/**
 * Interactive slope/gable indicators along each boundary edge of a selected roof (omitted for flat and barrel roofs).
 * Clicking an indicator toggles that edge between slope-defining (`eave`) and vertical end (`gable`) as one undo step.
 */
export function roofSlopeGrips(node: NodeDto): Grip[] {
  const shape = typeof node.props.shape === 'string' ? node.props.shape : 'hip';
  if (shape === 'flat' || shape === 'barrel') return [];
  const pts = fromPairs(node.props.contour);
  if (pts.length < 3) return [];
  const edges = Array.isArray(node.props.edges) ? (node.props.edges as Edge[]) : [];
  const ridgeDirection = typeof node.props.ridgeDirection === 'string' ? node.props.ridgeDirection : 'auto';
  const lowEdge = typeof node.props.lowEdge === 'number' ? node.props.lowEdge : -1;
  const shedFlip = Boolean(node.props.shedFlip);
  const defaultPitch = typeof node.props.pitch === 'number' ? node.props.pitch : 30;
  const autoKinds = resolveRoofEdgeKinds(shape, pts, ridgeDirection, lowEdge, shedFlip);
  const inwardSign = anticlockwise(pts) ? 1 : -1;
  const arcs = arcsOf(node.props.arcs, pts.length);

  const grips: Grip[] = [];
  for (let i = 0; i < pts.length; i++) {
    const a = pts[i], b = pts[(i + 1) % pts.length];
    const dx = b.x - a.x, dy = b.y - a.y;
    const edgeLen = Math.hypot(dx, dy);
    if (edgeLen < 1e-6) continue;
    const ux = dx / edgeLen, uy = dy / edgeLen;
    const overrideKind = edges[i]?.kind;
    const resolvedKind: EdgeKind = overrideKind ?? autoKinds[i];
    const pitch = typeof edges[i]?.pitch === 'number' ? edges[i]!.pitch! : defaultPitch;
    // In the unit the project types slopes in (forum topic 646): 35°, or 70 %.
    const pitchText = useStandards.getState().slopeInput === 'percent' ? `${Math.round(degreesToPercent(pitch) * 10) / 10} %` : `${Math.round(pitch * 10) / 10}°`;
    const nextKind = nextRoofEdgeKind(autoKinds[i], overrideKind);
    const nextLabel = nextKind === undefined ? `auto (${autoKinds[i]})` : nextKind;
    grips.push({
      key: `slope:${i}`,
      kind: 'slope',
      // On a curved edge, at the arc's middle (where its tangent runs as its chord), not inside the roof at the chord's.
      at: arcs?.[i] ? middle({ a, b, rise: arcs[i] }) : { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 },
      dir: { x: -uy * inwardSign + 0, y: ux * inwardSign + 0 },
      label: resolvedKind === 'eave' ? pitchText : resolvedKind === 'halfhip' ? 'HH' : 'G',
      // A half-hip's end is drawn as a gable's (its wall stands up to the hip's foot).
      slope: { kind: resolvedKind === 'eave' ? 'eave' : 'gable', override: overrideKind !== undefined },
      title: resolvedKind === 'eave'
        ? `Edge ${i + 1} · Eave (${pitchText}${overrideKind ? ', override' : ', auto'}) · Click to set ${nextLabel}`
        : `Edge ${i + 1} · ${resolvedKind === 'halfhip' ? 'Half-hip' : 'Gable'} (${overrideKind ? 'override' : 'auto'}) · Click to set ${nextLabel}`,
      click: () => ({
        command: 'architecture.updateRoof',
        args: { id: node.id, edges: mergeEdge(edges, pts.length, i, { kind: nextKind }) },
      }),
    });
  }
  return grips;
}

/**
 * A roof's overhang dragged in plan (forum topic 626, decision 4660): on each straight edge, a grip on the overhang's outer line
 * at its middle; dragged out or in, it sets that edge's own overhang (`edges[i].overhang`, 0–5 m, to the millimetre), the others
 * staying as the roof's Eave overhang and Gable overhang say. None on a roof brought in by reference, nor where the overhang is
 * under 2 cm (the outline's own grip is there).
 */
export function roofOverhangGrips(node: NodeDto): Grip[] {
  if (node.props.reference) return [];
  const shape = typeof node.props.shape === 'string' ? node.props.shape : 'hip';
  const pts = fromPairs(node.props.contour);
  if (pts.length < 3) return [];
  const edges = Array.isArray(node.props.edges) ? (node.props.edges as Edge[]) : [];
  const ridgeDirection = typeof node.props.ridgeDirection === 'string' ? node.props.ridgeDirection : 'auto';
  const lowEdge = typeof node.props.lowEdge === 'number' ? node.props.lowEdge : -1;
  const kinds = resolveRoofEdgeKinds(shape, pts, ridgeDirection, lowEdge, Boolean(node.props.shedFlip));
  const eave = typeof node.props.overhang === 'number' ? node.props.overhang : 0.5;
  const rake = typeof node.props.gableOverhang === 'number' ? node.props.gableOverhang : 0.3;
  const arcs = arcsOf(node.props.arcs, pts.length);
  const outward = anticlockwise(pts) ? 1 : -1;
  const grips: Grip[] = [];
  for (let i = 0; i < pts.length; i++) {
    if (arcs?.[i]) continue;
    const a = pts[i], b = pts[(i + 1) % pts.length];
    const len = Math.hypot(b.x - a.x, b.y - a.y);
    if (len < 1e-6) continue;
    const kind = edges[i]?.kind ?? kinds[i];
    const own = typeof edges[i]?.overhang === 'number' ? edges[i]!.overhang! : null;
    const by = own ?? (kind === 'eave' ? eave : rake);
    if (by < 0.02) continue;
    const n = { x: ((b.y - a.y) / len) * outward, y: (-(b.x - a.x) / len) * outward };
    const mid = { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 };
    grips.push({
      key: `overhang:${i}`, kind: 'edgeMid', at: { x: mid.x + n.x * by, y: mid.y + n.y * by },
      title: `Edge ${i + 1} · overhang ${Math.round(by * 1000)} mm${own != null ? ' (its own)' : ''} · Drag: this edge's overhang`,
      step: (to) => {
        const d = Math.round(Math.min(5, Math.max(0, (to.x - mid.x) * n.x + (to.y - mid.y) * n.y)) * 1000) / 1000;
        return { command: 'architecture.updateRoof', args: { id: node.id, edges: mergeEdge(edges, pts.length, i, { overhang: d }) } };
      },
    });
  }
  return grips;
}
