/**
 * A column placed by an insertion anchor (forum topic 226): the point clicked is where the chosen point of the column's box
 * lies (one of its four corners, four edge middles or its centre), and the column's insertion point goes where that puts it.
 * The anchor is a placement aid: the column is stored as ever, by its insertion point and rotation.
 */

import { activeStorey, useSession } from '../../engine/session';
import { ofClass } from '../../engine/model';
import type { Vec2 } from '../../platform/module';
import { anchorFor, insertionAt } from '../../platform/anchor';
import { extents, type ColumnTypeProps } from './memberDims';
import { useTypePick } from './typePick';
import { useColumnLean } from './beamOptions';

export const COLUMN_TOOL = 'structure.column';

/** The section's box in the column's own axes, of the type the tool would place with (the one picked in its bar, else the project's first). */
export function columnBox(): { x0: number; x1: number; y0: number; y1: number } {
  const s = useSession.getState();
  const id = useTypePick.getState().column;
  const type = (id ? s.nodes.get(id) : undefined) ?? ofClass(s, 'IfcColumnType')[0];
  return extents((type?.props as ColumnTypeProps | undefined)?.section);
}

/** Where the column's insertion point goes for a click at `at`. */
export const columnInsertion = (at: Vec2, box = columnBox()): Vec2 => insertionAt(at, anchorFor(COLUMN_TOOL), box);

/** The column as it would stand for a cursor at `at`: its box, and a cross at the anchor (the cursor). */
export function columnGhost(at: Vec2): Vec2[][] {
  const b = columnBox(), o = columnInsertion(at, b);
  const k = Math.min(0.15, Math.max(b.x1 - b.x0, b.y1 - b.y0) / 4);
  // Leaning (the bar's Lean): its base and top cuts and the lean arrow, as the plan will draw it.
  const { lean, toward } = useColumnLean.getState();
  return [
    ...leanGhost(o, b, lean, toward, lean ? columnHeight() : 0),
    [{ x: at.x - k, y: at.y }, { x: at.x + k, y: at.y }],
    [{ x: at.x, y: at.y - k }, { x: at.x, y: at.y + k }],
  ];
}

/** The height the tool's column would stand (m): its type's own, else the active storey's, else 3 m. */
export function columnHeight(): number {
  const s = useSession.getState();
  const id = useTypePick.getState().column;
  const type = (id ? s.nodes.get(id) : undefined) ?? ofClass(s, 'IfcColumnType')[0];
  const own = Number(type?.props.height);
  if (Number.isFinite(own) && own > 0) return own;
  const storey = Number(activeStorey(s)?.props.height);
  return Number.isFinite(storey) && storey > 0 ? storey : 3;
}

/**
 * A leaning column as the plan would show it while it is placed (docs/plan-slanted-members.md S3, done in S4): its level cut at
 * the base and at the top, the top's moved `height`·tan(lean) towards `toward` (degrees from +x), each the section stretched by
 * 1 / cos(lean) along the lean as a level cut of a section square to the tilted axis is, and the lean arrow between their points;
 * a plumb column (no lean): its box alone. `o` the insertion point, `box` the section's in the column's axes (rotation 0).
 */
export function leanGhost(o: Vec2, box: { x0: number; x1: number; y0: number; y1: number }, lean: number | null, toward: number, height: number): Vec2[][] {
  const rect = [{ x: box.x0, y: box.y0 }, { x: box.x1, y: box.y0 }, { x: box.x1, y: box.y1 }, { x: box.x0, y: box.y1 }, { x: box.x0, y: box.y0 }];
  if (!lean) return [rect.map((p) => ({ x: o.x + p.x, y: o.y + p.y }))];
  const t = (lean * Math.PI) / 180, d = (toward * Math.PI) / 180;
  const e = { x: Math.cos(d), y: Math.sin(d) }, k = { x: -e.y, y: e.x };
  const run = height * Math.tan(t);
  const cut = (shift: number) => rect.map((p) => {
    const a = (p.x * e.x + p.y * e.y) / Math.cos(t), b = p.x * k.x + p.y * k.y;
    return { x: o.x + e.x * (a + shift) + k.x * b, y: o.y + e.y * (a + shift) + k.y * b };
  });
  const tip = { x: o.x + e.x * run, y: o.y + e.y * run };
  const head = Math.min(0.15, run / 3);
  const back = { x: tip.x - e.x * head, y: tip.y - e.y * head };
  const lines = [cut(0), cut(run)];
  if (run >= 0.01) lines.push([o, tip], [{ x: back.x + (k.x * head) / 2, y: back.y + (k.y * head) / 2 }, tip, { x: back.x - (k.x * head) / 2, y: back.y - (k.y * head) / 2 }]);
  return lines;
}

/** The lean (degrees from vertical) and its direction (degrees from +x) a top clicked at `top` gives a column based at `base`, `height` high: as the engine works it out. */
export function leanFromTop(base: Vec2, top: Vec2, height: number): { lean: number; toward: number } {
  const dx = top.x - base.x, dy = top.y - base.y, d = Math.hypot(dx, dy);
  if (d < 1e-9 || !(height > 0)) return { lean: 0, toward: 0 };
  return { lean: (Math.atan2(d, height) * 180) / Math.PI, toward: (Math.atan2(dy, dx) * 180) / Math.PI };
}
