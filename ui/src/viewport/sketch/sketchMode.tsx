/**
 * The sketch mode every sketch board shares (forum topic 392, decisions 1217 and 1561), Revit's "Edit sketch": while a board is
 * open, what it edits and its own drafts are the only things picked, the rest of the model faded in 3D (an edit scope, as the
 * project's halftone says) and halftone in the board's own drawing (the engine's view subject, `Halftones.MarkSketchBoard`), still
 * there to snap to; the board's lines draw in the project's sketch colour. Seen from another view, the scope's bar offers the way
 * back to the board. Finish sketch or Cancel on the board ends it; the board undone or dropped elsewhere ends it too.
 *
 * Used by a wall's profile, an outline's sketch (floors, ceilings, floor openings, drawn rooms, platforms, hardscapes) and a stair's
 * sketch. A part's own sketch is opened inside the part's edit mode, whose scope already isolates the part.
 */

import { useEffect } from 'react';
import { ArrowLeft } from 'lucide-react';
import type { NodeDto } from '../../engine/protocol';
import { useUi } from '../../app/store';
import { useSession } from '../../engine/session';
import { enterScope, exitScope, useScope, type Scope } from '../../platform/scope';
import { clearWorkPlane, useWorkPlane } from './sketch3d';

export interface SketchMode {
  /** The board's view. */
  viewId: string;
  /** The board's kind (`wall-profile`, `outline`, `stair-sketch`): for the bar's test id. */
  board: string;
  /** What the board edits, picked with its drafts (none for a new stair). */
  subject: string[];
  /** The edited element's name, shown in the bar. */
  name: string;
  /** The bar's word for it: "Profile", "Sketch". */
  kind: string;
}

/** The scope's id for a board's view. */
export const sketchScopeId = (viewId: string): string => `sketch:${viewId}`;

/** Where a board is shown flat: a plan's board on the plan, any other (a reference plane) as a 2D drawing. */
export function flatView(viewId: string, nodes: ReadonlyMap<string, NodeDto>): Record<string, unknown> {
  return (nodes.get(viewId)?.props.kind ?? 'plan') === 'plan' ? { view: 'plan', planViewId: viewId } : { view: 'drawing', drawingViewId: viewId };
}

/** The scope a sketch board holds: its subject, its view and its drafts picked; the rest faded, snapped to only. */
export function sketchScope(m: SketchMode): Scope {
  const subject = new Set(m.subject);
  return {
    id: sketchScopeId(m.viewId), label: m.name, kind: m.kind,
    includes: (n) => subject.has(n.id) || n.id === m.viewId || n.props.viewId === m.viewId,
    // The board's drawing is the engine's, the rest already halftone there: not faded again, its lines at full ink (forum topic 430).
    ownView: m.viewId,
    // The board's bar takes Enter and Esc (sketch/board.ts boardKey); Finish or Cancel leaves the scope.
    holdsEsc: () => true,
    head: () => <SketchScopeHead mode={m} />,
  };
}

/** Enters a board's sketch mode (after its view is shown). */
export const enterSketchMode = (m: SketchMode): void => enterScope(sketchScope(m));

/** Leaves a board's sketch mode: its scope, and its plane as the 3D view's work plane. Not an undo step. */
export function leaveSketchMode(viewId: string): void {
  if (useScope.getState().scope?.id === sketchScopeId(viewId)) void exitScope(false);
  if (useWorkPlane.getState().plane?.planeId === viewId) clearWorkPlane();
}

/** Whether the board is what the interface shows now (flat, or on its plane in 3D): its own bar is there then. */
export function showsBoard(viewId: string, o: { view: string; planViewId: string | null; drawingViewId: string | null; plane: string | undefined }): boolean {
  return (o.view === 'plan' && o.planViewId === viewId) || (o.view === 'drawing' && o.drawingViewId === viewId) || (o.view === '3d' && o.plane === viewId);
}

/** The scope's bar: none on the board (its own bar is there); elsewhere, the way back to it. */
function SketchScopeHead({ mode }: { mode: SketchMode }) {
  const view = useUi((s) => s.view);
  const planViewId = useUi((s) => s.planViewId);
  const drawingViewId = useUi((s) => s.drawingViewId);
  const plane = useWorkPlane((s) => s.plane?.planeId);
  const open = useSession((s) => s.nodes.has(mode.viewId));
  // The board gone (undone, dropped by another session): the scope with it.
  useEffect(() => { if (!open) leaveSketchMode(mode.viewId); }, [open, mode.viewId]);
  if (!open || showsBoard(mode.viewId, { view, planViewId, drawingViewId, plane })) return null;
  return (
    <div className="scope-bar" role="status" data-testid="sketch-scope" data-board={mode.board}>
      <span className="scope-what"><span>Editing</span><span>{mode.kind}</span><span>·</span><span data-no-i18n>{mode.name}</span></span>
      <button type="button" data-action="back-to-sketch" title="Back to the sketch: Finish sketch or Cancel there ends the sketch mode"
        onClick={() => useUi.setState(flatView(mode.viewId, useSession.getState().nodes))}><ArrowLeft size={12} />Back to the sketch</button>
    </div>
  );
}
