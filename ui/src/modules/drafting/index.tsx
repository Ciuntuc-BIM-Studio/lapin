/** Drafting: CAD drawing on views (lines, polylines, circles, arcs, hatches on layers, and their edits), dimensions that follow the elements, texts, grid axes. */

import { hatchOriginGrip } from './draftHatch';
import { withEdgeVisibility } from './draftEdges';
import { promptText } from '../../shell/prompts';
import { askInPlace, type InPlaceResult } from '../../viewport/inPlaceText/store';
import { ArrowRightToLine, Brush, Crosshair, Eye, Hexagon, ListPlus, ListMinus, Circle, Copy, CopyPlus, CornerUpRight, Eraser, FileInput, FileText, FlipHorizontal2, Hash, Layers, Link2, Unlink2, Move, MoveHorizontal, RectangleHorizontal, RotateCw, Scaling, Scissors, Slash, Spline, Waypoints, Type, Redo2, PenLine, PencilLine, RulerDimensionLine, Tag, Tags, Grid3x3, Settings2, SlidersHorizontal, SquareDashed, Image as ImageIcon, ImageUpscale, Ruler, Replace, Shapes, Shapes as SymbolsIcon, FolderPlus, ListOrdered, ListRestart, FileImage, SquaresUnite, SquaresSubtract, SquaresIntersect, Combine, MoveDiagonal2, GitCommitHorizontal } from 'lucide-react';
import { openTempDimProperties } from '../../viewport/tempDimProps';
import { AngleIcon, ArcLengthIcon, DiameterIcon, DimensionIcon, EllipseIcon, GridAxisIcon, LevelIcon, OrdinateIcon, RadiusIcon, SlopeIcon } from '../../icons';
import { openPlaceCatalog } from '../../shell/placeCatalogStore';
import type { Grip, GripStep, GripView, LapinModule, RefLine, ToolDef, Vec2 } from '../../platform/module';
import { pressShown, pulldownTool, splitTool } from '../../shell/pulldown';
import { alongOf, alongOfChain, axisGrips, axisRef, keepLine, outlineGrips, pt } from '../../viewport/gripKit';
import type { NodeDto } from '../../engine/protocol';
import { notify, select, useUi } from '../../app/store';
import { execute, useSession } from '../../engine/session';
import { PartMarkSection, partMarkShows, renumberParts } from './PartMark';
import { newSheetPaper } from '../../shell/browserFind';
import { cadHost, cadLog, cancel, registerCommand, startCommand, startSimilar, useCad, withSelection, type Step } from '../../viewport/cad/session';
import './shapeBooleans';
import './divide';
import { draftSimilar } from './draftSimilar';
import { importDxf, importTrace } from '../../engine/files';
import { DimensionSection } from './DimensionSection';
import { stackedAt, stackSpacingMm } from './dimStack';
import { segLooks, segmentMenu } from './dimSegments';
import { DimensionOptions, heldAt, holdHighlight, isSamePoint, pickDirection, placed, segmentLabels, setStringMode, stringMode, useDimTool, type StringMode } from './dimensionTool';
import { DIM_KINDS, SmartDimensionOptions, setDimensionExtras, startDimension, useSmartDim, type DimKind } from './smartDimension';
import { NewStylePicker, newStyleArg } from './newStyles';
import { DraftSection } from './DraftSection';
import { arcThrough, bulgeOf, bulgeThrough, ellipseAt, fromJson, hasArcs, keyPoints, sideCount, sideMiddle, toJson, type Shape } from '../../viewport/cad/shapes';
import { movePolylineVertex, roundAt } from './polylineGrips';
import { sketchPartOf } from '../../viewport/cad/constraints';
import { viewHasConstraints } from '../../viewport/cad/sketchStore';
import { frontView } from '../../viewport/frontView';
import { BoundarySection, boundaryGrips, viewBoundary } from './ViewBoundary';
import { xy } from '../../platform/vec';
import { GridDialog, GridSection } from './GridDialog';
import { RenumberAxesDialog } from './RenumberAxesDialog';
import './axisLabelEdit';
import { withEndsTogether } from './axisEnds';
import { TagByCategoryDialog } from './TagByCategoryDialog';
import { DimensionRulesDialog } from './DimensionRulesDialog';
import { drawableElement } from '../core/shopDrawing';
import { openStandards } from '../core/standardsTab';
import { formatLength, formatLevel, lengthText, parseLength } from '../../engine/unitsStore';
import { JoinOptions, currentJoinTolerance, setJoinTolerance, useJoinTolerance } from './joinTolerance';
import { withBendsAndCorners } from './polylineGrips';
import { tp } from '../../viewport/cad/prompts';
import { explodePlacedParts } from '../../viewport/cad/vocabulary';
import { t } from '../../i18n';
import { SCALE_IMAGE_TOOL, scaleTarget, trueDistance } from './scaleImage';
import { ALIGN_IMAGE_COMMAND, ALIGN_IMAGE_TOOL } from './alignImage';
import { ScaleImageSection, scaleImageShows } from './ScaleImageSection';
import { TagOptions, setTagSource, tagCommand, tagGrips, tagOpenings } from './tag';
import { DRAW_ORDER, drawOrder } from '../../viewport/drawOrder';
import { lazyPart } from '../../platform/lazyPart';
import { AngleLockMark } from './AngleLock';
import { GridAxisDims } from './GridAxisDims';
import { DimGroupDims } from './DimGroupDims';
import '../core/symbols/symbolTools';
import { convertLayersInFront, convertSelection } from './convert/convert';
import { SymbolSection } from '../core/symbols/SymbolSection';
import { setNorthTool } from './northGrip';
import { annotateSheetTool, keyGrips, leaderNote, legendTool, northArrowTool, revisionCloudTool, scaleBarTool } from './sheetAnnotations';
import { wipeoutTool } from '../../viewport/cad/wipeout';
import { surveyPoint, useLocation } from '../../app/location';
import { TableSection, tableGrips, tablePartTool, tableTool } from './table/tableTool';
import { regionArg, selectedRegion } from '../core/regionScope';

// Fetched the first time each is opened (platform/lazyPart.tsx).
const ConvertDialog = lazyPart(() => import('./convert/ConvertDialog').then((m) => m.ConvertDialog), { title: 'Convert drafting' });
const ConvertLayersDialog = lazyPart(() => import('./convert/ConvertLayersDialog').then((m) => m.ConvertLayersDialog), { title: 'Convert layers' });
const ImportDxfDialog = lazyPart(() => import('./ImportDxfDialog').then((m) => m.ImportDxfDialog), { title: 'Import DXF' });
const ImportTraceDialog = lazyPart(() => import('./ImportTraceDialog').then((m) => m.ImportTraceDialog), { title: 'Import PDF or image' });
const LayersDialog = lazyPart(() => import('./LayersDialog').then((m) => m.LayersDialog), { title: 'Drafting layers' });
const TableEditor = lazyPart(() => import('./table/TableEditor').then((m) => m.TableEditor), { title: 'Table' });

/** An aligned dimension: its two points, then where its line goes; then on as a string, one object. Points on an element's cut edge, a grid axis or a wall's centre line follow it. */
const DRAFTED = new Set(['DRAFT', 'TEXT', 'DIMENSION', 'TAG', 'SYMBOL', 'SHEETLEGEND', 'SCALEBAR', 'NORTHARROW', 'TABLE', 'TABLEPART']);
const draftsFields = (node: NodeDto) => DRAFTED.has(String(node.props.predefinedType));

/**
 * The one Dimension tool (S9): smart (the kind from what is clicked), with every kind, a string's mode and the generated
 * dimensions in its bar. It was Aligned; DIMALIGNED stays a typed command.
 */
/** Create similar on a text (decision 1196): the style the Text tools place in until another tool is taken. */
let similarTextStyle: string | null = null;
useUi.subscribe((st, prev) => { if (st.tool !== prev.tool && st.tool !== 'drafting.text' && st.tool !== 'drafting.textBox') similarTextStyle = null; });
// Create similar's style first, else the one picked in the tool's bar (else the engine gives the project's for new texts: audit P13).
const textStyleArg = () => (similarTextStyle ? { textStyle: similarTextStyle } : newStyleArg('textStyle'));
/** The Text tools' bar: the style new texts take, and ★ Use for new (audit P13). */
const TextNewOptions = () => <NewStylePicker kind="textStyle" />;
/** What a new text is typed as, on the drawing where it goes (forum topic 409): its words, their formatting, its box's width if dragged. */
const typedText = (r: InPlaceResult) => ({ text: r.text.trim(), ...(r.rich ? { rich: r.rich } : {}), ...(r.width ? { width: r.width } : {}), ...(r.textStyle ? { textStyle: r.textStyle } : {}) });
const text: ToolDef = {
  id: 'drafting.text', label: 'Text', icon: Type, shortcut: 'TX',
  gesture: { kind: 'point' }, options: TextNewOptions,
  complete: async ({ points: [p], rotation }, ctx) => {
    const angle = rotation ? -rotation : 0;
    const typed = await askInPlace({ viewId: ctx.viewId, at: p, angle, ...textStyleArg() });
    if (typed?.text.trim()) await ctx.execute('drafting.addText', { viewId: ctx.viewId, at: [p.x, p.y], ...(angle ? { angle } : {}), ...textStyleArg(), ...typedText(typed) });
  },
};
const textBox: ToolDef = {
  id: 'drafting.textBox', label: 'Text box', icon: Type,
  gesture: { kind: 'rectangle' }, options: TextNewOptions,
  complete: async ({ points: [a, b], rotation }, ctx) => {
    const width = Math.abs(b.x - a.x);
    if (width < 1e-3) return;
    const angle = rotation ? -rotation : 0;
    const at = { x: Math.min(a.x, b.x), y: Math.max(a.y, b.y) };
    const typed = await askInPlace({ viewId: ctx.viewId, at, width, angle, ...textStyleArg() });
    if (typed?.text.trim()) await ctx.execute('drafting.addText', { viewId: ctx.viewId, at: [at.x, at.y], width, ...(angle ? { angle } : {}), ...textStyleArg(), ...typedText(typed) });
  },
};
/** A grid axis: its two ends; it takes the next label of its direction. Its bar: the whole grid's dialog and the axis types (report #68). */
const axis: ToolDef = {
  id: 'drafting.axis', label: 'Grid axis', icon: GridAxisIcon, shortcut: 'GR',
  gesture: { kind: 'twoPoints' },
  complete: async ({ points: [a, b] }, ctx) => { await ctx.execute('drafting.addAxis', { x1: a.x, y1: a.y, x2: b.x, y2: b.y }); },
  options: AxisOptions,
};
/** A whole grid from its spacings (report #68). */
const gridTool: ToolDef = { id: 'drafting.grid', label: 'Axis grid…', icon: Grid3x3, run: () => useUi.setState({ dialog: 'grid' }) };
/** The axes renumbered in order across them (forum #75). */
const renumberAxesTool: ToolDef = { id: 'drafting.renumberAxes', label: 'Renumber axes…', icon: ListOrdered, run: () => useUi.setState({ dialog: 'renumberAxes' }) };
/** How axes look: Drafting standards → Grid axes. */
/** Several levels at once from their heights (issue #83): core's New levels… dialog. */
const newLevelsTool: ToolDef = { id: 'drafting.newLevels', label: 'New levels…', icon: ListPlus, run: () => useUi.setState({ dialog: 'newLevels' }) };
const axisStylesTool: ToolDef = { id: 'drafting.axisStyles', label: 'Axis styles…', icon: Settings2, run: () => openStandards('axis') };
function AxisOptions() {
  return (
    <>
      <button type="button" className="cad-toggle" data-axis-grid title="A whole grid from its spacings" onClick={() => useUi.setState({ dialog: 'grid' })}>AXIS GRID…</button>
      <button type="button" className="cad-toggle" title="The axes renumbered in order across them" onClick={() => useUi.setState({ dialog: 'renumberAxes' })}>RENUMBER…</button>
      <button type="button" className="cad-toggle" title="How axes look: bubbles, ends, size, line type, the first label" onClick={() => openStandards('axis')}>AXIS STYLES…</button>
    </>
  );
}

/**
 * DIM (aligned) and DLI (linear: horizontal or vertical, by where its line goes): two points, then the line. One
 * dimension at a time by default, and the command asks for the next one (Esc leaves); with Continuous on (the bar's box,
 * or C) each next point goes on the same line, measured from the last, previewed with its values until Enter, a
 * right-click, the Finish button or a click on the last point again makes the whole string one dimension (one object,
 * one undo step; U takes the last point back). Esc, or another tool or command, keeps the string drawn so far and says
 * so. A linear dimension's direction holds once chosen (Tab flips it). Points on elements, grid axes or wall centre
 * lines follow them.
 */
