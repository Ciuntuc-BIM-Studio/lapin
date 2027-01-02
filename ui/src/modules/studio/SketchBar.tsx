/**
 * The bar over every sketch board (audit S11, docs/plan-sketch-canvas.md): whose sketch it is, how free it is (the constraint
 * chip), the Draft tools the board offers (the same commands as the Draft tab: LINE, TRIM, FILLET…), the constraint and dimension
 * tools when it takes them, Finish sketch and Cancel; over the 3D view also Look at plane and Open in 2D, flat Back to 3D. The same
 * bar for an outline's sketch (on its plan), a part's own sketch and Studio's sketch on a face (over the 3D view, on their plane).
 */

import type { ComponentType, HTMLAttributes } from 'react';
import { ArrowRightToLine, Check, Circle, Copy, CopyPlus, CornerUpRight, Eraser, FlipHorizontal2, Grid3x3, Move, MoveDiagonal2, Redo2, RectangleHorizontal, RotateCw, Scaling, Scissors, Slash, Spline, Waypoints, Scan, Type, X, Box, Magnet } from 'lucide-react';
import { EllipseIcon } from '../../icons';
import { useUi } from '../../app/store';
import { useSession } from '../../engine/session';
import { chipOf } from '../../viewport/cad/constraints';
import { cancel as cancelCommand, startCommand, useCad } from '../../viewport/cad/session';
import { useSketch } from '../../viewport/cad/sketchStore';
import { boardOf, type Board } from '../../viewport/sketch/board';
import { setWorkPlane, useWorkPlane } from '../../viewport/sketch/sketch3d';
import { flatView } from '../../viewport/sketch/sketchMode';
import { DIMENSIONS, GEOMETRIC } from './constraintTools';
import { usePrefs } from '../../app/prefs';
import { OverflowRow, Rank } from '../../app/OverflowRow';
import { recordsConstraints, switchRecordConstraints } from '../../viewport/cad/recordSwitch';
import { Docked } from '../../shell/OverlayDock';

type Icon = ComponentType<{ size?: number | string }>;

/** The Draft commands' labels and icons, as the Draft tab has them. */
export const DRAFT_TOOLS: Record<string, { label: string; icon: Icon }> = {
  LINE: { label: 'Line', icon: Slash }, PLINE: { label: 'Polyline', icon: Waypoints }, SPLINE: { label: 'Spline', icon: Spline }, RECTANGLE: { label: 'Rectangle', icon: RectangleHorizontal },
  CIRCLE: { label: 'Circle', icon: Circle }, ARC: { label: 'Arc', icon: Redo2 }, ELLIPSE: { label: 'Ellipse', icon: EllipseIcon },
  OFFSET: { label: 'Offset', icon: CopyPlus }, TRIM: { label: 'Trim', icon: Scissors }, EXTEND: { label: 'Extend', icon: ArrowRightToLine },
  FILLET: { label: 'Fillet', icon: CornerUpRight }, CHAMFER: { label: 'Chamfer', icon: CornerUpRight }, ERASE: { label: 'Erase', icon: Eraser },
  TEXT: { label: 'Text', icon: Type }, HATCH: { label: 'Hatch', icon: Grid3x3 },
  // The Modify tools a symbol's or a title block's board offers too (GitHub #69, decision 1374).
  MOVE: { label: 'Move', icon: Move }, COPY: { label: 'Copy', icon: Copy }, ROTATE: { label: 'Rotate', icon: RotateCw }, MIRROR: { label: 'Mirror', icon: FlipHorizontal2 },
  SCALE: { label: 'Scale', icon: Scaling }, STRETCH: { label: 'Stretch', icon: MoveDiagonal2 },
};

const EDITS = new Set(['OFFSET', 'TRIM', 'EXTEND', 'FILLET', 'CHAMFER', 'ERASE', 'MOVE', 'COPY', 'ROTATE', 'MIRROR', 'SCALE', 'STRETCH']);

/** A Draft or constraint command from the bar: the one running ends first, the ribbon's tool is put down. */
const run = (command: string) => {
  if (useCad.getState().command) cancelCommand(true);
  useUi.setState({ tool: null });
  void startCommand(command);
};

/** The Parts editor's bar: one row, what does not fit under its More menu. */
function PartBar({ children, ...props }: HTMLAttributes<HTMLDivElement>) { return <OverflowRow inset={24} {...props}>{children}</OverflowRow>; }
/** The other boards' bars: as they were, wrapping over the view. */
function PlainBar(props: HTMLAttributes<HTMLDivElement>) { return <div {...props} />; }

