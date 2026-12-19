/**
 * Direct input (docs/plan-unified-modelling.md §4.1, stage U3, decision 3800): SketchUp's way of drawing, the inference and the typed
 * value, as a switch over the same commands instead of other tools. With it on in the 3D view, Line, Rectangle, Circle and Offset
 * (typed as LINE, RECTANGLE, CIRCLE, OFFSET, started from either tab, or by KL, KR, KC, KO) draw with the cursor's inference
 * (sketch/inference.ts, red and green axes, parallels, locks) and the Measurements value (sketch/vcb.ts), and a closed shape ends in
 * the push/pull arrow; with it off they are the CAD commands alone (the command line's snaps, `@dx,dy`). One of the two snap systems
 * runs at a time, never both. Kept for this computer: on by default in 3D, off in the 2D views, where it only adds the value's way
 * of typing. This file decides which way a command goes and reads the typed value; the overlay (Sketch3D.tsx) draws.
 */

import type { NodeDto } from '../../engine/protocol';
import type { Vec2 } from '../../platform/module';
import { toggleDirectInput, useDisplay } from '../../app/display';
import { useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { parseLength } from '../liveInput';
import { frameOfView, type WorkFrame } from '../workPlane';
import { setRouteHook, setTypedHook, type TypedAnswer } from '../cad/session';
import { sketchPlaneOpen, useWorkPlane } from './sketch3d';
import { endDirect, startDirect, typed, useDirect, type DirectPlane, type DirectTool } from './direct';
import { parseVcb } from './vcb';

/** The commands Direct input is another way of drawing, and the direct tool each one is. */
export const DIRECT_OF: Readonly<Record<string, DirectTool>> = { LINE: 'line', RECTANGLE: 'rect', CIRCLE: 'circle', OFFSET: 'offset' };

/** The switch's state for the view in front: the 3D view's own, or the 2D views'. */
export const directInputOn = (view: string, d: { directInput3d: boolean; directInput2d: boolean } = useDisplay.getState()): boolean => (view === '3d' ? d.directInput3d : d.directInput2d);

/**
 * Where a command goes: `direct` (SketchUp's way: the 3D view, Direct input on, a command with a direct tool, and no sketch board
 * open, whose constraints are recorded by the CAD commands alone) or `cad` (the command as it is).
 */
export function routeOf(o: { command: string; view: string; on: boolean; sketchOpen: boolean }): 'direct' | 'cad' {
  return o.view === '3d' && o.on && !o.sketchOpen && DIRECT_OF[o.command.toUpperCase()] ? 'direct' : 'cad';
}

/** A reference plane named as the work plane (CPLANE, Pick a face, one selected): the direct tool draws on it, not on the face under the cursor. */
export function namedPlane(nodes: ReadonlyMap<string, NodeDto>): { id: string; name: string; frame: WorkFrame } | null {
  const wp = useWorkPlane.getState().plane;
  const id = wp ? (wp.cplane ? wp.planeId : null) : useUi.getState().selection;
  const v = id ? nodes.get(id) : undefined;
  if (!v || v.type !== 'LapinView' || v.props.kind !== 'plane') return null;
  const frame = frameOfView(v.id, nodes);
  return frame ? { id: v.id, name: v.name, frame } : null;
}

/** What starts in a command's place with Direct input on (the direct tool, on the named plane when there is one), or null: the CAD command. */
export function routeStart(command: string): (() => void) | null {
  const ui = useUi.getState();
  if (routeOf({ command, view: ui.view, on: directInputOn(ui.view), sketchOpen: sketchPlaneOpen() }) !== 'direct') return null;
  const tool = DIRECT_OF[command.toUpperCase()];
  const nodes = useSession.getState().nodes;
  const named = namedPlane(nodes);
  // Offset works on a face the cursor is over (SketchUp's), which a named plane has none of: there it is the CAD command, offsetting what is drafted on the plane.
  if (named && tool === 'offset') return null;
  return () => {
    const fixed: DirectPlane | null = named ? { frame: named.frame, name: named.name, viewId: named.id } : null;
    startDirect(tool, null, fixed);
  };
}

/**
 * A value typed at a step of a CAD command, in Direct input's grammar where it differs from the command line's: `1200,600` a
 * rectangle's width and height toward the cursor (the command line's `1200,600` is a point, `@1200,600` the size from the corner),
 * `1200<30` a line's next point at that length and angle from the last (the command line's `1200<30` is absolute), `r300` a circle's
 * radius. Anything else, and anything with `@` or `#`, is the command line's, whatever the switch says.
 */
export function directTyped(o: { command: string | null; step: { want?: string; base?: Vec2 | null; rect?: unknown; value?: unknown }; text: string; cursor: Vec2 | null }): TypedAnswer {
  const { command, step, text, cursor } = o;
  if (!command || step.want !== 'point' || /^[@#]/.test(text.trim())) return null;
  const v = parseVcb(text, (s) => parseLength(s));
  if (!v) return null;
  const base = step.base;
  if (command === 'RECTANGLE' && step.rect && base && v.kind === 'pair') {
    const r = typed('rect', [base], v, cursor);
    return r.kind === 'closed' ? { point: r.outline[2], size: { w: Math.abs(v.a), h: Math.abs(v.b) } } : null;
  }
  if (command === 'LINE' && base && v.kind === 'lengthAngle') {
    const r = typed('line', [base], v, cursor);
    return r.kind === 'more' ? { point: r.pts[r.pts.length - 1], length: v.value } : null;
  }
  if (command === 'CIRCLE' && step.value && base && v.kind === 'radius') return { value: v.value };
  return null;
}

/** The hooks of the command line: set once at start (app/commands.ts). */
export function installDirectInput(): void {
  setRouteHook((command) => routeStart(command));
  setTypedHook((o) => {
    const view = useUi.getState().view;
    return directInputOn(view) ? directTyped(o) : null;
  });
}

/** The switch pressed for the view in front (the ribbon's, the chips'): the other state, kept; a direct tool in hand is let go when it goes off. Returns the new state. */
export function switchDirectInput(view: string): boolean {
  toggleDirectInput(view === '3d');
  const on = directInputOn(view);
  if (!on && useDirect.getState().tool && !useDirect.getState().owner) endDirect();
  return on;
}