function dimCommand(linear: boolean): Step {
  const first = (): Step => {
    useDimTool.setState({ orient: null, forced: false, count: 0 });
    return {
      prompt: `First point [Chain/Baseline/Single: ${stringMode()}]`, want: 'point',
      keywords: modeWords(first), highlight: holdHighlight(),
      point: (a) => dimFrom(hold(a), linear, first),
    };
  };
  return first();
}

/**
 * The elements the string's points were told to hold on (forum topic 432): a point put on a reference of a wall, a column or a
 * beam by the choice ↓ and ↑ cycle (`placed`) is kept with its element, which `drafting.addDimension` is given as `holds`.
 */
const holdOf = new WeakMap<Vec2, string>();
/** A point clicked, put on the reference chosen of the element under it (unchanged when none is chosen or nothing is there). */
function hold(p: Vec2, base?: Vec2 | null, along?: Vec2 | null): Vec2 {
  const q = placed(p, base, along);
  if (q.hold) holdOf.set(q.p, q.hold);
  return q.p;
}
/** Where the cursor's point goes while a point is asked: on the reference chosen, if there is one under it. */
const heldPoint = (c: Vec2, base?: Vec2 | null, along?: Vec2 | null): Vec2 => heldAt(c, base, along)?.point ?? c;

/** The string modes typed at a dimension's first point: C a chain (again: single), B a baseline, S single. */
const modeWords = (again: () => Step): Record<string, () => Step> => {
  const to = (m: StringMode) => () => { setStringMode(m); return again(); };
  return {
    C: () => { setStringMode(stringMode() === 'chain' ? 'single' : 'chain'); return again(); },
    CONTINUOUS: to('chain'), CHAIN: to('chain'), B: to('baseline'), BASELINE: to('baseline'), S: to('single'), SINGLE: to('single'),
  };
};

/** A linear dimension's direction from where its line is (null: aligned), told to the bar after the draw. */
function dirOf(linear: boolean, a: Vec2, b: Vec2, at: Vec2): Vec2 | null {
  if (!linear) return null;
  const s = useDimTool.getState();
  const o = pickDirection(a, b, at, s.orient, s.forced);
  // Drawn from a preview, so the bar hears of a change after the draw.
  if (o !== s.orient) queueMicrotask(() => useDimTool.setState({ orient: o }));
  return o === 'h' ? { x: 1, y: 0 } : { x: 0, y: 1 };
}
const clickTol = () => 6 / (cadHost()?.pxPerMetre?.() || 1e6);

/** After a dimension's first point: its second, then its line (`enter`: what Enter does there, the smart tool's level). */
function dimFrom(a: Vec2, linear: boolean, again: () => Step, enter?: () => Step): Step {
  return {
    prompt: enter ? 'Second point (Enter: the level of the first)' : 'Second point', want: 'point', base: a,
    preview: (c) => [{ type: 'line', a, b: heldPoint(c, a) }],
    labels: (c) => { const q = heldPoint(c, a); return [{ at: { x: (a.x + q.x) / 2, y: (a.y + q.y) / 2 }, text: formatLength(Math.hypot(q.x - a.x, q.y - a.y)) }]; },
    highlight: holdHighlight(a),
    point: (b) => dimLine(a, hold(b, a), linear, again),
    ...(enter ? { enter } : {}),
  };
}

/**
 * A dimension's two points chosen: where its line goes. Single, it is made and the command asks for the next one; as a chain
 * (Continuous) each next point goes on the same line, measured from the last, until Enter makes the string one dimension; as a
 * baseline each next point is measured from the first, a dimension of its own on a line one step further out.
 */
function dimLine(a: Vec2, b: Vec2, linear: boolean, again: () => Step): Step {
  const tool = useDimTool;
  return {
    prompt: 'Where the dimension line goes', want: 'point', base: b,
    preview: (c) => stringPreview([a, b], c, dirOf(linear, a, b, c) ?? unit(a, b)),
    labels: (c) => segmentLabels([a, b], c, dirOf(linear, a, b, c) ?? unit(a, b)),
    point: async (at) => {
      const dir = dirOf(linear, a, b, at);
      tool.setState({ orient: dir ? (dir.x ? 'h' : 'v') : null, forced: true });
      if (tool.getState().baseline) { await addString([a, b], at, dir); return baselineNext(a, b, at, dir ?? unit(a, b), again); }
      if (!tool.getState().continuous) { await addString([a, b], at, dir); return again(); }
      const pts = [a, b];
      tool.setState({ count: 2 });
      // An aligned string measures along its first segment.
      const along = dir ?? unit(a, b);
      const make = () => addString(pts, at, dir ?? (collinear(pts) ? null : along));
      const finish = async () => { tool.setState({ count: 0 }); await make(); return null; };
      const next = (): Step => ({
        prompt: 'Next point [Undo] (Enter or right-click to finish)', want: 'point', base: pts[pts.length - 1],
        preview: (c) => stringPreview([...pts, heldPoint(c, pts[pts.length - 1], along)], at, along),
        labels: (c) => segmentLabels([...pts, heldPoint(c, pts[pts.length - 1], along)], at, along),
        highlight: holdHighlight(pts[pts.length - 1], along),
        point: (p) => {
          if (isSamePoint(p, pts[pts.length - 1], clickTol())) return finish();
          pts.push(hold(p, pts[pts.length - 1], along));
          tool.setState({ count: pts.length });
          return next();
        },
        keywords: { U: () => { if (pts.length > 2) pts.pop(); tool.setState({ count: pts.length }); return next(); } },
        enter: finish,
        // Esc (or another tool, or another command) keeps what is drawn, and says so.
        escape: async () => {
          tool.setState({ count: 0 });
          await make();
          notify(`Dimension string kept (${pts.length} points) · Undo removes it`);
        },
      });
      return next();
    },
  };
}

/** A baseline's step: 7 mm on the paper at the view's scale. */
function baselineGap(): number {
  const h = cadHost();
  const scale = Number(h ? useSession.getState().nodes.get(h.viewId)?.props.scale : NaN);
  return 0.007 * (scale > 0 ? scale : 100);
}

/**
 * A baseline (S9): after its first dimension, each point clicked is measured from the first point, a dimension of its own
 * (one undo step each) along the same direction, its line a step further out than the last; Enter or Esc ends it.
 */
function baselineNext(a: Vec2, b: Vec2, at: Vec2, u: Vec2, again: () => Step): Step {
  // Out: from the points towards the first dimension's line.
  const n0 = { x: -u.y, y: u.x };
  const side = Math.sign((at.x - a.x) * n0.x + (at.y - a.y) * n0.y) || 1;
  const out = { x: n0.x * side, y: n0.y * side };
  let k = 0;
  const lineAt = (i: number): Vec2 => ({ x: at.x + out.x * baselineGap() * i, y: at.y + out.y * baselineGap() * i });
  const next = (): Step => ({
    prompt: 'Next point, measured from the first (Enter to finish)', want: 'point', base: a,
    preview: (c) => stringPreview([a, heldPoint(c, a, u)], lineAt(k + 1), u),
    labels: (c) => segmentLabels([a, heldPoint(c, a, u)], lineAt(k + 1), u),
    highlight: holdHighlight(a, u),
    point: async (p) => {
      if (isSamePoint(p, a, clickTol()) || isSamePoint(p, b, clickTol())) return next();
      k++;
      await addString([a, hold(p, a, u)], lineAt(k), u);
      return next();
    },
    enter: () => again(),
  });
  return next();
}

const unit = (a: Vec2, b: Vec2): Vec2 => { const l = Math.hypot(b.x - a.x, b.y - a.y) || 1; return { x: (b.x - a.x) / l, y: (b.y - a.y) / l }; };
/** Whether the points lie on the line through the first two. */
const collinear = (pts: Vec2[]): boolean => {
  const u = unit(pts[0], pts[1]);
  return pts.every((p) => Math.abs((p.x - pts[0].x) * u.y - (p.y - pts[0].y) * u.x) < 1e-6);
};

/** A string of points made as one dimension (one engine command), with the elements its points were told to hold on. */
async function addString(pts: Vec2[], at: Vec2, dir: Vec2 | null): Promise<void> {
  const h = cadHost();
  if (!h) return;
  const holds = pts.map((p) => holdOf.get(p) ?? null);
  await execute('drafting.addDimension', { viewId: h.viewId, pts: pts.map(xy), at: xy(at), ...(dir ? { dir: xy(dir) } : {}), ...(holds.some((x) => x) ? { holds } : {}), ...newStyleArg('dimStyle') });
}

/** How a string will look: its dimension line through `at` along `u`, and each point's extension line onto it. */
function stringPreview(pts: Vec2[], at: Vec2, u: Vec2): Shape[] {
  const n = { x: -u.y, y: u.x };
  const onLine = pts.map((p) => { const o = (at.x - p.x) * n.x + (at.y - p.y) * n.y; return { x: p.x + n.x * o, y: p.y + n.y * o }; });
  const t = onLine.map((q) => (q.x - onLine[0].x) * u.x + (q.y - onLine[0].y) * u.y);
  const lo = Math.min(...t), hi = Math.max(...t);
  const shapes: Shape[] = [{ type: 'line', a: { x: onLine[0].x + u.x * lo, y: onLine[0].y + u.y * lo }, b: { x: onLine[0].x + u.x * hi, y: onLine[0].y + u.y * hi } }];
  pts.forEach((p, i) => shapes.push({ type: 'line', a: p, b: onLine[i] }));
  return shapes;
}
/** Whether an id is a dimension string (a linear or aligned dimension, not an angle, a radius…). */
const isString = (id: string | null | undefined): id is string => {
  const n = id ? useSession.getState().nodes.get(id) : undefined;
  return n?.props.predefinedType === 'DIMENSION' && !n.props.dimKind;
};

/**
 * DIMADD, as ArchiCAD inserts a dimension point: a dimension string (the one
 * selected, else one clicked), then each point clicked goes into it where it
 * falls along its line (inside it, or beyond an end as the new end), holding
 * on the element, axis or wall centre line it lands on; one undo step each,
 * Enter or Esc to finish.
 */
function dimAddCommand(): Step {
  const add = (id: string): Step => ({
    prompt: 'Point to add to the dimension string (Enter to finish)', want: 'point',
    point: async (p) => { await execute('drafting.insertDimensionPoint', { id, point: [p.x, p.y] }); return add(id); },
    enter: () => null,
  });
  const sel = useUi.getState().selected.filter(isString);
  if (sel.length === 1) return add(sel[0]);
  const pick = (): Step => ({
    prompt: 'Select the dimension string', want: 'select',
    point: (p) => { const id = cadHost()?.pickAny(p); if (!isString(id)) return pick(); select(id); return add(id); },
    enter: () => null,
  });
  return pick();
}
registerCommand({ names: ['DIMADD', 'DAP'], label: 'Add dimension points', start: dimAddCommand });

/**
 * DIMDEL: a dimension string (the one selected, else one clicked), then each
 * click takes out the string's point nearest it (the segments either side
 * become one); a string keeps two points. Enter or Esc to finish.
 */
function dimDelCommand(): Step {
  const del = (id: string): Step => ({
    prompt: 'Click near a point to take it out of the string (Enter to finish)', want: 'point',
    point: async (p) => {
      const n = useSession.getState().nodes.get(id);
      const pts = (Array.isArray(n?.props.pts) ? (n!.props.pts as unknown[]) : []).map(pt).filter((q): q is Vec2 => !!q);
      if (pts.length <= 2) { notify('A dimension keeps two points at least.'); return null; }
      let best = 0;
      pts.forEach((q, i) => { if (Math.hypot(q.x - p.x, q.y - p.y) < Math.hypot(pts[best].x - p.x, pts[best].y - p.y)) best = i; });
      await execute('drafting.removeDimensionPoint', { id, index: best });
      return del(id);
    },
    enter: () => null,
  });
  const sel = useUi.getState().selected.filter(isString);
  if (sel.length === 1) return del(sel[0]);
  const pick = (): Step => ({
    prompt: 'Select the dimension string', want: 'select',
    point: (p) => { const id = cadHost()?.pickAny(p); if (!isString(id)) return pick(); select(id); return del(id); },
    enter: () => null,
  });
  return pick();
}
registerCommand({ names: ['DIMDEL', 'DRP'], label: 'Remove dimension points', start: dimDelCommand });

registerCommand({ names: ['TAG', 'TG'], label: 'Tag', start: tagCommand, options: TagOptions });
/**
 * Rooms' interior dimensions (decision 249): on a plan, an aligned string inside each room along each of its sides, its
 * points at the corners and at the doors' and windows' jambs, held on the walls. The selected rooms, the rooms inside a selected
 * plan region (forum topic 635), or every room of the plan's storey; a room done again has its strings made anew.
 */