export function SketchBar({ board, in3d, onLook }: { board: Board; in3d: boolean; onLook?: () => void }) {
  const command = useCad((s) => s.command);
  const status = useSketch((s) => s.views[board.viewId]?.status ?? null);
  const count = useSketch((s) => s.views[board.viewId]?.constraints.length ?? 0);
  const isPlane = useSession((s) => s.nodes.get(board.viewId)?.props.kind === 'plane');
  // A plan's board in sketch mode (an outline's, a stair's: forum topic 392, decision 1561) is shown in 3D on its level too.
  const onLevel = useSession((s) => { const v = s.nodes.get(board.viewId); return !!v && v.props.sketch === true && (v.props.kind ?? 'plan') === 'plan'; });
  const to3d = (isPlane && (board.kind === 'part' || board.kind === 'face' || board.kind === 'wall-profile')) || onLevel;
  const chip = chipOf(status);
  usePrefs((p) => p.constrainWhileDrawing); usePrefs((p) => p.recordConstraintsDraft);
  const record = recordsConstraints(board.viewId);
  const tools = board.tools.filter((c) => DRAFT_TOOLS[c]);
  const draw = tools.filter((c) => !EDITS.has(c)), edit = tools.filter((c) => EDITS.has(c));
  const button = (c: string, label: string, Icon: Icon | undefined, attr: Record<string, string>) => (
    <button key={c} type="button" className={`icon mini${command === c ? ' on' : ''}`} title={label} aria-pressed={command === c} {...attr} onClick={() => run(c)}>
      {Icon ? <Icon size={14} /> : <span>{label.slice(0, 2)}</span>}
    </button>
  );
  // The Parts editor's bar stands at the view's foot, over the tool's prompt (audit P11, decision 5286's docks): never over the
  // upper part of the drawing; every bar is one row, what does not fit goes into its More menu.
  const foot = board.kind === 'part';
  const Bar = foot ? PartBar : PlainBar;
  return (
    <Docked at={foot ? 'bc' : 'tc'} order={foot ? 6 : 5}>
    <Bar className={`sketch-bar${in3d ? ' in3d' : ''}${foot ? ' foot' : ''}`} role="toolbar" aria-label="Sketch tools" data-testid={`${board.kind}-sketch-bar`} data-sketch-bar={board.kind}
      {...(board.kind === 'face' ? { 'data-draft3d': 'sketch' } : {})}>
      <Rank n={3}><span className="sketch-bar-title"><span>{board.kind === 'face' ? 'Sketching on' : 'Sketch of'}</span> <span data-no-i18n>{board.title}</span></span></Rank>
      {board.constraints && (count > 0 || status) && (
        <Rank n={6}><span className={`sketch-chip inline ${chip.tone}`} role="status" data-testid="sketch-chip" data-tone={chip.tone}>
          <span className="sketch-chip-dot" /><span data-testid="sketch-chip-text">{chip.text}</span>
        </span></Rank>
      )}
      <Rank n={8}><span className="sketch-bar-group" data-group="draw">{draw.map((c) => button(c, DRAFT_TOOLS[c].label, DRAFT_TOOLS[c].icon, { 'data-sketch-tool': c }))}</span></Rank>
      <Rank n={7}><span className="sketch-bar-group" data-group="edit">{edit.map((c) => button(c, DRAFT_TOOLS[c].label, DRAFT_TOOLS[c].icon, { 'data-sketch-tool': c }))}</span></Rank>
      {board.constraints && (
        <Rank n={5}><span className="sketch-bar-group" data-group="constrain">
          {[...GEOMETRIC, ...DIMENSIONS].map((t) => button(t.command, t.label, t.icon as Icon | undefined, { 'data-sketch-constraint': t.kind }))}
          {/* Record constraints for this board (decision 3804): the CNSTR switch's, read for the sketch. */}
          <button type="button" className={`icon mini${record ? ' on' : ''}`} title="Record constraints" aria-label="Record constraints" aria-pressed={record} data-sketch-record={record ? 'on' : 'off'}
            onClick={() => switchRecordConstraints(board.viewId)}><Magnet size={14} /></button>
        </span></Rank>
      )}
      {board.hint && !command && !in3d && <Rank n={1}><span className="muted sketch-bar-hint">{board.hint}</span></Rank>}
      {in3d && onLook && <Rank n={6}><button type="button" className="btn small" data-action="look-at-plane" title="Look at plane: the view square to it" onClick={onLook}><Scan size={12} />Look at plane</button></Rank>}
      {in3d && (isPlane || onLevel) && <Rank n={4}><button type="button" className="btn small" data-action="board-flat" title="Open the sketch's plane as a 2D view: the same sketch, the same tools" onClick={() => useUi.setState(flatView(board.viewId, useSession.getState().nodes))}>Open in 2D</button></Rank>}
      {!in3d && to3d && (
        <Rank n={6}><button type="button" className="btn small" data-action="board-3d"
          title={board.kind === 'wall-profile' ? 'The 3D view, the profile on its plane over the wall: the same sketch, the same tools, its points gripped there'
            : onLevel ? 'The 3D view, the sketch on its level: the same sketch, the same tools, its points gripped there' : 'Back to the 3D view, the sketch on its plane'} onClick={() => {
          if (useWorkPlane.getState().plane?.planeId !== board.viewId) setWorkPlane({ planeId: board.viewId, name: useSession.getState().nodes.get(board.viewId)?.name ?? '' });
          useUi.setState({ view: '3d' });
        }}><Box size={12} />{board.kind === 'wall-profile' || onLevel ? 'Show in 3D' : 'Back to 3D'}</button></Rank>
      )}
      <Rank n={9}><span className="sketch-bar-end">
        <button type="button" className="btn primary small" data-action={`finish-${board.kind}`} title="Finish sketch: what is drawn is kept (one undo step)" onClick={() => { if (useCad.getState().command) cancelCommand(true); void board.finish(); }}><Check size={12} />Finish sketch</button>
        <button type="button" className="btn small" data-action={`cancel-${board.kind}`} title="Cancel: what this sketch drew is dropped" onClick={() => { if (useCad.getState().command) cancelCommand(true); void board.cancel(); }}><X size={12} />Cancel</button>
      </span></Rank>
    </Bar>
    </Docked>
  );
}

/** Over a plan or a 2D view that is a board's: its bar. */
export function SketchBar2D() {
  const view = useUi((s) => s.view);
  const planViewId = useUi((s) => s.planViewId);
  const drawingViewId = useUi((s) => s.drawingViewId);
  const nodes = useSession((s) => s.nodes);
  const id = view === 'plan' ? planViewId : view === 'drawing' ? drawingViewId : null;
  const board = boardOf(id, nodes);
  if (!board) return null;
  const Panel = board.panel;
  return <><SketchBar board={board} in3d={false} />{Panel && <Panel key={board.viewId} board={board} />}</>;
}
