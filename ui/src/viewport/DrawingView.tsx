/**
 * A section or an elevation: the view's generated drawing, panned and zoomed
 * (wheel, drag). The drawing's x runs along the view, its y up. Drafting
 * works here as in plans: the command line, snaps, ortho and guide lines; a
 * click selects an annotation or a drafted shape, a left drag selects by a
 * box (window to the right, crossing to the left), a middle or right drag pans.
 * A left drag on the selection moves it (decision 453): the model's elements
 * along the view and up by their offset from the level, as MOVE does here.
 * A tool with a gesture (a bar, a stirrup distribution, a section across an element) draws here as in a plan.
 */

import { useEffect, useMemo, useRef, useState } from 'react';
import { useLeanCallback } from '../app/leanCallback';
import { FileText, RotateCw } from 'lucide-react';
import { select, setTool, useUi } from '../app/store';
import { useViewTheme } from '../app/viewTheme';
import { usePaneActive, usePaneField } from '../app/pane';
import { editSequence, execute, onUndone, undo, useSession } from '../engine/session';
import type { Vec2 } from '../platform/module';
import type { NodeDto } from '../engine/protocol';
import { findTool, useToolTick } from '../platform/modules';
import { gestureDoubleClick, gestureKey, repeatsLastPoint, type GestureKeyAction } from './gestureKeys';
import { chainClick, isChain, type ChainRun } from './chainClose';
import { chainBackAction, setChainBackAvailable, trailPush, trailUndone, useChainBack, type TrailEntry } from './chainTrail';
import { completeTool } from './tools';
import { DrawingLayer } from './DrawingLayer';
import { drawsOnDark, useDrawing } from './drawing';
import { underlayViewIdOf } from './storeyPlan';
import { referenceViews, storeysByHeight } from './traceReference';
import { doubleClickEdit } from './doubleClickEdit';
import { pickDrawing, pickDrawingAll } from './drawingPick';
import { openContextMenu } from '../shell/ContextMenu';
import { openContextOrQuad, quadWanted } from '../shell/quad';
import { useHighlight } from '../app/highlight';
import { createSimilarItems, groupItems, letLabelsMoveItems } from '../shell/selectionMenu';
import { shapeOpItems } from '../modules/drafting/shapeBooleans';
import { viewHideItems } from '../shell/viewHideMenu';
import { regionOf, viewSheetItems } from '../shell/browserFind';
import { dimensionItems } from '../modules/drafting/dimensionMenu';
import { menuFor } from './ownMenu';
import { symbolMenuItems } from '../modules/core/symbols/symbolTools';
import { membersOf, pickTarget, shownSelection } from '../platform/groups';
import { pickByMods, pickRegion, wholeOf } from '../platform/assemblies';
import { takesPick, useSelectFilter } from '../app/selectFilter';
import { modsOf, pansIn2d, regionMode, regionSelection, wheelFactor } from '../app/navStyle';
import { clickAddsNow, currentNavStyle, dragMovesNow } from '../app/navStyleStore';
import { clearShown, hiddenInDrawing, publishShown } from './cad/shown';
import { drawOrderItems, isDrafted } from './drawOrder';
import { CadOverlay } from './cad/canvas';
import { Crosshair } from './Crosshair';
import { fromBase, setDatum, useDatum } from './datum';
import { DatumMark } from './DatumMark';
import { snapShapes, useCadCanvas, type Aimed } from './cad/aim';
import { CommandLine } from './cad/CommandLine';
import { clickPoint, doubleClickStep, feedPoint, finishStep, frameArg, useCad } from './cad/session';
import { toolMenuItems } from './cad/toolMenu';
import { overridePress, spendOverride } from './cad/snapOverride';
import { canvasCursorClass, selectingGesture } from './toolCursor';
import { takeCompound } from './cad/snapCompound';
import type { Shape } from './cad/shapes';
import { carryBegin, carryBy, carryEnd, carrying, useTrace } from './moveTrace';
import { clearLiveRise, inModel, setLiveRise, toolFrameAt, viewFrameAt } from './viewFrame';
import { markIds, markOwner, markSelected } from './planPick';
import { isLinkedKey, useLinkedPicks, withLinked } from './linkedPicks';
import { inScope } from '../platform/scope';
import { dismissHeldMeasure, useMeasureHeld } from '../modules/core/measure';
import { MeasureMarks } from '../modules/core/MeasureMarks';
import { cycledId, cycleOpen, clearCycle, setCycleSource, usePickCycle, withFirst, type CycleSource } from './pickCycle';
import { markPaths } from './markPaths';
import { holdRefresh } from './tabHold';
import { autoholdOn, clickEnds, onAutoholdCancel, releaseEnds } from '../app/autohold';
import { boxOutcome, dragTo, regionBox, regionTestOf, SelectRegion, useLassoKey, type SelectDrag } from './selectDrag';
import { MarqueeShape } from './MarqueeOverlay';
import type { RegionTest } from './selectBox';
import { useGripEditor } from './GripLayer';
import { DrawingOverlays } from './DrawingOverlays';
import { LiveBar, LiveBox } from './LiveBox';
import { InPlaceText } from './inPlaceText/InPlaceText';
import { liveBegin, liveCommit, liveCursor, liveEnd, livePoint, liveTaken, useLive } from './liveInput';
import { actualScale, boundsOf, framing, middleDouble, popHistory, pushHistory, recall, remember, useZoomHost, wheelGesture, wheelZoom, type View2, type ZoomHost } from './zoom';
import { useFlatNavigator } from './useViewNavigator';
import { ScaleChip, ScalePicker, StructurePicker } from './ScaleChip';
import { KeyPlan } from './KeyPlan';
import { ViewZoom } from './ViewZoom';
import { DisplayMenu2D } from './DisplayMenu2D';
import { elementViewTurn, turnableElementView, turnItems } from './elementViewTurn';
import { movePartDim, partDimAt, partDimItems } from './partDimDrag';
import type { MarkDto } from '../platform/module';
import { isPaperView, openSheetOf, sheetOfPaper } from './paperView';
import { insetFrameOf, insetUnder as insetUnderMarks, PLACES_INSETS } from './insetMap';
import { tagTargets, trackTagHover, useTagHover, viewHasTags } from './tagTarget';
import { Docked } from '../shell/OverlayDock';

type View = View2;
/**
 * How far a view zooms in (px per metre): a model view to 40 px a millimetre, so a skirting or a joint of a few millimetres is placed
 * at ease (forum topic 278; it stopped at 4 px a millimetre); a sheet's paper, 1:1, much further (decision 620).
 */
const maxScaleOf = (id: string | null | undefined, kind?: unknown) => (isPaperView(id) || kind === 'paper' ? 400000 : 40000);