const roomDimensions: ToolDef = {
  id: 'drafting.roomDimensions', label: 'Room dimensions', icon: RulerDimensionLine, shortcut: 'ID',
  run: () => void (async () => {
    if (useUi.getState().view !== 'plan') { notify('Rooms are dimensioned on a plan: open one.'); return; }
    const viewId = await frontView();
    if (!viewId) return;
    const nodes = useSession.getState().nodes;
    const ids = useUi.getState().selected.filter((id) => nodes.get(id)?.type === 'IfcSpace');
    // A plan region selected (forum topic 635, decision 4782): only the rooms inside it.
    const region = selectedRegion(viewId);
    const r = await execute('drafting.dimensionRooms', { viewId, ...(ids.length ? { ids } : {}), ...regionArg(region) }) as { rooms?: number; strings?: number; views?: string[] } | null;
    if (!r) return;
    if (region && !r.rooms) { notify('No room inside the plan region to dimension: place rooms in it first (Architecture → Room, Within region).'); return; }
    // Asked on a site plan: the strings went to the storey's floor plan.
    if (r.rooms && r.views?.length) notify(`${r.strings} dimension strings in ${r.rooms} rooms, on the floor plan: ${r.views.join(', ')}.`);
    else notify(r.rooms ? `${r.strings} dimension strings in ${r.rooms} rooms.` : 'No room here to dimension: place rooms first (Architecture → Room).');
  })(),
};
/**
 * Exterior dimensions (forum #78): on a plan, parallel dimension strings outside the building along each straight exterior
 * facade, in the order of the dimension rules (Annotate → Dimension rules…). The selected walls, the facades of a selected plan
 * region cut to its outline (forum topic 635), or every exterior wall of the plan's storey; done again, the strings it made are replaced.
 */
const exteriorDimensions: ToolDef = {
  id: 'drafting.exteriorDimensions', label: 'Exterior dimensions', icon: SquareDashed, shortcut: 'ED',
  run: () => void (async () => {
    if (useUi.getState().view !== 'plan') { notify('Exteriors are dimensioned on a plan: open one.'); return; }
    const viewId = await frontView();
    if (!viewId) return;
    const nodes = useSession.getState().nodes;
    const wallIds = useUi.getState().selected.filter((id) => { const t = nodes.get(id)?.type; return t === 'IfcWall' || t === 'IfcWallStandardCase'; });
    // A plan region selected (decision 4783): the facades it draws, each cut to its outline.
    const region = selectedRegion(viewId);
    const r = await execute('drafting.exteriorDimensions', { viewId, ...(wallIds.length ? { wallIds } : {}), ...regionArg(region) }) as { facades?: number; strings?: number; views?: string[] } | null;
    if (!r) return;
    if (region && !r.facades) { notify('No exterior wall inside the plan region.'); return; }
    if (r.facades && r.views?.length) notify(`${r.strings} dimension strings on ${r.facades} facades, on the floor plan: ${r.views.join(', ')}.`);
    else notify(r.facades ? `${r.strings} dimension strings on ${r.facades} facades.` : 'No exterior wall found on this plan.');
  })(),
};
registerCommand({ names: ['EXTDIM', 'DEX'], label: 'Exterior dimensions', start: () => { void exteriorDimensions.run?.(); } });
registerCommand({ names: ['TAGCAT', 'TGC'], label: 'Tag by category', start: () => { void tagByCategoryTool.run?.(); } });
const dimensionRulesTool: ToolDef = { id: 'drafting.dimensionRules', label: 'Dimension rules…', icon: SlidersHorizontal, run: () => useUi.setState({ dialog: 'dimensionRules' }) };
registerCommand({ names: ['DIMALIGNED', 'DAL'], label: 'Aligned dimension', start: () => dimCommand(false), options: DimensionOptions });
registerCommand({ names: ['DIMLINEAR', 'DLI'], label: 'Linear dimension', start: () => dimCommand(true), options: DimensionOptions });

// ─── The other dimensions: angle, radius, diameter, arc length, slope, level, ordinate ───

const pair = (p: Vec2) => [p.x, p.y];
/** One dimension of a kind made (one undo step); then `again` (the one Dimension tool asks for the next) or the command ends. */
async function addKind(kind: string, args: Record<string, unknown>, again?: () => Step | null): Promise<Step | null> {
  const h = cadHost();
  if (!h) return null;
  await execute('drafting.addDimension', { viewId: h.viewId, dimKind: kind, ...newStyleArg('dimStyle'), ...args });
  return again?.() ?? null;
}
type Again = (() => Step | null) | undefined;
/** DIMANGULAR: the vertex, a point on each side, then where the arc goes (the side it lies on picks the angle or its reflex). */
function angularCommand(again?: Again): Step {
  return {
    prompt: 'The angle\'s vertex', want: 'point',
    point: (c) => angleFrom(c, again),
  };
}
/** An angle's vertex given: a point on each side, then the arc. */
function angleFrom(c: Vec2, again?: Again): Step {
  return ({
      prompt: 'A point on the first side', want: 'point', base: c, preview: (q) => [{ type: 'line', a: c, b: q }],
      point: (a) => ({
        prompt: 'A point on the second side', want: 'point', base: c, preview: (q) => [{ type: 'line', a: c, b: a }, { type: 'line', a: c, b: q }],
        point: (b) => angleArc(c, a, b, again),
      }),
  });
}
/** An angle's vertex and a point on each side given: where its arc goes (the side it lies on picks the angle or its reflex). */
function angleArc(c: Vec2, a: Vec2, b: Vec2, again?: Again): Step {
  return {
    prompt: 'Where the arc goes', want: 'point', base: c,
    preview: (q) => [{ type: 'line', a: c, b: a }, { type: 'line', a: c, b }, { type: 'circle', c, r: Math.max(1e-3, Math.hypot(q.x - c.x, q.y - c.y)) }],
    point: (at) => addKind('angular', { c: pair(c), a: pair(a), b: pair(b), at: pair(at) }, again),
  };
}
/** DIMRADIUS / DIMDIAMETER: a drafted circle or arc (it follows and drives it), or its centre and a point on it [Points]; then where the text goes. */
/** A radius's or a diameter's circle given (a drafted one, or its centre and a point): where the text goes. */
function roundPlace(kind: 'radial' | 'diameter', args: Record<string, unknown>, centre: Vec2, again?: Again): Step {
  return {
    prompt: 'Where the text goes', want: 'point', base: centre,
    preview: (q) => [{ type: 'line', a: centre, b: q }],
    point: (at) => addKind(kind, { ...args, at: pair(at) }, again),
  };
}
function roundCommand(kind: 'radial' | 'diameter', again?: Again): Step {
  const place = (args: Record<string, unknown>, centre: Vec2): Step => roundPlace(kind, args, centre, again);
  return {
    prompt: `Pick a drafted circle or arc [Points]`, want: 'pick',
    pick: (hit) => (hit.shape.type === 'circle' || hit.shape.type === 'arc' ? place({ shape: hit.id }, hit.shape.c) : (cadLog('Pick a circle or an arc.'), roundCommand(kind, again))),
    keywords: {
      P: () => ({
        prompt: 'The centre', want: 'point',
        point: (c) => ({ prompt: 'A point on the circle', want: 'point', base: c, preview: (q) => [{ type: 'circle', c, r: Math.max(1e-3, Math.hypot(q.x - c.x, q.y - c.y)) }], point: (a) => place({ c: pair(c), a: pair(a) }, c) }),
      }),
    },
  };
}
/** DIMARC: a drafted arc, then where the dimension arc goes. */
function arcLengthCommand(again?: Again): Step {
  return {
    prompt: 'Pick a drafted arc', want: 'pick',
    pick: (hit) => (hit.shape.type === 'arc' ? arcLengthPlace(hit.id, hit.shape.c, again) : (cadLog('Pick an arc.'), arcLengthCommand(again))),
  };
}
/** An arc's length: where the dimension arc goes. */
function arcLengthPlace(id: string, centre: Vec2, again?: Again): Step {
  return { prompt: 'Where the dimension goes', want: 'point', base: centre, point: (at: Vec2) => addKind('arc', { shape: id, at: pair(at) }, again) };
}
/** DIMSLOPE: two points on the sloped line [Percent/Degrees/Ratio/Auto], then a point beside it. */
function slopeCommand(again?: Again): Step {
  let format = 'auto';
  const kw = (next: () => Step) => ({ P: () => { format = '%'; return next(); }, D: () => { format = 'deg'; return next(); }, R: () => { format = 'ratio'; return next(); }, A: () => { format = 'auto'; return next(); } });
  const first = (): Step => ({
    prompt: `First point on the slope [Percent/Degrees/Ratio/Auto: ${format}]`, want: 'point', keywords: kw(() => first()),
    point: (a) => ({
      prompt: 'Second point on it', want: 'point', base: a, preview: (q) => [{ type: 'line', a, b: q }],
      point: (b) => addKind('slope', { a: pair(a), b: pair(b), at: pair({ x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 }), format }, again),
    }),
  });
  return first();
}
/** DIMLEVEL: the point, then the side the text goes; a typed value is the level itself (in a plan: else the storey's). */
function levelCommand(again?: Again): Step {
  return { prompt: 'The point whose level is written', want: 'point', point: (a) => levelFrom(a, again) };
}
/** A level's point given: which side its text goes (a typed value is the level itself). */
function levelFrom(a: Vec2, again?: Again): Step {
  let z: number | null = null;
  const side = (): Step => ({
    prompt: `Which side the text goes${z != null ? ` (level ${formatLevel(z)})` : ' (type a level to write it)'}`, want: 'point', base: a,
    value: (v) => { z = v; return side(); },
    point: (at) => addKind('level', { a: pair(a), at: pair(at), ...(z != null ? { z } : {}) }, again),
  });
  return side();
}
/** DIMORDINATE: the point, then where its leader ends [X/Y: which coordinate; Origin: set it]. */
const ordinate = { origin: { x: 0, y: 0 } as Vec2 };
function ordinateCommand(again?: Again): Step {
  let axis: 'x' | 'y' = 'x';
  const step = (): Step => ({
    prompt: `The point [X/Y: ${axis}; Origin at ${formatLength(ordinate.origin.x)}, ${formatLength(ordinate.origin.y)}]`, want: 'point',
    keywords: { X: () => { axis = 'x'; return step(); }, Y: () => { axis = 'y'; return step(); }, O: () => ({ prompt: 'The origin', want: 'point', point: (o) => { ordinate.origin = o; return step(); } }) },
    point: (a) => ({ prompt: 'Where the leader ends', want: 'point', base: a, preview: (q) => [{ type: 'line', a, b: q }], point: (at) => addKind('ordinate', { a: pair(a), at: pair(at), axis, o: pair(ordinate.origin) }, again) }),
  });
  return step();
}
registerCommand({ names: ['DIMANGULAR', 'DAN'], label: 'Angular dimension', start: () => angularCommand() });
registerCommand({ names: ['DIMRADIUS', 'DRA'], label: 'Radius', start: () => roundCommand('radial') });
registerCommand({ names: ['DIMDIAMETER', 'DDI'], label: 'Diameter', start: () => roundCommand('diameter') });
registerCommand({ names: ['DIMARC', 'DAR'], label: 'Arc length', start: () => arcLengthCommand() });
registerCommand({ names: ['DIMSLOPE', 'DSL'], label: 'Slope', start: () => slopeCommand() });
registerCommand({ names: ['DIMLEVEL', 'DLV'], label: 'Level', start: () => levelCommand() });
registerCommand({ names: ['DIMORDINATE', 'DOR'], label: 'Ordinate', start: () => ordinateCommand() });

/**
 * DIMCOORD (decision 447): a spot coordinate on a plan, the point then where its leader ends [Map/Project/Internal:
 * what it reads]. Map by default when the project is tied to the map (eastings and northings through the survey
 * point, turned to true north), else the project base point's X and Y; worked out again whenever the points move.
 */
function coordinateCommand(again?: Again): Step | null {
  let system: 'map' | 'project' | 'internal' = surveyPoint(useLocation.getState().loc) ? 'map' : 'project';
  const names = { map: 'map E, N', project: 'base point X, Y', internal: 'plan origin X, Y' };
  const step = (): Step => ({
    prompt: `The point [Map/Project/Internal: ${names[system]}]`, want: 'point',
    keywords: {
      M: () => { if (surveyPoint(useLocation.getState().loc)) system = 'map'; else cadLog('The project has no survey point: Manage → Location ties it to the map.'); return step(); },
      P: () => { system = 'project'; return step(); },
      I: () => { system = 'internal'; return step(); },
    },
    point: (a) => ({ prompt: 'Where the leader ends', want: 'point', base: a, preview: (q) => [{ type: 'line', a, b: q }], point: (at) => addKind('coordinate', { a: pair(a), at: pair(at), system }, again) }),
  });
  if (useUi.getState().view !== 'plan') { cadLog('A spot coordinate is written on a plan: open one.'); return null; }
  return step();
}
registerCommand({ names: ['DIMCOORD', 'DCO'], label: 'Spot coordinate', start: () => coordinateCommand() });

