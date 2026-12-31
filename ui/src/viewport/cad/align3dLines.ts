/**
 * The planes ALIGN in 3D offers on a wall (report 390, follow-up of the plan's lines): its centreline, the reference line it keeps,
 * its core's faces and its faces, each as an upright plane from the wall's base to its top. Aimed at the wall's top, the plane
 * nearest the pointer is the one a click takes (the plan's pick, `pickCandidate`); aimed at a side, the face under the pointer is,
 * as before. A curved wall offers none of these (Align moves along straight lines; its straight end faces stay named faces).
 * The names are the plan's (`AlignLineKind`). Pure, apart from the cached ask of the engine's line.
 */

import type { Vec2 } from '../../platform/module';
import type { NodeDto } from '../../engine/protocol';
import { query, useSession } from '../../engine/session';
import { wallHeights } from '../../modules/architecture/grips3d';
import { storeyOf } from '../storeys3d';
import { alignCandidates, pickCandidate, type AlignLineKind, type DimLine } from './alignLines';
import type { Line, Shape } from './shapes';
import type { Plane3 } from './align3dModel';

/**
 * How Align's planes are drawn in the 3D view (decision 4911): the one a click takes filled translucent and drawn round with a
 * thick solid line; the other candidates fainter, a thinner solid line (they were dashed hairlines, hard to see). Opacities
 * of the fill and the line; the line's width in screen pixels.
 */
export const ALIGN_PLANE_LOOK = {
  pick: { fill: 0.4, line: 1, linePx: 3.5 },
  other: { fill: 0.06, line: 0.6, linePx: 1.5 },
} as const;

export interface WallPlane { kind: AlignLineKind; line: Line; plane: Plane3; /** The upright rectangle, base to top, for the highlight. */ outline: number[][] }

/** A hit on the wall's top, as against its side: its normal is nearly vertical. */
const onTop = (normal?: number[]): boolean => !!normal && Math.abs(normal[2] ?? 0) > 0.7;

/** The planes of a straight wall: `node` (its type and props), the engine's line for it (`view.dimLines`), its base and top. */
export function wallPlanes(node: { type: string; props: Record<string, unknown> }, dim: DimLine | null, z: { base: number; top: number }): WallPlane[] {
  if (!node.type.startsWith('IfcWall') || !dim || Math.abs(dim.arc ?? 0) > 1e-6) return [];
  const l = Math.hypot(dim.b.x - dim.a.x, dim.b.y - dim.a.y);
  if (l < 1e-9) return [];
  const nx = -(dim.b.y - dim.a.y) / l, ny = (dim.b.x - dim.a.x) / l;
  // The faces, left of the axis as the engine counts them, as the lines of a plan's cut.
  const faces: Shape[] = (dim.faces ?? []).map((t) => ({ type: 'line', a: { x: dim.a.x + nx * t, y: dim.a.y + ny * t }, b: { x: dim.b.x + nx * t, y: dim.b.y + ny * t } }));
  return alignCandidates(node, faces, dim).map((c) => ({
    kind: c.kind, line: c.line,
    plane: { point: [c.line[0].x, c.line[0].y, (z.base + z.top) / 2], normal: [nx + 0, ny + 0, 0] },
    outline: [[c.line[0].x, c.line[0].y, z.base], [c.line[1].x, c.line[1].y, z.base], [c.line[1].x, c.line[1].y, z.top], [c.line[0].x, c.line[0].y, z.top]],
  }));
}

const distTo = (p: Vec2, [a, b]: Line): number => {
  const dx = b.x - a.x, dy = b.y - a.y, l2 = dx * dx + dy * dy;
  const t = l2 > 0 ? Math.max(0, Math.min(1, ((p.x - a.x) * dx + (p.y - a.y) * dy) / l2)) : 0;
  return Math.hypot(a.x + dx * t - p.x, a.y + dy * t - p.y);
};

/**
 * What a pointer at `at` (plan position) on a wall takes: on its top the nearest plane; on a side (`pick` null) the face under it,
 * which the caller names. `others`: the planes to light lightly, not the face the pointer is on.
 */
export function pickWallPlane(planes: readonly WallPlane[], at: Vec2, normal?: number[]): { pick: WallPlane | null; others: WallPlane[] } {
  if (onTop(normal)) {
    const c = pickCandidate(planes.map((p) => ({ line: p.line, kind: p.kind })), at);
    const pick = c ? planes.find((p) => p.line === c.pick.line) ?? null : null;
    return { pick, others: planes.filter((p) => p !== pick) };
  }
  return { pick: null, others: planes.filter((p) => distTo(at, p.line) > 2e-3) };
}

// ─── The engine's line for a wall: asked once a storey, again when the model changes ───

let cache: { storeyId: string; nodes: unknown; lines: Promise<Map<string, DimLine>> } | null = null;

/** The engine's line (axis, faces, core) of the walls of a storey, by wall id. */
export function wallLines(storeyId: string, nodes: unknown): Promise<Map<string, DimLine>> {
  if (cache && cache.storeyId === storeyId && cache.nodes === nodes) return cache.lines;
  const lines = query<{ lines: { id: string; start: [number, number]; end: [number, number]; faces: [number, number]; core: [number, number]; arc?: number }[] }>('view.dimLines', { storeyId })
    .then((r) => new Map((r?.lines ?? []).map((w) => [w.id, { a: { x: w.start[0], y: w.start[1] }, b: { x: w.end[0], y: w.end[1] }, faces: w.faces, core: w.core, arc: w.arc } as DimLine])))
    .catch(() => new Map<string, DimLine>());
  cache = { storeyId, nodes, lines };
  return lines;
}

/** What a pointer at `hit` on `node` offers: its planes, the one a click takes (null: the face under the pointer), the others; null for anything but a straight wall. */
export async function alignWallOffer(node: NodeDto, hit: { point: number[]; normal?: number[] }): Promise<{ pick: WallPlane | null; others: WallPlane[]; label: string | null } | null> {
  if (!node.type.startsWith('IfcWall')) return null;
  const nodes = useSession.getState().nodes;
  const storey = storeyOf(nodes, node);
  if (!storey) return null;
  const dim = (await wallLines(storey, nodes)).get(node.id) ?? null;
  const planes = wallPlanes(node, dim, wallHeights(node));
  if (!planes.length) return null;
  const r = pickWallPlane(planes, { x: hit.point[0], y: hit.point[1] }, hit.normal);
  return { ...r, label: r.pick ? r.pick.kind : null };
}

/** The plane of a wall's line, through the point on it nearest the click (its height kept): what Align takes. */
export function planeAtClick(p: WallPlane, point: number[]): Plane3 {
  const [nx, ny] = p.plane.normal;
  const d = (point[0] - p.plane.point[0]) * nx + (point[1] - p.plane.point[1]) * ny;
  return { point: [point[0] - nx * d, point[1] - ny * d, point[2] ?? p.plane.point[2]], normal: [...p.plane.normal] };
}
