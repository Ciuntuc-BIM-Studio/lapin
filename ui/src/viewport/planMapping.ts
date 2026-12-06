/**
 * The plan's transform as its view draws it, written on its svg (`data-view`: "cx cy scale turn") on every render, so whatever
 * reads the screen (the guide's scenes, the films, a test) maps points with the transform the clicks use, never a copy kept
 * elsewhere that may lag or belong to another plan (the film findings of 06.12.2026: after a tight fit, clicks missed).
 */

export interface PlanTransform { cx: number; cy: number; scale: number; turn: number }

export const planViewAttr = (t: PlanTransform): string => `${t.cx} ${t.cy} ${t.scale} ${t.turn}`;

export function parsePlanView(attr: string | null | undefined): PlanTransform | null {
  const n = (attr ?? '').trim().split(/\s+/).map(Number);
  if (n.length !== 4 || n.some((x) => !Number.isFinite(x)) || n[2] <= 0) return null;
  return { cx: n[0], cy: n[1], scale: n[2], turn: n[3] };
}

const rotate = (x: number, y: number, a: number) => (a ? { x: x * Math.cos(a) - y * Math.sin(a), y: x * Math.sin(a) + y * Math.cos(a) } : { x, y });

/** A plan point (metres) → pixels within the svg of width `w` and height `h`; the same sum as PlanView's toScreen. */
export function planToScreen(t: PlanTransform, w: number, h: number, p: { x: number; y: number }): { x: number; y: number } {
  const d = rotate(p.x - t.cx, p.y - t.cy, t.turn);
  return { x: d.x * t.scale + w / 2, y: h / 2 - d.y * t.scale };
}

/** Pixels within the svg → a plan point; the same sum as PlanView's toWorld. */
export function screenToPlan(t: PlanTransform, w: number, h: number, x: number, y: number): { x: number; y: number } {
  const d = rotate((x - w / 2) / t.scale, (h / 2 - y) / t.scale, -t.turn);
  return { x: d.x + t.cx, y: d.y + t.cy };
}