// ─── The one Dimension tool (S9): the kind from what is clicked, the rest in its bar ───

/** A drafted shape's straight piece under a point: a line, or a polyline's side nearest it. */
export function segmentAt(shape: Shape, p: Vec2): { a: Vec2; b: Vec2 } | null {
  if (shape.type === 'line') return { a: shape.a, b: shape.b };
  if (shape.type !== 'polyline' || shape.pts.length < 2) return null;
  const n = shape.pts.length, sides = shape.closed ? n : n - 1;
  let best: { a: Vec2; b: Vec2 } | null = null, bd = Infinity;
  for (let i = 0; i < sides; i++) {
    const a = shape.pts[i], b = shape.pts[(i + 1) % n];
    const dx = b.x - a.x, dy = b.y - a.y, l2 = dx * dx + dy * dy || 1;
    const t = Math.max(0, Math.min(1, ((p.x - a.x) * dx + (p.y - a.y) * dy) / l2));
    const d = Math.hypot(a.x + dx * t - p.x, a.y + dy * t - p.y);
    if (d < bd) { bd = d; best = { a, b }; }
  }
  return best;
}

/** Where two lines (each through two points) cross; null when they are parallel. */
export function crossing(a1: Vec2, b1: Vec2, a2: Vec2, b2: Vec2): Vec2 | null {
  const d1 = { x: b1.x - a1.x, y: b1.y - a1.y }, d2 = { x: b2.x - a2.x, y: b2.y - a2.y };
  const den = d1.x * d2.y - d1.y * d2.x;
  if (Math.abs(den) < 1e-9 * (Math.hypot(d1.x, d1.y) * Math.hypot(d2.x, d2.y) || 1)) return null;
  const t = ((a2.x - a1.x) * d2.y - (a2.y - a1.y) * d2.x) / den;
  return { x: a1.x + d1.x * t, y: a1.y + d1.y * t };
}

/** A point on a side of an angle at `c`: the one clicked on it, or, clicked on the vertex, the side's end farther from it. */
export function sidePoint(c: Vec2, seg: { a: Vec2; b: Vec2 }, clicked: Vec2, tol: number): Vec2 {
  if (Math.hypot(clicked.x - c.x, clicked.y - c.y) > tol) return clicked;
  return Math.hypot(seg.a.x - c.x, seg.a.y - c.y) >= Math.hypot(seg.b.x - c.x, seg.b.y - c.y) ? seg.a : seg.b;
}

/** Whether the point clicked came from an object snap (an end, a middle, a centre, a crossing…), not from a bare place on a shape. */
const snappedClick = (): boolean => { const aim = useCad.getState().aim; return aim?.kind === 'point' && !!aim.mode && aim.mode !== 'nearest'; };

/**
 * A circle or an arc the click snapped to (its centre, a quadrant, a point on it): the smart tool takes the curve itself, as a
 * hover over a circle does in CAD (a dimension from a centre is the Aligned kind's).
 */
function roundSnapped(): { id: string; shape: Shape } | null {
  const aim = useCad.getState().aim;
  if (!aim?.shapeId || aim.kind !== 'point' || !aim.mode || !['center', 'quadrant', 'nearest', 'perpendicular'].includes(aim.mode)) return null;
  const shape = cadHost()?.shapeOf(aim.shapeId);
  return shape && (shape.type === 'circle' || shape.type === 'arc') ? { id: aim.shapeId, shape } : null;
}

/**
 * DIMENSION, smart: a point (snapped, or on nothing drafted) starts an aligned or linear dimension, as the bar says; a drafted line
 * (or a polyline's side) clicked away from its snaps is measured end to end, and a second line clicked next makes the angle
 * between them instead; a circle or an arc its radius, diameter or arc length, as the bar says; a level's line clicked in a
 * section or an elevation its spot elevation (audit §17 leftover), as Enter after the first point writes that point's level.
 * Each dimension made, it asks for the next one.
 */
function smartFirst(): Step {
  useDimTool.setState({ orient: null, forced: false, count: 0 });
  const linear = () => useSmartDim.getState().linear;
  return {
    prompt: `A point, a drafted line, circle or arc [Chain/Baseline/Single: ${stringMode()}]`, want: 'point',
    keywords: { ...modeWords(smartFirst), ...kindWords() }, highlight: holdHighlight(),
    point: (p) => {
      const hit = roundSnapped() ?? (snappedClick() ? null : cadHost()?.pickDraft(p) ?? null);
      if (hit && (hit.shape.type === 'circle' || hit.shape.type === 'arc')) {
        const as = useSmartDim.getState().roundAs;
        if (as === 'arc' && hit.shape.type === 'arc') return arcLengthPlace(hit.id, hit.shape.c, smartFirst);
        return roundPlace(as === 'diameter' ? 'diameter' : 'radial', { shape: hit.id }, hit.shape.c, smartFirst);
      }
      const seg = hit ? segmentAt(hit.shape, p) : null;
      if (seg) return smartLine(seg, p, linear());
      // A level's line clicked in a section or an elevation (no object snap, nothing drafted there): its spot elevation.
      const level = !hit && !snappedClick() && cadHost()?.isPlan?.() === false ? cadHost()?.pickLevel?.(p) ?? null : null;
      if (level) return levelFrom({ x: p.x, y: level.y }, smartFirst);
      const q = hold(p);
      return dimFrom(q, linear(), smartFirst, () => levelFrom(q, smartFirst));
    },
  };
}

/** A line picked: where its dimension line goes, or a second line for the angle between them. */
function smartLine(seg: { a: Vec2; b: Vec2 }, clicked: Vec2, linear: boolean): Step {
  const plain = dimLine(seg.a, seg.b, linear, smartFirst);
  return {
    ...plain,
    prompt: 'Where the dimension line goes, or a second line for the angle',
    point: (q) => {
      const hit = snappedClick() ? null : cadHost()?.pickDraft(q) ?? null;
      const other = hit ? segmentAt(hit.shape, q) : null;
      const c = other && !(isSamePoint(other.a, seg.a, 1e-9) && isSamePoint(other.b, seg.b, 1e-9)) ? crossing(seg.a, seg.b, other.a, other.b) : null;
      if (other && c) return angleArc(c, sidePoint(c, seg, clicked, clickTol()), sidePoint(c, other, q, clickTol()), smartFirst);
      return plain.point!(q);
    },
  };
}

/** The kinds typed at the first point: the tool goes on in that kind. */
function kindWords(): Record<string, () => Step | null> {
  const words: Record<string, DimKind> = {
    AL: 'aligned', ALIGNED: 'aligned', LI: 'linear', LINEAR: 'linear', AN: 'angular', ANGLE: 'angular', RA: 'radial', RADIUS: 'radial',
    DI: 'diameter', DIAMETER: 'diameter', AR: 'arc', ARC: 'arc', OR: 'ordinate', ORDINATE: 'ordinate', SL: 'slope', SLOPE: 'slope',
    LE: 'level', LEVEL: 'level', CO: 'coordinate', COORDINATE: 'coordinate', SM: 'smart', SMART: 'smart',
  };
  return Object.fromEntries(Object.entries(words).map(([w, k]) => [w, () => { useSmartDim.setState({ kind: k }); return dimensionStart(); }]));
}

/** DIMENSION at the bar's kind: smart, or one kind's own steps, each asking for the next once made. */
function dimensionStart(): Step | null {
  const kind = useSmartDim.getState().kind;
  const again = () => dimensionStart();
  const words = { ...kindWords() };
  const withWords = (st: Step | null): Step | null => (st ? { ...st, keywords: { ...words, ...(st.keywords ?? {}) } } : st);
  switch (kind) {
    case 'smart': return smartFirst();
    case 'aligned': case 'linear': {
      const first = (): Step => {
        useDimTool.setState({ orient: null, forced: false, count: 0 });
        return { prompt: `First point [Chain/Baseline/Single: ${stringMode()}]`, want: 'point', keywords: { ...words, ...modeWords(first) }, highlight: holdHighlight(), point: (a) => dimFrom(hold(a), kind === 'linear', first) };
      };
      return first();
    }
    case 'angular': return withWords(angularCommand(again));
    case 'radial': case 'diameter': return withWords(roundCommand(kind, again));
    case 'arc': return withWords(arcLengthCommand(again));
    case 'slope': return withWords(slopeCommand(again));
    case 'level': return withWords(levelCommand(again));
    case 'ordinate': return withWords(ordinateCommand(again));
    case 'coordinate': return withWords(coordinateCommand(again));
  }
}
registerCommand({ names: ['DIMENSION', 'DIM'], label: 'Dimension', start: dimensionStart, options: SmartDimensionOptions });

// ─── Linework (LW…): the view's generated lines hidden, shown or restyled, joined at corners ───

type LwMode = { action: 'hide' | 'show' | 'style'; style?: { pen?: number; color?: string; pattern?: string } };
const LW_STYLES: Record<string, LwMode> = {
  INVISIBLE: { action: 'hide' }, SHOW: { action: 'show' },
  THIN: { action: 'style', style: { pen: 1, pattern: 'solid' } }, MEDIUM: { action: 'style', style: { pen: 3, pattern: 'solid' } }, WIDE: { action: 'style', style: { pen: 5, pattern: 'solid' } },
  HIDDEN: { action: 'style', style: { pattern: 'hidden' } }, OVERHEAD: { action: 'style', style: { pattern: 'dashed' } },
  BEYOND: { action: 'style', style: { pen: 1, color: '#9ca3af' } }, CENTER: { action: 'style', style: { pattern: 'center' } }, DOTTED: { action: 'style', style: { pattern: 'dotted' } },
};
let lwMode = 'INVISIBLE';
let lwPen: number | null = null;

function lineworkStep(): Step {
  const mode = (): LwMode => (lwPen != null ? { action: 'style', style: { pen: lwPen } } : LW_STYLES[lwMode]);
  const step = (): Step => ({
    prompt: `Click the edges [${lwPen != null ? `pen ${lwPen}` : lwMode}: ${Object.keys(LW_STYLES).join('/')}; a number: a pen]`, want: 'select',
    keywords: Object.fromEntries(Object.keys(LW_STYLES).map((k) => [k, () => { lwMode = k; lwPen = null; return step(); }])),
    value: (n) => { if (n >= 1 && n <= 16) lwPen = Math.round(n); return step(); },
    point: async (p) => {
      const id = await frontView();
      if (id && id !== '3d') await execute('view.linework', { id, at: [p.x, p.y], ...mode() });
      return step();
    },
    enter: () => null,
  });
  return step();
}

function lineworkCorner(mode: 'join' | 'trim' | 'extend'): Step {
  const first = (): Step => ({
    prompt: mode === 'join' ? 'First edge' : mode === 'trim' ? 'The edge to cut at' : 'The edge to extend to', want: 'select',
    point: (a) => ({
      prompt: mode === 'join' ? 'Second edge' : mode === 'trim' ? 'The edge to cut (the side clicked goes)' : 'The edge to extend', want: 'select',
      point: async (b) => {
        const id = await frontView();
        if (id && id !== '3d') await execute('view.lineworkCorner', { id, first: [a.x, a.y], second: [b.x, b.y], mode });
        return first();
      },
    }),
    enter: () => null,
  });
  return first();
}

function lineworkReset(): Step {
  const step = (): Step => ({
    prompt: 'Click an edge to give it back its own lines [ALL: the whole view; ORPHANS: the edits that lost their edge]', want: 'select',
    keywords: {
      ALL: async () => { const id = await frontView(); if (id && id !== '3d') await execute('view.lineworkReset', { id, all: true }); return null; },
      ORPHANS: async () => { const id = await frontView(); if (id && id !== '3d') await execute('view.lineworkReset', { id, orphans: true }); return null; },
    },
    point: async (p) => { const id = await frontView(); if (id && id !== '3d') await execute('view.lineworkReset', { id, at: [p.x, p.y] }); return step(); },
    enter: () => null,
  });
  return step();
}

/**
 * JOIN: lines, arcs and open polylines welded end to end into polylines, arcs kept as arc sides; a chain that comes back closes.
 * Ends meet within the tolerance typed in the command bar or while selecting (decision 998, stage 3), else the engine's default
 * (0.5 mm, less for tiny pieces).
 */