export function DrawingView() {
  const id = usePaneField('drawingViewId');
  const active = usePaneActive();
  const node = useSession((s) => (id ? s.nodes.get(id) : undefined));
  // A sheet's paper (decision 620): the sheet it is of.
  const paperSheet = useSession((s) => { const sh = sheetOfPaper(id); return sh ? s.nodes.get(sh) : undefined; });
  const nodes = useSession((s) => s.nodes);
  const selected = useUi((s) => s.selected);
  const relations = useSession((s) => s.relations);
  // A group selected draws its members selected (drafted lines grouped, report #98).
  const shown = useMemo(() => [...shownSelection(selected, nodes, relations)], [selected, nodes, relations]);
  // The dark theme: the drawing on the theme's background, its black pens in the theme's ink, as a plan (report #90).
  const onDark = drawsOnDark(useViewTheme());
  const drawing = useDrawing(id);
  // A reference's backdrop while it is edited (forum topic 270): the level's plan as shown, or the plan view it names, faded behind.
  const nodesAll = nodes;
  const backId = node?.props.kind === 'drafting' && typeof node.props.underlay === 'string' && nodesAll.get(node.props.underlay)
    ? (nodesAll.get(node.props.underlay)!.type === 'LapinView' ? node.props.underlay : underlayViewIdOf(nodesAll, node.props.underlay)) : null;
  const backdrop = useDrawing(backId);
  const backdropShapes = useMemo(() => (backdrop ? snapShapes(backdrop).shapes : undefined), [backdrop]);
  // What this section or elevation hides (its clicks take only its drawing's marks), for Properties' note on an element selected from a list (decision 498).
  const render = useSession((s) => s.render);
  const paneKey = useRef(`drawing:${Math.random().toString(36).slice(2)}`).current;
  useEffect(() => {
    if (!active) { clearShown(paneKey); return; }
    publishShown(paneKey, (x) => hiddenInDrawing(x, drawing, (e) => render.has(e), (e) => wholeOf(e, nodes, relations)));
  }, [active, drawing, render, nodes, relations, paneKey]);
  useEffect(() => () => clearShown(paneKey), [paneKey]);
  // What the selected or hovered tags tag, and what the TAG command hovers (report #130).
  const tagHover = useTagHover();
  const targets = useMemo(() => tagTargets(selected, nodes, tagHover), [selected, nodes, tagHover]);
  const targetList = useMemo(() => [...targets], [targets]);
  const anyTags = useMemo(() => viewHasTags(nodes, id), [nodes, id]);
  const ref = useRef<SVGSVGElement>(null);
  const [size, setSize] = useState({ w: 0, h: 0 });
  // The view is remembered per section or elevation for the session; a new one fits itself once its drawing arrives.
  const key = id ?? 'drawing:none';
  const [view, setView] = useState<View | null>(() => recall<View>(key) ?? null);
  useEffect(() => { if (view) remember(key, view); }, [key, view]);
  const go = useLeanCallback((v: View) => { setView((old) => { if (old) pushHistory(key, old); return v; }); }, [key]);
  const [hover, setHover] = useState<Aimed | null>(null);
  /** What a click would select under the cursor now (lit; null while a tool or a step takes the point). */
  const [hoverId, setHoverId] = useState<string | null>(null);
  /** A press; `carry`: the selection it was pressed on (a drag moves it, or copies it with Ctrl/⌘/Alt), from `base` (the press, snapped). */
  const drag = useRef<{ x: number; y: number; view: View; moved: boolean; carry?: string[]; copy?: boolean; base?: Vec2; pan?: boolean; /** Pressed on an element that is not selected, to be moved: selected when the drag starts (reports #275, #313). */ pre?: string; /** Pressed on one of an element view's part dimensions (decision 582): dragged off its place. */ partDim?: { key: string; mark: MarkDto; base: Vec2 } } | null>(null);
  /** A part dimension being dragged: its mark and how far it has gone; or the one under the cursor, lit. */
  const [partGhost, setPartGhost] = useState<{ mark: MarkDto; by: Vec2 } | null>(null);
  const [partHover, setPartHover] = useState<MarkDto | null>(null);
  /** A selection box or lasso being dragged (screen px); Space turns the box into a lasso. */
  const [box, setBox] = useState<SelectDrag | null>(null);
  useLassoKey(!!box, setBox);
  const cadStep = useCad((s) => s.step);
  const toolId = useUi((s) => s.tool);
  const tool = findTool(toolId);
  // A loop Measure closed, held until the next click or Esc (decision 1166).
  const heldMeasure = useMeasureHeld((m) => m.held);
  /** The points of the gesture being drawn. */
  const [pts, setPts] = useState<Vec2[]>([]);
  useToolTick((s) => s.n);
  const toolMode = tool?.mode?.();
  useEffect(() => { setPts([]); }, [toolId, id, toolMode]);
  // The points placed, told to a tool that writes them (Measure's coordinates on the command line, in-app report #261): a section's
  // or an elevation's in the model through the view's frame, with their heights; a drafting view's or a sheet's as they are.
  useEffect(() => {
    if (!tool?.pointsPlaced) return;
    if (drawing?.kind === 'plan') { tool.pointsPlaced(pts, 'plan'); return; }
    tool.pointsPlaced(pts.map((p) => {
      const f = viewFrameAt(drawing, p);
      if (!f) return { x: p.x, y: p.y };
      const [x, y, z] = [0, 1, 2].map((k) => f.origin[k] + f.right[k] * p.x + f.up[k] * p.y);
      return { x, y, z };
    }), 'drawing');
  }, [pts]); // eslint-disable-line react-hooks/exhaustive-deps
  // A temporary reference point (F6, viewport/datum.ts) belongs to the tool it was set for.
  const datum = useDatum((d) => d.pt);
  useEffect(() => { setDatum(null); }, [toolId, id]);

  useEffect(() => {
    const el = ref.current;
    if (!el) return;
    const ro = new ResizeObserver(([e]) => setSize({ w: e.contentRect.width, h: e.contentRect.height }));
    ro.observe(el);
    return () => ro.disconnect();
  }, []);

  const maxScale = maxScaleOf(id, node?.props.kind);
  const clampScale = (s: number) => Math.min(maxScale, Math.max(2, s));
  const fit = useLeanCallback(() => {
    const b = drawing?.bounds;
    if (!b || !size.w) return;
    go(framing(b, size, 0.85, 2, maxScale));
  }, [drawing?.bounds, size, go, maxScale]);
  /** The model framed (a section's cut and what lies near it), a level far from it left out; ZE frames everything. */
  const fitModel = useLeanCallback(() => {
    const b = drawing?.fit ?? drawing?.bounds;
    if (!b || !size.w) return;
    go(framing(b, size, 0.85, 2, maxScale));
  }, [drawing?.fit, drawing?.bounds, size, go, maxScale]);
  useEffect(() => { setView(recall<View>(id ?? 'drawing:none') ?? null); }, [id]);
  useEffect(() => { if (!view && drawing?.bounds) fitModel(); }, [drawing, view, fitModel]);

  const v = view ?? { cx: 0, cy: 0, scale: 40 };
  // The elements of links held apart: their pick marks asked near the cursor and for the selection and the tags' targets (decision 4490).
  const linked = useLinkedPicks(id, drawing, nodes, v.scale, useMemo(() => [...selected, ...targetList], [selected, targetList]));
  /** The drawing's marks with the linked ones near the cursor: what the plain selection and the tag tool pick from (decision 4491). */
  const linkedMarks = useMemo(() => withLinked(drawing?.marks, linked.marks), [drawing, linked.marks]);
  const host: ZoomHost = {
    fitAll: fit,
    fitModel,
    fitSelection: () => {
      const pts: Vec2[] = [];
      for (const m of drawing?.marks ?? []) if (markSelected(m.id, shown)) for (let k = 0; k + 1 < m.segments.length; k += 2) pts.push({ x: m.segments[k], y: m.segments[k + 1] });
      const b = boundsOf(pts);
      if (!b || !size.w) return false;
      go(framing(b, size, 0.6, 2, maxScale));
      return true;
    },
    zoomWindow: (a, b) => go(framing([Math.min(a.x, b.x), Math.min(a.y, b.y), Math.max(a.x, b.x), Math.max(a.y, b.y)], size, 0.95, 2, maxScale)),
    actual: () => go({ ...v, scale: clampScale(actualScale(drawing?.scale ?? 100)) }),
    zoomBy: (f) => go({ ...v, scale: clampScale(v.scale * f) }),
    visible: () => (size.w > 0 && size.h > 0 ? { view: v, w: size.w, h: size.h } : null),
    setView: (nv) => go({ ...nv, scale: clampScale(nv.scale) }),
    previous: () => { const p = popHistory<View>(key); if (!p) return false; setView(p); return true; },
  };
  useZoomHost(active, host);
  // A navigation provider's device (useViewNavigator.ts, SDK 1.6) pans and zooms the drawing, not as steps of the zoom history.
  useFlatNavigator(active, ref, {
    get: () => (view && size.w > 0 && size.h > 0 ? { cx: view.cx, cy: view.cy, scale: view.scale, w: size.w, h: size.h } : null),
    set: (nv) => { const scale = clampScale(nv.scale); setView({ cx: nv.cx, cy: nv.cy, scale }); return { cx: nv.cx, cy: nv.cy, scale }; },
    bounds: () => drawing?.bounds ?? null,
  });
  const middleTwice = useRef(middleDouble());
  const wheelBurst = useRef(0);
  const wheelMode = useRef(wheelGesture());
  const toScreen = useLeanCallback((p: Vec2) => ({ x: (p.x - v.cx) * v.scale + size.w / 2, y: size.h / 2 - (p.y - v.cy) * v.scale }), [v.cx, v.cy, v.scale, size]);
  const toWorld = useLeanCallback((x: number, y: number): Vec2 => ({ x: (x - size.w / 2) / v.scale + v.cx, y: (size.h / 2 - y) / v.scale + v.cy }), [v.cx, v.cy, v.scale, size]);

  /** The annotation, drafted shape or element under a point: by a line, else inside its cut (decision 223). */
  // Tab over several elements lights the next one, and a click takes it (forum topic 105: pickCycle.ts).
  const cycleKey = useRef(`drawing-cycle:${Math.random().toString(36).slice(2)}`).current;
  const rawHover = useRef<Vec2 | null>(null);
  const cycleSource = useRef<CycleSource | null>(null);
  /** `withLinks`: a linked element too (the plain selection's and the tag tool's: decision 4491, never another tool's). */
  const pickAny = useLeanCallback((p: Vec2, withLinks = false): string | null => {
    const lit = cycledId(usePickCycle.getState().cycle, cycleKey, p, 3 / v.scale);
    // The plain selection (no tool, no command) takes only what the selection filter lets it (the Select menu, forum topic 643).
    const plain = !tool?.gesture && !useCad.getState().step, f = useSelectFilter.getState();
    const links = withLinks && (!plain || f.linked);
    const takes = (id: string) => !plain || takesPick(id, nodes, f);
    // In an edit scope (a wall's profile sketched, a group edited) only its own are picked; the rest stays to snap to (forum topic 392).
    if (lit && markOwner(lit, nodes) && inScope(lit, nodes) && (links || !isLinkedKey(lit, nodes)) && takes(lit)) return lit;
    const marks = links ? linkedMarks : drawing?.marks;
    return pickDrawing(p, 6 / v.scale, plain ? marks?.filter((m) => takesPick(m.id, nodes, f)) : marks, nodes, (n) => inScope(n.id, nodes));
  }, [drawing, linkedMarks, nodes, v.scale, cycleKey, tool]);
  /** Whether what the cursor is over now may be a linked element: nothing runs, or the step running takes them (the tag tool's). */
  const linksNow = () => { const step = useCad.getState().step; return !tool?.gesture && (!step || !!step.linked); };

  /** The annotations and drafted shapes a box takes, added to the selection with shift (or while a command asks for a selection). */
  const selectBox = (b: SelectDrag, e: React.PointerEvent): 'click' | 'done' => {
    const takes = regionTestOf(b, toWorld);
    const ids = pickRegion(markIds(takes, nodes, drawing?.marks).filter((x) => inScope(x, nodes)));
    const outcome = boxOutcome(b, ids.length);
    if (outcome === 'click') return 'click';
    const step = useCad.getState().step;
    const mode = step ? 'add' : regionMode(currentNavStyle(), modsOf(e));
    // The plain selection's box takes linked elements too, asked of the engine for the box (decision 4490): added when they come.
    if (linked.held && !step && !tool?.gesture) {
      const [lo, hi] = regionBox(b, toWorld);
      void linked.inBox(lo, hi).then((marks) => {
        const more = pickRegion(markIds(takes, nodes, marks)).filter((x) => isLinkedKey(x, nodes) && inScope(x, nodes));
        if (!more.length) return;
        const next = regionSelection(useUi.getState().selected, more, mode === 'replace' && outcome !== 'keep' ? 'add' : mode);
        useUi.setState({ selected: next, selection: next[next.length - 1] ?? null });
      });
    }
    if (outcome === 'keep') return 'done';
    const next = regionSelection(useUi.getState().selected, ids, mode);
    useUi.setState({ selected: next, selection: next[next.length - 1] ?? null });
    return 'done';
  };

  /** Everything selectable a region takes in this view (a window or crossing polygon, a marquee). */
  const viewInRegion = (takes: RegionTest) => markIds(takes, nodes, drawing?.marks).filter((x) => inScope(x, nodes));
  const { aim, acquire } = useCadCanvas({ viewId: id, drawing, extra: backdropShapes, scale: v.scale, pickAny: (p, o) => pickAny(p, !!o?.linked), inRegion: viewInRegion });

  /** The inset view the points all fall in, with its mapping into its source (host → source: centre + (p − at) / factor); null when none. */
  const insetUnder = useLeanCallback((points: Vec2[]) => insetUnderMarks(drawing?.marks, points), [drawing]);

  /** The element a pick-then-point gesture took with its first click. */
  const picked = useRef<NodeDto | undefined>(undefined);
  useEffect(() => { picked.current = undefined; }, [toolId, id]);
  /** A chain tool's run: its first point, to close on (forum topic 373). */
  const chainRun = useRef<ChainRun | null>(null);
  /** The pieces the running chain made, with where its reference point was before each (Undo and Backspace go back along it, forum topic 477, issue 206). */
  const trail = useRef<TrailEntry[]>([]);
  const pieceRun = useRef<ChainRun | null | undefined>(undefined);
  useEffect(() => { if (!pts.length) { chainRun.current = null; trail.current = []; } }, [pts.length, toolId]);

  const complete = useLeanCallback(async (points: Vec2[], entity?: NodeDto, typed?: number) => {
    if (!tool) return;
    picked.current = undefined;
    const piece = tool.gesture?.kind === 'twoPoints' && tool.gesture.repeat && points.length >= 2 ? { from: points[points.length - 2], to: points[points.length - 1], run: pieceRun.current !== undefined ? pieceRun.current : chainRun.current } : null;
    pieceRun.current = undefined;
    // Drawn on an inset view: it goes on the source view, in its own coordinates, and shows here through the inset.
    const inset = insetUnder(points);
    if (inset && !PLACES_INSETS.has(tool.id)) {
      const source = points.map(inset.map);
      const sourceFrame = insetFrameOf(inset, source[source.length - 1] ?? null);
      const frame = sourceFrame ? { ...sourceFrame, ...(sourceFrame.clip ? { clip: sourceFrame.clip } : {}) } : undefined;
      await completeTool(tool, { points: source, entity, typed, ...(frame ? { frame } : {}) }, inset.source, inset.kind === 'plan' ? inset.storeyId : undefined);
    } else {
      const at = points[points.length - 1] ?? null;
      const sourceFrame = toolFrameAt(drawing, at);
      const viewFrame = sourceFrame
        ? { ...sourceFrame, ...(drawing?.depth != null ? { depth: drawing.depth } : {}), ...(drawing?.clip ? { clip: sourceFrame.clip ?? drawing.clip } : {}) }
        : drawing?.frame ? { ...drawing.frame, ...(drawing.depth != null ? { depth: drawing.depth } : {}) } : undefined;
      await completeTool(tool, { points, entity, typed, ...(viewFrame ? { frame: viewFrame } : {}) });
    }
    if (piece) trail.current = trailPush(trail.current, { ...piece, prev: null, seq: editSequence() });
    if (tool.gesture?.kind === 'twoPoints' && tool.gesture.repeat) setPts([points[points.length - 1]]);
    else setPts([]);
  }, [tool, insetUnder]);

  // Undo of the chain's last piece, or Backspace: the reference point goes back to the piece's start (forum topic 477, issue 206);
  // an outline or a polyline drops its last point. An Undo of anything else leaves the tool as it is.
  const chainNow = useRef({ pts, tool, active });
  chainNow.current = { pts, tool, active };
  useEffect(() => onUndone((seqBefore) => {
    const now = chainNow.current;
    if (!now.active || !isChain(now.tool?.gesture) || now.pts.length !== 1) return;
    const r = trailUndone(trail.current, seqBefore, editSequence());
    if (!r.entry) return;
    trail.current = r.trail;
    chainRun.current = r.entry.run;
    setPts([r.entry.from]);
  }), []);
  const canBack = active && !!tool?.gesture && !cadStep && pts.length > 0;
  useEffect(() => { if (!active) return; setChainBackAvailable(canBack); return () => setChainBackAvailable(false); }, [active, canBack]);
  const backAsks = useChainBack((st) => st.asks);
  const backAsksSeen = useRef(backAsks);
  useEffect(() => {
    if (backAsks === backAsksSeen.current) return;
    backAsksSeen.current = backAsks;
    if (!active || !tool?.gesture || !pts.length) return;
    if (isChain(tool.gesture)) {
      const what = chainBackAction(trail.current, editSequence(), pts.length);
      if (what === 'undo') void undo();
      else if (what === 'drop') { chainRun.current = null; setPts([]); }
    } else { setPts(pts.slice(0, -1)); picked.current = undefined; }
  }, [backAsks]); // eslint-disable-line react-hooks/exhaustive-deps

  /** Enter's (or a right-click's, forum topic 373) finishing of the gesture: a chain ends, a polyline ends, an outline closes. */
  const finishGesture = (act: GestureKeyAction) => {
    if (act === 'completePick') void complete([pts[0]], picked.current!);
    else if (act === 'clear') { setPts([]); picked.current = undefined; }
    else if (act === 'complete') void complete(pts);
  };

  /** The element under the cursor that a tool may work on (picked by what it drew), or null. */
  const pickFor = useLeanCallback((raw: Vec2, types: string[]): NodeDto | null => {
    const hit = pickDrawing(raw, 6 / v.scale, drawing?.marks, nodes, (n) => types.includes('*') || types.includes(n.type));
    const owner = hit?.includes('#') ? hit.slice(0, hit.indexOf('#')) : hit;
    const n = owner ? nodes.get(owner) : undefined;
    return n && (types.includes('*') || types.includes(n.type)) ? n : null;
  }, [drawing, nodes, v.scale]);

  /** A click for the tool's gesture: the points it takes, or the element under the cursor; `typed`: the length typed in the live input, when the point came from it. */
  const gestureClick = useLeanCallback((p: Vec2, raw: Vec2, typed?: number) => {
    const g = tool?.gesture;
    if (!g) return false;
    acquire(p);
    if (useDatum.getState().pt) setDatum(null);
    switch (g.kind) {
      case 'point': void complete([p]); break;
      case 'pick':
      case 'face': {
        const n = pickFor(raw, g.types);
        // What is placed along a host (a door on a wall) goes to the object snap shown, a wall's midpoint (forum topic 226).
        if (n) void complete([g.kind === 'pick' && g.placing && useCad.getState().aim?.exact ? p : raw], n);
        else useSession.setState({ error: 'Pick an element this tool works on.' });
        break;
      }
      case 'pickThenPoint': {
        // The first click picks the element and is the first point; the second is where the cursor is (or the typed length).
        if (pts.length === 0) {
          const n = pickFor(raw, g.types);
          if (n) { picked.current = n; setPts([raw]); }
          else useSession.setState({ error: 'Pick an element this tool works on.' });
        } else void complete([pts[0], p], picked.current, typed);
        break;
      }
      case 'twoPoints':
      case 'rectangle':
        // A chain: back on its first point it closes and ends (forum topic 373).
        if (g.kind === 'twoPoints' && g.repeat && !g.drag) {
          const step = chainClick(chainRun.current, pts, p, 8 / v.scale);
          pieceRun.current = chainRun.current;
          chainRun.current = step.run;
          if (step.closed) void complete(step.done!).then(() => { chainRun.current = null; setPts([]); });
          else if (step.done) void complete(step.done);
          else setPts(step.pts);
          break;
        }
        // A measuring gesture hands on the true distance typed (Scale image, forum 143).
        if (pts.length === 0) setPts([p]); else void complete([pts[0], p], undefined, g.kind === 'twoPoints' && g.measure ? typed : undefined);
        break;
      case 'threePoints':
        if (pts.length < 2) setPts([...pts, p]); else void complete([pts[0], pts[1], p]);
        break;
      case 'polygon': {
        const first = pts[0];
        if (repeatsLastPoint(pts, p, 6 / v.scale)) break; // a double-click's second click (decision 1195)
        if (first && pts.length >= 3 && Math.hypot(first.x - p.x, first.y - p.y) < 8 / v.scale) void complete(pts); else setPts([...pts, p]);
        break;
      }
      case 'polyline': {
        // A loop Measure closed and still shows (decision 1166): this click lets it go, it places no point.
        if (tool?.legLabels && !pts.length && dismissHeldMeasure()) break;
        const last = pts[pts.length - 1];
        // Back on the first point (Measure's loop, forum topic 360): the chain closes, its first point again the last.
        if (g.closes && pts.length >= 3 && Math.hypot(pts[0].x - p.x, pts[0].y - p.y) < 8 / v.scale) { void complete([...pts, pts[0]]); break; }
        if (last && pts.length >= 2 && Math.hypot(last.x - p.x, last.y - p.y) < 8 / v.scale) void complete(pts); else setPts([...pts, p]);
        break;
      }
    }
    return true;
  }, [tool, pts, complete, acquire, pickFor, v.scale]);

  useEffect(() => {
    if (!active) return;
    const onKey = (e: KeyboardEvent) => {
      if ((e.target as HTMLElement)?.closest('input, select, textarea, [role="dialog"]') || e.defaultPrevented || useCad.getState().step) return;
      // Esc while the selection is dragged by its body: nothing moves.
      if (e.key === 'Escape' && carrying()) { drag.current = null; carryEnd(); clearLiveRise(); return; }
      // A reference point being held: Esc drops it before the gesture's own rule.
      if (e.key === 'Escape' && useDatum.getState().pt) { setDatum(null); return; }
      // One rule (gestureKeys.ts): Enter finishes, Esc cancels the step in progress. A typed length is the key router's (Enter takes it, Esc clears it).
      const act = gestureKey(e.key, tool?.gesture, pts.length, !!picked.current);
      if (act === 'completePick') {
        const l = useLive.getState();
        if (e.defaultPrevented || (l.owner === 'tool' && (l.len || l.ang || l.rel))) return;
        void complete([pts[0]], picked.current!);
        return;
      }
      // A loop Measure closed and still shows (decision 1166): Esc lets it go, the tool stays on.
      if (act === 'exit' && dismissHeldMeasure()) return;
      if (act === 'exit') setTool(null);
      else finishGesture(act);
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [active, tool, pts, complete]);

  // A pick-then-point tool after its pick: the second point's distance can be typed (Enter takes it; the tool measures it along its own path).
  const live = useLive();
  const clickRef = useRef(gestureClick);
  clickRef.current = gestureClick;
  // A measuring two-point tool (Scale image, forum 143) likewise: the distance shown, the true one typed.
  const measuring = tool?.gesture?.kind === 'twoPoints' && !!tool.gesture.measure;
  const gk = tool?.gesture?.kind;
  const first = (gk === 'pickThenPoint' || measuring) && pts.length === 1 && active ? pts[0] : undefined;
  // A chain of points (Measure, a polyline, a rectangle…) reads its length and angle from the last point, here as in a plan (forum topic 228).
  const chainFrom = !first && active && pts.length > 0 && (gk === 'twoPoints' || gk === 'polyline' || gk === 'polygon' || gk === 'rectangle' || gk === 'threePoints') ? pts[pts.length - 1] : undefined;
  const fromDatum = datum && active && (gk === 'point' || gk === 'twoPoints' || gk === 'polyline' || gk === 'polygon' || gk === 'rectangle' || gk === 'threePoints') ? datum : undefined;
  useEffect(() => {
    // From a temporary reference point: ΔX and ΔY typed at the cursor.
    if (fromDatum) liveBegin('tool', fromDatum, (p, typed) => { setDatum(null); clickRef.current(p, p, typed); }, { rect: `datum:${tool?.id ?? 'point'}` });
    else if (first) liveBegin('tool', first, (p, typed) => clickRef.current(p, p, typed), { measure: measuring });
    else if (chainFrom) liveBegin('tool', chainFrom, (p, typed) => clickRef.current(p, p, typed), gk === 'rectangle' ? { rect: tool?.id ?? 'rectangle' } : { angles: true });
    else liveEnd('tool');
  }, [first, chainFrom, fromDatum, measuring, gk, tool?.id]);
  useEffect(() => () => liveEnd('tool'), []);
  // A view that goes while the selection is dragged takes the drag's trace with it.
  useEffect(() => () => { if (carrying()) carryEnd(); clearLiveRise(); }, []);
  // Esc in autohold (issue 86), from any focus: the selection is not moved.
  useEffect(() => onAutoholdCancel(() => { if (carrying()) { drag.current = null; carryEnd(); clearLiveRise(); } }), []);
  const dragTrace = useTrace((s) => s.trace?.owner === 'drag');

  /**
   * The selection dragged by its body (decision 453): moved as MOVE moves it, one undo step, the model's elements along
   * the view in plan and up by their offset from the level, drafted shapes in the view; Ctrl/⌘ or Alt leaves a copy.
   */
  const carryTo = useLeanCallback((ids: string[], base: Vec2, to: Vec2, copy: boolean) => {
    const by = carryBy(base, to);
    carryEnd();
    clearLiveRise();
    if (!by) return;
    // What is drafted on an inset's source, dragged through the inset (decision 576): moved on its source, by the source's metres.
    const inset = insetUnderMarks(drawing?.marks, [base]);
    const nodes = useSession.getState().nodes;
    if (inset && ids.every((i) => nodes.get(i)?.props.viewId === inset.source)) {
      const [a, b] = [inset.map(base), inset.map({ x: base.x + by[0], y: base.y + by[1] })];
      void execute('element.transform', { ids, op: copy ? 'copy' : 'move', by: [b.x - a.x, b.y - a.y] });
      return;
    }
    void execute('element.transform', { ids, op: copy ? 'copy' : 'move', by, ...frameArg(base) });
  }, [drawing]);
  /** While dragged: what the move raises the model's elements by so far, for their offset in Properties. */
  const showRise = useLeanCallback((ids: string[], base: Vec2, to: Vec2) => {
    const f = viewFrameAt(drawing, base);
    const by = carryBy(base, to);
    const dz = f && by ? inModel(f, by[0], by[1])[2] : 0;
    setLiveRise(Math.abs(dz) > 1e-9 ? ids : [], dz);
  }, [drawing]);

  cycleSource.current = {
    key: cycleKey,
    at: () => rawHover.current,
    ids: (p) => {
      if (!cycleOpen(tool?.gesture?.kind, cadStep?.want, !!(drag.current || editor.dragging), [])) return [];
      const plain = !tool?.gesture && !useCad.getState().step, f = useSelectFilter.getState();
      const all = linksNow() && (!plain || f.linked) ? linkedMarks : drawing?.marks;
      // The plain selection's candidates are what the selection filter lets it take (forum topic 643).
      const marks = plain ? all?.filter((m) => takesPick(m.id, nodes, f)) : all;
      return withFirst(pickDrawing(p, 6 / v.scale, marks, nodes, (n) => inScope(n.id, nodes)), pickDrawingAll(p, 6 / v.scale, marks, nodes).filter((x) => inScope(x, nodes)));
    },
    tol: () => 3 / v.scale,
    // Tab held, then let go (tabHold.ts): what is lit is taken as the click does.
    take: () => {
      const raw = rawHover.current;
      if (!raw) return;
      const step = useCad.getState().step;
      if (step) { void feedPoint(raw); return; }
      pickByMods(pickAny(raw, true), { shift: false, ctrl: false, alt: false }, currentNavStyle(), clickAddsNow());
    },
  };
  const cycle = usePickCycle((c) => c.cycle);
  useEffect(() => {
    if (!cycle || cycle.key !== cycleKey) return;
    const lit = pickAny(cycle.at, linksNow());
    const target = lit ? pickTarget(lit) ?? lit : null;
    setHoverId((cur) => (cur === target ? cur : target));
  }, [cycle, cycleKey, pickAny]);
  useEffect(() => () => setCycleSource(null, cycleKey), [cycleKey]);

  const at = (e: React.PointerEvent): { raw: Vec2; aimed: Aimed } => {
    const r = ref.current!.getBoundingClientRect();
    const raw = toWorld(e.clientX - r.left, e.clientY - r.top);
    const aimed = aim(raw, useCad.getState().step?.base ?? datum ?? pts[pts.length - 1] ?? null, { orthoHeld: e.shiftKey });
    useCad.setState({ cursor: aimed.point, aim: aimed });
    liveCursor(aimed.point);
    return { raw, aimed };
  };

  // Direct editing of the shapes drafted on this view (and of a solid sketched here): their grips and lines.
  const editor = useGripEditor({
    viewIds: [id], mode: 'drawing', toScreen, scale: v.scale, disabled: !!cadStep, svg: ref, marks: drawing?.marks,
    raw: (cx, cy) => { const r = ref.current!.getBoundingClientRect(); return toWorld(cx - r.left, cy - r.top); },
    frame: drawing?.frame, viewKind: drawing?.kind, developed: (drawing?.frames?.length ?? 0) > 0,
    aim: (cx, cy, from, _z, along, square) => {
      const r = ref.current!.getBoundingClientRect();
      const a = aim(toWorld(cx - r.left, cy - r.top), from, { orthoHeld: false, along, square });
      setHover(a);
      liveCursor(a.point);
      return a.point;
    },
  });

  return (
    <div className="view-pane">
      <Docked at="tb" order={1}>
        <div className="view-toolbar">
          {paperSheet ? (
            <>
              {/* A sheet's paper (decision 620): what is drawn here prints on the sheet; its views are arranged on the sheet itself. */}
              <span className="view-title">{String(paperSheet.props.number ?? '')} · {paperSheet.name} · <span className="muted">drawing on the sheet</span></span>
              <button type="button" className="icon" data-testid="paper-back" title="Back to the sheet: place, move and crop its views there"
                onClick={() => { const to = openSheetOf(id!); if (to) useUi.setState(to); }}><FileText size={14} /><span className="small">Sheet</span></button>
            </>
          ) : null}
  {(drawing?.lineworkOrphans?.length ?? 0) > 0 && id && (
            <button type="button" className="chip warn" title="The edges they were on are gone: remove them" onClick={() => void execute('view.lineworkReset', { id: id, orphans: true })}>
              {drawing!.lineworkOrphans!.length} line edit(s) lost their edge · clean
            </button>
          )}
          {/* A reference's backdrop: a level's plan or another plan view, faded behind, snapped to (forum topic 270). */}
          {id && node?.props.reference === true && <select className={`chip underlay-pick${backId ? ' on' : ''}`} data-testid="reference-backdrop" aria-label="Backdrop" title="Backdrop: a level's plan or a plan view behind the reference, faded, to place it against"
            value={typeof node.props.underlay === 'string' ? node.props.underlay : ''}
            onChange={(e) => { const x = e.target.value || null; void execute('view.setUnderlay', x && nodesAll.get(x)?.type === 'LapinView' ? { id, viewId: x } : { id, storeyId: x }); }}>
            <option value="">No backdrop</option>
            {storeysByHeight(nodesAll).map((n) => <option key={n.id} value={n.id} data-no-i18n>{n.name}</option>)}
            {referenceViews(nodesAll, id).filter((n) => n.props.kind !== 'drafting').map((n) => <option key={n.id} value={n.id} data-no-i18n>{n.name}</option>)}
          </select>}
          {!paperSheet && node?.props.kind !== 'paper' && <ScalePicker viewId={id} scale={drawing?.scale ?? Number(node?.props.scale ?? 100)} />}
          {!paperSheet && node?.props.kind !== 'plane' && node?.props.kind !== 'paper' && <StructurePicker viewId={id} kind={typeof node?.props.kind === 'string' ? node.props.kind : null} />}
          <ScaleChip pxPerMetre={v.scale} scale={drawing?.scale ?? 100} onActual={host.actual} />
          {id && turnableElementView(node) && (
            <button type="button" className={`icon${Math.abs(elementViewTurn(node)) > 1e-9 ? ' on' : ''}`} data-testid="element-view-turn"
              title="Turn view: turn this shop drawing view on screen and on its sheet" aria-label="Turn view: turn this shop drawing view on screen and on its sheet"
              onClick={(e) => { const r = e.currentTarget.getBoundingClientRect(); openContextMenu(r.left, r.bottom + 4, turnItems(id, node)); }}><RotateCw size={14} /></button>
          )}
        </div>
      </Docked>
      <ViewZoom paper />
      <DisplayMenu2D plan={false} />
      {!paperSheet && node?.props.kind !== 'paper' && <KeyPlan mode="drawing" viewId={id} />}
      <svg ref={ref} className={`plan-svg drawing-svg${canvasCursorClass({ gesture: tool?.gesture, placed: pts.length, hasTool: !!tool, stepWant: cadStep?.want, hasStep: !!cadStep, hovering: !!hoverId })}`} data-testid="drawing"
        onWheel={(e) => {
          // A wheel, a pinch or two fingers up and down zoom; two fingers sideways or Shift pan; one or the other for a whole run.
          const mode = wheelMode.current(e);
          if (!mode) return;
          if (mode === 'pan') { setView({ ...v, cx: v.cx + e.deltaX / v.scale, cy: v.cy - e.deltaY / v.scale }); return; }
          const r = ref.current!.getBoundingClientRect();
          const p = toWorld(e.clientX - r.left, e.clientY - r.top);
          const scale = clampScale(v.scale * wheelFactor(currentNavStyle(), wheelZoom(e, size.h)));
          const now = performance.now();
          if (now - wheelBurst.current > 400) pushHistory(key, v);
          wheelBurst.current = now;
          setView({ scale, cx: p.x - (p.x - v.cx) * (v.scale / scale), cy: p.y - (p.y - v.cy) * (v.scale / scale) });
        }}
        onPointerDown={(e) => {
          if (overridePress(e)) { drag.current = null; return; }
          // A body drag held by autohold (issue 86) ends at a left click, where the pointer is (or where the typed values put it).
          if (e.button === 0 && clickEnds(autoholdOn()) && carrying() && drag.current?.carry && drag.current.base) {
            const d = drag.current;
            drag.current = null;
            const r = ref.current!.getBoundingClientRect();
            carryTo(d.carry!, d.base!, aim(toWorld(e.clientX - r.left, e.clientY - r.top), d.base!, { orthoHeld: e.shiftKey }).point, !!d.copy || e.ctrlKey || e.metaKey || e.altKey);
            return;
          }
          if (middleTwice.current(e)) { fit(); return; }
          if (editor.onPointerDown(e)) return;
          // Pressed on a part's dimension string on its element view (a shop drawing's): a drag moves it off its place.
          if (e.button === 0 && id && !tool?.gesture && !useCad.getState().step && turnableElementView(node)) {
            const { raw } = at(e);
            const pd = partDimAt(id, raw, 6 / v.scale, drawing?.marks);
            if (pd) {
              drag.current = { x: e.clientX, y: e.clientY, view: v, moved: false, partDim: { ...pd, base: raw } };
              (e.target as Element).setPointerCapture?.(e.pointerId);
              return;
            }
          }
          // Pressed on what is selected, with no tool or command running: a drag carries the selection.
          let carry: string[] | undefined;
          let base: Vec2 | undefined;
          let pre: string | undefined;
          if (e.button === 0 && !tool?.gesture && !useCad.getState().step) {
            const { raw, aimed } = at(e);
            const hit = pickAny(raw);
            const sel = useUi.getState().selected;
            if (hit && (sel.includes(hit) || sel.includes(pickTarget(hit) ?? hit) || markSelected(hit, sel))) { carry = sel; base = aimed.point; }
            else if (hit && !tool && dragMovesNow(modsOf(e))) { pre = pickTarget(hit) ?? hit; carry = [pre]; base = aimed.point; }
          }
          drag.current = { x: e.clientX, y: e.clientY, view: v, moved: false, carry, pre, copy: e.altKey || e.ctrlKey || e.metaKey, base, pan: e.button === 0 || pansIn2d(currentNavStyle(), e.button, modsOf(e)) };
          (e.target as Element).setPointerCapture?.(e.pointerId);
        }}
        onPointerMove={(e) => {
          if (editor.onPointerMove(e)) return;
          const d = drag.current;
          if (d) {
            if (Math.hypot(e.clientX - d.x, e.clientY - d.y) > 4) d.moved = true;
            if (d.partDim) {
              if (d.moved) {
                const r = ref.current!.getBoundingClientRect();
                const to = toWorld(e.clientX - r.left, e.clientY - r.top);
                setPartGhost({ mark: d.partDim.mark, by: { x: to.x - d.partDim.base.x, y: to.y - d.partDim.base.y } });
              }
              return;
            }
            const step = useCad.getState().step;
            // Left drag on the selection: carried as a move grip carries it (the trace from the press, the readout, snaps from the base).
            if (d.moved && (e.buttons === 1 || autoholdOn()) && d.carry && d.base) {
              // Pressed on what was not selected: it is selected as the drag starts, and what that takes in (its group) is what moves.
              if (d.pre) { pickByMods(d.pre, { shift: false, ctrl: false, alt: false }, currentNavStyle(), false); d.carry = useUi.getState().selected; d.pre = undefined; }
              const { carry: ids, base, copy } = d;
              if (!carrying()) {
                const ghost = (drawing?.marks ?? []).filter((m) => markSelected(m.id, ids)).flatMap((m) => {
                  const s = m.segments, out: Shape[] = [];
                  for (let k = 0; k + 3 < s.length; k += 4) out.push({ type: 'line', a: { x: s[k], y: s[k + 1] }, b: { x: s[k + 2], y: s[k + 3] } });
                  return out;
                });
                // A typed length or angle, then Enter: put there, as on release.
                carryBegin(base, ghost, (p) => { drag.current = null; carryTo(ids, base, p, !!copy); });
              }
              const r = ref.current!.getBoundingClientRect();
              const a = aim(toWorld(e.clientX - r.left, e.clientY - r.top), base, { orthoHeld: e.shiftKey });
              setHover(a);
              liveCursor(a.point);
              showRise(ids, base, a.point);
              return;
            }
            if (d.moved && e.buttons === 1 && !d.carry && (!step || step.want === 'select')) {
              const r = ref.current!.getBoundingClientRect();
              const to = { x: e.clientX - r.left, y: e.clientY - r.top };
              setBox((cur) => dragTo(cur ?? { a: { x: d.x - r.left, y: d.y - r.top }, b: to }, to));
              return;
            }
            if (d.moved && d.pan) { setView({ ...d.view, cx: d.view.cx - (e.clientX - d.x) / d.view.scale, cy: d.view.cy + (e.clientY - d.y) / d.view.scale }); return; }
          }
          const here = at(e);
          rawHover.current = here.raw;
          linked.near(here.raw);
          setCycleSource(cycleSource.current);
          { const c = usePickCycle.getState().cycle; if (c && !cycledId(c, cycleKey, here.raw, 3 / v.scale)) clearCycle(); }
          holdRefresh();
          setHover(here.aimed);
          {
            const step = useCad.getState().step;
            // A tool that only selects (forum topic 530) lights what its click would take, among the classes it works on.
            const g = tool?.gesture;
            const selecting = !!g && selectingGesture(g, pts.length);
            const idle = useHighlight.getState().preselect && (!g || selecting) && !d && !editor.dragging && (!step || (step.want === 'pick' && !step.highlight) || step.want === 'select');
            const id = idle ? (selecting && g && 'types' in g ? pickFor(here.raw, g.types)?.id ?? null : pickAny(here.raw, linksNow())) : null;
            setHoverId((cur) => (cur === id ? cur : id));
            // A part dimension under the cursor, with nothing to do but select: lit, as it can be dragged.
            const pd = !g && !step && !d && node && turnableElementView(node) ? partDimAt(node.id, here.raw, 6 / v.scale, drawing?.marks)?.mark ?? null : null;
            setPartHover((cur) => (cur?.id === pd?.id ? cur : pd));
          }
          trackTagHover(here.raw, { pickElement: (q) => pickAny(q, true), pickTag: (q) => { const t = pickDrawing(q, 6 / v.scale, drawing?.marks, nodes, (n) => n.props.predefinedType === 'TAG'); return t ?? null; }, anyTags, busy: !!tool?.gesture || !!d });
        }}
        onPointerCancel={() => { drag.current = null; setBox(null); setPartGhost(null); if (carrying()) { carryEnd(); clearLiveRise(); } }}
        onPointerUp={(e) => {
          if (editor.onPointerUp()) return;
          // Autohold: the button is let go, the body drag is not.
          if (e.button === 0 && !releaseEnds(autoholdOn()) && carrying() && drag.current?.carry) return;
          spendOverride(e);
          const d = drag.current;
          drag.current = null;
          if (d?.partDim) {
            setPartGhost(null);
            if (d.moved && id) {
              const r = ref.current!.getBoundingClientRect();
              const to = toWorld(e.clientX - r.left, e.clientY - r.top);
              void movePartDim(id, d.partDim.key, { x: to.x - d.partDim.base.x, y: to.y - d.partDim.base.y });
              return;
            }
          }
          if (box) {
            const b = box;
            setBox(null);
            // A tiny box is the press taken as a click (where it began), not a window.
            if (selectBox(b, e) === 'done' || !d) return;
            const r = ref.current!.getBoundingClientRect();
            const raw = toWorld(d.x - r.left, d.y - r.top);
            const step = useCad.getState().step;
            if (step) { void feedPoint(raw); return; }
            pickByMods(pickAny(raw, true), modsOf(e), currentNavStyle(), clickAddsNow());
            return;
          }
          if (d?.moved && e.button === 0 && d.carry && d.base) {
            const r = ref.current!.getBoundingClientRect();
            const to = aim(toWorld(e.clientX - r.left, e.clientY - r.top), d.base, { orthoHeld: e.shiftKey }).point;
            carryTo(d.carry, d.base, to, !!d.copy || e.ctrlKey || e.metaKey || e.altKey);
            return;
          }
          // A right-click on drafting: its draw order (decision 339), what is under the cursor (its group when in one) selected
          // first; then grouping the selection (report #98).
          if (d && !d.moved && e.button === 2 && useCad.getState().step?.enter) { void finishStep(); return; }
          // A right-click while a tool draws is its Enter (forum topic 373): a chain ends with the pieces drawn, a polyline ends, an outline closes.
          if (d && !d.moved && e.button === 2 && !useCad.getState().step && tool?.gesture && pts.length) {
            const l = useLive.getState();
            if (l.owner === 'tool' && (l.len || l.ang || l.rel)) liveCommit();
            else finishGesture(gestureKey('Enter', tool.gesture, pts.length, !!picked.current));
            return;
          }
          // A tool or command running with nothing to finish yet: its menu, to cancel it or go back to selecting (in-app report #262).
          if (d && !d.moved && e.button === 2 && toolMenuItems().length) { openContextMenu(e.clientX, e.clientY, toolMenuItems()); return; }
          if (d && !d.moved && e.button === 2 && !useCad.getState().step) {
            // On a grip with a menu of its own (a curtain wall's grid line: remove it, back to its rule; forum topic 401): that menu.
            if (!tool?.gesture && editor.onContextMenu(e)) return;
            const here = at(e).raw;
            const under = pickAny(here);
            const target = under ? pickTarget(under) : null;
            const pd = id && turnableElementView(node) ? partDimAt(id, here, 6 / v.scale, drawing?.marks) : null;
            let sel = useUi.getState().selected;
            if (under && target && isDrafted(nodes.get(under)) && !sel.includes(target)) { select(target); sel = [target]; }
            // The Quad when it is chosen for the right click (in-app report #296, decision 4180): drafting views, sections and a sheet's paper.
            openContextOrQuad(e.clientX, e.clientY, menuFor(sel, nodes, [...(pd && id ? partDimItems(id, pd.key, node) : []), ...editor.cornerItems(e), ...drawOrderItems(sel.flatMap((id) => [id, ...membersOf(id)]), nodes), ...symbolMenuItems(sel, nodes), ...dimensionItems(), ...letLabelsMoveItems(), ...createSimilarItems(), ...shapeOpItems(), ...groupItems(), ...viewHideItems(id), ...viewSheetItems(sheetOfPaper(id) ?? id, nodes, sheetOfPaper(id) ? undefined : () => regionOf([toWorld(0, 0), toWorld(size.w, size.h)]))], quadWanted()));
            return;
          }
          if (!d || d.moved || e.button !== 0) return;
          const { raw, aimed } = at(e);
          const step = useCad.getState().step;
          const taken = liveTaken(aimed.point);
          const compound = takeCompound(taken?.point ?? aimed.point);
          if (compound.consumed) { if (compound.track) acquire(compound.track); if (compound.base) fromBase(compound.base); return; }
          const where = compound.point;
          if (step) { void feedPoint(clickPoint(step, raw, where), undefined, step.snap ? where : undefined); acquire(where); return; }
          if (gestureClick(where, raw, taken?.typed)) return;
          // A plain click on a side of what is already selected: its edge palette (forum topic 375), not the pick again.
          const hitId = pickAny(raw, true);
          if (hitId && !e.shiftKey && !e.ctrlKey && !e.metaKey && !e.altKey && useUi.getState().selected.includes(hitId) && editor.paletteAt(raw)) return;
          pickByMods(hitId, modsOf(e), currentNavStyle(), clickAddsNow());
        }}
        onPointerLeave={() => { setCycleSource(null, cycleKey); setHover(null); setHoverId(null); trackTagHover(null, { pickElement: () => null, pickTag: () => null, anyTags, busy: true }); editor.onPointerLeave(); }}
        onContextMenu={(e) => e.preventDefault()}
        onDoubleClick={(e) => {
          // While drawing, a double-click finishes as Enter does (decision 1195).
          if (useCad.getState().step) { void doubleClickStep(); return; }
          if (tool?.gesture) { const act = gestureDoubleClick(tool.gesture, pts.length, !!picked.current); if (act) finishGesture(act); return; }
          const r = ref.current!.getBoundingClientRect();
          const w = toWorld(e.clientX - r.left, e.clientY - r.top);
          // The element's edit mode (doubleClickEdit.ts, forum topic 383): a view, a dimension, a text, a curtain wall's panels…
          doubleClickEdit(pickAny(w) ?? null, 'drawing', w);
        }}>
        <rect width="100%" height="100%" className="paper" />
        {backdrop && <g className="plan-underlay reference-backdrop" aria-label="Backdrop" style={{ opacity: 0.35, filter: 'grayscale(1)' }} pointerEvents="none"><DrawingLayer drawing={backdrop} toScreen={toScreen} pxPerMetre={v.scale} onDark={onDark} screen={size} /></g>}
        {drawing && <DrawingLayer drawing={drawing} toScreen={toScreen} pxPerMetre={v.scale} onDark={onDark} screen={size} />}
        {markPaths((linkedMarks ?? []).filter((m) => targets.size > 0 && markSelected(m.id, targetList) && !markSelected(m.id, shown)), 'tag', toScreen).map((p) => (
          <path key={p.key} className="plan-mark tag-target" d={p.d} />
        ))}
        {hoverId && !markSelected(hoverId, shown) && markPaths((linkedMarks ?? []).filter((m) => m.id === hoverId || markSelected(m.id, [hoverId])), 'hover', toScreen).map((p) => (
          <path key={p.key} className="plan-mark plan-hover-mark" aria-hidden="true" d={p.d} />
        ))}
        {markPaths((linkedMarks ?? []).filter((m) => markSelected(m.id, shown)), 'sel', toScreen).map((p) => (
          <path key={p.key} className="plan-mark selected" d={p.d} />
        ))}
        {partHover && !partGhost && markPaths([partHover], 'partdim-hover', toScreen).map((p) => (
          <path key={p.key} className="plan-mark plan-hover-mark" aria-hidden="true" data-testid="part-dim-hover" d={p.d} />
        ))}
        {partGhost && markPaths([{ id: partGhost.mark.id, segments: partGhost.mark.segments.map((c, i) => c + (i % 2 ? partGhost.by.y : partGhost.by.x)) }], 'partdim-ghost', toScreen).map((p) => (
          <path key={p.key} className="plan-preview" data-testid="part-dim-ghost" d={p.d} fill="none" stroke="currentColor" strokeDasharray="5 4" opacity={0.7} />
        ))}
        {datum && <DatumMark at={toScreen(datum)} to={pts.length === 0 && hover ? toScreen(hover.point) : null} />}
        {pts.length > 0 && (() => {
          // The next point: the cursor's, or where a typed length puts it.
          const cur = hover ? (live.owner === 'tool' && (live.len || live.ang || live.rel) ? livePoint({ ...live, cursor: hover.point }) : null) ?? hover.point : null;
          const chain = [...pts, ...(cur ? [cur] : [])].map(toScreen);
          const closed = tool?.gesture?.kind === 'polygon' || tool?.gesture?.kind === 'rectangle';
          const d = tool?.gesture?.kind === 'rectangle' && chain.length === 2
            ? `M${chain[0].x} ${chain[0].y}H${chain[1].x}V${chain[1].y}H${chain[0].x}Z`
            : chain.map((q, i) => `${i ? 'L' : 'M'}${q.x} ${q.y}`).join('') + (closed && chain.length > 2 ? 'Z' : '');
          // Measure (forum topic 360): each placed leg's length at its middle, every corner's angle (decision 1166), the running total by the cursor.
          const measuring3 = [...pts, ...(cur ? [cur] : [])].map((q) => ({ x: q.x, y: q.y, z: 0 }));
          const info = tool?.legLabels && tool.liveInfo ? tool.liveInfo(measuring3) : null;
          const c = chain[chain.length - 1];
          return (
            <>
              <path className="plan-preview" d={d} fill="none" stroke="currentColor" strokeDasharray="5 4" opacity={0.7} />
              {tool?.legLabels && (
                <g className="plan-preview" data-testid="measure-preview">
                  <MeasureMarks chain={measuring3} placed={pts.length} project={toScreen} />
                  {info && c && <text x={c.x + 14} y={c.y + 30} data-testid="measure-total">{info}</text>}
                </g>
              )}
            </>
          );
        })()}
        {heldMeasure?.where === 'drawing' && tool?.legLabels && pts.length === 0 && <g className="plan-preview"><MeasureMarks chain={heldMeasure.points} placed={heldMeasure.points.length} project={toScreen} held /></g>}
        {box && <SelectRegion d={box} />}
        {editor.render}
        <Crosshair at={hover ? toScreen(hover.point) : null} width={size.w} height={size.h} />
        <DrawingOverlays toScreen={toScreen} toWorld={toWorld} scale={v.scale} view={{ id: id ?? null }}
          drawing={drawing ? { kind: drawing.kind, frame: drawing.frame, depth: drawing.depth, clip: drawing.clip, frames: drawing.frames, developed: (drawing.frames?.length ?? 0) > 0, marks: drawing.marks } : null} />
        {(cadStep || editor.dragging || dragTrace || (tool?.gesture && hover)) && <CadOverlay aimed={hover} toScreen={toScreen} />}
        <MarqueeShape viewId={id} toScreen={toScreen} toWorld={toWorld} inRegion={viewInRegion} />
      </svg>
      {drawing?.problem && <div className="error-text view-problem">{drawing.problem}</div>}
      {/* A text edited on the drawing (forum topic 409). */}
      <InPlaceText toScreen={toScreen} pxPerMetre={v.scale} marks={drawing?.marks} viewIds={[id]} />
      {active && <LiveBox toScreen={toScreen} />}
      {active && <LiveBar />}
      <CommandLine />
    </div>
  );
}
