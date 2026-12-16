/**
 * The pointer over a plan, section, elevation or drafting view while a tool runs (forum topic 530): a tool that draws or
 * places (a point, a line, a door on a wall) keeps the cross; a tool that only selects what is under the cursor (a face, an
 * element to work on, the first click of "pick then point") takes the pointer's hand, and what its click would take is lit.
 */

/** The parts of a tool's gesture that say whether it selects or draws. */
export interface GestureLike { kind: string; placing?: unknown; ghost?: unknown; types?: string[] }

/** Whether the gesture, with `placed` points down, takes an element under the cursor and puts nothing down itself. */
export function selectingGesture(g: GestureLike | undefined | null, placed = 0): boolean {
  if (!g) return false;
  if (g.kind === 'face') return true;
  if (g.kind === 'pickThenPoint') return placed === 0;
  // A door or a window is put on a wall, a ghost shows what a click puts down: those draw.
  return g.kind === 'pick' && !g.placing && !g.ghost;
}

/** The canvas class naming the pointer: the cross for a point asked or a drawing tool, the hand for a pick, the arrow's own when idle over nothing. */
export function canvasCursorClass(o: { gesture?: GestureLike | null; placed?: number; hasTool: boolean; stepWant?: string | null; hasStep: boolean; hovering: boolean }): '' | ' plan-tool' | ' plan-pick' {
  if (o.gesture) return selectingGesture(o.gesture, o.placed ?? 0) ? ' plan-pick' : ' plan-tool';
  if (o.stepWant === 'point') return ' plan-tool';
  return o.hasTool || o.hasStep || o.hovering ? ' plan-pick' : '';
}