registerCommand({ names: ['JOIN', 'J'], label: 'Join', options: JoinOptions, start: () => withSelection(async (ids) => {
  const tolerance = currentJoinTolerance();
  const r = await execute('drafting.join', { ids, ...(tolerance != null ? { tolerance } : {}) }) as { joined?: number; pieces?: number; tolerance?: number } | null;
  const within = r?.tolerance != null ? ` (${lengthText(r.tolerance)})` : '';
  cadLog(r?.joined ? `${r.joined} polyline${r.joined === 1 ? '' : 's'} from ${r.pieces} pieces${within}.` : `Nothing met end to end${within}.`);
  return null;
}, () => ({
  prompt: tp('Select the pieces to join (tolerance {0}; type a length to change it, 0 for the default), Enter to join', useJoinTolerance.getState().text.trim() || t('auto')),
  value: (v: number) => { setJoinTolerance(v); },
})) });

/** EXPLODE: polylines and rectangles split into lines (an arc side into its arc), the way back from JOIN; circles, arcs, hatches and dimensions stay (report #121). */
registerCommand({ names: ['EXPLODE', 'X'], label: 'Explode', start: () => withSelection(async (ids) => {
  // Placed parts selected alone: EXPLODEPART's work (Studio), the drafts' explode is unchanged.
  if (explodePlacedParts.run?.(ids)) return null;
  const r = await execute('drafting.explode', { ids }) as { exploded?: number; pieces?: number; kept?: number } | null;
  if (r) cadLog(`${r.exploded} shape${r.exploded === 1 ? '' : 's'} into ${r.pieces} lines and arcs${r.kept ? ` (${r.kept} left as they are)` : ''}.`);
  return null;
}) });

registerCommand({ names: ['LINEWORK', 'LW'], label: 'Linework', start: lineworkStep });
registerCommand({ names: ['LWJOIN', 'LWJ'], label: 'Linework join', start: () => lineworkCorner('join') });
registerCommand({ names: ['LWTRIM', 'LWTR'], label: 'Linework trim', start: () => lineworkCorner('trim') });
registerCommand({ names: ['LWEXTEND', 'LWEX'], label: 'Linework extend', start: () => lineworkCorner('extend') });
registerCommand({ names: ['LWRESET', 'LWR'], label: 'Linework reset', start: lineworkReset });

/** A CAD command started from the ribbon, as if typed. */
const cad = (id: string, label: string, icon: ToolDef['icon'], command: string, tooltip?: string): ToolDef => ({ id: `cad.${id}`, label, icon, ...(tooltip ? { tooltip } : {}), run: () => void startCommand(command) });

/**
 * A polyline with arc sides' grips (forum topic 344, decision 998): its vertices (the arcs on either side keep their bulge, so
 * they follow; Ctrl/⌘ takes one out, the side left straight) and each side's middle: a straight side pushed square to itself, an
 * arc side's middle dragged to bend it more or less (or the other way); Ctrl/⌘ on a middle adds a vertex there (an arc halved).
 */
/** Stretch (decision 1370): a polyline's or a spline's points inside the window moved together, its bends kept. */
function pointsStretch(s: Extract<Shape, { pts: Vec2[] }>, save: (next: Shape) => GripStep): NonNullable<Grip['stretch']> {
  return { set: 'pts', move: (keys, by) => save({ ...s, pts: s.pts.map((q, i) => (keys.includes(`p${i}`) ? { x: q.x + by.x, y: q.y + by.y } : q)) } as Shape) };
}

function bentGrips(s: Extract<Shape, { type: 'polyline' }>, save: (next: Shape) => GripStep): Grip[] {
  const n = s.pts.length;
  const bulges = s.pts.map((_, i) => bulgeOf(s, i));
  const out: Grip[] = s.pts.map((q, i) => ({
    key: `p${i}`, kind: 'vertex' as const, at: q, stretch: pointsStretch(s, save),
    step: (p: Vec2, mods?: { ctrl?: boolean }) => save(movePolylineVertex(s, i, p, !!mods?.ctrl)),
    ...(roundAt(s, i) ?? (s.closed ? {} : keepLine(alongOfChain(s.pts, i)))),
    remove: () => {
      if (n <= 2) return null;
      const next = bulges.slice();
      next[(i - 1 + n) % n] = 0;
      next.splice(i, 1);
      return save({ ...s, pts: s.pts.filter((_, j) => j !== i), bulges: next });
    },
  }));
  for (let i = 0; i < sideCount(s); i++) {
    const a = s.pts[i], b = s.pts[(i + 1) % n], bulge = bulges[i], m = sideMiddle(a, b, bulge);
    const len = Math.hypot(b.x - a.x, b.y - a.y) || 1, left = { x: -(b.y - a.y) / len, y: (b.x - a.x) / len };
    const bent = Math.abs(bulge) > 1e-12;
    out.push({
      key: `e${i}`, kind: 'edgeMid', at: m,
      ...(bent ? { title: 'Drag: the arc side through the point, its ends staying' } : {}),
      step: (p: Vec2) => {
        if (bent) {
          // The arc through the side's ends and the point dragged to (issue #189, decision 1132: CAD's three-point arc); straight
          // when the three fall on a line.
          const next = bulges.slice();
          next[i] = bulgeThrough(a, p, b) ?? 0;
          return save({ ...s, bulges: next });
        }
        // The straight side moved parallel to itself.
        const d = (p.x - m.x) * left.x + (p.y - m.y) * left.y;
        return save({ ...s, pts: s.pts.map((x, j) => (j === i || j === (i + 1) % n ? { x: x.x + left.x * d, y: x.y + left.y * d } : x)) });
      },
      insert: () => {
        const next = bulges.slice();
        // An arc halved: each half turns half as far, tan(θ/8) from tan(θ/4).
        const half = bent ? bulge / (1 + Math.sqrt(1 + bulge * bulge)) : 0;
        next.splice(i + 1, 0, half);
        next[i] = half;
        return save({ ...s, pts: [...s.pts.slice(0, i + 1), m, ...s.pts.slice(i + 1)], bulges: next });
      },
    });
  }
  return out;
}

/**
 * A drafted shape's grips, drawn in the view it is on: a line's ends and
 * middle; a polyline's vertices and edge middles (Ctrl/⌘ inserts or removes a
 * vertex); a circle's centre and quadrants; an arc's centre, ends and middle.
 */
/** A drafted hatch's or a filled shape's pattern origin, as a grip (in-app report #221, decision 1053). */
const originGrips = (node: NodeDto): Grip[] => { const g = hatchOriginGrip(node); return g ? [g] : []; };

function draftGrips(node: NodeDto): Grip[] {
  if (node.props.predefinedType !== 'DRAFT' || !node.props.shape) return [];
  const s = fromJson(node.props.shape as Record<string, unknown>);
  if (!s) return [];
  const view = typeof node.props.viewId === 'string' ? node.props.viewId : undefined;
  // A component's detail drawn here: its points as this view draws them, which the engine takes back to its own (forum #224).
  const save = (next: Shape): GripStep => ({ command: 'drafting.updateDraft', args: { id: node.id, shape: toJson(next), ...(typeof node.props.detailSet === 'string' && view ? { viewId: view } : {}) } });
  const on = (r: number, t: number): Vec2 => (s.type === 'arc' || s.type === 'circle' ? { x: s.c.x + Math.cos(t) * r, y: s.c.y + Math.sin(t) * r } : { x: 0, y: 0 });
  const grips: Grip[] = (() => {
    switch (s.type) {
      case 'line': {
        const mid = { x: (s.a.x + s.b.x) / 2, y: (s.a.y + s.b.y) / 2 };
        return [
          { key: 'start', kind: 'end', at: s.a, step: (to: Vec2) => save({ ...s, a: to }), ...keepLine(alongOf(s.b, s.a)) },
          { key: 'end', kind: 'end', at: s.b, step: (to: Vec2) => save({ ...s, b: to }), ...keepLine(alongOf(s.a, s.b)) },
          {
            key: 'arc', kind: 'radius', at: mid, title: 'Drag to curve into a 3-point arc',
            step: (to: Vec2) => {
              const a = arcThrough(s.a, to, s.b);
              return a ? save(a) : save(s);
            },
          },
        ];
      }
      case 'polyline': {
        // Make arc / Make straight on a side, fillet and chamfer on a corner (decision 998, stage 3); a component's detail drawn
        // here (its points this view's, not its own) only bends.
        const extras = (g: Grip[]) => {
          // Hide edge / Show edge on each side's middle grip (in-app report #226, decision 1124).
          const out = withEdgeVisibility(withBendsAndCorners(g, s, node.id, save), node);
          return typeof node.props.detailSet === 'string' ? out.map((x) => (x.corner ? { ...x, corner: undefined } : x)) : out;
        };
        if (hasArcs(s)) return extras(bentGrips(s, save));
        if (s.closed && s.pts.length >= 3) return extras(outlineGrips({ pts: s.pts }, (o) => save({ ...s, pts: o.pts })));
        const out: Grip[] = s.pts.map((q, i) => ({
          key: `p${i}`, kind: 'vertex' as const, at: q, stretch: pointsStretch(s, save),
          step: (p: Vec2) => save({ ...s, pts: s.pts.map((x, j) => (j === i ? p : x)) }),
          ...keepLine(alongOfChain(s.pts, i)),
          remove: () => (s.pts.length > 2 ? save({ ...s, pts: s.pts.filter((_, j) => j !== i) }) : null),
        }));
        for (let i = 0; i + 1 < s.pts.length; i++) {
          const a = s.pts[i], b = s.pts[i + 1], m = { x: (a.x + b.x) / 2, y: (a.y + b.y) / 2 };
          out.push({
            key: `e${i}`, kind: 'edgeMid', at: m,
            // The segment moved parallel to itself.
            step: (p: Vec2) => {
              const len = Math.hypot(b.x - a.x, b.y - a.y) || 1, n = { x: -(b.y - a.y) / len, y: (b.x - a.x) / len };
              const d = (p.x - m.x) * n.x + (p.y - m.y) * n.y;
              return save({ ...s, pts: s.pts.map((x, j) => (j === i || j === i + 1 ? { x: x.x + n.x * d, y: x.y + n.y * d } : x)) });
            },
            insert: () => save({ ...s, pts: [...s.pts.slice(0, i + 1), m, ...s.pts.slice(i + 1)] }),
          });
        }
        return extras(out);
      }
      case 'spline':
        // Every point drags alone; the curve between follows (decision 1104).
        return s.pts.map((q, i) => ({
          key: `p${i}`, kind: 'vertex' as const, at: q, stretch: pointsStretch(s, save),
          step: (p: Vec2) => save({ ...s, pts: s.pts.map((x, j) => (j === i ? p : x)) }),
          remove: () => (s.pts.length > (s.closed ? 3 : 2) ? save({ ...s, pts: s.pts.filter((_, j) => j !== i) }) : null),
        }));
      case 'circle': {
        const norm = (a: number) => ((a % (2 * Math.PI)) + 2 * Math.PI) % (2 * Math.PI);
        const angle = (p: Vec2) => norm(Math.atan2(p.y - s.c.y, p.x - s.c.x));
        const rp = on(s.r, Math.PI / 4);
        return [
          { key: 'c', kind: 'centre', at: s.c, title: 'Circle centre: drag to move', step: (p: Vec2) => save({ ...s, c: p }) },
          { key: 'rp', kind: 'radius', at: rp, center: s.c, title: 'Drag to adjust radius (or type radius)', step: (p: Vec2) => save({ ...s, r: Math.max(1e-3, Math.hypot(p.x - s.c.x, p.y - s.c.y)) }) },
          ...keyPoints(s).quadrants.map((q, i) => {
            const qAng = (i * Math.PI) / 2;
            return {
              key: `q${i}`, kind: 'end' as const, at: q, center: s.c, stretch: false as const,
              title: 'Drag along circle (CCW or CW) to open into an arc, or radially to change radius',
              step: (p: Vec2) => {
                const pa = angle(p);
                let diff = pa - qAng;
                while (diff > Math.PI) diff -= 2 * Math.PI;
                while (diff < -Math.PI) diff += 2 * Math.PI;
                if (Math.abs(diff) <= 0.05) return save({ ...s, r: Math.max(1e-3, Math.hypot(p.x - s.c.x, p.y - s.c.y)) });
                // Dragging CCW opens gap [qAng, pa] -> arc from pa to qAng; dragging CW opens gap [pa, qAng] -> arc from qAng to pa.
                return save({
                  type: 'arc',
                  c: s.c, r: s.r,
                  start: diff > 0 ? pa : qAng,
                  end: diff > 0 ? qAng : pa,
                });
              },
            };
          }),
        ];
      }
      case 'arc': {
        const sweep = (((s.end - s.start) % (2 * Math.PI)) + 2 * Math.PI) % (2 * Math.PI);
        const mid = s.start + sweep / 2;
        const angle = (p: Vec2) => Math.atan2(p.y - s.c.y, p.x - s.c.x);
        const startPt = on(s.r, s.start), endPt = on(s.r, s.end), midPt = on(s.r, mid);
        // Closing into a circle when an end is dragged onto the other: within 5 cm (3.5 % of the radius on a large arc), never more
        // than a third of how far apart the ends are now, so a small arc's short drags stay arcs.
        const closeTol = Math.min(Math.max(0.05, s.r * 0.035), Math.hypot(endPt.x - startPt.x, endPt.y - startPt.y) / 3);
        const round = { c: s.c, r: s.r };
        // On its own circle (Ctrl/⌘ held, or the Extension snap on its circle): the radius kept, only the angle at that end changes.
        const onCircle = (p: Vec2) => Math.abs(Math.hypot(p.x - s.c.x, p.y - s.c.y) - s.r) <= 1e-6 * Math.max(1, s.r);
        // The arc through three points, a line when they fall on one (issue #189, decision 1132: CAD's three-point arc).
        const through = (a: Vec2, m: Vec2, b: Vec2): GripStep => save(arcThrough(a, m, b) ?? { type: 'line', a, b });
        const endGrip = (key: 's' | 'e', at: Vec2, other: Vec2): Grip => ({
          key, kind: 'end', at, center: s.c, round,
          title: 'Drag: the arc through its other end and its middle (drag onto the other end for a full circle) · hold Ctrl/⌘ while dragging to keep its radius',
          step: (p: Vec2, mods?: { ctrl?: boolean }) => {
            if (Math.hypot(p.x - other.x, p.y - other.y) <= closeTol) return save({ type: 'circle', c: s.c, r: s.r });
            if (mods?.ctrl || onCircle(p)) return save(key === 's' ? { ...s, start: angle(p) } : { ...s, end: angle(p) });
            return key === 's' ? through(p, midPt, endPt) : through(startPt, midPt, p);
          },
        });
        const radial = { x: Math.cos(mid), y: Math.sin(mid) };
        return [
          { key: 'c', kind: 'centre', at: s.c, title: 'Arc centre: drag to move', step: (p: Vec2) => save({ ...s, c: p }) },
          endGrip('s', startPt, endPt),
          endGrip('e', endPt, startPt),
          {
            key: 'm', kind: 'radius', at: midPt, along: { from: s.c, dir: radial },
            title: 'Drag: the arc through the point, its ends staying · hold Ctrl/⌘ while dragging to keep its centre (the radius changes)',
            step: (p: Vec2, mods?: { ctrl?: boolean }) => (mods?.ctrl
              ? save({ ...s, r: Math.max(1e-3, Math.hypot(p.x - s.c.x, p.y - s.c.y)) })
              : through(startPt, p, endPt)),
          },
        ];
      }
      case 'ellipse': {
        // Its centre moves it; the major axis's ends turn and stretch it; the minor axis's ends set its other semi-axis (audit S4).
        const a = Math.hypot(s.m.x, s.m.y);
        const major = (p: Vec2, sign: number) => ({ ...s, m: { x: (p.x - s.c.x) * sign, y: (p.y - s.c.y) * sign }, ratio: (s.ratio * a) / Math.max(1e-3, Math.hypot(p.x - s.c.x, p.y - s.c.y)) });
        // The ratio may pass 1 (the minor semi-axis longer, decision 1104); the major axis stays where it points.
        const minor = (p: Vec2) => {
          const n = { x: -s.m.y / a, y: s.m.x / a };
          return { ...s, ratio: Math.max(1e-3, Math.abs((p.x - s.c.x) * n.x + (p.y - s.c.y) * n.y) / a) };
        };
        const q = [0, 1, 2, 3].map((k) => ellipseAt(s, (k * Math.PI) / 2));
        return [
          { key: 'c', kind: 'centre', at: s.c, step: (p: Vec2) => save({ ...s, c: p }) },
          { key: 'q0', kind: 'radius', at: q[0], step: (p: Vec2) => save(major(p, 1)) },
          { key: 'q2', kind: 'radius', at: q[2], step: (p: Vec2) => save(major(p, -1)) },
          { key: 'q1', kind: 'radius', at: q[1], step: (p: Vec2) => save(minor(p)) },
          { key: 'q3', kind: 'radius', at: q[3], step: (p: Vec2) => save(minor(p)) },
        ];
      }
    }
  })();
  return grips.map((g) => withSketch(g, node.id, view, s));
}

