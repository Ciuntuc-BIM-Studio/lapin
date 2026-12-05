/**
 * Drawing in space (forum topic 381, decisions 1177–1178), the rules kept apart from the overlay so they are tested alone:
 * X, Y and Z lock the red, green and blue axis as → ← ↑ do (SketchUp's and Blender's letters; both kept), only while nothing
 * is typed, so the x of `5x` stays the value's; an edge Ctrl+clicked joins the 3D polyline whole, nearest end first; edges
 * picked for a path are kept once each.
 */
import type { Vec3 } from './camera';
import type { Axis3 } from './snap3d';
import type { Vec2 } from '../platform/module';
import type { Seg2 } from './sketch/inference';

/** The axis a letter locks (x red, y green, z blue), or null: another key, a chord, or a value being typed. */
export function letterAxis(key: string, text: string, mods: { ctrlKey?: boolean; metaKey?: boolean; altKey?: boolean } = {}): Axis3 | null {
  if (mods.ctrlKey || mods.metaKey || mods.altKey || text.trim()) return null;
  const k = key.toLowerCase();
  return k === 'x' ? 'red' : k === 'y' ? 'green' : k === 'z' ? 'blue' : null;
}

/** The arrow key a letter stands for (x →, y ←, z ↑), for the tools that read the arrows; null when it stands for none. */
export function letterArrow(key: string, text: string, mods: { ctrlKey?: boolean; metaKey?: boolean; altKey?: boolean } = {}): string | null {
  const a = letterAxis(key, text, mods);
  return a === 'red' ? 'ArrowRight' : a === 'green' ? 'ArrowLeft' : a === 'blue' ? 'ArrowUp' : null;
}

const dist = (a: Vec3, b: Vec3) => Math.hypot(a.x - b.x, a.y - b.y, a.z - b.z);

/** A whole edge added to a polyline in space: from its end nearer the last point (that end left out when it is the last point). */
export function withEdge(pts: readonly Vec3[], a: Vec3, b: Vec3, tol = 1e-6): Vec3[] {
  if (!pts.length) return [a, b];
  const last = pts[pts.length - 1];
  const [p, q] = dist(last, a) <= dist(last, b) ? [a, b] : [b, a];
  return dist(last, p) < tol ? [...pts, q] : [...pts, p, q];
}

/** An edge picked for a path, or taken off again when it was picked already (either way round). */
export function toggleEdge(edges: readonly [Vec3, Vec3][], a: Vec3, b: Vec3, tol = 1e-6): [Vec3, Vec3][] {
  const same = (e: [Vec3, Vec3]) => (dist(e[0], a) < tol && dist(e[1], b) < tol) || (dist(e[0], b) < tol && dist(e[1], a) < tol);
  return edges.some(same) ? edges.filter((e) => !same(e)) : [...edges, [a, b]];
}

/** The 3D path command's arguments: the points (closed when the last is back on the first), or the edges joined by the engine. */
export function path3dArgs(o: { pts?: readonly Vec3[]; edges?: readonly [Vec3, Vec3][]; smooth?: boolean }): Record<string, unknown> | null {
  const j = (p: Vec3) => [p.x, p.y, p.z];
  if (o.edges?.length) return { edges: o.edges.map(([a, b]) => [j(a), j(b)]) };
  const pts = o.pts ?? [];
  if (pts.length < 2) return null;
  const closed = pts.length > 3 && dist(pts[0], pts[pts.length - 1]) < 1e-6;
  const args: Record<string, unknown> = { points: (closed ? pts.slice(0, -1) : pts).map(j) };
  if (closed) args.closed = true;
  if (o.smooth) args.smooth = true;
  return args;
}

/** What a Ctrl+click takes whole (decision 1178): the edge the cursor is on, else the face's boundary under it; null: neither. */
export function ctrlPick(inferred: { kind: string; edge?: Seg2 } | null, outline: Vec2[] | null): { kind: 'edge'; a: Vec2; b: Vec2 } | { kind: 'face'; pts: Vec2[] } | null {
  if (inferred?.edge && inferred.kind === 'On edge') return { kind: 'edge', a: inferred.edge.a, b: inferred.edge.b };
  if (outline && outline.length >= 3) return { kind: 'face', pts: outline };
  return null;
}

