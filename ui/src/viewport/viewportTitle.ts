/**
 * A view's title on a sheet (in-app report 244, decision 1571): moved by its square grip, turned by its round one about its
 * insertion point (15° steps, Shift free), kept on the viewport by sheet.viewportTitle as an offset from its place under the
 * box's lower-left corner and an angle anticlockwise on the paper (paper mm, y down).
 */

export interface TitleAt { x: number; y: number; angle: number }

/** How far along the title its turning grip sits (paper mm). */
export const TURN_REACH = 25;

/** Where the turning grip is: along the title's baseline from its insertion point. */
export function titleTurnGrip(t: TitleAt): { x: number; y: number } {
  const a = (t.angle * Math.PI) / 180;
  return { x: t.x + TURN_REACH * Math.cos(a), y: t.y - TURN_REACH * Math.sin(a) };
}

/** The title's turn that lays its baseline towards a paper point: 15° steps unless free, between −180 and 180. */
export function titleTurn(t: TitleAt, p: { x: number; y: number }, free = false): number {
  if (Math.hypot(p.x - t.x, p.y - t.y) < 1e-6) return t.angle;
  let deg = (Math.atan2(-(p.y - t.y), p.x - t.x) * 180) / Math.PI;
  deg = free ? Math.round(deg * 10) / 10 : Math.round(deg / 15) * 15;
  if (deg <= -180) deg += 360;
  return Object.is(deg, -0) ? 0 : deg;
}

/** What to send for a title dragged to `to` from where the view has it: its new offset or angle, or null when nothing moved. */
export function titleArgs(vp: { x0: number; y1: number; title?: (TitleAt & { shown: boolean }) | null }, to: TitleAt): { offset?: number[]; angle?: number } | null {
  const t = vp.title;
  if (!t) return null;
  const out: { offset?: number[]; angle?: number } = {};
  if (Math.hypot(to.x - t.x, to.y - t.y) > 0.3) out.offset = [Math.round((to.x - vp.x0) * 100) / 100, Math.round((to.y - vp.y1) * 100) / 100];
  if (Math.abs(to.angle - t.angle) > 1e-6) out.angle = to.angle;
  return out.offset || out.angle != null ? out : null;
}