/**
 * A point grip of a shape in a constrained sketch: dragging it asks the sketch's solver (`studio.dragSketch`, previewed live),
 * so what the constraints tie to the point follows, or the drag is refused with its reason; with Alt held it is Drag free (the
 * constraints in its way dropped and named, decision 3804). The constraints are read when the drag drops, not when the grips are made.
 */
function withSketch(g: Grip, id: string, view: string | undefined, s: Shape): Grip {
  const part = sketchPartOf(s, g.key);
  if (!view || !part || !g.step) return { ...g, view };
  const plain = g.step;
  return {
    ...g, view, sketch: { viewId: view, shape: id, part },
    // Alt held: Drag free (decision 3804), the constraints in the way dropped and named.
    step: (to, mods) => (viewHasConstraints(view) ? { command: 'studio.dragSketch', args: { viewId: view, shape: id, part, to: [to.x, to.y], ...(mods?.alt ? { free: true } : {}) } } : plain(to, mods)),
  };
}

/**
 * A dimension string's grips, like a polyline's: a grip on each measured
 * point (dragged: the point goes there and holds on what it lands on; Ctrl/⌘:
 * taken out, two stay), one in each segment's middle on the dimension line
 * (dragged: the line goes through the point, as at its ends; Ctrl/⌘-drag: a new
 * point where it is dropped; Ctrl/⌘-click: one halfway), and the dimension
 * line's ends (dragged: the line goes through the point). They stand
 * where the view draws the points (on the elements they hold on), else where
 * they were placed.
 */
function dimensionGrips(node: NodeDto, view?: GripView): Grip[] {
  if (node.props.predefinedType !== 'DIMENSION' || node.props.dimKind) return [];
  const data = view?.mark?.data as { points?: unknown[]; line?: unknown[] } | undefined;
  const list = (raw: unknown): Vec2[] => (Array.isArray(raw) ? raw.map(pt).filter((p): p is Vec2 => !!p) : []);
  const stored = Array.isArray(node.props.pts) ? list(node.props.pts) : list([node.props.a, node.props.b]);
  const pts = data?.points && list(data.points).length === stored.length ? list(data.points) : stored;
  if (pts.length < 2) return [];
  const at = pt(node.props.at) ?? pts[0];
  const dir = pt(node.props.dir);
  const u = dir ? unit({ x: 0, y: 0 }, dir) : unit(pts[0], pts[pts.length - 1]);
  const n = { x: -u.y, y: u.x };
  const line = data?.line && list(data.line).length === pts.length ? list(data.line)
    : pts.map((p) => { const o = (at.x - p.x) * n.x + (at.y - p.y) * n.y; return { x: p.x + n.x * o, y: p.y + n.y * o }; });
  const id = node.id;
  // Its line dragged near a parallel dimension's snaps at the stacking distance from it (forum topic 236); Shift: free.
  const stack = {
    constrain: (to: Vec2, free: boolean): Vec2 => (free ? to : stackedAt(useSession.getState().nodes, id, to)?.at ?? to),
    guide: (at: Vec2) => {
      const nodes = useSession.getState().nodes;
      const s = stackedAt(nodes, id, at);
      return s && Math.hypot(s.at.x - at.x, s.at.y - at.y) < 1e-9 ? { ...s.guide, label: `${stackSpacingMm(nodes)} mm` } : null;
    },
  };
  const grips: Grip[] = pts.map((p, i) => ({
    key: `p${i}`, kind: 'vertex' as const, at: p, title: 'Drag: the point moves (and holds on what it lands on); Alt-click or Ctrl/⌘-click: take it out',
    altRemove: true,
    step: (to: Vec2) => ({ command: 'drafting.moveDimensionPoint', args: { id, index: i, point: [to.x, to.y] } }),
    remove: () => (pts.length > 2 ? { command: 'drafting.removeDimensionPoint', args: { id, index: i } } : null),
  }));
  // Each segment drawn its own way (forum topic 415): hidden, half its line off, its arrows; a right-click on its grip.
  const looks = segLooks(node.props.segs, pts.length - 1);
  for (let i = 0; i + 1 < pts.length; i++) {
    const m = { x: (line[i].x + line[i + 1].x) / 2, y: (line[i].y + line[i + 1].y) / 2 };
    const half = { x: (pts[i].x + pts[i + 1].x) / 2, y: (pts[i].y + pts[i + 1].y) / 2 };
    grips.push({
      key: `e${i}`, kind: 'edgeMid', at: m, title: 'Drag: the dimension line goes through the point · Ctrl/⌘-drag: a new point where it is dropped · Ctrl/⌘-click: one halfway · Right-click: hide the segment, its line, its arrows',
      ...stack,
      menu: segmentMenu(id, i, looks),
      step: (to: Vec2) => ({ command: 'drafting.moveDimension', args: { id, at: [to.x, to.y] } }),
      insertAt: (to: Vec2) => ({ command: 'drafting.insertDimensionPoint', args: { id, point: [to.x, to.y] } }),
      insert: () => ({ command: 'drafting.insertDimensionPoint', args: { id, index: i + 1, point: [half.x, half.y] } }),
    });
  }
  // Each segment's value: dragged, it moves off its place (to stand clear of a neighbour's); Ctrl/⌘-click: back on its line.
  const texts = Array.isArray((data as { texts?: unknown[] } | undefined)?.texts) ? ((data as { texts: unknown[] }).texts) : [];
  // A value the engine moved clear of its neighbours (forum #78): dragged, it goes where it is dropped, from where it is shown.
  const autoBy = Array.isArray((data as { textAuto?: unknown[] } | undefined)?.textAuto) ? ((data as { textAuto: unknown[] }).textAuto) : [];
  texts.forEach((raw, i) => {
    const at = pt(raw);
    if (!at) return;
    const auto = pt(autoBy[i]) ?? { x: 0, y: 0 };
    grips.push({
      key: `t${i}`, kind: 'move', at, title: 'Drag: move the value · Ctrl/⌘-click: back on its line',
      step: (to: Vec2) => ({ command: 'drafting.moveDimensionText', args: { id, segment: i, by: [to.x - at.x + auto.x, to.y - at.y + auto.y] } }),
      remove: () => ({ command: 'drafting.moveDimensionText', args: { id, segment: i, reset: true } }),
    });
  });
  // The dimension line's ends: dragged, the line goes through the point.
  const t = line.map((q) => (q.x - line[0].x) * u.x + (q.y - line[0].y) * u.y);
  for (const [key, s] of [['l0', Math.min(...t)], ['l1', Math.max(...t)]] as const) {
    grips.push({
      key, kind: 'end', at: { x: line[0].x + u.x * s, y: line[0].y + u.y * s }, title: 'Drag: the dimension line goes through the point · Ctrl/⌘-click: go on, the next clicks add points beyond it',
      ...stack,
      step: (to: Vec2) => ({ command: 'drafting.moveDimension', args: { id, at: [to.x, to.y] } }),
      extend: () => { select(id); void startCommand('DIMADD'); },
    });
  }
  const viewId = typeof node.props.viewId === 'string' ? node.props.viewId : undefined;
  return grips.map((g) => ({ ...g, view: viewId }));
}

/** An annotation's grips: a drafted shape's, a dimension string's, a tag's. */
/**
 * A note's leader (audit §16 leftovers): a grip on its arrow's tip and on each bend, drawn in the note's view (a sheet's paper
 * too); dragged, the point goes there (`drafting.moveLeaderPoint`, one undo step) and the note stays where it is.
 */
function leaderGrips(node: NodeDto): Grip[] {
  if (node.props.predefinedType !== 'TEXT' || !Array.isArray(node.props.leader)) return [];
  const view = typeof node.props.viewId === 'string' ? node.props.viewId : undefined;
  return (node.props.leader as unknown[]).flatMap((p, index) => {
    if (!Array.isArray(p) || typeof p[0] !== 'number' || typeof p[1] !== 'number') return [];
    const grip: Grip = {
      key: `leader${index}`, kind: index === 0 ? 'end' : 'vertex', at: { x: p[0], y: p[1] }, view,
      title: index === 0 ? "Drag to move the leader's arrow" : 'Drag to move the bend',
      step: (to: Vec2) => ({ command: 'drafting.moveLeaderPoint', args: { id: node.id, index, at: [to.x, to.y] } }),
    };
    return [grip];
  });
}

