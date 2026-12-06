/**
 * A view on a sheet cropped to a polygon of its own (GitHub issue 90, in-app report #160, decision 1311): its nodes edited on
 * the sheet. Right-click → Crop to a shape gives the box's four corners as nodes; a node dragged moves it, the round handle in a
 * side's middle dragged adds a node there, a node double-clicked goes (three stay at least); Rectangular crop takes the shape
 * off. Each change is one `sheet.shapeViewport`, one undo step; the engine cuts the drawing to the polygon.
 */

export type Pt = [number, number];

/** The box (paper mm) as a shape: its four corners, clockwise on the paper from the top left. */
export function boxShape(b: { x0: number; y0: number; x1: number; y1: number }): Pt[] {
  return [[b.x0, b.y0], [b.x1, b.y0], [b.x1, b.y1], [b.x0, b.y1]];
}

/** The shape with node <i> moved by (dx, dy). */
export function movedNode(pts: readonly Pt[], i: number, dx: number, dy: number): Pt[] {
  return pts.map((p, k) => (k === i ? [p[0] + dx, p[1] + dy] : [p[0], p[1]]));
}

/** The shape with a node added after node <i> (in the side from i to i + 1), at <at>. */
export function insertedNode(pts: readonly Pt[], i: number, at: Pt): Pt[] {
  const o = pts.map((p) => [p[0], p[1]] as Pt);
  o.splice(i + 1, 0, [at[0], at[1]]);
  return o;
}

/** The shape without node <i>; null when three would not stay. */
export function removedNode(pts: readonly Pt[], i: number): Pt[] | null {
  if (pts.length <= 3) return null;
  return pts.filter((_, k) => k !== i).map((p) => [p[0], p[1]]);
}

/** The middle of each side (side i from node i to node i + 1): where a node is added. */
export function sideMiddles(pts: readonly Pt[]): Pt[] {
  return pts.map((p, i) => {
    const q = pts[(i + 1) % pts.length];
    return [(p[0] + q[0]) / 2, (p[1] + q[1]) / 2];
  });
}

/** The shape a viewport reports, or null (none, or fewer than three nodes). */
export function shapeOf(v: unknown): Pt[] | null {
  if (!Array.isArray(v) || v.length < 3) return null;
  const pts = v.filter((p): p is Pt => Array.isArray(p) && p.length >= 2 && typeof p[0] === 'number' && typeof p[1] === 'number').map((p) => [p[0], p[1]] as Pt);
  return pts.length >= 3 ? pts : null;
}
