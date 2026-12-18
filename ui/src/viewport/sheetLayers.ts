/**
 * A sheet's pens split while one view is dragged or slid (GitHub issue #237): the view's own pens, which go with the pointer, and
 * the rest, which stay. Kept by the drawing and the view, so every pointer move hands the memoised drawing layers the same objects
 * and only the dragged group's offset changes; before, each move made both layers anew and redrew every pen of the sheet (a view
 * in material colours is thousands of fills).
 */

import type { DrawingDto } from './drawing';

export interface SheetLayers { rest: DrawingDto; own: DrawingDto }

const cache = new WeakMap<object, Map<string, SheetLayers>>();

/** The pens of `pens` that are view `id`'s and those that are not, each as a drawing at paper scale; the same objects for the same pens and view. */
export function sheetLayers(pens: DrawingDto['pens'], id: string): SheetLayers {
  let byView = cache.get(pens);
  if (!byView) { byView = new Map(); cache.set(pens, byView); }
  let hit = byView.get(id);
  if (!hit) {
    hit = { rest: { pens: pens.filter((p) => p.viewport !== id), scale: 1000 } as DrawingDto, own: { pens: pens.filter((p) => p.viewport === id), scale: 1000 } as DrawingDto };
    byView.set(id, hit);
  }
  return hit;
}

/** The whole sheet as one drawing at paper scale, the same object for the same pens. */
const whole = new WeakMap<object, DrawingDto>();
export function sheetDrawing(pens: DrawingDto['pens']): DrawingDto {
  let d = whole.get(pens);
  if (!d) { d = { pens, scale: 1000 } as DrawingDto; whole.set(pens, d); }
  return d;
}