/**
 * A text's box (forum topic 409): a grip in the middle of each side, from where the engine drew it (its mark's `textBox`);
 * dragged, that side goes there and the lines wrap at the new width, the other side kept (`drafting.setTextWidth`, one step).
 */
function textBoxGrips(node: NodeDto, view?: GripView): Grip[] {
  if (node.props.predefinedType !== 'TEXT' || !node.editable) return [];
  const b = view?.mark?.data?.textBox as { left?: number[]; right?: number[] } | undefined;
  if (!b?.left || !b.right) return [];
  const viewId = typeof node.props.viewId === 'string' ? node.props.viewId : undefined;
  return (['left', 'right'] as const).map((side) => ({
    key: `box-${side}`, kind: 'edgeMid' as const, at: { x: b[side]![0], y: b[side]![1] }, view: viewId,
    title: 'Drag: the box\'s width; its lines wrap in it',
    step: (to: Vec2) => ({ command: 'drafting.setTextWidth', args: { id: node.id, side, to: [to.x, to.y] } }),
  }));
}

const annotationGrips = (node: NodeDto, view?: GripView): Grip[] => [...draftGrips(node), ...originGrips(node), ...leaderGrips(node), ...textBoxGrips(node, view), ...dimensionGrips(node, view), ...tagGrips(node, view), ...tableGrips(node, view), ...keyGrips(node, view)];

/** A grid's axes: each axis's ends and middle (keys "<tag>:start"…), shown when that axis is selected (grid#tag); Shift-dragging an end moves every end lined up with it. */
function gridGrips(node: NodeDto): Grip[] {
  const axes = (node.props.axes as { tag: string; a: number[]; b: number[] }[] | undefined) ?? [];
  return axes.flatMap((ax) => {
    const a = pt(ax.a), b = pt(ax.b);
    if (!a || !b) return [];
    // Shift on an end: every axis end lined up with it moves too (forum topic 421 §5a).
    const own = axisGrips(a, b, (s, e) => ({ command: 'drafting.updateAxis', args: { gridId: node.id, tag: ax.tag, x1: s.x, y1: s.y, x2: e.x, y2: e.y } }));
    return withEndsTogether(own, node.id, ax.tag, () => useUi.getState().selected).map((g) => ({ ...g, key: `${ax.tag}:${g.key}` }));
  });
}
const gridRefs = (node: NodeDto): RefLine[] => ((node.props.axes as { tag: string; a: number[]; b: number[] }[] | undefined) ?? [])
  .flatMap((ax) => { const a = pt(ax.a), b = pt(ax.b); return a && b ? [{ ...axisRef(a, b), tag: ax.tag }] : []; });

/**
 * The one Tag tool (S9): TAG with its source first in its bar (an element, a room, a parameter, a material or layers, a keynote).
 * Tag a parameter (report #64) is its alias set to the parameter source; Door & window tags stays a button (all of a plan at once).
 */
const tagTool = cad('tag', 'Tag', Tag, 'TAG');
const tagParameter: ToolDef = { id: 'drafting.tagParameter', label: 'Tag a parameter', icon: Tag, run: () => { setTagSource('parameter'); void startCommand('TAG'); } };
const tagAliases: ToolDef[] = [tagParameter];
const tagOpeningsTool: ToolDef = { id: 'tagOpenings', label: 'Door & window tags', icon: Tags, run: () => void tagOpenings() };
/**
 * Tag by category (forum topic 367, decision 1189): every element of the ticked categories the view shows, one tag each; in a plan,
 * or in a section or elevation opened as a drawing (materials, decision 1197; rooms in a section, forum topic 634).
 */
const tagByCategoryTool: ToolDef = { id: 'drafting.tagByCategory', label: 'Tag by category…', icon: Tags, run: () => {
  const view = useUi.getState().view;
  if (view !== 'plan' && view !== 'drawing') { notify('Tags by category are placed on a plan, a section or an elevation: open one.'); return; }
  useUi.setState({ dialog: 'tagByCategory' });
} };

/** The draw order of the selected drafting (report #44, decision 339): to the front and back as tools, a step either way and behind the model small. */
const orderTools: ToolDef[] = DRAW_ORDER.map((d) => ({ id: `drafting.order.${d.move}`, label: d.label, icon: d.icon, shortcut: d.shortcut, run: () => void drawOrder(d.move) }));
const orderSteps = pulldownTool('drafting.orderSteps', orderTools[1].label, orderTools[1].icon, [orderTools[1], orderTools[2], orderTools[4]]);
const orderGroup = { label: 'Order', tools: [orderTools[0], orderTools[3]], small: [orderSteps] };

// Forum topic 439, tabs step (docs/plan-ui-consolidation.md T1): variants of one tool under one button; each keeps its id and letters.
const shapeTools = splitTool('drafting.shapeTools', [cad('union', 'Add shapes', SquaresUnite, 'UNION', 'Join closed shapes into one outline'), cad('subtract', 'Subtract shapes', SquaresSubtract, 'SUBTRACT', 'Cut closed shapes out of another'), cad('intersect', 'Intersect shapes', SquaresIntersect, 'INTERSECT'), cad('merge', 'Merge shapes', Combine, 'MERGESHAPES')]);
const curveTools = splitTool('drafting.curveTools', [cad('spline', 'Spline', Spline, 'SPLINE', 'Draw a smooth curve through points'), cad('freehand', 'Freehand', Brush, 'FREEHAND', 'Draw with the mouse without holding a button: click, move, click again; a point is kept every segment length, with smoothing')]);
// A revision cloud and a wipeout (in-app report #310): closed outlines drawn for what they mark or mask, under one button.
const cloudTools = splitTool('drafting.cloudTools', [revisionCloudTool, wipeoutTool]);
const hatchTools = splitTool('drafting.hatchTools', [cad('hatch', 'Hatch', Hash, 'HATCH', 'Fill a closed outline with a hatch pattern or a colour'), cad('hatchDraw', 'Hatch by points', PencilLine, 'HATCHDRAW')]);
const lineworkEdits = pulldownTool('drafting.lineworkEdits', 'Join linework', CornerUpRight, [cad('lwJoin', 'Join linework', CornerUpRight, 'LWJOIN'), cad('lwTrim', 'Trim linework', Scissors, 'LWTRIM'), cad('lwExtend', 'Extend linework', ArrowRightToLine, 'LWEXTEND'), cad('lwReset', 'Reset linework', Eraser, 'LWRESET')]);
const tagTools = pulldownTool('drafting.tagTools', tagOpeningsTool.label, tagOpeningsTool.icon, [tagOpeningsTool, tagByCategoryTool]);

/**
 * An image to trace, or an imported PDF's group, scaled true (decision 371; forum 143): with it selected, two points on it,
 * the distance between them shown as the second is picked and their true distance typed there (or asked for after a click);
 * it grows or shrinks about the first point (scaleImage.ts).
 */
const scaleImage: ToolDef = {
  id: SCALE_IMAGE_TOOL, label: 'Scale image', icon: Ruler,
  gesture: { kind: 'twoPoints', measure: true },
  complete: async ({ points: [a, b], typed }, ctx) => {
    const { nodes, relations } = useSession.getState();
    const id = scaleTarget(useUi.getState().selected, nodes, relations);
    if (!id) { notify('Select the image to scale first.'); return; }
    // Asked only when nothing was typed at the cursor (the AskBox is async; trueDistance stays sync).
    const asked = typed === undefined ? await promptText('Their true distance apart (m)', (Math.hypot(b.x - a.x, b.y - a.y)).toFixed(3)) : null;
    const length = trueDistance(typed, () => asked, (s) => parseLength(s, 'm'));
    if (length == null) return;
    await ctx.execute('drafting.calibrateImage', { id, a: [a.x, a.y], b: [b.x, b.y], length });
    useUi.setState({ tool: null });
  },
};

/**
 * Align image (forum topic 676): the selected image or PDF moved, turned and scaled by two points on it and where each goes
 * (alignImage.ts, the command line's ALIGNIMAGE).
 */
const alignImageTool: ToolDef = {
  id: ALIGN_IMAGE_TOOL, label: 'Align image', icon: ImageUpscale,
  tooltip: 'Move, turn and scale the selected image or PDF by two points on it and where each goes',
  run: () => void startCommand(ALIGN_IMAGE_COMMAND),
};

/** The Dimension tool's kinds as the tools they were (S9): each starts it at its kind; ids, letters, quick slots and My tools keep working. */
const KIND_ICONS: Partial<Record<DimKind, ToolDef['icon']>> = {
  linear: MoveHorizontal, angular: AngleIcon, radial: RadiusIcon, diameter: DiameterIcon, arc: ArcLengthIcon, slope: SlopeIcon, ordinate: OrdinateIcon, coordinate: Crosshair, level: LevelIcon,
};
const kindTool = (kind: DimKind): ToolDef => {
  const k = DIM_KINDS.find((x) => x.kind === kind)!;
  return { id: k.tool!, label: k.label, icon: KIND_ICONS[kind] ?? DimensionIcon, ...(kind === 'level' ? { shortcut: 'LL' } : {}), run: () => startDimension(kind) };
};
/** The short typed command of each kind, shown beside it in the Dimension button's list (the long ones work too). */
const KIND_COMMANDS: Record<string, string> = { aligned: 'DAL', linear: 'DLI', angular: 'DAN', radial: 'DRA', diameter: 'DDI', arc: 'DAR', ordinate: 'DOR', slope: 'DSL', level: 'DLV', coordinate: 'DCO' };
/**
 * The ribbon's Dimension button (in-app report #258): a split button. The main part starts the tool as before (smart, or the kind
 * picked last: the button then shows it); its arrow lists every kind with its typed command, each starting the same tool at it.
 */
const dimensionSmart: ToolDef = {
  id: 'drafting.dimensionSmart', label: 'Dimension', menuLabel: 'Smart', icon: DimensionIcon, command: 'DIM',
  tooltip: 'Dimension. The arrow beside it picks the kind: Aligned, Linear, Angle, Radius, Diameter, Arc length, Ordinate, Slope, Level, Spot coordinate',
  run: () => startDimension('smart'),
};
const dimensionKindItems: ToolDef[] = DIM_KINDS.filter((k) => k.kind !== 'smart').map((k) => ({ ...kindTool(k.kind), command: KIND_COMMANDS[k.kind] }));
const dimension: ToolDef = { ...dimensionSmart, id: 'drafting.dimension', menuLabel: undefined, command: undefined, shortcut: 'DI', items: [dimensionSmart, ...dimensionKindItems], split: true, run: () => pressShown(dimension) };
/** A level mark (Datum → Level): the Dimension tool at its Level kind. */
const levelTool = kindTool('level');
const dimensionAliases: ToolDef[] = DIM_KINDS.filter((k) => k.tool && k.kind !== 'level').map((k) => kindTool(k.kind));
const dimAddTool = cad('dimAdd', 'Add points', ListPlus, 'DIMADD');
const dimDelTool = cad('dimDel', 'Remove points', ListMinus, 'DIMDEL');
// The Dimension tool's bar: the generated strings and a string's points, beside the kinds.
setDimensionExtras([
  { testId: 'rooms', label: 'Rooms', title: 'Room dimensions: strings inside the selected rooms, or every room of the plan (ID)', run: () => void roomDimensions.run?.() },
  { testId: 'exterior', label: 'Exterior', title: 'Exterior dimensions: strings outside the selected walls, or every facade of the plan (ED)', run: () => void exteriorDimensions.run?.() },
  { testId: 'add', label: 'Add points', title: 'Points clicked into a dimension string (DIMADD)', run: () => void startCommand('DIMADD') },
  { testId: 'remove', label: 'Remove points', title: 'Points taken out of a dimension string (DIMDEL)', run: () => void startCommand('DIMDEL') },
  { testId: 'rules', label: 'Rules…', title: 'Dimension rules: the strings of exterior and room dimensions', run: () => useUi.setState({ dialog: 'dimensionRules' }) },
]);

const dimPointTools = pulldownTool('drafting.dimPointTools', dimAddTool.label, dimAddTool.icon, [dimAddTool, dimDelTool]);
const sheetDrawTools = pulldownTool('drafting.sheetDrawTools', annotateSheetTool.label, annotateSheetTool.icon, [annotateSheetTool, legendTool, scaleBarTool, northArrowTool, revisionCloudTool]);

const drafting: LapinModule = {
  id: 'drafting',
  name: 'Drafting',
  summary: 'CAD drawing on views, annotations, grid axes, levels, hatches and sheets.',
  tabs: [
    {
      id: 'draft', label: 'Draft', order: 10,
      // Core's Modify group is this tab's Modify: its Move, Copy… are drawn once, Scale, Array and Erase stay, and the rest of core's (Pin, Match properties, groups) join them.
      include: ['groups'],
      groups: [
        // The whole tab is small buttons (the user: "the buttons can still be smaller"), in columns of three, the most used first (decision 2570); the ribbon with names (Comfortable) brings the first `named` of each group out as named buttons (decision 2780).
        { label: 'Draw', named: 7, tools: [], small: [cad('line', 'Line', Slash, 'LINE', 'Draw a straight line between two points'), cad('pline', 'Polyline', Waypoints, 'PLINE', 'Draw connected line and arc segments as one shape'), curveTools, cad('rect', 'Rectangle', RectangleHorizontal, 'RECTANGLE', 'Draw a rectangle from two opposite corners'), cad('circle', 'Circle', Circle, 'CIRCLE', 'Draw a circle from its centre and radius'), cad('arc', 'Arc', Redo2, 'ARC', 'Draw part of a circle through three points'), cad('ellipse', 'Ellipse', EllipseIcon, 'ELLIPSE', 'Draw an ellipse from its centre and two axes'), cad('polygon', 'Polygon', Hexagon, 'POLYGON', 'Draw a regular polygon from its number of sides, centre and radius, or from one edge'), cloudTools] },
        { label: 'Modify', named: 4, tools: [], small: [cad('move', 'Move', Move, 'MOVE', 'Move the selected shapes to a new place'), cad('copy', 'Copy', Copy, 'COPY', 'Copy the selected shapes to one or more places'), cad('rotate', 'Rotate', RotateCw, 'ROTATEREF', 'Turn the selected shapes around a point'), cad('mirror', 'Mirror', FlipHorizontal2, 'MIRROR', 'Flip the selected shapes across a line'), cad('stretch', 'Stretch', MoveDiagonal2, 'STRETCH', 'Stretch the shapes by the points inside a window'), cad('scale', 'Scale', Scaling, 'SCALE', 'Make the selected shapes larger or smaller around a point'), cad('array', 'Array', Grid3x3, 'ARRAY', 'Repeat the selected shapes in rows and columns or around a point'), cad('erase', 'Erase', Eraser, 'ERASE', 'Delete the selected shapes'), cad('connect', 'Connect', Crosshair, 'CONNECT', 'Bring two lines or walls to where they meet: each is cut back or carried on to the corner (Combine joins them into one polyline)')] },
        { label: 'Edit', named: 4, tools: [], small: [cad('offset', 'Offset', CopyPlus, 'OFFSET', 'Draw a parallel copy of a line or shape at a distance'), cad('trim', 'Trim', Scissors, 'TRIM', 'Cut a line back to where it meets another'), cad('extend', 'Extend', ArrowRightToLine, 'EXTEND', 'Lengthen a line until it meets another'), cad('fillet', 'Fillet', CornerUpRight, 'FILLET', 'Round the corner between two lines'), cad('chamfer', 'Chamfer', CornerUpRight, 'CHAMFER', 'Cut the corner between two lines with a straight edge'), cad('join', 'Join', Link2, 'JOIN', 'Join lines and arcs that touch into one polyline'), cad('explode', 'Explode', Unlink2, 'EXPLODE', 'Break a polyline or a block into its separate lines'), cad('divide', 'Divide', GitCommitHorizontal, 'DIVIDE', 'Place points along a line in equal parts'), cad('measureAlong', 'Measure along', Ruler, 'MEASUREALONG', 'Place points along a line at a set distance')] },
        // Add, Subtract, Intersect and Merge closed shapes, a fill or none (in-app report #234, decision 1194).
        { label: 'Shapes', named: 1, tools: [], small: [shapeTools] },
        { label: 'Fill', named: 1, tools: [], small: [hatchTools, cad('saveHatch', 'Save as hatch pattern', Grid3x3, 'SAVEHATCH', 'Keep the selected lines as a hatch pattern')] },
        { label: 'Symbol', named: 1, tools: [], small: [cad('symbol', 'Symbol', Shapes, 'SYMBOL', 'Place a saved drawing symbol'), cad('saveSymbol', 'Save as symbol', FolderPlus, 'SAVESYMBOL', 'Keep the selected shapes as a symbol to place again')] },
        // Annotate keeps its large Order buttons; here they are small.
        { ...orderGroup, named: 2, tools: [], small: [orderTools[0], orderTools[3], orderSteps] },
        { label: 'Linework', named: 1, tools: [], small: [cad('linework', 'Linework', PenLine, 'LINEWORK', 'Change how a line the view draws of the model is shown'), lineworkEdits] },
        // Drafted lines and shapes made into elements by the modules' converters (docs/plan-user-extensibility.md §7.4–7.5).
        { label: 'Convert', named: 1, tools: [], small: [{ id: 'drafting.convert', label: 'Convert to…', icon: Replace, tooltip: 'Turn drafted lines and shapes into building elements', run: () => void convertSelection() }, { id: 'drafting.convertLayers', label: 'Convert layers…', icon: Layers, tooltip: 'Turn every drafted shape on chosen layers into elements', run: () => void convertLayersInFront() }] },
        { label: 'Layers', named: 1, tools: [], small: [cad('layerVis', 'Layer visibility', Eye, 'LAYERVIS', 'Click an object to hide or lock its whole layer; hovering lights the layer first'), { id: 'drafting.layers', label: 'Layers', icon: Layers, tooltip: 'Set the drafting layers: colour, line type and what is shown', run: () => useUi.setState({ dialog: 'draftLayers' }) }] },
        { label: 'Import', named: 2, tools: [], small: [{ id: 'drafting.importDxf', label: 'Import DXF', icon: FileInput, tooltip: 'Bring a DXF or DWG drawing into this view', run: () => void importDxf() }, { id: 'drafting.importTrace', label: 'PDF or image', icon: ImageIcon, tooltip: 'Place a PDF or an image under the drawing to trace over it', run: () => void importTrace() }, scaleImage, alignImageTool] },
      ],
    },
    {
      id: 'annotate', label: 'Annotate', order: 60,
      groups: [
        // One Dimension tool (S9): the kinds are in its bar, the old buttons its aliases (legacyTools); the generated strings stay beside it.
        { label: 'Dimension', tools: [dimension, roomDimensions, exteriorDimensions],
          // Points clicked into a selected string, as ArchiCAD's Insert dimension point.
          small: [dimensionRulesTool, dimPointTools, { id: 'drafting.tempDimensions', label: 'Temporary dimensions…', icon: Ruler, run: openTempDimProperties }] },
        // A drafting table (issue #71): cells, formulas, merges, on a view or a sheet.
        { label: 'Text', small: [textBox, leaderNote, tagTools], tools: [text, tagTool, tableTool] },
        { label: 'Datum', small: [gridTool, renumberAxesTool, axisStylesTool, newLevelsTool], tools: [
          axis,
          levelTool,
        ] },
        // Symbols of the user's own (docs/plan-user-extensibility.md §3): placed with a ghost (R/Space turns, X and Y flip), made from drafting, managed and edited in Manage → Symbols….
        { label: 'Symbols', tools: [cad('symbol', 'Symbol', Shapes, 'SYMBOL', 'Place a saved drawing symbol'), cad('saveSymbol', 'Save as symbol', FolderPlus, 'SAVESYMBOL', 'Keep the selected shapes as a symbol to place again')], small: [cad('saveHatch', 'Save as hatch pattern', Grid3x3, 'SAVEHATCH', 'Keep the selected lines as a hatch pattern'), { id: 'drafting.symbols', label: 'Symbols…', icon: SymbolsIcon, run: () => openPlaceCatalog('symbols') }] },
        orderGroup,
        // An element's own sheet (decision 581): its views from its own axes, chosen in a dialog with the engine's live preview.
        { label: 'Shop drawings', tools: [{
          id: 'shopDrawing', label: 'Shop drawing', icon: FileImage,
          run: () => {
            if (!drawableElement(useUi.getState().selected, useSession.getState().nodes)) { notify('Select one element of the model to make its shop drawing.'); return; }
            useUi.setState({ dialog: 'shopDrawing' });
          },
        }], small: [{
          // Identical parts share a mark (decision 583): the project's steel parts and every drawn part numbered, marks kept as they were.
          id: 'marks.number', label: 'Number parts', icon: ListOrdered,
          run: () => void execute('marks.number', {}).then(() => notify('The parts are numbered: identical parts share a mark.')),
        }, {
          // Every mark from 1 again, the frozen ones kept (decision 583); the host's alone in a shared session.
          id: 'marks.renumber', label: 'Renumber parts', icon: ListRestart,
          run: () => void renumberParts(),
        }] },
        // Drawing on a sheet itself (decision 620): its paper, a legend of its views, a scale bar, a revision cloud.
        { label: 'Sheets', small: [sheetDrawTools], tools: [{ id: 'sheet', label: 'Sheet', icon: FileText, run: () => void execute('sheet.create', { name: 'Sheet', ...newSheetPaper(useSession.getState().nodes) }).then((r) => { const id = (r as { id?: string } | null)?.id; if (id) useUi.setState({ view: 'sheet', sheetId: id, selection: id, selected: [id] }); }) }, viewBoundary] },
      ],
    },
  ],
  hotbar: [dimension],
  legacyTools: [...dimensionAliases, ...tagAliases, tablePartTool, setNorthTool],
  dialogs: { convertDrafting: ConvertDialog, convertLayers: ConvertLayersDialog, draftLayers: LayersDialog, importDxf: ImportDxfDialog, importTrace: ImportTraceDialog, grid: GridDialog, renumberAxes: RenumberAxesDialog, tagByCategory: TagByCategoryDialog, dimensionRules: DimensionRulesDialog, tableEditor: TableEditor },
  propertySections: [
    // The drafted kinds show their own fields (a line its ends, a circle its radius), so the class's generic ones stay out.
    // Not on a plan region (forum topic 635): its View list moved the region to another plan, where its range was looked for;
    // a region is its plan's, its own section sets its range.
    { id: 'draft', label: 'Drafting', classes: ['IfcAnnotation'], shows: (n) => n.props.predefinedType !== 'PLANREGION', component: DraftSection, replacesFields: draftsFields },
    { id: 'dimension', label: 'Dimension', classes: ['IfcAnnotation'], component: DimensionSection },
    { id: 'symbol', label: 'Symbol', classes: ['IfcAnnotation'], component: SymbolSection },
    { id: 'table', label: 'Table', classes: ['IfcAnnotation'], component: TableSection },
    { id: 'viewBoundary', label: 'View boundary', classes: ['LapinViewBoundary'], component: BoundarySection },
    { id: 'grid', label: 'Axes', classes: ['IfcGrid'], component: GridSection },
    // A numbered part's mark and which way its drawings see it (decision 583).
    { id: 'partMark', label: 'Mark', classes: ['*'], shows: partMarkShows, component: PartMarkSection },
    // An image or an imported PDF's group: scaled to a known distance from its properties too (forum 143).
    { id: 'scaleImage', label: 'Scale', classes: ['LapinViewImage', 'IfcGroup'], shows: scaleImageShows, component: ScaleImageSection },
  ],
  grips: { IfcAnnotation: annotationGrips, IfcGrid: gridGrips, LapinViewBoundary: boundaryGrips },
  // Create similar (CS, the Modify ribbon, the right-click menu; in-app report #235, decision 1196): a drafted shape's command set up
  // like it (layer, role, fill, its own pen), a hatch's HATCH, a text the Text tool in its style, a dimension the Dimension tool at its kind.
  similarFor: (n) => {
    if (n.type !== 'IfcAnnotation') return null;
    const s = draftSimilar(n);
    if (s) return () => { void startSimilar(s); };
    if (n.props.predefinedType === 'TEXT') return () => { similarTextStyle = typeof n.props.textStyle === 'string' ? n.props.textStyle : null; const tool = n.props.width ? textBox : text; if (useCad.getState().step) cancel(true); useUi.setState({ tool: tool.id }); };
    if (n.props.predefinedType === 'DIMENSION') return () => startDimension(DIM_KINDS.some((k) => k.kind === n.props.dimKind) ? n.props.dimKind as DimKind : 'smart');
    return null;
  },
  // A selected grid axis's temporary dimensions to its neighbours (forum #78); a selected chain's to its reference or the chain before (forum #415).
  planOverlays: [GridAxisDims, AngleLockMark, DimGroupDims],
  references: { IfcGrid: gridRefs },
};

export default drafting;
