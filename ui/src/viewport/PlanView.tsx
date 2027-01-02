/**
 * The plan of one storey: the engine's plan items for it, drawn in SVG, and
 * the gestures the active tool needs (adapted from BubbleBIM Pro's plan
 * view). North is up; metres inside, mm shown. Every gesture ends in one
 * engine command. Hold Shift to square a line; Esc drops the gesture.
 */

import { membersOf, pickTarget, shownSelection, useExpansion } from '../platform/groups';
import { drillInside, pickByMods, pickClick, pickRegion, useDrill, wholeOf } from '../platform/assemblies';
import { modsOf, pansIn2d, regionMode, regionSelection, wheelFactor, type Mods } from '../app/navStyle';
import { clickAddsNow, currentNavStyle, dragMovesNow } from '../app/navStyleStore';
import { orthophotos } from './textures';
import { useEffect, useMemo, useRef, useState } from 'react';
import { useLeanCallback } from '../app/leanCallback';
import { ArrowUpDown, Compass, FileDown, Footprints, Layers, MousePointer2, PenLine, RotateCw } from 'lucide-react';
import { openContextMenu } from '../shell/ContextMenu';
import { currentDxfProfile, dxfProfiles, profileArg, profileItems } from './dxfProfiles';
import { selectionItems } from '../shell/selectionMenu';
import { openContextOrQuad, quadWanted } from '../shell/quad';
import { viewHideItems } from '../shell/viewHideMenu';
import { regionOf, viewSheetItems } from '../shell/browserFind';
import { dimensionItems } from '../modules/drafting/dimensionMenu';
import { lockedLayerNames, onLockedLayer } from './cad/lockedLayers';
import { useLayers } from './cad/layers';
import { noteAxisClick } from '../modules/drafting/gridDims';
import { menuFor } from './ownMenu';
import { symbolMenuItems } from '../modules/core/symbols/symbolTools';
import { drawOrderItems, isDrafted } from './drawOrder';
import { num } from '../engine/model';
import { useWalk, walkInto } from './walk';
import { notify, select, setTool, useUi } from '../app/store';
import { clickTarget, isBackgroundReference, takesNode, takesPick, useSelectFilter } from '../app/selectFilter';
import { useViewTheme } from '../app/viewTheme';
import { usePaneActive, usePaneField } from '../app/pane';
import { activeStorey, editSequence, execute, onUndone, query, undo, useSession } from '../engine/session';
import { ownPlanOf, underlayViewIdOf } from './storeyPlan';
import { useLevelXrefs, XrefCanvas } from './XrefCanvas';
import { xrefAt, xrefBounds, xrefShapesNear } from './xrefs';
import type { NodeDto, RenderItem } from '../engine/protocol';
import type { FaceHit, Vec2 } from '../platform/module';
import { aimedAt, priorityAt } from './cad/priority';
import { askPlacement, findTool, useToolTick } from '../platform/modules';
import { gestureDoubleClick, gestureKey, repeatsLastPoint, type GestureKeyAction } from './gestureKeys';
import { setDrawnPath } from './drawnPath';
import { previousRef } from './angleDims';
import { placedAt, reasonLines, requestFor, resetPlacement, setPlacing, usePlacement, verdictFor } from '../platform/placement';
import { useGripEditor } from './GripLayer';
import { LiveBar, LiveBox } from './LiveBox';
import { InPlaceText } from './inPlaceText/InPlaceText';
import { liveBegin, liveCommit, liveCursor, liveEnd, livePoint, liveTaken, parseLength, useLive } from './liveInput';
import { useHighlight } from '../app/highlight';
import { isPickArea, markIds, markSelected, nearestOf, pickAllAt, pickAt, regionIds } from './planPick';
import { dismissHeldMeasure, useMeasureHeld } from '../modules/core/measure';
import { MeasureMarks } from '../modules/core/MeasureMarks';
import { baseMoved, clearRefDirection, pickRefEdge, REF_COMMANDS, shapeSegments, takesRefDirection, useRefDirection } from './refDirection';
import { clearCycle, cycledId, cycleOpen, setCycleSource, usePickCycle, withFirst, type CycleSource } from './pickCycle';
import { markPaths } from './markPaths';
import { holdRefresh } from './tabHold';
import { autoholdOn, clickEnds, onAutoholdCancel, releaseEnds } from '../app/autohold';
import { markOwner } from './planPick';
import { boxOutcome, dragTo, regionBox, regionTestOf, SelectRegion, useLassoKey, type SelectDrag } from './selectDrag';
import { MarqueeShape } from './MarqueeOverlay';
import type { RegionTest } from './selectBox';
import { fadesDrawing, inScope, pickable, pickableMarks, useScope } from '../platform/scope';
import { pairs } from './snap';
import { formatLength, lengthText } from '../engine/unitsStore';
import { completeTool } from './tools';
import { drawsThroughInsets, insetUnder } from './insetMap';
import { DrawingLayer } from './DrawingLayer';
import { PlanOverlays } from './PlanOverlays';
import { useShallow } from 'zustand/react/shallow';
import { useDisplay } from '../app/display';
import { gridSnapStep, gridStepAt, setPrefs, useGridScale, usePrefs } from '../app/prefs';
import { exportFile, planFileName } from '../engine/files';
import { planViewAttr } from './planMapping';
import { basePoint, surveyPoint, fromFrame, isIdentity, setTrueNorth, toFrame, trueNorthTurn, turn, ucsOf, useLocation, useTrueNorth, viewTrueNorth } from '../app/location';
import { UcsIcon } from './UcsIcon';
import { drawnFrom, drawsOnDark, useDrawing } from './drawing';
import { VIEW_KEPT } from '../shell/settingsScope';
import { isReferenceView, shownReferenceViews, useDrawings, referenceUseIn } from './references';
import { isViewReference, nextTraceReference, referenceViews, storeysByHeight, toggleTrace, useTraceRef } from './traceReference';
import { OverflowRow, Rank } from '../app/OverflowRow';
import { setUnderlay, setViewUnderlayStyle, tintMatrix, useUnderlay, useUnderlayStyle, viewUnderlayStyle, type UnderlayStyle } from './underlay';
import { doubleClickEdit } from './doubleClickEdit';
import { dimensionValueAt, editDimension } from './dimensionEdit';
import { CadOverlay } from './cad/canvas';
import { Crosshair } from './Crosshair';
import { placeAlong, placeAlongStepped, useStepAlong } from '../platform/anchor';
import { fromBase, setDatum, useDatum } from './datum';
import { DatumMark } from './DatumMark';
import { snapShapes, useCadCanvas, type Aimed, type OwnGuide } from './cad/aim';
import { WALL_CLASSES, elementCenters, elementCurves, gridAxisShapes, wallAxes, wallAxisPoints } from './cad/elementSnaps';
import { cornerSnapLines } from './wallCorners';
import { clearShown, hiddenInDrawing, publishShown, shownItems, shownWholeOf } from './cad/shown';
import { CommandLine } from './cad/CommandLine';
import './cad/ucs';
import './cad/plan';
import { FOLLOW_UCS, normalizeDeg, orientationOf, screenAxes, screenCorners, setOrientation, turnOf } from './orientation';
import { ask, numberField } from '../shell/AskBox';
import { clickPoint, doubleClickStep, feedPoint, finishStep, startCommand, useCad } from './cad/session';
import { toolMenuItems } from './cad/toolMenu';
import { overridePress, spendOverride } from './cad/snapOverride';
import { canvasCursorClass, selectingGesture } from './toolCursor';
import { takeCompound } from './cad/snapCompound';
import { tagTargets, trackTagHover, useTagHover, viewHasTags } from './tagTarget';
import { carryBegin, carryBy, carryEnd, carrying, useTrace } from './moveTrace';
import type { Shape } from './cad/shapes';
import { actualScale, clampPlanScale, planMaxScale, boundsOf, coreBounds, cropCorners, framing, middleDouble, popHistory, pushHistory, recall, remember, lockedView, noteLockSource, subscribeLockSource, useZoomHost, wheelGesture, wheelZoom, type Bounds, type View2, type ZoomHost } from './zoom';
import { useFlatNavigator } from './useViewNavigator';
import { ScaleChip, ScalePicker, StructurePicker } from './ScaleChip';
import { ViewZoom } from './ViewZoom';
import { DisplayMenu2D } from './DisplayMenu2D';
import { DASHES, onPaper, planDetail, shownAt } from './planDetail';
import { useLineTypes } from '../modules/core/lineTypes/lineTypes';
import { arcFromCenterStartEnd, arcLength, arcOf, arcShape, arcTangentFrom, axisLine, circleFromTwoTangentsAndPoint, isArc, middle, riseThrough, tanTanThrough, tangentAt } from './arc';
import { SmoothCurve } from './cad/smoothCurve';
import { PICKED, arrivingDir, circleOutline, ellipseOutline, loopOf, pickOutline, rectangleOutline, rotatedRectangleOutline, rotatedWidth, tangentRise, useOutlineShape } from './outlineShape';
import { useLang } from '../i18n';
import { others, reportPresence, useShare } from '../engine/share';
import { useInterface } from '../app/interface';
import { missionTargets, useOnboarding } from '../app/onboarding';
import { equalSpacingMagnets, storeyAnchorPoints } from './smartMagnets';

/** The radius of the arc from a to b through p (Infinity: in line). */
function radiusOf(a: Vec2, b: Vec2, p: Vec2): number {
  const rise = riseThrough(a, b, p), c = Math.hypot(b.x - a.x, b.y - a.y);
  return rise === 0 ? Infinity : (c * c / 4 + rise * rise) / (2 * Math.abs(rise));
}
import { KeyPlan } from './KeyPlan';
import { chainClick, chainCloseStep, closeTarget, isChain, setChainClosable, useChainClose, type ChainRun } from './chainClose';
import { endDirection, isArcChain, isMixedChain, keepsDot, pieceTail, pointsBack, runBefore } from './chainArcs';
import { chainBackAction, setChainBackAvailable, trailPush, trailUndone, useChainBack, type TrailEntry } from './chainTrail';
import { isLinkedKey, useLinkedPicks, withLinked } from './linkedPicks';
import { FirstSteps } from '../shell/FirstSteps';
import { Docked } from '../shell/OverlayDock';

type View = View2; // scale = px per metre
/** Pixels per metre: from a site of kilometres (a railway, a road) to a detail. */
/** The grid's step for a zoom: the first of 1, 5, 25, 100, 500… m that stays 12 px apart or more on screen. */

const KIND_ORDER: Record<string, number> = { grid: 0, overhead: 1, ridge: 2, hip: 2, valley: 2, break: 2, outline: 3, cut: 4, symbol: 5, heavy: 5, label: 6 };

/** Into a room in 3D: the eye over its floor (its body's foot, else the storey's level), inside its outline (walk.ts). */
function walkIntoRoom(room: NodeDto, item: RenderItem, storeyElevation: number) {
  const outline = item.plan.find((p) => p.kind === 'room')?.points;
  if (!outline) return;
  let floor = Infinity;
  for (let k = 2; k < item.positions.length; k += 3) floor = Math.min(floor, item.positions[k]);
  const start = walkInto(room.name, outline, item.plan.filter((p) => p.kind === 'roomIsland').map((p) => p.points), Number.isFinite(floor) ? floor : storeyElevation);
  if (!start) return;
  useWalk.setState({ start });
  useUi.setState({ view: '3d' });
}

export function PlanView() {
  // The project's own line types are drawn with their dashes (they join the table the plan dashes by).
  useLineTypes();
  const svgRef = useRef<SVGSVGElement>(null);
  const [size, setSize] = useState({ w: 0, h: 0 });
  const [pts, setPts] = useState<Vec2[]>([]);
  // Reference point before placing the first point (forum #126): Space switches distance/angle and X/Y offsets.
  // Shared with sections and set by F6 as well (viewport/datum.ts, forum topic 226).
  const refPt = useDatum((d) => d.pt);
  const refMode = useDatum((d) => d.mode);
  // A command asking for a point: From's base is marked for it as for a tool (forum topic 538).
  const cadAsks = useCad((s) => s.step?.want === 'point');
  const setRefPt = (p: Vec2 | null) => setDatum(p, 'polar');
  const [pickRef, setPickRef] = useState(false);
  // A shaped outline's edges as drawn (forum topic 97): edge i's rise, from pts[i] to pts[i + 1].
  const rises = useRef<number[]>([]);
  // Redraws the plan when a tool's hover has its answer (a contour found under the cursor).
  const [, setHoverTick] = useState(0);
  useEffect(() => { rises.current = pts.length < 2 ? [] : rises.current.slice(0, pts.length - 1); }, [pts]);
  const [hover, setHover] = useState<Aimed | null>(null);
  /** What a click would select under the cursor now (the outline lit; null while a tool or a step takes the point). */
  const [hoverId, setHoverId] = useState<string | null>(null);
  const [faceHover, setFaceHover] = useState<{ at: Vec2; label: string; outline: Vec2[] } | null>(null);
  const faceReq = useRef(0);
  /** Where the cursor is, unsnapped: what a pick reads, and the side of a wall a door opens to. */
  const rawHover = useRef<Vec2 | null>(null);
  const cycleSource = useRef<CycleSource | null>(null);
  /** The pointer's last place on screen (client pixels), for what Tab let go takes. */
  const lastClient = useRef<{ x: number; y: number } | null>(null);
  // Space while a tool is on changes what its ghost shows.
  useToolTick((s) => s.n);
  usePlacement((s) => s.verdict); // a module's answer to whether a door or window fits where the cursor is
  const lang = useLang((s) => s.lang); // its reason, written by the cursor, in the language the interface speaks
  const [ortho, setOrtho] = useState(false);
  /** A press: where, the view then, whether it moved; `carry`: the selection it was pressed on (a drag moves it, or copies it with Ctrl), from `base` (the press, snapped). */
  const drag = useRef<{ x: number; y: number; view: View; moved: boolean; carry?: string[]; copy?: boolean; base?: Vec2; pan?: boolean; /** Pressed on an element that is not selected, to be moved: selected when the drag starts (reports #275, #313). */ pre?: string } | null>(null);
  /** A selection box or lasso being dragged (screen px): left to right a window, right to left crossing; Space turns the box into a lasso. */
  const [box, setBox] = useState<SelectDrag | null>(null);
  useLassoKey(!!box, setBox);

  const render = useSession((s) => s.render);
  const nodes = useSession((s) => s.nodes);
  const relations = useSession((s) => s.relations);
  useUi((s) => s.storeyId);
  const storey = activeStorey();
  const selected = useUi((s) => s.selected);
  // The others of a shared session (docs/plan-multiplayer.md): their selections and cursors on this storey.
  const participants = useShare((s) => s.participants);
  const welcome = useShare((s) => s.welcome);
  const peers = participants.length > 1 ? others(participants, welcome) : [];
  const toolId = useUi((s) => s.tool);
  const tool = findTool(toolId);
  useEffect(() => { if (tool?.gesture?.kind !== 'face') setFaceHover(null); }, [tool]);
  useEffect(() => { setRefPt(null); setPickRef(false); }, [tool?.id]);
  useEffect(() => { if (pts.length > 0) { setRefPt(null); setPickRef(false); } }, [pts.length]);
  const canRef = pts.length === 0 && !!tool?.gesture && (tool.gesture.kind === 'point' || tool.gesture.kind === 'twoPoints' || tool.gesture.kind === 'polyline' || tool.gesture.kind === 'polygon' || tool.gesture.kind === 'rectangle' || tool.gesture.kind === 'threePoints');
  // The generated drawing of this storey's plan (its own view, else the storey's), the modelling lines over it only where selected.
  const planViewId = usePaneField('planViewId');
  const active = usePaneActive();
  const planDrawing = useUi((s) => s.planDrawing);
  const onDark = drawsOnDark(useViewTheme());
  // The plan view open, else the level's own (its imported DXF and drafting are on it: a tester's report #113), else its default plan.
  const ownPlan = storey ? ownPlanOf(nodes, storey.id, planViewId) : null;
  const drawing = useDrawing(storey ? ownPlan ?? `plan:${storey.id}` : null, planDrawing);
  // A plan seen from below (a reflected ceiling plan): a ceiling's whole area is picked (planPick.ts).
  const ceilingPlan = !!ownPlan && nodes.get(ownPlan)?.props.look === 'up';
  // A site plan or a location plan (docs/site-plans.md): the whole model from above, so no reference level or view range of its own.
  const siteView = ownPlan && typeof nodes.get(ownPlan)?.props.site === 'string' ? nodes.get(ownPlan)! : null;
  // The level's linked DXFs (File → Link DXF…, decision 2400): drawn from their tiles under the drawing, snapped to near the cursor.
  const levelXrefs = useLevelXrefs(storey && !siteView ? storey.id : null);
  // A plan's own row for a linked DXF (forum topic 270): hidden here, its opacity, over the drawing.
  const xrefUse = (id: string) => { const l = nodes.get(id); return l ? referenceUseIn(ownPlan ? nodes.get(ownPlan) : undefined, l) : null; };
  // Only the plan's rows change what is shown: an edit elsewhere leaves the linked drawing as it was (it is never redrawn by one).
  const planRefsKey = JSON.stringify((ownPlan ? nodes.get(ownPlan)?.props.references : null) ?? null);
  const { xrefs, underXrefs, overXrefs, xrefOpacity } = useMemo(() => {
    const shown = levelXrefs.filter((x) => xrefUse(x.id)?.visible !== false);
    const op: Record<string, number> = {};
    for (const x of shown) op[x.id] = xrefUse(x.id)?.opacity ?? 1;
    return { xrefs: shown, underXrefs: shown.filter((x) => !xrefUse(x.id)?.over), overXrefs: shown.filter((x) => xrefUse(x.id)?.over), xrefOpacity: op };
  }, [levelXrefs, planRefsKey]); // eslint-disable-line react-hooks/exhaustive-deps
  const xrefOpacityOf = useMemo(() => (id: string) => xrefOpacity[id] ?? 1, [xrefOpacity]);
  // Another storey beneath this one, faded: seen and snapped to, never picked.
  // The reference level: the plan's own view's (kept with the project), else the one remembered in this browser for the level.
  const remembered = useUnderlay((u) => (storey ? u.of[storey.id] : undefined));
  const ownUnder = ownPlan ? nodes.get(ownPlan)?.props.underlay : undefined;
  const underId = typeof ownUnder === 'string' ? ownUnder : ownPlan ? undefined : remembered;
  const under = underId && underId !== storey?.id && underId !== ownPlan && nodes.get(underId) && !(ownPlan && typeof nodes.get(ownPlan)?.props.site === 'string') ? underId : null;
  // Trace (forum topics 436, 270): the reference hidden or shown again for the session, one key or the bar's button; nothing kept.
  const traceKey = ownPlan ?? (storey ? `plan:${storey.id}` : 'plan:none');
  const traceOff = useTraceRef((t) => !!t.off[traceKey]);
  // The reference is a level (its plan as shown) or, since stage 4, any other plan view or a reference. A plan's model only,
  // none of its annotations (forum topic 421, §5c: no second grid); a reference (a drafting view) is drawn whole by the engine.
  const underDrawing = useDrawing(under && !traceOff ? (isViewReference(nodes, under) ? under : underlayViewIdOf(nodes, under)) : null, true, true);
  // The references this plan shows (forum topic 270): their own drawings, under or over this one, with their opacity.
  const planNode = ownPlan ? nodes.get(ownPlan) : undefined;
  const refViewsKey = useMemo(() => { const o: string[] = []; for (const n of nodes.values()) if (isReferenceView(n)) o.push(n.id); return o.join('|'); }, [nodes]);
  const refUses = useMemo(() => shownReferenceViews(nodes, planNode), [planRefsKey, refViewsKey]); // eslint-disable-line react-hooks/exhaustive-deps
  const refDrawings = useDrawings(refUses.map((r) => r.id));
  // Its look (a tint colour, its opacity; forum topic 436), kept with the plan's view (decision 2591); a plan whose view keeps none
  // shows what this browser remembered for it before (by its view's id, else its level's), adopted into the view at its first change.
  const legacyStyle = useUnderlayStyle((u) => u.of[ownPlan ?? (storey ? storey.id : 'none')]);
  const keptStyle = viewUnderlayStyle(ownPlan ? nodes.get(ownPlan)?.props.underlayStyle : undefined, legacyStyle);
  // A drag of the opacity or a pick in the colour dialog is drawn as it goes and kept once, at its end: one undo step.
  const [draftStyle, setDraftStyle] = useState<{ key: string; style: UnderlayStyle } | null>(null);
  const underStyle = draftStyle && draftStyle.key === (ownPlan ?? storey?.id ?? '') ? draftStyle.style : keptStyle;
  /** Keeps the look in the plan's view: a level's default plan becomes its plan view, its browser's reference level going along. */
  const keepUnderStyle = (patch: Partial<UnderlayStyle>) => {
    if (!storey) { setDraftStyle(null); return; }
    // The draft stays drawn until the view's new look comes back (or the change is refused), so it does not flash back.
    void setViewUnderlayStyle(ownPlan ?? `plan:${storey.id}`, keptStyle, patch, ownPlan ? null : remembered).catch(() => null).finally(() => setDraftStyle(null));
  };
  /** The Trace reference stepped: the level below, the level above, none (kept with the plan as the Underlay list keeps it). */
  const cycleTrace = () => {
    if (!storey) return;
    const next = nextTraceReference(storeysByHeight(nodes), storey.id, under);
    if (ownPlan) void execute('view.setUnderlay', { id: ownPlan, storeyId: next });
    else setUnderlay(storey.id, next);
    if (traceOff) toggleTrace(traceKey);
  };
  // The keys (app.trace, app.traceCycle) act on the plan in front.
  const traceToggleN = useTraceRef((t) => t.toggleN);
  const traceCycleN = useTraceRef((t) => t.cycleN);
  useEffect(() => { if (traceToggleN > 0 && active) { if (under) toggleTrace(traceKey); else cycleTrace(); } }, [traceToggleN]); // eslint-disable-line react-hooks/exhaustive-deps
  useEffect(() => { if (traceCycleN > 0 && active) cycleTrace(); }, [traceCycleN]); // eslint-disable-line react-hooks/exhaustive-deps
  // The view (centre, zoom) is remembered per plan for the session, so the tab comes back as it was left.
  const key = ownPlan ?? (storey ? `plan:${storey.id}` : 'plan:none');
  const [view, setView] = useState<View>(() => recall<View>(key) ?? { cx: 4, cy: 2, scale: 60 });
  // The zoom the snap step follows, for the status line to say the step really used (forum topic 226).
  useEffect(() => { useGridScale.setState({ scale: view.scale }); }, [view.scale]);
  // The view held is the key's only once it was recalled or framed for it: another plan's framing (a new plan view
  // opened from one zoomed in, 318 %) is never remembered as this one's (decision 399).
  const viewKey = useRef<string | null>(recall<View>(key) ? key : null);
  useEffect(() => { if (viewKey.current === key) { remember(key, view); noteLockSource(key, view, usePrefs.getState().lockPlanOptOut); } }, [key, view]);
  // Live sync in Split View (forum topic 561): when Lock view between plans is on and another plan pans/zooms, follow it.
  useEffect(() => subscribeLockSource((src) => {
    const prefs = usePrefs.getState();
    if (!prefs.lockPlanViews || prefs.lockPlanOptOut.includes(key) || src.key === key) return;
    setView((cur) => (
      Math.abs(cur.cx - src.view.cx) < 1e-6 &&
      Math.abs(cur.cy - src.view.cy) < 1e-6 &&
      Math.abs(cur.scale - src.view.scale) < 1e-6
    ) ? cur : { ...src.view });
  }), [key]);
  /** A zoom the user can come back from (ZP). */
  const go = useLeanCallback((v: View) => { setView((old) => { pushHistory(key, old); return v; }); }, [key]);

  useEffect(() => {
    const el = svgRef.current;
    if (!el) return;
    const ro = new ResizeObserver(([e]) => setSize({ w: e.contentRect.width, h: e.contentRect.height }));
    ro.observe(el);
    return () => ro.disconnect();
  }, []);

  // A new tool starts a new gesture.
  const toolMode = tool?.mode?.();
  // A method chosen between the pieces of a running chain keeps the dot it goes on from (forum topic 477); else it starts over.
  const modeSeen = useRef({ toolId, toolMode });
  const dotNow = useRef<{ run: ChainRun | null }>({ run: null });
  useEffect(() => {
    const was = modeSeen.current;
    modeSeen.current = { toolId, toolMode };
    if (was.toolId === toolId && keepsDot(dotNow.current.run, pts, tool?.gesture)) return;
    setPts([]);
  }, [toolId, toolMode]); // eslint-disable-line react-hooks/exhaustive-deps
  // The points placed, told to a tool that writes them (Measure's coordinates on the command line, in-app report #261).
  useEffect(() => { tool?.pointsPlaced?.(pts, 'plan'); }, [pts]); // eslint-disable-line react-hooks/exhaustive-deps

  // True north up (decision 447): the plan turned on screen by the angle to true north, chosen per plan; drawn,
  // snapped and picked through these two, so all of it turns together. Sheets and the PDF keep project north up.
  const northAngle = useLocation((st) => basePoint(st.loc).northAngle);
  // A plan view's own orientation (decision 526): kept with the view, printed as shown; it takes over from true north up.
  const ucsAngle = useLocation((st) => ucsOf(st.loc)?.angle ?? null);
  const orientationValue = ownPlan ? nodes.get(ownPlan)?.props.orientation : undefined;
  const orientation = orientationOf(orientationValue, ucsAngle == null ? null : { origin: { x: 0, y: 0 }, angle: ucsAngle });
  const oriented = Math.abs(orientation) > 1e-9;
  // Kept with the plan's view (decision 2591); a view that says nothing shows what this browser remembered for the plan before.
  const northOn = viewTrueNorth(ownPlan ? nodes.get(ownPlan)?.props.trueNorth : undefined, useTrueNorth((st) => st.on[key]));
  const trueNorth = !oriented && northOn && Math.abs(northAngle) > 1e-9;
  const rot = oriented ? turnOf(orientation) : trueNorth ? trueNorthTurn(northAngle) : 0;
  /** The axes ortho, polar tracking and the grid follow in a turned plan with no UCS: the screen's. */
  const axes = useMemo(() => (oriented ? screenAxes(orientation) : null), [oriented, orientation]);
  const toScreen = useLeanCallback((p: Vec2) => {
    const d = turn({ x: p.x - view.cx, y: p.y - view.cy }, rot);
    return { x: d.x * view.scale + size.w / 2, y: size.h / 2 - d.y * view.scale };
  }, [view, size, rot]);
  const toWorld = useLeanCallback((x: number, y: number): Vec2 => {
    const d = turn({ x: (x - size.w / 2) / view.scale, y: (size.h / 2 - y) / view.scale }, -rot);
    return { x: d.x + view.cx, y: d.y + view.cy };
  }, [view, size, rot]);
  /** A screen move (pixels) as a move in the plan. */
  const screenDelta = (dx: number, dy: number, scale: number): Vec2 => turn({ x: dx / scale, y: -dy / scale }, -rot);
  /** Framing for points of the plan as the screen shows them (turned to true north or not). */
  const frameOn = useLeanCallback((pts: Vec2[], pad: number, min: number, max: number): View => {
    const q = pts.map((p) => turn(p, rot));
    const v = framing([Math.min(...q.map((p) => p.x)), Math.min(...q.map((p) => p.y)), Math.max(...q.map((p) => p.x)), Math.max(...q.map((p) => p.y))], size, pad, min, max);
    const c = turn({ x: v.cx, y: v.cy }, -rot);
    return { ...v, cx: c.x, cy: c.y };
  }, [size, rot]);
  const corners = (b: Bounds): Vec2[] => [{ x: b[0], y: b[1] }, { x: b[2], y: b[1] }, { x: b[2], y: b[3] }, { x: b[0], y: b[3] }];

  // The shown storey only.
  // The storey's items, each with the plan items its plan's scale draws (a track: its axis at 1:2000, its rails at 1:500, every sleeper at 1:100).
  const detail = planDetail(drawing?.scale ?? 100);
  // What is sized on paper (an MEP device's symbol) at the plan's scale, as its drawing has it, so the selection and the picks lie on it.
  const paperScale = drawing?.scale ?? 100;
  // A furniture type's plan symbol per level of development (decision 1022): the one the drawing's level draws.
  const lod = drawing?.lod ?? null;
  const items = useMemo(() => [...render.values()].filter((r) => r.storeyId === storey?.id)
    .map((r) => (r.plan.every((it) => shownAt(it, detail, lod) && !it.paper) ? r : { ...r, plan: r.plan.filter((it) => shownAt(it, detail, lod)).map((it) => onPaper(it, paperScale)) })), [render, storey?.id, detail, lod, paperScale]);
  // What the snaps and the selection take: only the elements the view's drawing shows (forum #31, decisions 491 and 498), all
  // of them over modelling lines; a part of a whole drawn as one keeps its own lines (drilling into assemblies).
  // An element made since the drawing was asked for (the wall just drawn) snaps until the next drawing comes (forum topic 373).
  const snapItems = useMemo(() => {
    const known = drawing ? drawnFrom.get(drawing) : undefined;
    return shownItems(items, drawing, shownWholeOf(relations, (id) => wholeOf(id, nodes, relations)), known ? (id) => nodes.has(id) && !known.has(id) : undefined);
  }, [items, drawing, nodes, relations]);
  // Forum topic 151: with the Wall axis snap on, a wall's axis ends are its (named so, and taken after the drawn lines' ends and
  // crossings); off, they stay the endpoints they always were.
  const wallAxisOn = usePrefs((p) => p.snapModes.includes('wallAxis'));
  const snapPoints = useMemo(() => snapItems.flatMap((r) => {
    const own = pairs(r.snaps ?? []);
    if (!wallAxisOn || !WALL_CLASSES.has(nodes.get(r.nodeId)?.type ?? '')) return own;
    const ends = wallAxisPoints([r], nodes);
    return own.filter((q) => !ends.some((e) => Math.hypot(e.x - q.x, e.y - q.y) < 1e-9));
  }), [snapItems, wallAxisOn, nodes]);
  // And each wall's reference line carried on to the corner it makes with the wall joined to it (forum topic 366, decision 1077).
  const snapWallAxes = useMemo(() => [...wallAxes(snapItems, nodes),
    ...cornerSnapLines(nodes, relations, new Set(snapItems.map((r) => r.nodeId))).map((l) => arcShape({ a: l.a, b: l.b, rise: 0 }))], [snapItems, nodes, relations]);
  // The shown grid's axes (an IfcGrid's `axes`, each a line): the Grid axis snap and "Grid only" take them.
  const snapGridAxes = useMemo(() => snapItems.flatMap((r) => (nodes.get(r.nodeId)?.type === 'IfcGrid' ? gridAxisShapes(nodes.get(r.nodeId)?.props.axes) : [])), [snapItems, nodes]);
  const snapCurves = useMemo(() => elementCurves(snapItems, nodes), [snapItems, nodes]);
  // Marks with exact shapes or line segments are already parsed by snapShapes() with their endpoint/midpoint/centre kinds;
  // turning their flat snaps list into zero-length lines would label midpoints as endpoints (forum #111).
  const markSnaps = useMemo(() => (drawing?.marks ?? []).filter((m) => !(m as { shapes?: unknown[] }).shapes?.length && !m.segments?.length).flatMap((m) => pairs(m.snaps ?? [])), [drawing]);
  // What the tool on snaps to besides (the Pad footing tool: the columns of the storey above, decision 507).
  // eslint-disable-next-line react-hooks/exhaustive-deps
  const toolSnaps = useMemo(() => tool?.snapPoints?.(storey?.id ?? null) ?? [], [tool, storey?.id, nodes, relations]);

  // A plan cropped (made from the section box's top, its crop turned on) shows its crop region: opened and fitted on it (decision 1154).
  const cropProps = ownPlan ? nodes.get(ownPlan)?.props.crop : undefined;
  const cropped = useMemo(() => cropCorners(cropProps, turnOf(orientation)), [cropProps, orientation]);
  const croppedRef = useRef(cropped);
  croppedRef.current = cropped;
  /** What the elements and the drawing's annotations span; null when the plan is empty. */
  const extent = useLeanCallback((only?: Set<string>, clouds = true): Bounds | null => {
    const pts: Vec2[] = [];
    // A device's reach (a hydrant's 26 m) does not widen the frame.
    for (const r of items) if (!only || only.has(r.nodeId)) for (const it of r.plan) if (it.kind !== 'reach') for (let i = 0; i + 1 < it.points.length; i += 2) pts.push({ x: it.points[i], y: it.points[i + 1] });
    for (const m of drawing?.marks ?? []) if (!only || only.has(m.id)) for (let k = 0; k + 1 < m.segments.length; k += 2) pts.push({ x: m.segments[k], y: m.segments[k + 1] });
    // The links held apart, by their boxes (their elements' marks are not in the drawing: decision 4490).
    for (const l of drawing?.links ?? []) if (!only || only.has(l.id)) pts.push({ x: l.box[0], y: l.box[1] }, { x: l.box[2], y: l.box[3] });
    // A point cloud's slice (decision 396) is what the plan shows of it.
    if (!only && clouds) for (const p of drawing?.pens ?? []) for (const img of p.images ?? []) if (img.id.startsWith('pointcloud:')) for (let k = 0; k + 1 < img.corners.length; k += 2) pts.push({ x: img.corners[k], y: img.corners[k + 1] });
    // A linked DXF's extent, as a cloud's slice: framed with everything, alone on a plan with nothing else.
    const xb = !only && clouds ? xrefBounds(xrefs) : null;
    if (xb) pts.push({ x: xb[0], y: xb[1] }, { x: xb[2], y: xb[3] });
    return boundsOf(pts);
  }, [items, drawing, xrefs]);
  const fit = useLeanCallback(() => {
    if (cropped) { go(frameOn(cropped, 0.85, 0.02, 2000)); return; }
    const b = extent();
    if (b) go(frameOn(corners(b), 0.8, 0.02, 400));
  }, [extent, frameOn, go, cropped]);

  /** Each element's, annotation's and point cloud slice's box, for the model's frame (decision 446). */
  const boxes = useLeanCallback((clouds = true): Bounds[] => {
    const out: Bounds[] = [];
    const add = (pts: ArrayLike<number>) => { const b = boundsOf(pairs(pts)); if (b) out.push(b); };
    for (const r of items) { const pts: number[] = []; for (const it of r.plan) if (it.kind !== 'reach') for (let i = 0; i < it.points.length; i++) pts.push(it.points[i]); if (pts.length >= 2) add(pts); }
    for (const m of drawing?.marks ?? []) if (m.segments.length >= 2) add(m.segments);
    for (const l of drawing?.links ?? []) add(l.box);
    if (clouds) for (const p of drawing?.pens ?? []) for (const img of p.images ?? []) if (img.id.startsWith('pointcloud:')) add(img.corners);
    const xb = clouds ? xrefBounds(xrefs) : null;
    if (xb) out.push(xb);
    return out;
  }, [items, drawing, xrefs]);
  const boxesRef = useRef(boxes);
  boxesRef.current = boxes;
  /** The model framed: its main body, what stands far from it left out and said so. */
  const fitModel = useLeanCallback(() => {
    if (cropped) { go(frameOn(cropped, 0.85, 0.02, 2000)); return; }
    const c = coreBounds(boxes(false)) ?? coreBounds(boxes());
    if (!c) return;
    go(frameOn(corners(c.bounds), 0.8, 0.02, 400));
    if (c.left) notify(`Left out of the frame, far from the model: ${c.left}. ZE frames everything.`);
  }, [boxes, frameOn, go, cropped]);

  // A different storey: its remembered view, else frame it. Only then: an edit or a
  // resize keeps the view, so the effect reads the current fit through a ref, not as a dependency.
  const measured = size.w > 0 && size.h > 0;
  const fitRef = useRef(fit);
  fitRef.current = fit;
  /** The framing made by opening the plan, while the user has not moved it: framed again when the drawing comes. */
  const autoFit = useRef<{ key: string; view: View; drawn: boolean } | null>(null);
  const extentRef = useRef(extent);
  extentRef.current = extent;
  const frameNow = useLeanCallback((): View => {
    // The model first; a point cloud's slice only on a plan with nothing else (an airborne scan is a whole district).
    if (croppedRef.current) return frameOn(croppedRef.current, 0.85, 0.02, 2000);
    const c = coreBounds(boxesRef.current(false)) ?? coreBounds(boxesRef.current());
    return c ? frameOn(corners(c.bounds), 0.8, 0.02, 400) : { cx: 4, cy: 2, scale: 60 };
  }, [drawing, frameOn]);
  const frameRef = useRef(frameNow);
  frameRef.current = frameNow;
  const drawingRef = useRef(drawing);
  drawingRef.current = drawing;
  useEffect(() => {
    if (!measured) return;
    const r = recall<View>(key);
    viewKey.current = key;
    // Lock view between plans: the last plan's centre and zoom, over a remembered view (decision 3869).
    const locked = lockedView(usePrefs.getState().lockPlanViews, key, usePrefs.getState().lockPlanOptOut);
    if (locked) { autoFit.current = null; setView(locked); return; }
    if (r) { autoFit.current = null; setView(r); return; }
    const v = frameRef.current();
    autoFit.current = { key, view: v, drawn: !!drawingRef.current };
    setView(v);
  }, [key, measured]);
  // The plan's drawing come after it was framed (a point cloud's slice, the annotations): framed again, unless moved since.
  useEffect(() => {
    const a = autoFit.current;
    if (!a || a.key !== key || a.drawn || !drawing || !measured) return;
    if (view !== a.view) { autoFit.current = null; return; }
    const v = frameRef.current();
    autoFit.current = { key, view: v, drawn: true };
    setView(v);
  }, [drawing, key, measured, view]);

  // The zoom commands and keys, while this pane is in front.
  /** Zoom kept within the plan's limit, which follows its scale (7000 % of paper size at least). */
  function clampScale(s: number) { return clampPlanScale(s, shownScale); }
  const host: ZoomHost = {
    fitAll: fit,
    fitModel,
    fitSelection: () => { const b = extent(new Set(selected)); if (!b) return false; go(frameOn(corners(b), 0.6, 0.02, Math.max(1000, planMaxScale(shownScale) / 2))); return true; },
    // The window's two corners as dragged on screen: on a turned plan its box is the screen's, not the plan's.
    zoomWindow: (a, b) => go(frameOn([a, b], 0.95, 0.02, planMaxScale(shownScale))),
    actual: () => go({ ...view, scale: clampScale(actualScale(drawing?.scale ?? 100)) }),
    zoomBy: (f) => go({ ...view, scale: clampScale(view.scale * f) }),
    // A turned plan has its box on the screen's axes, not the plan's: Left, Right and Dynamic wait for it.
    visible: () => (rot === 0 && size.w > 0 && size.h > 0 ? { view, w: size.w, h: size.h } : null),
    setView: (v) => go({ ...v, scale: clampScale(v.scale) }),
    previous: () => { const p = popHistory<View>(key); if (!p) return false; setView(p); return true; },
  };
  useZoomHost(active, host);
  // A navigation provider's device (useViewNavigator.ts, SDK 1.6) pans and zooms the plan as the screen shows it (turned to
  // true north or its orientation), not as steps of the zoom history.
  useFlatNavigator(active, svgRef, {
    get: () => {
      if (!(size.w > 0 && size.h > 0)) return null;
      const c = turn({ x: view.cx, y: view.cy }, rot);
      return { cx: c.x, cy: c.y, scale: view.scale, w: size.w, h: size.h };
    },
    set: (v) => {
      const scale = clampScale(v.scale);
      const c = turn({ x: v.cx, y: v.cy }, -rot);
      setView((old) => ({ ...old, cx: c.x, cy: c.y, scale }));
      return { cx: v.cx, cy: v.cy, scale };
    },
    bounds: () => {
      const b = extent();
      if (!b) return null;
      const q = corners(b).map((p) => turn(p, rot));
      return [Math.min(...q.map((p) => p.x)), Math.min(...q.map((p) => p.y)), Math.max(...q.map((p) => p.x)), Math.max(...q.map((p) => p.y))];
    },
  });
  const middleTwice = useRef(middleDouble());
  const wheelBurst = useRef(0);
  const wheelMode = useRef(wheelGesture());

  // ─── Picking ─────────────────────────────────────────────────────────────

  // In an edit scope only its elements are picked (the rest stays to snap to).
  const scope = useScope((s) => s.scope);
  // What the selection draws highlighted: a group's members with it.
  const expansion = useExpansion((s) => s.version);
  // eslint-disable-next-line react-hooks/exhaustive-deps
  // A drafted item on a locked layer is selected but dimmed and dashed (forum topic 540): it cannot be edited.
  const lockedLayers = lockedLayerNames(useLayers());
  const shown = useMemo(() => shownSelection(selected, nodes, relations), [selected, nodes, relations, expansion]);
  const shownList = useMemo(() => [...shown], [shown]);
  // What the selected or hovered tags tag, and what the TAG command hovers (report #130).
  const tagHover = useTagHover();
  const targets = useMemo(() => tagTargets(selected, nodes, tagHover), [selected, nodes, tagHover]);
  const targetList = useMemo(() => [...targets], [targets]);
  const anyTags = useMemo(() => viewHasTags(nodes, ownPlan ?? (storey ? `plan:${storey.id}` : null)), [nodes, ownPlan, storey]);
  // The elements of links held apart: their pick marks asked near the cursor and for the selection and the tags' targets (decision 4490).
  const linked = useLinkedPicks(ownPlan ?? (storey ? `plan:${storey.id}` : null), drawing, nodes, view.scale, useMemo(() => [...selected, ...targetList], [selected, targetList]));
  /** The drawing's marks with the linked ones near the cursor: what the plain selection and the tag tool pick from (decision 4491). */
  const linkedMarks = useMemo(() => withLinked(drawing?.marks, linked.marks), [drawing, linked.marks]);
  // Drilled into a whole (platform/assemblies.ts): what is outside it dimmed, as an edit scope's is (more lightly).
  const drillPath = useDrill((st) => st.path);
  const drillOn = useDisplay((st) => st.drillSelect);
  const inside = useMemo(() => (drillOn && !scope ? drillInside(drillPath, selected, nodes, relations) : null), [drillOn, scope, drillPath, selected, nodes, relations]);
  const pickItems = useMemo(() => (scope ? snapItems.filter((r) => pickable(nodes.get(r.nodeId))) : snapItems), [scope, snapItems, nodes]);
  // The selection filter (the Select menu in the status bar, forum topic 643): what the plain selection's click, hover and Tab may take.
  const selectFilter = useSelectFilter();
  const plainItems = useMemo(() => pickItems.filter((r) => { const n = nodes.get(r.nodeId); return !n || takesNode(n, selectFilter); }), [pickItems, nodes, selectFilter]);
  const plainMarks = useMemo(() => {
    const keep = (list: typeof linkedMarks) => list?.filter((m) => takesPick(m.id, nodes, selectFilter));
    return { own: keep(drawing?.marks), linked: selectFilter.linked ? keep(linkedMarks) : keep(drawing?.marks) };
  }, [drawing, linkedMarks, nodes, selectFilter]);
  // What this plan hides, for Properties' note on an element selected from a list (decision 498).
  const paneKey = useRef(`plan:${Math.random().toString(36).slice(2)}`).current;
  useEffect(() => {
    if (!active) { clearShown(paneKey); return; }
    publishShown(paneKey, (id) => hiddenInDrawing(id, drawing, (x) => render.has(x), shownWholeOf(relations, (x) => wholeOf(x, nodes, relations))));
  }, [active, drawing, render, nodes, relations, paneKey]);
  useEffect(() => () => clearShown(paneKey), [paneKey]);
  // Tab over several elements lights the next one, and a click takes it (forum topic 105: pickCycle.ts).
  const cycleKey = useRef(`plan-cycle:${Math.random().toString(36).slice(2)}`).current;
  /** What a click at `p` takes; `withLinks`: a linked element too (the plain selection's and the tag tool's: decision 4491, never a tool's). */
  const pick = useLeanCallback((p: Vec2, types?: string[], withLinks = false): NodeDto | null => {
    {
      const id = cycledId(usePickCycle.getState().cycle, cycleKey, p, 3 / view.scale);
      const hit = id && inScope(id, nodes) && (withLinks || !isLinkedKey(id, nodes)) ? markOwner(id, nodes) : null;
      if (hit && (!types || types.includes('*') || types.includes(hit.owner.type))) return hit.pick === hit.owner.id ? hit.owner : { ...hit.owner, id: hit.pick, name: `Axis ${hit.pick.slice(hit.pick.indexOf('#') + 1)}` };
    }
    // In an edit scope, only its own marks (a sketch board's lines, forum topic 430); the rest stays to snap to. The plain
    // selection (no tool, no command) takes only what the selection filter lets it (forum topic 643): what it leaves out is passed over.
    const plain = !types && !tool?.gesture && !useCad.getState().step;
    let hit = plain
      ? pickAt(p, 6 / view.scale, plainItems, nodes, pickableMarks(withLinks ? plainMarks.linked : plainMarks.own, nodes), undefined, ceilingPlan)
      : pickAt(p, 6 / view.scale, pickItems, nodes, pickableMarks(withLinks && !types ? linkedMarks : drawing?.marks, nodes), types, ceilingPlan);
    // A terrain, an orthophoto or an underlay under the click gives way to a building element under it too (Tab still reaches it).
    if (plain && hit && selectFilter.building && isBackgroundReference(hit)) {
      const alt = clickTarget(pickAllAt(p, 6 / view.scale, plainItems, nodes, pickableMarks(withLinks ? plainMarks.linked : plainMarks.own, nodes), ceilingPlan), nodes, selectFilter);
      const n = alt ? nodes.get(alt) : null;
      if (n) hit = n;
    }
    if (hit || scope || !xrefs.length || (types && !types.includes('*') && !types.includes('LapinLink'))) return hit;
    // Nothing of the model there: a linked DXF's line picks the link, one object (in-app report #274).
    const x = xrefAt(xrefs, p, 4 / view.scale);
    return x && !(plain && !takesPick(x, nodes, selectFilter)) ? nodes.get(x) ?? null : null;
  }, [selectFilter, pickItems, plainItems, plainMarks, nodes, view.scale, drawing, linkedMarks, scope, cycleKey, ceilingPlan, xrefs, tool]);

  /**
   * The model element a command's click takes: the first under the point, or, when the command wants a kind (`accepts`: Join walls,
   * Fillet), the first of that kind lying under it, so a terrain or an orthophoto over the walls never takes the click (forum topic 643).
   */
  const pickModelWhere = useLeanCallback((p: Vec2, accepts?: (id: string) => boolean): string | null => {
    const first = pick(p, ['*'])?.id ?? null;
    if (!accepts || (first && accepts(first))) return first;
    return pickAllAt(p, 6 / view.scale, pickItems, nodes, pickableMarks(drawing?.marks, nodes), ceilingPlan).find(accepts) ?? null;
  }, [pick, pickItems, nodes, view.scale, drawing, ceilingPlan]);

  // ─── Gestures ────────────────────────────────────────────────────────────

  const chainKind = tool?.gesture?.kind;
  /** A chain tool's run (a wall drawn piece after piece): its first point, to close the perimeter on (forum topic 373). */
  const chainRun = useRef<ChainRun | null>(null);
  dotNow.current.run = chainRun.current;
  const chainClose = isChain(tool?.gesture) ? closeTarget(chainRun.current, pts) : null;
  const chainStart = (chainKind === 'polyline' || chainKind === 'polygon') && pts.length >= 2 ? pts[0] : chainClose;
  // Where a click closes what is drawn: the snap marker there says "Close".
  const closesAt = chainClose ?? (pts.length >= 3 && (chainKind === 'polygon' || (chainKind === 'polyline' && tool?.gesture?.kind === 'polyline' && tool.gesture.closes)) ? pts[0] : null);
  // The modelling lines as shapes to snap to (the drawing's own lines come from the canvas).
  const extra = useMemo(() => {
    const o: Shape[] = [];
    for (const r of snapItems) for (const it of r.plan) {
      if (it.kind === 'label' || isPickArea(it.kind) || it.kind === 'grid' || it.kind === 'reach') continue;
      const ps = pairs(it.points);
      for (let i = 0; i + 1 < ps.length + (it.closed ? 1 : 0); i++) o.push({ type: 'line', a: ps[i], b: ps[(i + 1) % ps.length] });
    }
    for (const q of [...snapPoints, ...markSnaps, ...toolSnaps]) o.push({ type: 'line', a: q, b: q });
    // A chain's or an outline's first point, to come back to and close it (forum topic 360).
    if (chainStart) o.push({ type: 'line', a: chainStart, b: chainStart });
    if (underDrawing) o.push(...snapShapes(underDrawing).shapes);
    for (const d of Object.values(refDrawings)) o.push(...snapShapes(d).shapes);
    return o;
  }, [snapItems, snapPoints, markSnaps, toolSnaps, underDrawing, chainStart, refDrawings]);
  const planViewOf = storey ? ownPlan ?? `plan:${storey.id}` : null;
  // The plan's scale: its view's (shown with modelling lines too, when no drawing is asked for), else its drawing's.
  const shownScale = Number((ownPlan ? nodes.get(ownPlan)?.props.scale : undefined) ?? drawing?.scale ?? 100);
  /** An element's modelling lines on this plan, as shapes (what MOVE and a dragged grip leave as the ghost and carry). */
  const outlines = useLeanCallback((id: string): Shape[] => {
    const r = items.find((x) => x.nodeId === id);
    if (!r) return [];
    const o: Shape[] = [];
    for (const it of r.plan) {
      if (it.kind === 'label' || isPickArea(it.kind) || it.kind === 'grid') continue;
      const ps = pairs(it.points);
      if (ps.length >= 2) o.push({ type: 'polyline', pts: ps, closed: it.closed });
    }
    return o;
  }, [items]);
  /** Everything selectable a region takes in this plan (a window or crossing polygon, a marquee). */
  const planInRegion = (takes: RegionTest) => regionIds(takes, pickItems, nodes, pickableMarks(drawing?.marks, nodes));
  const { aim, acquire } = useCadCanvas({
    viewId: planViewOf, drawing, extra, scale: view.scale, pickAny: (p, o) => pick(p, undefined, !!o?.linked)?.id ?? null, pickModel: (p, accepts) => pickModelWhere(p, accepts), outlines,
    inRegion: planInRegion, axes, turn: rot,
    wallAxes: snapWallAxes, gridAxes: snapGridAxes, curves: snapCurves,
    near: xrefs.length ? (p, tol) => xrefShapesNear(xrefs, p, tol) : undefined,
  });
  const cadStep = useCad((s) => s.step);
  /** The selection dragged by its body (its trace shows over the plan). */
  const dragTrace = useTrace((s) => s.trace?.owner === 'drag');

  /**
   * Where what is placed along a host (a door on a wall) goes: the object snap the cursor shows (a wall's midpoint: forum
   * topic 226), else the cursor moved along the host's axis to the grid step in force.
   */
  const alongGrid = (host: NodeDto, at: Vec2): Vec2 => {
    const arc = arcOf(host.props);
    if (!arc) return at;
    // The step from where the temporary dimensions measure (GitHub issue #191, decision 1164), when the host's module says it.
    const st = useStepAlong.getState(), g = tool?.gesture;
    const rule = st.hostId === host.id ? st.rule : null;
    const what = rule && g?.kind === 'pick' && g.placing ? g.placing(host, at) : null;
    return rule ? placeAlongStepped(arc, at, gridSnapStep(view.scale), useCad.getState().aim, what, rule) : placeAlong(arc, at, gridSnapStep(view.scale), useCad.getState().aim);
  };

  // Parallel or Perpendicular to a picked edge (forum topic 358): the segment from the last point held to it.
  const refLock = useRefDirection((st) => st.lock);
  const refArming = useRefDirection((st) => st.arming);
  const cadCommand = useCad((st) => st.command);
  const refServed = takesRefDirection(tool?.gesture?.kind) || (!!cadCommand && REF_COMMANDS.includes(cadCommand));
  const snapAt = useLeanCallback((clientX: number, clientY: number, from?: Vec2, along?: OwnGuide, square?: readonly Vec2[]): Aimed => {
    const rect = svgRef.current!.getBoundingClientRect();
    const raw = toWorld(clientX - rect.left, clientY - rect.top);
    const held = !along && from && refLock ? { from, dir: refLock.dir, locked: true } : along;
    // A tool's own points first (an MEP run's ports, forum topic 451): nearer than anything else would take the cursor.
    const first = tool?.gesture && tool.priorityPoints ? priorityAt(tool.priorityPoints(), raw, storey?.id ?? null, view.scale) : null;
    const a = first ? aimedAt(first, raw) : aim(raw, from ?? null, { grid: gridSnapStep(view.scale), orthoHeld: ortho, along: held, square });
    useCad.setState({ cursor: a.point, aim: a });
    liveCursor(a.point);
    return a;
  }, [toWorld, view.scale, aim, ortho, refLock]);

  /** A tool's own rule for its next point (a pipe's material), over the snap. */
  const constrained = (a: Aimed): Aimed => {
    const g = tool?.gesture;
    // A tool's priority point (a port) is where the point goes, whatever the tool's own rule would make of it.
    if ((g?.kind !== 'polyline' && g?.kind !== 'threePoints') || !g.constrain || pts.length === 0 || a.named) return a;
    const p = g.constrain(pts, a.point);
    if (p.x === a.point.x && p.y === a.point.y) return a;
    // The live box measures the leg as the tool lays it (a run kept square), not as the snap aimed it.
    liveCursor(p);
    return { ...a, point: p, kind: 'free', guides: [], lock: undefined };
  };

  /** The start of the piece a chain tool drew last (its next piece's angle is measured from it); none when the chain starts again. */
  const chainPrev = useRef<Vec2 | null>(null);
  /** The pieces the running chain made, each with where its reference point was before it: Undo and Backspace go back along it (forum topic 477, issue 206). */
  const trail = useRef<TrailEntry[]>([]);
  /** The chain's run as it was before the click now making a piece. */
  const pieceRun = useRef<ChainRun | null | undefined>(undefined);
  /** The departing tangent direction for tangent-arc mode (forum topic 293). */
  const tangentDir = useRef<Vec2 | null>(null);
  /** The two picked tangent lines for 2-tangents+point arc mode (forum topic 293). */
  const tanLines = useRef<{ a: Vec2; b: Vec2 }[]>([]);
  useEffect(() => { if (pts.length === 0) { chainPrev.current = null; chainRun.current = null; trail.current = []; tangentDir.current = null; tanLines.current = []; } }, [pts.length]);
  /** Counts tool changes: a completion that ends after another tool was picked leaves that tool's points alone. */
  const toolEpoch = useRef(0);
  useEffect(() => { toolEpoch.current++; chainPrev.current = null; chainRun.current = null; trail.current = []; tangentDir.current = null; tanLines.current = []; }, [toolId]);

  /**
   * The departing tangent direction at point `at` when it is the end of a shown line or arc element (forum topic 293): of all the
   * ends within reach, the nearest one's (an end snapped to exactly wins over one a little way off).
   */
  const tangentAtEnd = useLeanCallback((at: Vec2): Vec2 | null => {
    const tol = Math.max(0.05, 12 / view.scale);
    let best: { d: number; dir: Vec2 } | null = null;
    const offer = (end: Vec2, dir: () => Vec2) => {
      const d = Math.hypot(end.x - at.x, end.y - at.y);
      if (d <= tol && (!best || d < best.d)) best = { d, dir: dir() };
    };
    for (const r of snapItems) {
      const n = nodes.get(r.nodeId);
      if (!n) continue;
      const c = arcOf(n.props);
      if (c) {
        offer(c.b, () => tangentAt(c, arcLength(c)));
        offer(c.a, () => { const t = tangentAt(c, 0); return { x: -t.x, y: -t.y }; });
      }
      if (n.type === 'IfcAnnotation' && typeof n.props.shape === 'string') {
        try {
          const sh = JSON.parse(n.props.shape) as Shape;
          if (sh.type === 'line') {
            const dx = sh.b.x - sh.a.x, dy = sh.b.y - sh.a.y, d = Math.hypot(dx, dy);
            if (d > 1e-6) {
              offer(sh.b, () => ({ x: dx / d, y: dy / d }));
              offer(sh.a, () => ({ x: -dx / d, y: -dy / d }));
            }
          } else if (sh.type === 'arc') {
            const pa = { x: sh.c.x + Math.cos(sh.start) * sh.r, y: sh.c.y + Math.sin(sh.start) * sh.r };
            const pb = { x: sh.c.x + Math.cos(sh.end) * sh.r, y: sh.c.y + Math.sin(sh.end) * sh.r };
            offer(pb, () => ({ x: -Math.sin(sh.end), y: Math.cos(sh.end) }));
            offer(pa, () => ({ x: Math.sin(sh.start), y: -Math.cos(sh.start) }));
          }
        } catch { /* ignore malformed draft */ }
      }
    }
    return (best as { d: number; dir: Vec2 } | null)?.dir ?? null;
  }, [snapItems, nodes, view.scale]);

  /** Pick the straight axis line of an element near `at` for 2-tangents+point mode (forum topic 293). */
  const pickTangentLine = useLeanCallback((at: Vec2): { a: Vec2; b: Vec2 } | null => {
    const e = pick(at);
    if (e) {
      const c = arcOf(e.props);
      if (c && !isArc(c)) return { a: c.a, b: c.b };
      if (typeof e.props.shape === 'string') {
        try {
          const sh = JSON.parse(e.props.shape) as Shape;
          if (sh.type === 'line') return { a: sh.a, b: sh.b };
        } catch { /* ignore */ }
      }
    }
    // Fallback: check nearest straight wall/draft segment within tolerance.
    const tol = Math.max(0.2, 18 / view.scale);
    let best: { a: Vec2; b: Vec2; d: number } | null = null;
    for (const r of snapItems) {
      const n = nodes.get(r.nodeId);
      if (!n) continue;
      const c = arcOf(n.props);
      if (!c || isArc(c)) continue;
      const dx = c.b.x - c.a.x, dy = c.b.y - c.a.y, l2 = dx * dx + dy * dy;
      if (l2 < 1e-12) continue;
      const t = Math.max(0, Math.min(1, ((at.x - c.a.x) * dx + (at.y - c.a.y) * dy) / l2));
      const d = Math.hypot(at.x - (c.a.x + dx * t), at.y - (c.a.y + dy * t));
      if (d <= tol && (!best || d < best.d)) best = { a: c.a, b: c.b, d };
    }
    return best ? { a: best.a, b: best.b } : null;
  }, [pick, snapItems, nodes, view.scale]);

  /** The element a pick-then-point gesture took with its first click. */
  const picked = useRef<NodeDto | undefined>(undefined);
  useEffect(() => { picked.current = undefined; }, [toolId]);

  const complete = useLeanCallback(async (points: Vec2[], entity?: NodeDto, face?: FaceHit, typed?: number, arcs?: number[], ellipses?: unknown[], fullCircle?: boolean) => {
    if (!tool) return;
    picked.current = undefined;
    const epoch = toolEpoch.current;
    // A chain's piece, noted with where the reference point was, once its edit is in (the trail, forum topic 477).
    const lineChain = tool.gesture?.kind === 'twoPoints' && !!tool.gesture.repeat;
    const arcChain = isArcChain(tool.gesture) && !fullCircle && points.length >= 2;
    const piece = lineChain && points.length >= 2 ? { from: points[points.length - 2], to: points[points.length - 1], prev: chainPrev.current, dir: tangentDir.current, run: pieceRun.current !== undefined ? pieceRun.current : chainRun.current }
      : arcChain ? { from: points[0], to: points[1], prev: chainPrev.current, dir: tangentDir.current, run: runBefore(chainRun.current, points[0]) } : null;
    pieceRun.current = undefined;
    // An annotation drawn over an inset view goes on its source, in its own coordinates (decision 576); the model's tools stay on the plan.
    const inset = drawsThroughInsets(tool.id) ? insetUnder(drawing?.marks, points) : null;
    if (inset) await completeTool(tool, { points: points.map(inset.map), entity, typed, ...(rot ? { rotation: rot } : {}), ...(fullCircle ? { fullCircle } : {}) }, inset.source);
    else await completeTool(tool, { points, entity, face, typed, ...(rot ? { rotation: rot } : {}), ...(arcs?.some((r) => Math.abs(r) > 1e-6) ? { arcs } : {}), ...(ellipses?.some(Boolean) ? { ellipses } : {}), ...(fullCircle ? { fullCircle } : {}) });
    // Another tool picked while the engine worked: the new tool starts clean (its points were cleared when it was picked).
    if (epoch !== toolEpoch.current) return;
    if (piece) trail.current = trailPush(trail.current, { ...piece, seq: editSequence() });
    // A chain goes on from the last point: the piece just drawn is what the next one's angle is measured from (decision 738).
    if (lineChain) {
      chainPrev.current = points.length >= 2 ? points[points.length - 2] : null;
      if (points.length >= 2) tangentDir.current = endDirection(points.slice(-2));
      setPts([points[points.length - 1]]);
    } else if (arcChain) {
      // The chain goes on from the arc's end like from a straight piece's, whatever the method (forum topic 477): the arc counts as a piece,
      // the next piece's angle is measured from its end tangent, and the tangent method goes on along it.
      const t = pieceTail(chainRun.current, points);
      chainRun.current = t.run; chainPrev.current = t.prev; tangentDir.current = t.dir;
      setPts([t.held]);
    } else setPts([]);
  }, [tool, drawing, rot]);

  /** The chain's last piece to its first point, then the chain ends there (forum topic 373). */
  const closeChain = async (piece: [Vec2, Vec2]) => {
    const epoch = toolEpoch.current;
    await complete(piece);
    if (epoch === toolEpoch.current) { chainRun.current = null; setPts([]); }
  };

  // C closes a chain that can close (forum topic 373): the view in front says when it can (keys.ts offers the letter then), and closes when asked.
  const canClose = active && (!!chainClose || (isArcChain(tool?.gesture) && !!closeTarget(chainRun.current, pts)));
  useEffect(() => { if (!active) return; setChainClosable(canClose); return () => setChainClosable(false); }, [active, canClose]);
  const closeAsks = useChainClose((st) => st.asks);
  const closeAsksSeen = useRef(closeAsks);
  useEffect(() => {
    if (closeAsks === closeAsksSeen.current) return;
    closeAsksSeen.current = closeAsks;
    const step = active ? chainCloseStep(chainRun.current, pts) : null;
    if (step) void closeChain(step.done!);
  }, [closeAsks]); // eslint-disable-line react-hooks/exhaustive-deps

  // Undo of the chain's last piece (Ctrl+Z, the button, Backspace): the reference point goes back to the piece's start and the chain goes on
  // from there (forum topic 477). An Undo of anything else leaves the tool as it is.
  const chainNow = useRef({ pts, tool, active });
  chainNow.current = { pts, tool, active };
  useEffect(() => onUndone((seqBefore) => {
    const now = chainNow.current;
    if (!now.active || !isMixedChain(now.tool?.gesture) || now.pts.length !== 1) return;
    const r = trailUndone(trail.current, seqBefore, editSequence());
    if (!r.entry) return;
    trail.current = r.trail;
    chainPrev.current = r.entry.prev;
    tangentDir.current = r.entry.dir ?? null;
    chainRun.current = r.entry.run;
    setPts([r.entry.from]);
  }), []);

  // Backspace takes one point back (issue 206): a chain's last piece is undone (one undo step, the dot goes back with it), a lone start
  // point is let go, and an outline or a polyline drops its last point. Not while something typed or a command asks for the keys (keys.ts).
  const canBack = active && !!tool?.gesture && !cadStep && pts.length > 0;
  useEffect(() => { if (!active) return; setChainBackAvailable(canBack); return () => setChainBackAvailable(false); }, [active, canBack]);
  const backAsks = useChainBack((st) => st.asks);
  const backAsksSeen = useRef(backAsks);
  useEffect(() => {
    if (backAsks === backAsksSeen.current) return;
    backAsksSeen.current = backAsks;
    if (!active || !tool?.gesture || !pts.length) return;
    if (isMixedChain(tool.gesture) && pts.length > 1) setPts(pointsBack(pts, !!chainRun.current, tool.gesture.kind === 'threePoints' && tool.gesture.arcMode === 'center'));
    else if (isMixedChain(tool.gesture)) {
      const what = chainBackAction(trail.current, editSequence(), pts.length);
      if (what === 'undo') void undo();
      else if (what === 'drop') { chainRun.current = null; setPts([]); }
    } else { setPts(pts.slice(0, -1)); picked.current = undefined; }
  }, [backAsks]); // eslint-disable-line react-hooks/exhaustive-deps

  /** Enter's (or a right-click's, forum topic 373) finishing of the gesture: a chain ends, a polyline ends, an outline closes. */
  const finishGesture = (act: GestureKeyAction) => {
    if (act === 'completePick') void complete([pts[0]], picked.current!);
    else if (act === 'clear') { setPts([]); picked.current = undefined; }
    else if (act === 'complete' && tool?.gesture?.kind === 'polygon') void complete(pts, undefined, undefined, undefined, polygonArcs(tool.gesture.shapes && useOutlineShape.getState().arcs ? nextRise(pts[0]) : 0));
    else if (act === 'complete') void complete(pts, undefined, undefined, undefined, tool?.gesture?.kind === 'polyline' && tool.gesture.arcs ? polylineArcs() : undefined);
  };

  /** The rise of the edge from the last point to q: an arc going on tangent from the edge before (straight after the first point). */
  const nextRise = (q: Vec2): number => {
    const dir = arrivingDir(pts, rises.current);
    return dir ? tangentRise(pts[pts.length - 1], dir, q) : 0;
  };
  /** The drawn polygon's rises, its closing edge's last. */
  const polygonArcs = (closing: number): number[] => [...pts.slice(0, -1).map((_, i) => rises.current[i] ?? 0), closing];
  /** The drawn polyline's rises: one per edge. */
  const polylineArcs = (): number[] => pts.slice(0, -1).map((_, i) => rises.current[i] ?? 0);

  /** The grip editor's edge palette along a selected element's side (forum topic 375), for a click (the editor is made after `click`). */
  const edgeAlong = useRef<((p: Vec2) => boolean) | null>(null);
  const click = useLeanCallback((p0: Vec2, raw: Vec2, add: boolean, typed0?: number, leaf = false, mods?: Mods) => {
    // A typed length, angle, width or height holds: the click gives the direction only, as the preview showed.
    const taken = liveTaken(p0);
    // The override menu's compound snaps (temporary track point, From, Mid between 2 points, .X/.Y): a click they take places nothing.
    const compound = takeCompound(taken?.point ?? p0);
    if (compound.consumed) { if (compound.track) acquire(compound.track); if (compound.base) fromBase(compound.base); return; }
    const p = compound.point;
    const typed = typed0 ?? taken?.typed;
    // Parallel or Perpendicular armed (forum topic 358): this click picks the reference edge, it places no point.
    if (useRefDirection.getState().arming && refServed) {
      const own = pts.slice(1).map((b, i) => ({ a: pts[i], b }));
      pickRefEdge(raw, [...own, ...shapeSegments([...snapShapes(drawing, extra).shapes, ...snapWallAxes])], 10 / view.scale);
      return;
    }
    // A drafting command takes the click: a snapped point, or what lies under the cursor.
    const step = useCad.getState().step;
    if (step) { void feedPoint(clickPoint(step, raw, p), undefined, step.snap ? p : undefined); acquire(p); return; }
    if (tool?.gesture) acquire(p);
    if (!tool?.gesture) {
      // A plain click on a dimension's value asks for it and keeps the selection: the element selected at one end of the
      // segment moves, the other end stays (forum topic 404, post 8; decision 4947).
      const value = !add && !leaf && !(mods && (mods.shift || mods.ctrl || mods.alt)) && !scope ? dimensionValueAt(raw, 12 / view.scale, drawing?.marks, nodes, useUi.getState().selected) : null;
      if (value) {
        const sel = useUi.getState().selected;
        // One that cannot drive (no end held, a radius…) is selected as before.
        void editDimension(value.id, undefined, { segment: value.segment, selected: sel }).then((taken) => { if (!taken) pickClick(value.id, { add, leaf }); });
        return;
      }
      // A member of a group picks the group (docs/groups.md); drilling, a part its wholes first (platform/assemblies.ts).
      const hitId = pick(raw, undefined, true)?.id;
      // A plain click on a side of what is already selected: its edge palette (forum topic 375), not the pick again.
      if (hitId && !add && !leaf && !(mods && (mods.shift || mods.ctrl || mods.alt)) && useUi.getState().selected.includes(hitId) && edgeAlong.current?.(raw)) return;
      noteAxisClick(hitId, raw);
      if (mods) pickByMods(hitId, mods, currentNavStyle(), clickAddsNow()); else pickClick(hitId, { add, leaf });
      return;
    }
    const g = tool.gesture;
    switch (g.kind) {
      case 'point': void complete([p]); break;
      case 'pick': {
        const e = g.reach ? nearestOf(raw, g.reach / view.scale, pickItems, nodes, g.types) : pick(raw, g.types);
        // A door or window a module refused where the cursor is goes to the place it offered, when that is near.
        // What is placed along a wall goes to the grid along it (forum topic 226), the anchor edge at the cursor.
        const at = e && g.placing ? alongGrid(e, raw) : raw;
        const what = e && g.placing ? g.placing(e, at) : null;
        const q = e && what ? requestFor(e, at, what) : null;
        const to = q ? placedAt(q.arc, at, verdictFor(q.req), what?.shift).point : at;
        if (e) void complete([to], e);
        else useSession.setState({ error: 'Pick an element this tool works on.' });
        break;
      }
      case 'face': {
        const e = pick(raw, g.types);
        if (e) void complete([raw], e, { point: [raw.x, raw.y] });
        else useSession.setState({ error: 'Pick an element this tool works on.' });
        break;
      }
      case 'pickThenPoint': {
        // The first click picks the element and is the first point; the second is where the cursor is (or the typed length).
        if (pts.length === 0) {
          const e = pick(raw, g.types);
          if (e) { picked.current = e; setPts([raw]); }
          else useSession.setState({ error: 'Pick an element this tool works on.' });
        } else void complete([pts[0], p], picked.current, undefined, typed);
        break;
      }
      case 'twoPoints':
      case 'rectangle':
        // A chain (a wall): back on its first point it closes and ends (forum topic 373).
        if (g.kind === 'twoPoints' && g.repeat && !g.drag) {
          const step = chainClick(chainRun.current, pts, p, 8 / view.scale);
          pieceRun.current = chainRun.current;
          chainRun.current = step.run;
          if (step.closed) void closeChain(step.done!);
          else if (step.done) void complete(step.done);
          else setPts(step.pts);
          break;
        }
        if (pts.length === 0) setPts([p]);
        // A measuring gesture hands on the true distance typed (Scale image, forum 143).
        else void complete([pts[0], p], undefined, undefined, g.kind === 'twoPoints' && g.measure ? typed : undefined);
        break;
      case 'threePoints': {
        if (g.arc && g.arcMode === 'center') {
          // Going on from a chain's dot: the first click is the centre, and the arc starts at the dot (forum topic 477).
          if (g.chain && chainRun.current && pts.length === 1) { setPts([p, pts[0]]); break; }
          if (pts.length < 2) { setPts([...pts, p]); break; }
          // Clicking/double-clicking the start point again creates a full circle (forum topic 293).
          if (Math.hypot(p.x - pts[1].x, p.y - pts[1].y) <= Math.max(0.05, 10 / view.scale)) {
            void complete([pts[0], pts[1]], undefined, undefined, undefined, undefined, undefined, true);
          } else {
            const a = arcFromCenterStartEnd(pts[0], pts[1], p, true);
            if (a) void complete([a.a, a.b, middle(a)]);
          }
          break;
        }
        if (g.arc && g.arcMode === 'tangent') {
          if (pts.length === 0) {
            const dir = tangentAtEnd(p);
            tangentDir.current = dir ?? { x: 1, y: 0 };
            setPts([p]);
          } else {
            const dir = tangentDir.current ?? { x: 1, y: 0 };
            const a = arcTangentFrom(pts[0], dir, p);
            if (a) void complete([a.a, a.b, middle(a)]);
            else void complete([pts[0], p]);
          }
          break;
        }
        if (g.arc && g.arcMode === 'tanTanPt') {
          if (tanLines.current.length < 2) {
            const line = pickTangentLine(raw);
            if (line) { tanLines.current = [...tanLines.current, line]; setPts([...pts, p]); }
            else useSession.setState({ error: 'Pick a straight line or wall as a tangent.' });
          } else {
            const sol = circleFromTwoTangentsAndPoint(tanLines.current[0], tanLines.current[1], p);
            if (sol) void complete([sol.t1, sol.t2, tanTanThrough(sol, p)]);
            else useSession.setState({ error: 'No tangent arc found for that point.' });
          }
          break;
        }
        if (pts.length < 2) setPts([...pts, p]);
        else void complete([pts[0], pts[1], p]);
        break;
      }
      case 'polygon': {
        // A shaped outline (forum topic 97): a rectangle, a circle, inside walls, or a polygon whose edges may be arcs.
        const shaped = g.shapes ? (g.shape ? { shape: g.shape, arcs: false } : useOutlineShape.getState()) : null;
        // Or taken whole with a click (audit S4): inside the walls, from a closed drafted shape, from a room.
        if (shaped && PICKED.includes(shaped.shape)) {
          void pickOutline(shaped.shape, p, storey?.id ?? null, useCad.getState().host?.viewId ?? ownPlan ?? null).then((o) => {
            if (typeof o === 'string') notify(o);
            else void complete(o.pts, undefined, undefined, undefined, o.arcs, o.ellipses);
          });
          break;
        }
        // An ellipse (audit S4): its centre, the end of one semi-axis, then the other semi-axis.
        if (shaped?.shape === 'ellipse') {
          if (pts.length < 2) { setPts([...pts, p]); break; }
          const e = ellipseOutline(pts[0], pts[1], p);
          if (e) void complete(e.pts, undefined, undefined, undefined, undefined, e.ellipses);
          break;
        }
        // A rotated rectangle (forum topic 353): the start, the direction and first side, then the width (typed, or the third point's distance).
        if (shaped?.shape === 'rotated') {
          if (pts.length < 2) { if (!pts.length || Math.hypot(p.x - pts[0].x, p.y - pts[0].y) > 1e-4) setPts([...pts, p]); break; }
          const r = rotatedRectangleOutline(pts[0], pts[1], rotatedWidth(pts[0], pts[1], p, typed));
          if (r) void complete(r);
          break;
        }
        if (shaped?.shape === 'rectangle' || shaped?.shape === 'circle') {
          if (!pts.length) { setPts([p]); break; }
          if (shaped.shape === 'rectangle') void complete(rectangleOutline(pts[0], p));
          else { const c = circleOutline(pts[0], p); if (c) void complete(c.pts, undefined, undefined, undefined, c.arcs); }
          break;
        }
        const first = pts[0];
        const rise = shaped?.arcs ? nextRise(p) : 0;
        // A click on the last corner again (a double-click's second) places none: the double-click closes the outline (decision 1195).
        if (repeatsLastPoint(pts, p, 6 / view.scale)) break;
        if (first && pts.length >= 3 && Math.hypot(first.x - p.x, first.y - p.y) < 8 / view.scale) void complete(pts, undefined, undefined, undefined, polygonArcs(shaped?.arcs ? nextRise(first) : 0));
        else { if (pts.length) rises.current = [...rises.current.slice(0, pts.length - 1), rise]; setPts([...pts, p]); }
        break;
      }
      case 'polyline': {
        // A loop Measure closed and still shows (decision 1166): this click lets it go, it places no point.
        if (tool.legLabels && !pts.length && dismissHeldMeasure()) break;
        const last = pts[pts.length - 1];
        // With `arcs` (and the bar's Arcs on): each edge after the first goes on tangent from the one before.
        const arcsOn = !!g.arcs && useOutlineShape.getState().arcs;
        // Back on the first point (Measure's loop, forum topic 360): the chain closes, its first point again the last.
        if (g.closes && pts.length >= 3 && Math.hypot(pts[0].x - p.x, pts[0].y - p.y) < 8 / view.scale) {
          void complete([...pts, pts[0]], undefined, undefined, undefined, g.arcs ? [...polylineArcs(), arcsOn ? nextRise(pts[0]) : 0] : undefined);
          break;
        }
        if (last && pts.length >= 2 && Math.hypot(last.x - p.x, last.y - p.y) < 8 / view.scale) void complete(pts, undefined, undefined, undefined, g.arcs ? polylineArcs() : undefined);
        else { if (g.arcs && pts.length) rises.current = [...rises.current.slice(0, pts.length - 1), arcsOn ? nextRise(p) : 0]; setPts([...pts, p]); }
        break;
      }
    }
  }, [tool, pts, pick, complete, view.scale, acquire, drawing, extra, snapWallAxes, refServed]);

  // The Parallel / Perpendicular lock is one segment's (forum topic 358): it lets go once a point is placed from it, the gesture
  // ends, or the tool or command that took it is gone.
  const refBase = pts[pts.length - 1] ?? cadStep?.base ?? null;
  const refBaseWas = useRef<Vec2 | null>(null);
  useEffect(() => {
    if (refLock && baseMoved(refBaseWas.current, refBase)) clearRefDirection();
    refBaseWas.current = refBase;
  }, [refBase?.x, refBase?.y, refLock]); // eslint-disable-line react-hooks/exhaustive-deps
  useEffect(() => { if (!refServed && (refArming || refLock)) clearRefDirection(); }, [refServed, refArming, refLock]);

  useEffect(() => {
    if (!active) return;
    const onKey = (e: KeyboardEvent) => {
      if ((e.target as HTMLElement)?.closest('input, select, textarea')) return;
      if (e.key === 'Shift') setOrtho(true);
      // Esc with Parallel or Perpendicular armed or held: that goes first.
      if (e.key === 'Escape') { const r = useRefDirection.getState(); if (r.arming || r.lock) { clearRefDirection(); e.stopImmediatePropagation(); return; } }
      // Esc while the selection is dragged by its body: nothing moves.
      if (e.key === 'Escape' && carrying()) { drag.current = null; carryEnd(); return; }
      // What the key router took (a typed length committed or cleared, the command line) or a CAD step's: not the gesture's.
      if (e.defaultPrevented || useCad.getState().step) return;
      // One rule (gestureKeys.ts): Enter finishes, Esc cancels the step in progress. A typed length is the key router's (Enter takes it, Esc clears it).
      const act = gestureKey(e.key, tool?.gesture, pts.length, !!picked.current);
      if (act === 'completePick') {
        const l = useLive.getState();
        if (l.owner === 'tool' && (l.len || l.ang || l.rel)) return;
        void complete([pts[0]], picked.current!);
        return;
      }
      // A reference point being set or picked (forum #126): Esc drops it before the gesture's own rule.
      if (e.key === 'Escape' && pickRef) { setPickRef(false); return; }
      if (e.key === 'Escape' && refPt) { setRefPt(null); return; }
      // A loop Measure closed and still shows (decision 1166): Esc lets it go, the tool stays on.
      if (act === 'exit' && dismissHeldMeasure()) return;
      if (act === 'exit' || (e.key === 'Escape' && !tool?.gesture)) setTool(null);
      else finishGesture(act);
    };
    const onUp = (e: KeyboardEvent) => { if (e.key === 'Shift') setOrtho(false); };
    window.addEventListener('keydown', onKey);
    window.addEventListener('keyup', onUp);
    return () => { window.removeEventListener('keydown', onKey); window.removeEventListener('keyup', onUp); };
  }, [active, pts, tool, complete, refPt, pickRef]);

  // A tool drawing from a point (or from a reference point before the first point, forum #126): its length/angle or X/Y offsets can be typed.
  const live = useLive();
  /** A tool drawing the rotated rectangle (the outline shape chosen, or the tool's own). */
  const rotatedOutlineTool = (t: typeof tool) => { const g = t?.gesture; return g?.kind === 'polygon' && !!g.shapes && (g.shape ?? useOutlineShape.getState().shape) === 'rotated'; };
  const clickRef = useRef(click);
  clickRef.current = click;
  const last = pts[pts.length - 1];
  useEffect(() => {
    const k = tool?.gesture?.kind;
    const base = refPt ?? last;
    if (base && (k === 'point' || k === 'twoPoints' || k === 'polyline' || k === 'polygon' || k === 'rectangle' || k === 'threePoints' || k === 'pickThenPoint')) {
      // The angle to the piece before (decision 738): a polyline's previous point, a chain tool's last piece's start.
      const prev = !last ? null : k === 'polyline' || k === 'polygon' ? pts[pts.length - 2] : k === 'twoPoints' ? chainPrev.current : null;
      const ref = previousRef(last ?? base, prev);
      liveBegin('tool', base, (p, typed) => { if (refPt) setDatum(null); clickRef.current(p, p, false, typed); },
        // From a reference point set by the key: ΔX and ΔY typed at the cursor; set from the menu: a distance and an angle.
        refPt && refMode === 'xy' ? { rect: `datum:${tool?.id ?? 'point'}` } : refPt ? { rect: `ref:${tool?.id ?? 'point'}`, delta: true }
          : k === 'rectangle' && last ? { rect: tool?.id ?? 'rectangle' }
          : last && tool?.gesture?.kind === 'twoPoints' && tool.gesture.measure ? { measure: true }
          // The third step of a rotated rectangle: one field, the width across the first side.
          : k === 'polygon' && pts.length >= 2 && rotatedOutlineTool(tool) ? { across: [pts[0], pts[1]] as [Vec2, Vec2] }
          : last && (k === 'twoPoints' || k === 'polyline' || k === 'polygon') ? { angles: true, ...(ref ? { ref } : {}) } : {});
    } else liveEnd('tool');
  }, [last, refPt, refMode, tool]);
  useEffect(() => () => liveEnd('tool'), []);
  // A plan that goes while the selection is dragged takes the drag's trace with it.
  useEffect(() => () => { if (carrying()) carryEnd(); }, []);
  // Esc in autohold (issue 86), from any focus: the selection is not moved.
  useEffect(() => onAutoholdCancel(() => { if (carrying()) { drag.current = null; carryEnd(); } }), []);

  // Direct editing: the selection's axes, outlines and grips (none while a tool or a command is busy).
  const editor = useGripEditor({
    viewIds: [ownPlan, storey ? `plan:${storey.id}` : null], mode: 'plan', storeyId: storey?.id, toScreen, scale: view.scale,
    aim: (cx, cy, from, _z, along, square) => { const s = snapAt(cx, cy, from, along, square); setHover(s); return s.point; },
    raw: (cx, cy) => { const r = svgRef.current!.getBoundingClientRect(); return toWorld(cx - r.left, cy - r.top); },
    disabled: !!tool?.gesture || !!cadStep, svg: svgRef, marks: drawing?.marks,
  });
  edgeAlong.current = editor.paletteAt;
  // What Tab cycles through here: every element under the pointer (also while a tool or a command picks elements; nothing while it waits for a point or a drag is on, so Tab keeps its meaning).
  cycleSource.current = {
    key: cycleKey,
    at: () => rawHover.current,
    ids: (at) => {
      if (!cycleOpen(tool?.gesture?.kind, cadStep?.want, !!(drag.current || editor.dragging))) return [];
      const types = tool?.gesture && 'types' in tool.gesture ? tool.gesture.types : undefined;
      // The linked elements only for the plain selection and the tag tool (decision 4491).
      const step = useCad.getState().step;
      const marks = scope ? undefined : !tool?.gesture && (!step || step.linked) ? linkedMarks : drawing?.marks;
      const plain = !tool?.gesture && !step;
      const items = plain ? plainItems : pickItems, near = plain && marks ? (marks === linkedMarks ? plainMarks.linked : plainMarks.own) : marks;
      const all = withFirst(pickAt(at, 6 / view.scale, items, nodes, near, types, ceilingPlan)?.id, pickAllAt(at, 6 / view.scale, items, nodes, near, ceilingPlan));
      // A command that wants a kind of element (Join walls, Fillet) cycles only through those and drafted shapes (forum topic 643).
      const wants = !tool?.gesture ? cadStep?.elementsFirst : undefined;
      if (wants) return all.filter((id) => { const n = nodes.get(id); return !n || n.props.predefinedType === 'DRAFT' || wants(id); });
      return types && !types.includes('*') ? all.filter((id) => { const n = nodes.get(id.includes('#') ? id.slice(0, id.indexOf('#')) : id); return !!n && types.includes(n.type); }) : all;
    },
    tol: () => 3 / view.scale,
    // Tab held, then let go (tabHold.ts): what is lit is taken as the click does, at the pointer where it stands.
    take: () => {
      const c = lastClient.current, raw = rawHover.current;
      if (!c || !raw) return;
      const snapped = snapAt(c.x, c.y, refPt ?? pts[pts.length - 1] ?? useCad.getState().step?.base ?? undefined);
      click(constrained(snapped).point, raw, false, undefined, false, { shift: false, ctrl: false, alt: false });
    },
  };
  const cycle = usePickCycle((c) => c.cycle);
  useEffect(() => {
    // Tab lit another candidate: it takes the pre-highlight (the next move of the pointer gives it back to what is under it).
    if (!cycle || cycle.key !== cycleKey) return;
    const step = useCad.getState().step;
    const hit = pick(cycle.at, undefined, !tool?.gesture && (!step || !!step.linked));
    const id = hit ? pickTarget(hit.id) ?? hit.id : null;
    setHoverId((cur) => (cur === id ? cur : id));
  }, [cycle, cycleKey, pick, tool]);
  useEffect(() => () => setCycleSource(null, cycleKey), [cycleKey]);

  /** A body drag held by autohold (issue 86) ends at a left click: where the pointer is, its snap, or the typed values. */
  const endHeldCarry = (e: React.PointerEvent) => {
    const d = drag.current;
    drag.current = null;
    if (!d?.carry) return;
    const a = d.base ?? snapAt(d.x, d.y).point;
    const by = carryBy(a, snapAt(e.clientX, e.clientY, a).point);
    carryEnd();
    // `at`: where it was let go, so a door grabbed by its leaf goes into the wall under the pointer (in-app report #251).
    if (by) void execute('element.transform', { ids: d.carry, op: d.copy || e.ctrlKey || e.metaKey || e.altKey ? 'copy' : 'move', by, at: [a.x + by[0], a.y + by[1]] });
  };
  const onPointerDown = (e: React.PointerEvent) => {
    if (overridePress(e)) { drag.current = null; return; }
    if (e.button === 0 && clickEnds(autoholdOn()) && carrying() && drag.current?.carry) { endHeldCarry(e); return; }
    (e.target as Element).setPointerCapture?.(e.pointerId);
    if (middleTwice.current(e)) { fitModel(); return; }
    if (editor.onPointerDown(e)) return;
    // Pressed on what is selected, with no tool or command running: a drag carries the selection.
    let carry: string[] | undefined;
    let pre: string | undefined;
    if (e.button === 0 && !tool?.gesture && !useCad.getState().step) {
      const rect = svgRef.current!.getBoundingClientRect();
      // A linked element is never carried (decision 4491): it moves only with its link.
      const hit = pick(toWorld(e.clientX - rect.left, e.clientY - rect.top));
      const sel = useUi.getState().selected.filter((id) => !isLinkedKey(id, nodes));
      if (hit && sel.includes(hit.id)) carry = sel;
      else if (hit && !tool && dragMovesNow(modsOf(e))) { pre = pickTarget(hit.id) ?? hit.id; carry = [pre]; }
    }
    const base = carry ? snapAt(e.clientX, e.clientY).point : undefined;
    // A drag tool (a contour dragged): the press is its first point, whatever follows.
    if (e.button === 0 && tool?.gesture?.kind === 'twoPoints' && tool.gesture.drag && !useCad.getState().step) setPts([snapAt(e.clientX, e.clientY).point]);
    drag.current = { x: e.clientX, y: e.clientY, view, moved: false, carry, pre, copy: e.altKey || e.ctrlKey || e.metaKey, base, pan: pansIn2d(currentNavStyle(), e.button, modsOf(e)) };
  };
  const onPointerMove = (e: React.PointerEvent) => {
    if (peers.length) { const rect = svgRef.current!.getBoundingClientRect(); const w = toWorld(e.clientX - rect.left, e.clientY - rect.top); reportPresence({ cursor: [w.x, w.y] }); }
    if (editor.onPointerMove(e)) return;
    const d = drag.current;
    lastClient.current = { x: e.clientX, y: e.clientY };
    if (d) {
      const dx = e.clientX - d.x, dy = e.clientY - d.y;
      if (Math.hypot(dx, dy) > 4) d.moved = true;
      const step = useCad.getState().step;
      // Left drag with no tool: a selection box; middle or right: pan.
      if (d.moved && e.buttons === 1 && !tool?.gesture && !d.carry && (!step || step.want === 'select')) {
        const rect = svgRef.current!.getBoundingClientRect();
        const to = { x: e.clientX - rect.left, y: e.clientY - rect.top };
        setBox((cur) => dragTo(cur ?? { a: { x: d.x - rect.left, y: d.y - rect.top }, b: to }, to));
        return;
      }
      // Left drag on the selection: carried as a move grip carries it (the trace from the press, the readout, snaps from the base).
      if (d.moved && (e.buttons === 1 || autoholdOn()) && d.carry && d.base) {
        // Pressed on what was not selected: it is selected as the drag starts, and what that takes in (its group) is what moves.
        if (d.pre) { pickByMods(d.pre, { shift: false, ctrl: false, alt: false }, currentNavStyle(), false); d.carry = useUi.getState().selected; d.pre = undefined; }
        if (!carrying()) {
          const host = useCad.getState().host;
          const { carry: ids, base, copy } = d;
          carryBegin(base, ids.flatMap((id) => host?.outlinesOf?.(id) ?? []), (p) => {
            // A typed length or angle, then Enter: put there, as on release.
            drag.current = null;
            carryEnd();
            const by = [p.x - base.x, p.y - base.y];
            if (Math.hypot(by[0], by[1]) > 1e-9) void execute('element.transform', { ids, op: copy ? 'copy' : 'move', by, at: [p.x, p.y] });
          });
        }
        setHover(snapAt(e.clientX, e.clientY, d.base));
        return;
      }
      if (d.moved && e.buttons !== 1 && d.pan) { const m = screenDelta(dx, dy, d.view.scale); setView({ ...d.view, cx: d.view.cx - m.x, cy: d.view.cy - m.y }); }
    }
    setHover(constrained(snapAt(e.clientX, e.clientY, pts[pts.length - 1] ?? useCad.getState().step?.base ?? undefined)));
    { const r = svgRef.current!.getBoundingClientRect(); rawHover.current = toWorld(e.clientX - r.left, e.clientY - r.top); }
    linked.near(rawHover.current);
    setCycleSource(cycleSource.current);
    { const c = usePickCycle.getState().cycle; if (c && !cycledId(c, cycleKey, rawHover.current!, 3 / view.scale)) clearCycle(); }
    holdRefresh();
    if (tool?.gesture?.kind === 'pick' && tool.gesture.placing) {
      const g = tool.gesture, at0 = rawHover.current;
      const host = g.reach ? nearestOf(at0, g.reach / view.scale, pickItems, nodes, g.types) : pick(at0, g.types);
      const at = host ? alongGrid(host, at0) : at0;
      const what = host ? g.placing!(host, at) : null;
      const q = host && what ? requestFor(host, at, what) : null;
      if (q) { askPlacement(q.req); setPlacing(q.req); } else resetPlacement();
    }
    {
      // Idle, or a step asking for a pick or a selection: what a click would take is lit (the same pick the click uses: decision 498).
      const step = useCad.getState().step;
      // A tool that only selects (forum topic 530) lights what its click would take, among the classes it works on; a face tool lights its own face.
      const g = tool?.gesture;
      const selecting = !!g && g.kind !== 'face' && selectingGesture(g, pts.length);
      const idle = useHighlight.getState().preselect && (!g || selecting) && !d && !editor.dragging && (!step || (step.want === 'pick' && !step.highlight) || step.want === 'select');
      const hit = idle ? pick(rawHover.current, selecting && g && 'types' in g ? g.types : undefined, !g && (!step || !!step.linked)) : null;
      const id = hit ? pickTarget(hit.id) ?? hit.id : null;
      setHoverId((cur) => (cur === id ? cur : id));
    }
    if (tool?.gesture?.kind === 'face') {
      const g = tool.gesture, at = rawHover.current!;
      const hit = pick(at, g.types);
      const req = ++faceReq.current;
      if (!hit) { if (faceHover) setFaceHover(null); }
      else {
        void query<{ label?: string; finish?: string; bare?: boolean; outline?: number[][] } | null>(g.query ?? 'core.faceAt', { id: hit.id, point: [at.x, at.y] })
          .then((r) => {
            if (faceReq.current !== req) return;
            if (!r) { setFaceHover(null); return; }
            const what = r.bare ? 'bare' : r.finish;
            const label = what ? `${r.label ?? ''} · ${what}` : (r.label ?? '');
            const outline = (r.outline ?? []).filter((p) => p.length >= 2).map((p) => ({ x: p[0], y: p[1] }));
            setFaceHover({ at, label, outline });
          });
      }
    }
    trackTagHover(rawHover.current, { pickElement: (q) => pick(q, undefined, true)?.id ?? null, pickTag: (q) => pick(q, ['IfcAnnotation'])?.id ?? null, anyTags, busy: !!tool?.gesture || !!d });
  };
  const onPointerUp = (e: React.PointerEvent) => {
    if (editor.onPointerUp()) return;
    // Autohold (issue 86): the button is let go, the body drag is not.
    if (e.button === 0 && !releaseEnds(autoholdOn()) && carrying() && drag.current?.carry) return;
    spendOverride(e);
    const d = drag.current;
    drag.current = null;
    if (box) {
      const b = box;
      setBox(null);
      // A tiny box is the press taken as a click (where it began), not a window.
      if (selectBox(b, e) === 'done' || !d) return;
      const rect = svgRef.current!.getBoundingClientRect();
      click(constrained(snapAt(d.x, d.y, pts[pts.length - 1] ?? useCad.getState().step?.base ?? undefined)).point, toWorld(d.x - rect.left, d.y - rect.top), e.shiftKey, undefined, e.ctrlKey || e.metaKey, modsOf(e));
      return;
    }
    if (d?.moved && e.button === 0) {
      // A drag is two points: where it was pressed and where it was let go, both snapped.
      const step = useCad.getState().step;
      if (d.carry) {
        const a = d.base ?? snapAt(d.x, d.y).point;
        const by = carryBy(a, snapAt(e.clientX, e.clientY, a).point);
        carryEnd();
        if (by) void execute('element.transform', { ids: d.carry, op: d.copy || e.ctrlKey || e.metaKey || e.altKey ? 'copy' : 'move', by, at: [a.x + by[0], a.y + by[1]] });
        return;
      }
      // A drag tool: let go where the drag ends (Esc while it is down dropped its first point: nothing happens).
      if (tool?.gesture?.kind === 'twoPoints' && tool.gesture.drag && !step) {
        if (pts[0]) void complete([pts[0], snapAt(e.clientX, e.clientY, pts[0]).point]);
        return;
      }
      if (step?.want === 'point' && !tool?.gesture) {
        const a = snapAt(d.x, d.y, step.base ?? undefined).point;
        void (async () => {
          await feedPoint(a);
          acquire(a);
          const next = useCad.getState().step;
          if (next?.want !== 'point') return;
          const b0 = snapAt(e.clientX, e.clientY, next.base ?? a).point;
          const b = liveTaken(b0)?.point ?? b0;
          await feedPoint(b);
          acquire(b);
        })();
        return;
      }
    }
    // A right-click while a command asks for points is its Enter: it finishes (a dimension string, a polyline).
    if (d && !d.moved && e.button === 2 && useCad.getState().step?.enter) { void finishStep(); return; }
    // A right-click while a tool draws is its Enter (forum topic 373): a chain (a wall) ends with the pieces drawn, a polyline ends, an outline closes.
    if (d && !d.moved && e.button === 2 && tool?.gesture && pts.length) {
      const l = useLive.getState();
      if (l.owner === 'tool' && (l.len || l.ang || l.rel)) { liveCommit(); return; }
      finishGesture(gestureKey('Enter', tool.gesture, pts.length, !!picked.current));
      return;
    }
    // A tool or command running with nothing to finish yet: its menu, to cancel it or go back to selecting (in-app report #262).
    if (d && !d.moved && e.button === 2 && !canRef && toolMenuItems().length) { openContextMenu(e.clientX, e.clientY, toolMenuItems()); return; }
    if (d && !d.moved && e.button === 2 && canRef) {
      const snapped = snapAt(e.clientX, e.clientY).point;
      openContextMenu(e.clientX, e.clientY, [
        ...toolMenuItems(),
        { label: 'From this point (offset…)', onSelect: () => { setRefPt(snapped); setPickRef(false); } },
        { label: 'Pick reference point…', onSelect: () => { setPickRef(true); } },
        ...(refPt ? [{ label: 'Clear reference point', onSelect: () => { setRefPt(null); setPickRef(false); } }] : []),
      ]);
      return;
    }
    if (d && !d.moved && e.button === 2 && !tool?.gesture && !useCad.getState().step) { if (!editor.onContextMenu(e)) roomMenu(e.clientX, e.clientY); return; }
    if (!d || d.moved || e.button !== 0) return;
    const rect = svgRef.current!.getBoundingClientRect();
    const snapped = snapAt(e.clientX, e.clientY, refPt ?? pts[pts.length - 1] ?? useCad.getState().step?.base ?? undefined);
    if (canRef && (pickRef || e.altKey)) { setRefPt(snapped.point); setPickRef(false); return; }
    const to = constrained(snapped).point;
    if (refPt) setDatum(null);
    click(to, toWorld(e.clientX - rect.left, e.clientY - rect.top), e.shiftKey, undefined, e.ctrlKey || e.metaKey, modsOf(e));
  };
  /**
   * A right-click (not a drag): on drafting, its draw order (decision 339; what is under the cursor selected first when it
   * is not already); on a room, walk into it in 3D or select it; with a selection, group it (or a group: ungroup, edit) and
   * copy it to storeys or move it to another.
   */
  const roomMenu = (x: number, y: number) => {
    const rect = svgRef.current!.getBoundingClientRect();
    const at = toWorld(x - rect.left, y - rect.top);
    const under = pick(at);
    let selected = useUi.getState().selected;
    // Under the cursor, its group when it is in one (as a left click picks it).
    const target = under ? pickTarget(under.id) : null;
    if (isDrafted(under ?? undefined) && target && !selected.includes(target)) { select(target); selected = [target]; }
    const order = drawOrderItems(selected.flatMap((id) => [id, ...membersOf(id)]), nodes);
    const room = pick(at, ['IfcSpace']);
    const item = room ? render.get(room.id) : undefined;
    const rooms = room && item ? [
      { label: 'Walk in 3D', icon: <Footprints size={13} />, onSelect: () => walkIntoRoom(room, item, num(storey ?? undefined, 'elevation')) },
      { label: 'Select', icon: <MousePointer2 size={13} />, onSelect: () => select(room.id) },
    ] : [];
    openContextOrQuad(x, y, menuFor(selected, nodes, [...editor.cornerItems({ clientX: x, clientY: y }), ...order, ...symbolMenuItems(selected, nodes), ...rooms, ...dimensionItems(), ...selectionItems(), ...viewHideItems(storey ? ownPlan ?? `plan:${storey.id}` : null), ...viewSheetItems(storey ? ownPlan ?? `plan:${storey.id}` : null, nodes, () => regionOf(screenCorners(toWorld, size.w, size.h)))], quadWanted()));
  };
  /** What a selection box or lasso takes: inside it wholly (a window, dragged to the right) or touching it (crossing, to the left). */
  const selectBox = (b: SelectDrag, e: React.PointerEvent): 'click' | 'done' => {
    const takes = regionTestOf(b, toWorld);
    const ids = pickRegion(regionIds(takes, pickItems, nodes, pickableMarks(drawing?.marks, nodes)));
    const outcome = boxOutcome(b, ids.length);
    if (outcome === 'click') return 'click';
    // How it joins the selection is the navigation style's (Shift adds in Lapin's; Ctrl adds and Shift removes in Revit's); a command asking for a selection collects.
    const step = useCad.getState().step;
    const mode = step ? 'add' : regionMode(currentNavStyle(), modsOf(e));
    // The plain selection's box takes linked elements too, asked of the engine for the box (decision 4490): added when they come.
    if (linked.held && !step && !tool?.gesture && !scope) {
      const [lo, hi] = regionBox(b, toWorld);
      void linked.inBox(lo, hi).then((marks) => {
        const more = pickRegion(markIds(takes, nodes, marks)).filter((id) => isLinkedKey(id, nodes));
        if (!more.length) return;
        // Added to what the box took of the project's own (a box with none of them replaces the selection with the linked ones).
        const next = regionSelection(useUi.getState().selected, more, mode === 'replace' && outcome !== 'keep' ? 'add' : mode);
        useUi.setState({ selected: next, selection: next[next.length - 1] ?? null });
      });
    }
    if (outcome === 'keep') return 'done';
    const next = regionSelection(useUi.getState().selected, ids, mode);
    useUi.setState({ selected: next, selection: next[next.length - 1] ?? null });
    return 'done';
  };

  const onWheel = (e: React.WheelEvent) => {
    // A wheel, a pinch or two fingers up and down zoom; two fingers sideways or Shift pan; one or the other for a whole run.
    const mode = wheelMode.current(e);
    if (!mode) return;
    if (mode === 'pan') {
      { const m = screenDelta(e.deltaX, e.deltaY, view.scale); setView({ ...view, cx: view.cx + m.x, cy: view.cy + m.y }); }
      return;
    }
    const rect = svgRef.current!.getBoundingClientRect();
    const at = toWorld(e.clientX - rect.left, e.clientY - rect.top);
    const scale = clampScale(view.scale * wheelFactor(currentNavStyle(), wheelZoom(e, size.h)));
    // Zoom about the cursor; a burst of wheel steps is one zoom for ZP.
    const now = performance.now();
    if (now - wheelBurst.current > 400) pushHistory(key, view);
    wheelBurst.current = now;
    setView({ scale, cx: at.x - (at.x - view.cx) * (view.scale / scale), cy: at.y - (at.y - view.cy) * (view.scale / scale) });
  };

  // ─── Drawing ─────────────────────────────────────────────────────────────

  const path = useLeanCallback((flat: ArrayLike<number>, closed: boolean) => {
    const p = pairs(flat).map(toScreen);
    if (p.length === 0) return '';
    return `M${p.map((q) => `${q.x.toFixed(1)},${q.y.toFixed(1)}`).join('L')}${closed ? 'Z' : ''}`;
  }, [toScreen]);

  // The background grid (F7) is for the eyes only: snapping to it stays. Adaptive (its step follows the zoom) or fixed
  // (File → Preferences: one step whatever the zoom, thinned to its heavier lines when they would crowd); in a UCS it
  // turns with its axes from its origin (decision 445).
  const gridShown = useDisplay((st) => st.grid);
  const gridPrefs = usePrefs(useShallow((p) => ({ gridMode: p.gridMode, gridStep: p.gridStep, gridMajor: p.gridMajor, gridSnap: p.gridSnap })));
  const ucs = useLocation((st) => ucsOf(st.loc));
  const ucsKey = ucs ? `${ucs.origin.x},${ucs.origin.y},${ucs.angle}` : '';
  const grid = useMemo(() => {
    const lines: { d: string; major: boolean }[] = [];
    if (!measured) return lines;
    const frame = ucs && !isIdentity(ucs) ? ucs : axes;
    let step = gridStepAt(view.scale, gridPrefs);
    const major = gridPrefs.gridMode === 'fixed' ? gridPrefs.gridMajor : 5;
    let every = 1;
    // A fixed step too fine for the zoom: only every major-th line, then every major²-th…
    while (step * every * view.scale < 6 && every < 1e9) every *= Math.max(2, major);
    step *= every;
    const L = (p: Vec2) => (frame ? toFrame(frame, p) : p), W = (q: Vec2) => (frame ? fromFrame(frame, q) : q);
    const corners = [toWorld(0, 0), toWorld(size.w, 0), toWorld(0, size.h), toWorld(size.w, size.h)].map(L);
    const min = { x: Math.min(...corners.map((c) => c.x)), y: Math.min(...corners.map((c) => c.y)) };
    const max = { x: Math.max(...corners.map((c) => c.x)), y: Math.max(...corners.map((c) => c.y)) };
    if ((max.x - min.x) / step > 2000 || (max.y - min.y) / step > 2000) return lines;
    const seg = (a: Vec2, b: Vec2) => { const p = toScreen(W(a)), q = toScreen(W(b)); return `M${p.x.toFixed(1)},${p.y.toFixed(1)}L${q.x.toFixed(1)},${q.y.toFixed(1)}`; };
    const isMajor = (v: number) => every > 1 || Math.round(v / step) % major === 0;
    // By index, not by adding the step: far from the origin (a wall thousands of km long, report #316) x + step can round
    // back to x, and the loop would never end.
    const x0 = Math.floor(min.x / step), y0 = Math.floor(min.y / step);
    for (let i = 0; i <= 2001 && (x0 + i) * step <= max.x; i++) { const x = (x0 + i) * step; lines.push({ d: seg({ x, y: min.y }, { x, y: max.y }), major: isMajor(x) }); }
    for (let i = 0; i <= 2001 && (y0 + i) * step <= max.y; i++) { const y = (y0 + i) * step; lines.push({ d: seg({ x: min.x, y }, { x: max.x, y }), major: isMajor(y) }); }
    return lines;
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [view, size, measured, toScreen, toWorld, gridPrefs, ucsKey, axes]);

  const drawn = useMemo(() => {
    const out: { key: string; r: RenderItem; kind: string; d: string; closed: boolean; text: string | null; at: Vec2; pattern: string | null }[] = [];
    // Hit areas are drawn only round what is selected (a bare opening's gap: decision 312).
    for (const r of items) r.plan.forEach((it, i) => out.push({
      key: `${r.nodeId}:${i}`, r, kind: it.kind, closed: it.closed, text: it.text ?? null, pattern: it.pattern ?? null,
      d: it.kind === 'label' ? '' : path(it.points, it.closed), at: toScreen({ x: it.points[0] ?? 0, y: it.points[1] ?? 0 }),
    }));
    return out.sort((a, b) => (KIND_ORDER[a.kind] ?? 5) - (KIND_ORDER[b.kind] ?? 5));
  }, [items, toScreen, path]);

  // A loop Measure closed, held until the next click or Esc (decision 1166).
  const heldMeasure = useMeasureHeld((m) => m.held);
  const preview = (() => {
    if (!tool?.gesture || !hover) return null;
    const cur = (live.owner === 'tool' && (live.len || live.ang || live.rel) ? livePoint({ ...live, cursor: hover.point }) : null) ?? hover.point;
    if (pts.length === 0 && refPt) {
      const a = toScreen(refPt), b = toScreen(cur);
      return (
        <g className="plan-preview" data-testid="ref-point-preview">
          <line x1={a.x} y1={a.y} x2={b.x} y2={b.y} strokeDasharray="4 4" />
          <circle cx={a.x} cy={a.y} r={4} fill="none" />
          <path d={`M${a.x - 6},${a.y}H${a.x + 6}M${a.x},${a.y - 6}V${a.y + 6}`} />
        </g>
      );
    }
    const g = tool.gesture.kind;
    if (g === 'face' && faceHover) {
      const col = tool.id === 'architecture.paintClear' ? '#dc2626' : '#ea580c';
      const s = toScreen(faceHover.at);
      const pts2 = faceHover.outline.map(toScreen);
      return (
        <g className="plan-preview" data-testid="face-hover-preview">
          {pts2.length >= 2 && <polygon fill={col} fillOpacity={0.14} stroke={col} strokeWidth={2.5} points={pts2.map((p) => `${p.x},${p.y}`).join(' ')} />}
          {faceHover.label && <text x={s.x + 10} y={s.y - 8} fill={col}>{faceHover.label}</text>}
        </g>
      );
    }
    // What the press of a drag tool would take.
    if (tool.gesture.kind === 'twoPoints' && tool.gesture.hover && pts.length === 0) {
      const lines = tool.gesture.hover(cur, () => setHoverTick((n) => n + 1));
      return lines.length ? <g className="plan-preview" data-testid="drag-hover">{lines.map((l, i) => <polyline key={i} fill="none" points={l.map(toScreen).map((p) => `${p.x},${p.y}`).join(' ')} />)}</g> : null;
    }
    // What a pick would put down (a door, on the side of the wall the cursor is on).
    if (tool.gesture.kind === 'pick' && tool.gesture.ghost && rawHover.current) {
      const at0 = rawHover.current;
      const host = tool.gesture.reach ? nearestOf(at0, tool.gesture.reach / view.scale, pickItems, nodes, tool.gesture.types) : pick(at0, tool.gesture.types);
      if (!host) return null;
      const at = tool.gesture.placing ? alongGrid(host, at0) : at0;
      // A module's verdict on whether it fits here: refused, the ghost is an error with the reason; or it stands at the place offered.
      const what = tool.gesture.placing?.(host, at) ?? null;
      const q = what ? requestFor(host, at, what) : null;
      const verdict = q ? verdictFor(q.req) : null;
      const put = q ? placedAt(q.arc, at, verdict, what?.shift) : { point: at, snapped: false };
      const bad = verdict?.ok === false && !put.snapped;
      const label = reasonLines(verdict, lang);
      const tip = toScreen(at);
      return (
        <g className={`plan-preview${bad ? ' bad' : ''}`} data-testid="pick-ghost" data-fits={verdict ? String(verdict.ok || put.snapped) : undefined}>
          {tool.gesture.ghost(host, put.point).map((l, i) => <polyline key={i} fill="none" points={l.map(toScreen).map((p) => `${p.x},${p.y}`).join(' ')} />)}
          {label.length > 0 && <text x={tip.x + 14} y={tip.y + 18} data-testid="pick-reason">{label.map((t, i) => <tspan key={i} x={tip.x + 14} dy={i ? 14 : 0}>{t}</tspan>)}</text>}
        </g>
      );
    }
    // A point tool's ghost: the outline of what the click would put down, at the cursor.
    if (tool.gesture.kind === 'point' && tool.gesture.ghost) {
      const lines = tool.gesture.ghost(cur);
      if (lines.length) return <g className="plan-preview" data-testid="point-ghost">{lines.map((l, i) => <polyline key={i} fill="none" points={l.map(toScreen).map((p) => `${p.x},${p.y}`).join(' ')} />)}</g>;
    }
    // The tool's own preview (a detour's bypass), when it has one for these points.
    const own = tool.gesture.kind === 'threePoints' && tool.gesture.preview && pts.length > 0 ? tool.gesture.preview(pts, cur) : null;
    if (own && own.length > 1) {
      const ps = own.map(toScreen);
      return <g className="plan-preview"><polyline points={ps.map((p) => `${p.x},${p.y}`).join(' ')} /></g>;
    }
    // What the path would build (a wall's body, on the side of the line it goes: decision 692).
    const body = (path: { a: Vec2; b: Vec2; rise: number }) => {
      const gb = tool.gesture?.kind === 'twoPoints' || tool.gesture?.kind === 'threePoints' ? tool.gesture.body : undefined;
      const lines = gb && Math.hypot(path.b.x - path.a.x, path.b.y - path.a.y) > 1e-6 ? gb(path) : [];
      return lines.length ? <g className="plan-body" data-testid="draw-body">{lines.map((l, i) => <polyline key={i} fill="none" points={l.map(toScreen).map((p) => `${p.x},${p.y}`).join(' ')} />)}</g> : null;
    };
    if ((g === 'twoPoints' || g === 'pickThenPoint') && pts.length === 1) {
      const a = toScreen(pts[0]), b = toScreen(cur);
      return (
        <g className="plan-preview">
          {g === 'twoPoints' && body({ a: pts[0], b: cur, rise: 0 })}
          <line x1={a.x} y1={a.y} x2={b.x} y2={b.y} />
          <text x={(a.x + b.x) / 2 + 8} y={(a.y + b.y) / 2 - 8}>{lengthText(Math.hypot(cur.x - pts[0].x, cur.y - pts[0].y))}</text>
        </g>
      );
    }
    if (tool.gesture.kind === 'threePoints' && tool.gesture.arc && pts.length >= 1) {
      const am = tool.gesture.arcMode ?? '3pt';
      if (am === 'center') {
        // Going on from a chain's dot: the centre is not placed yet, the arc will start at the dot (forum topic 477).
        if (pts.length === 1 && chainRun.current) {
          const d = toScreen(pts[0]), b = toScreen(cur);
          const r = Math.hypot(cur.x - pts[0].x, cur.y - pts[0].y);
          return (
            <g className="plan-preview">
              <line x1={d.x} y1={d.y} x2={b.x} y2={b.y} strokeDasharray="4 3" />
              <circle cx={b.x} cy={b.y} r={r * view.scale} fill="none" strokeDasharray="4 4" opacity={0.5} />
              <text x={(d.x + b.x) / 2 + 8} y={(d.y + b.y) / 2 - 8}>{`R ${lengthText(r)}`}</text>
            </g>
          );
        }
        if (pts.length === 1) {
          const c = toScreen(pts[0]), b = toScreen(cur);
          const r = Math.hypot(cur.x - pts[0].x, cur.y - pts[0].y);
          return (
            <g className="plan-preview">
              <line x1={c.x} y1={c.y} x2={b.x} y2={b.y} strokeDasharray="4 3" />
              <circle cx={c.x} cy={c.y} r={r * view.scale} fill="none" strokeDasharray="4 4" opacity={0.5} />
              <text x={(c.x + b.x) / 2 + 8} y={(c.y + b.y) / 2 - 8}>{`R ${lengthText(r)}`}</text>
            </g>
          );
        }
        const c = toScreen(pts[0]);
        const r = Math.hypot(pts[1].x - pts[0].x, pts[1].y - pts[0].y);
        const full = Math.hypot(cur.x - pts[1].x, cur.y - pts[1].y) <= Math.max(0.05, 10 / view.scale);
        const a = full ? null : arcFromCenterStartEnd(pts[0], pts[1], cur, true);
        const line = a ? axisLine(a) : [];
        const ps = line.map(toScreen);
        return (
          <g className="plan-preview">
            {a && body(a)}
            {full ? <circle cx={c.x} cy={c.y} r={r * view.scale} fill="none" /> : <polyline points={ps.map((p) => `${p.x},${p.y}`).join(' ')} />}
            <text x={c.x + 10} y={c.y - 8}>{full ? `Circle R ${lengthText(r)}` : `R ${lengthText(r)}`}</text>
          </g>
        );
      }
      if (am === 'tangent' && pts.length === 1) {
        const dir = tangentDir.current ?? { x: 1, y: 0 };
        const a = arcTangentFrom(pts[0], dir, cur);
        const line = a ? axisLine(a) : [pts[0], cur];
        const ps = line.map(toScreen);
        const m = toScreen(line[Math.floor(line.length / 2)]);
        return (
          <g className="plan-preview">
            {a ? body(a) : body({ a: pts[0], b: cur, rise: 0 })}
            <polyline points={ps.map((p) => `${p.x},${p.y}`).join(' ')} />
            <text x={m.x + 8} y={m.y - 8}>{a ? `R ${lengthText(Math.abs(radiusOf(a.a, a.b, middle(a))))}` : lengthText(Math.hypot(cur.x - pts[0].x, cur.y - pts[0].y))}</text>
          </g>
        );
      }
      if (am === 'tanTanPt' && tanLines.current.length === 2) {
        const sol = circleFromTwoTangentsAndPoint(tanLines.current[0], tanLines.current[1], cur);
        if (sol) {
          const arc = { a: sol.t1, b: sol.t2, rise: riseThrough(sol.t1, sol.t2, tanTanThrough(sol, cur)) };
          const line = axisLine(arc);
          const ps = line.map(toScreen);
          const cs = toScreen(sol.c);
          return (
            <g className="plan-preview">
              {body(arc)}
              <polyline points={ps.map((p) => `${p.x},${p.y}`).join(' ')} />
              <text x={cs.x + 8} y={cs.y - 8}>{`R ${lengthText(sol.r)}`}</text>
            </g>
          );
        }
      }
      // 3-point arc: its ends, then through the cursor.
      const b = pts[1] ?? cur;
      const line = pts.length === 2 ? axisLine({ a: pts[0], b, rise: riseThrough(pts[0], b, cur) }) : [pts[0], b];
      const ps = line.map(toScreen);
      const m = toScreen(line[Math.floor(line.length / 2)]);
      return (
        <g className="plan-preview">
          {body(pts.length === 2 ? { a: pts[0], b, rise: riseThrough(pts[0], b, cur) } : { a: pts[0], b, rise: 0 })}
          <polyline points={ps.map((p) => `${p.x},${p.y}`).join(' ')} />
          <text x={m.x + 8} y={m.y - 8}>{pts.length === 2 ? `R ${lengthText(Math.abs(radiusOf(pts[0], b, cur)))}` : lengthText(Math.hypot(b.x - pts[0].x, b.y - pts[0].y))}</text>
        </g>
      );
    }
    if (g === 'threePoints' && pts.length >= 1) {
      const a = toScreen(pts[0]), b = toScreen(pts[1] ?? cur), c = toScreen(cur);
      return (
        <g className="plan-preview">
          <line x1={a.x} y1={a.y} x2={b.x} y2={b.y} />
          {pts.length === 2 && <line x1={c.x} y1={c.y} x2={c.x + b.x - a.x} y2={c.y + b.y - a.y} />}
          <text x={(a.x + b.x) / 2 + 8} y={(a.y + b.y) / 2 - 8}>{lengthText(Math.hypot((pts[1] ?? cur).x - pts[0].x, (pts[1] ?? cur).y - pts[0].y))}</text>
        </g>
      );
    }
    if (g === 'rectangle' && pts.length === 1) {
      const a = toScreen(pts[0]), b = toScreen(cur);
      return (
        <g className="plan-preview">
          <rect x={Math.min(a.x, b.x)} y={Math.min(a.y, b.y)} width={Math.abs(b.x - a.x)} height={Math.abs(b.y - a.y)} />
          <text x={Math.max(a.x, b.x) + 8} y={Math.min(a.y, b.y) - 6}>{formatLength(Math.abs(cur.x - pts[0].x))} × {lengthText(Math.abs(cur.y - pts[0].y))}</text>
        </g>
      );
    }
    // A shaped outline (forum topic 97): the rectangle or circle as it would be, or the polygon with its arcs and the next edge.
    if (g === 'polygon' && tool.gesture.shapes && pts.length > 0) {
      const own = tool.gesture.shape;
      const { shape, arcs } = own ? { shape: own, arcs: false } : useOutlineShape.getState();
      const outline = shape === 'rectangle' ? { pts: rectangleOutline(pts[0], cur), arcs: undefined as number[] | undefined }
        : shape === 'circle' ? circleOutline(pts[0], cur) : null;
      const line = (ps: Vec2[], rs: (number | undefined)[], closed: boolean) => ps.flatMap((a, i) => {
        if (!closed && i === ps.length - 1) return [a];
        const seg = axisLine({ a, b: ps[(i + 1) % ps.length], rise: rs[i] ?? 0 });
        return seg.slice(0, -1);
      });
      if (shape === 'rotated') {
        // The first side, then the rectangle at the width the cursor (or the length typed) gives.
        const typedW = pts.length >= 2 && live.owner === 'tool' && live.mode === 'polar' ? parseLength(live.len) : null;
        const w = pts.length >= 2 ? rotatedWidth(pts[0], pts[1], cur, typedW) : 0;
        const r = pts.length >= 2 ? rotatedRectangleOutline(pts[0], pts[1], w) : null;
        const ps = (r ?? [pts[0], pts.length >= 2 ? pts[1] : cur]).map(toScreen);
        if (r) ps.push(ps[0]);
        const side = pts.length >= 2 ? pts[1] : cur;
        const label = r ? `${formatLength(Math.hypot(pts[1].x - pts[0].x, pts[1].y - pts[0].y))} × ${lengthText(Math.abs(w))}` : lengthText(Math.hypot(side.x - pts[0].x, side.y - pts[0].y));
        return <g className="plan-preview" data-testid="outline-preview"><polyline points={ps.map((p) => `${p.x},${p.y}`).join(' ')} /><text x={toScreen(cur).x + 10} y={toScreen(cur).y - 8}>{label}</text></g>;
      }
      if (shape === 'ellipse') {
        const e = pts.length >= 2 ? ellipseOutline(pts[0], pts[1], cur) : null;
        const ps = (e ? loopOf(e) : [pts[0], cur]).map(toScreen);
        if (e) ps.push(ps[0]);
        return <g className="plan-preview" data-testid="outline-preview"><polyline points={ps.map((p) => `${p.x},${p.y}`).join(' ')} /></g>;
      }
      if (outline) {
        const ps = line(outline.pts, outline.arcs ?? [], true).map(toScreen);
        ps.push(ps[0]);
        const label = shape === 'circle' ? `R ${lengthText(Math.hypot(cur.x - pts[0].x, cur.y - pts[0].y))}` : `${formatLength(Math.abs(cur.x - pts[0].x))} × ${lengthText(Math.abs(cur.y - pts[0].y))}`;
        return <g className="plan-preview" data-testid="outline-preview"><polyline points={ps.map((p) => `${p.x},${p.y}`).join(' ')} /><text x={toScreen(cur).x + 10} y={toScreen(cur).y - 8}>{label}</text></g>;
      }
      const all = [...pts, cur];
      const rs = [...pts.slice(0, -1).map((_, i) => rises.current[i] ?? 0), arcs ? nextRise(cur) : 0];
      const ps = line(all, rs, false).map(toScreen);
      return (
        <g className="plan-preview" data-testid="outline-preview">
          <polyline points={ps.map((p) => `${p.x},${p.y}`).join(' ')} />
          {pts.length >= 2 && <line className="closing" x1={ps[ps.length - 1].x} y1={ps[ps.length - 1].y} x2={ps[0].x} y2={ps[0].y} />}
        </g>
      );
    }
    // A polyline whose edges may be arcs: those drawn, then the next edge as it would be.
    if (tool.gesture.kind === 'polyline' && tool.gesture.arcs && pts.length > 0) {
      const rs = [...pts.slice(0, -1).map((_, i) => rises.current[i] ?? 0), useOutlineShape.getState().arcs ? nextRise(cur) : 0];
      const all = [...pts, cur];
      const ps = all.flatMap((a, i) => (i === all.length - 1 ? [a] : axisLine({ a, b: all[i + 1], rise: rs[i] ?? 0 }).slice(0, -1))).map(toScreen);
      return <g className="plan-preview" data-testid="outline-preview"><polyline points={ps.map((p) => `${p.x},${p.y}`).join(' ')} /></g>;
    }
    // A smooth curve (the Wall tool's Spline, GitHub #68): the curve through the points placed and the cursor.
    if (tool.gesture.kind === 'polyline' && tool.gesture.smooth && pts.length > 0) {
      const ps = new SmoothCurve([...pts, cur], false).points().map(toScreen);
      return <g className="plan-preview" data-testid="outline-preview"><polyline points={ps.map((p) => `${p.x},${p.y}`).join(' ')} /></g>;
    }
    if ((g === 'polyline' || g === 'polygon') && pts.length > 0) {
      const all = [...pts, cur].map(toScreen);
      // Measure (forum topic 360): each placed leg's length at its middle, every corner's angle (decision 1166), the running total (and a closed loop's area) by the cursor.
      const chain = [...pts, cur].map((p) => ({ x: p.x, y: p.y, z: 0 }));
      const info = tool.legLabels && tool.liveInfo ? tool.liveInfo(chain) : null;
      const c = all[all.length - 1];
      return (
        <g className="plan-preview" data-testid={tool.legLabels ? 'measure-preview' : undefined}>
          <polyline points={all.map((p) => `${p.x},${p.y}`).join(' ')} />
          {g === 'polygon' && pts.length >= 2 && <line className="closing" x1={all[all.length - 1].x} y1={all[all.length - 1].y} x2={all[0].x} y2={all[0].y} />}
          {tool.legLabels && <MeasureMarks chain={chain} placed={pts.length} project={toScreen} />}
          {info && <text x={c.x + 14} y={c.y + 30} data-testid="measure-total">{info}</text>}
        </g>
      );
    }
    return null;
  })();
  // The straight piece being drawn, for the plan overlays (a wall's temporary dimensions before the click: decision 693).
  // A point tool's (a column's: decision 733) is the point the cursor would place, `a` and `b` both.
  const pointTool = tool?.gesture?.kind === 'point';
  const drawnTo = (tool?.gesture?.kind === 'twoPoints' && pts.length === 1) || (pointTool && pts.length === 0) ? hover
    ? (live.owner === 'tool' && (live.len || live.ang || live.rel) ? livePoint({ ...live, cursor: hover.point }) : null) ?? hover.point : null : null;
  useEffect(() => {
    setDrawnPath(drawnTo && tool ? { tool: tool.id, storeyId: storey?.id ?? null, a: pointTool ? drawnTo : pts[0], b: drawnTo } : null);
  }, [tool, pts, drawnTo?.x, drawnTo?.y, storey?.id]); // eslint-disable-line react-hooks/exhaustive-deps
  useEffect(() => () => setDrawnPath(null), []);

  const marker = hover && (tool?.gesture || editor.dragging || cadStep?.want === 'point' || cadStep?.snap || cadStep?.highlight || dragTrace) ? toScreen(hover.point) : null;
  const obOpen = useOnboarding((s) => s.open && s.sandbox);
  const workspace = useInterface((s) => s.workspace);
  const ghostTargets = obOpen ? missionTargets(workspace) : [];
  const precisionTools = usePrefs((p) => p.precisionTools);
  const lockOn = usePrefs((p) => p.lockPlanViews);
  const lockOptOut = usePrefs((p) => p.lockPlanOptOut.includes(key));
  const setLockOptOut = (out: boolean) => {
    const cur = usePrefs.getState().lockPlanOptOut.filter((k) => k !== key);
    setPrefs({ lockPlanOptOut: out ? [...cur, key] : cur });
    if (!out) noteLockSource(key, view, usePrefs.getState().lockPlanOptOut);
  };
  const showArcCenters = usePrefs((p) => p.showArcCenters);
  const magnets = useMemo(() => {
    if (!precisionTools || !hover || !tool?.gesture || !storey) return [];
    const anchors = storeyAnchorPoints(nodes.values(), storey.id);
    return equalSpacingMagnets(hover.point, anchors);
  }, [precisionTools, hover, tool?.gesture, storey, nodes]);

  return (
    <div className="view-pane">
      <FirstSteps />
      <Docked at="tb" order={1}>
        <OverflowRow className="view-toolbar">
          <Rank n={9}>
  {(drawing?.lineworkOrphans?.length ?? 0) > 0 && ownPlan && (
            <button type="button" className="chip warn" title="The edges they were on are gone: remove them" onClick={() => void execute('view.lineworkReset', { id: ownPlan, orphans: true })}>
              {drawing!.lineworkOrphans!.length} line edit(s) lost their edge · clean
            </button>
          )}
                  {(drawing?.problems?.length ?? 0) > 0 && (
            <button type="button" className="chip warn" title="The view range is out of order" onClick={() => useUi.setState({ dialog: 'viewRange' })}>view range: {drawing!.problems!.length} problem(s)</button>
          )}
          </Rank>
          <Rank n={3}>
          {storey && !siteView && <select className={`chip underlay-pick${under ? ' on' : ''}`} title="Underlay: another level's plan, another plan view or a reference beneath this one, faded, to snap to" aria-label="Underlay"
            value={under ?? ''} onChange={(e) => {
              const v = e.target.value || null;
              if (v && isViewReference(nodes, v)) void execute('view.setUnderlay', { id: ownPlan ?? `plan:${storey.id}`, viewId: v });
              else if (ownPlan) void execute('view.setUnderlay', { id: ownPlan, storeyId: v });
              else setUnderlay(storey.id, v);
              if (traceOff) toggleTrace(traceKey);
            }}>
            <option value="">No underlay</option>
            {[...nodes.values()].filter((n) => n.type === 'IfcBuildingStorey' && n.id !== storey.id)
              .sort((a, b) => Number(a.props.elevation ?? 0) - Number(b.props.elevation ?? 0))
              .map((n) => <option key={n.id} value={n.id}>{`Underlay: ${n.name}`}</option>)}
            {/* Any other plan view, or a reference (stage 4 of docs/plan-trace-reference.md). */}
            {referenceViews(nodes, ownPlan).length > 0 && <optgroup label="Views and references">
              {referenceViews(nodes, ownPlan).map((n) => <option key={n.id} value={n.id} data-no-i18n>{n.name}</option>)}
            </optgroup>}
          </select>}
          {storey && !siteView && <button type="button" className={`chip trace-toggle${under && !traceOff ? ' on' : ''}`} data-testid="plan-trace" disabled={!under}
            title="Trace: show or hide the underlay (Alt+T); Alt+Shift+T steps it to the level below, above, none" aria-pressed={!!under && !traceOff} onClick={() => toggleTrace(traceKey)}>Trace</button>}
          </Rank>
          <Rank n={2}>
          {lockOn && <button type="button" className="chip" data-testid="plan-lock-optout" title="Lock view between plans is on: this plan keeps its own zoom and position (a detail plan)" aria-pressed={lockOptOut} onClick={() => setLockOptOut(!lockOptOut)}>{lockOptOut ? 'Own view' : 'Locked'}</button>}
          </Rank>
          <Rank n={2}>
          {storey && !siteView && <button type="button" className="icon" data-testid="plan-trace-cycle" title="Trace reference: the level below, the level above, none (Alt+Shift+T)" aria-label="Trace reference: next" onClick={() => cycleTrace()}><ArrowUpDown size={14} /></button>}
          </Rank>
          <Rank n={2}>
          {under && !traceOff && !siteView && <>
            <CommitInput type="color" className="underlay-color" title={VIEW_KEPT.underlayColour} aria-label="Underlay colour" value={underStyle.color ?? '#808080'}
              onDraft={(v) => setDraftStyle({ key: ownPlan ?? storey?.id ?? '', style: { ...underStyle, color: v } })} onCommit={(v) => keepUnderStyle({ color: v })} />
            {underStyle.color && <button type="button" className="icon" title="Underlay in grey (no tint)" aria-label="Underlay in grey (no tint)"
              onClick={() => keepUnderStyle({ color: null })}>×</button>}
            <CommitInput type="range" className="underlay-opacity" min={5} max={100} step={5} title={VIEW_KEPT.underlayOpacity} aria-label="Underlay opacity" value={String(Math.round(underStyle.opacity * 100))}
              onDraft={(v) => setDraftStyle({ key: ownPlan ?? storey?.id ?? '', style: { ...underStyle, opacity: Number(v) / 100 } })} onCommit={(v) => keepUnderStyle({ opacity: Number(v) / 100 })} />
          </>}
          </Rank>
          <Rank n={4}>
          {!siteView && <button type="button" className="icon" title="View range" aria-label="View range" onClick={() => useUi.setState({ dialog: 'viewRange' })}><Layers size={14} /></button>}
          </Rank>
          <Rank n={2}>
          <button type="button" className={`icon${planDrawing ? ' on' : ''}`} title={planDrawing ? 'Drawing: hatches and pens (click for modelling lines)' : 'Modelling lines (click for the drawing)'} aria-label={planDrawing ? 'Drawing: hatches and pens (click for modelling lines)' : 'Modelling lines (click for the drawing)'}
            onClick={() => useUi.setState({ planDrawing: !planDrawing })}><PenLine size={14} /></button>
          </Rank>
          <Rank n={6}>
          <ScalePicker viewId={planViewOf} scale={shownScale} />
          <StructurePicker viewId={planViewOf} kind="plan" />
          <ScaleChip pxPerMetre={view.scale} scale={shownScale} onActual={host.actual} />
          </Rank>
          <Rank n={1}>
          {planViewOf && (
            <button type="button" className={`icon${oriented ? ' on' : ''}`} data-testid="plan-orientation"
              title={oriented ? 'Rotated view: change its orientation or set north up again' : 'Rotate view: turn the plan on screen and on its sheets'} aria-label={oriented ? 'Rotated view: change its orientation or set north up again' : 'Rotate view: turn the plan on screen and on its sheets'}
              onClick={(e) => {
                const r = e.currentTarget.getBoundingClientRect();
                const id = planViewOf;
                const following = orientationValue === FOLLOW_UCS;
                const levelLabels = ownPlan ? nodes.get(ownPlan)?.props.levelLabels === true : false;
                // Levelled labels that overlap nudged apart (decision 4830): on with Adjust annotations unless switched off.
                const nudgeLabels = levelLabels && nodes.get(ownPlan!)?.props.nudgeLabels !== false;
                openContextMenu(r.left, r.bottom + 4, [
                  { label: 'North up (not rotated)', checked: !oriented && !following, onSelect: () => void setOrientation(id, null) },
                  { label: 'Rotate view…', checked: oriented && !following, onSelect: async () => {
                    const v = await ask('Rotate view', [numberField('angle', 'Direction shown horizontal (° from X)', Math.round(orientation * 1e6) / 1e6)]);
                    if (v && Number.isFinite(Number(v.angle))) void setOrientation(id, Number(v.angle));
                  } },
                  { label: 'Rotate view to align with an edge', onSelect: () => void startCommand('ALIGNVIEW') },
                  { label: 'Follow the UCS', checked: following, disabled: ucsAngle == null, onSelect: () => void setOrientation(id, FOLLOW_UCS) },
                  ...(Math.abs(northAngle) > 1e-9 ? [{ label: 'True north up', checked: oriented && !following && Math.abs(normalizeDeg(orientation - northAngle)) < 1e-6, onSelect: () => void setOrientation(id, northAngle) }] : []),
                  // Forum topic 641 (contributed by Antonio J. Estepa Giraldez): a saved plan's ordinary labels kept level on its screen.
                  { label: 'Adjust annotations', hint: 'Ordinary texts, tags and room stamps stay level on screen and on sheets', checked: levelLabels, disabled: !ownPlan,
                    onSelect: () => void execute('view.setOrientation', { id, levelLabels: !levelLabels }) },
                  { label: 'Move overlapping labels apart', hint: 'Levelled labels nobody placed by hand are nudged clear of each other', checked: nudgeLabels, disabled: !ownPlan || !levelLabels,
                    onSelect: () => void execute('view.setOrientation', { id, nudgeLabels: !nudgeLabels }) },
                ]);
              }}><RotateCw size={14} /></button>
          )}
          {Math.abs(northAngle) > 1e-9 && !oriented && (
            <button type="button" className={`icon${trueNorth ? ' on' : ''}`} data-testid="plan-true-north"
              title={trueNorth ? VIEW_KEPT.trueNorthOn : VIEW_KEPT.trueNorthOff} aria-label={trueNorth ? VIEW_KEPT.trueNorthOn : VIEW_KEPT.trueNorthOff}
              onClick={() => { if (storey) void setTrueNorth(ownPlan ?? `plan:${storey.id}`, !trueNorth, ownPlan ? null : remembered); }}><Compass size={14} /></button>
          )}
          {storey && <button type="button" className="icon" data-testid="plan-export-dxf" title="Export the plan as DXF: in the plan's, the base point's or the map's coordinates"
            onClick={async (e) => {
              const r = e.currentTarget.getBoundingClientRect();
              const id = ownPlan ?? `plan:${storey.id}`;
              // The view's own name (a named plan, a site plan); the storey's for the storey's plan (filming, decision 1154).
              const name = planFileName(ownPlan ? nodes.get(ownPlan)?.name : null, storey.name, 'dxf');
              // The export profile last chosen (forum topic 361, decision 1512): its layers, colours, hatches and metadata.
              const profiles = await dxfProfiles();
              const loc = useLocation.getState().loc;
              // Choosing a profile in its submenu keeps it and opens the menu again, to choose the coordinates.
              const show = (profile: string) => {
                const run = (coords: 'internal' | 'project' | 'map') => void exportFile('export.dxf', { id, coords, ...profileArg(profile) }, name, 'dxf');
                const chosen = profiles.find((p) => p.id === profile);
                openContextMenu(r.left, r.bottom + 4, [
                  { label: oriented ? 'In the plan’s coordinates, turned as it shows (mm)' : 'In the plan’s coordinates (mm)', onSelect: () => run('internal') },
                  { label: 'From the project base point (mm)', onSelect: () => run('project') },
                  { label: 'In map coordinates (E, N in metres)', disabled: !surveyPoint(loc), onSelect: () => run('map') },
                  ...(profiles.length ? [{ label: 'DXF profile', hint: chosen && !chosen.builtIn ? undefined : chosen?.name, onSelect: () => {},
                    submenu: profileItems(profiles, profile, show, false) }] : []),
                ]);
              };
              show(currentDxfProfile(profiles));
            }}><FileDown size={14} /><span className="small">DXF</span></button>}
          </Rank>
        </OverflowRow>
      </Docked>
      <ViewZoom paper />
      <DisplayMenu2D plan={true} />
      <KeyPlan mode="plan" frame={measured ? screenCorners(toWorld, size.w, size.h) : null} onLookAt={(p) => go({ ...view, cx: p.x, cy: p.y })} />
      <svg ref={svgRef} className={`plan-svg${canvasCursorClass({ gesture: tool?.gesture, placed: pts.length, hasTool: !!tool, stepWant: cadStep?.want, hasStep: !!cadStep, hovering: !!hoverId })}`} data-testid="plan" data-view={planViewAttr({ cx: view.cx, cy: view.cy, scale: view.scale, turn: rot })}
        onPointerDown={onPointerDown} onPointerMove={onPointerMove} onPointerUp={onPointerUp} onPointerCancel={() => { drag.current = null; setBox(null); if (carrying()) carryEnd(); }}
        onPointerLeave={() => { setCycleSource(null, cycleKey); setHover(null); setHoverId(null); trackTagHover(null, { pickElement: () => null, pickTag: () => null, anyTags, busy: true }); editor.onPointerLeave(); }} onWheel={onWheel} onContextMenu={(e) => e.preventDefault()}
        onDoubleClick={(e) => {
          // While drawing, a double-click finishes as Enter does (in-app report #233, decision 1195): a command's polyline, spline or
          // chain of lines, a tool's outline, polyline or chain; its second click placed nothing.
          if (useCad.getState().step) { void doubleClickStep(); return; }
          if (tool?.gesture) { const act = gestureDoubleClick(tool.gesture, pts.length, !!picked.current); if (act) finishGesture(act); return; }
          const rect = svgRef.current!.getBoundingClientRect();
          const w = toWorld(e.clientX - rect.left, e.clientY - rect.top);
          // The element's edit mode (doubleClickEdit.ts, forum topic 383): a group, a view's mark, a floor's sketch, a dimension…
          doubleClickEdit(pick(w)?.id ?? null, 'plan', w);
        }}>
        {gridShown && <g className="plan-grid">{grid.map((l, i) => <path key={i} d={l.d} className={l.major ? 'major' : ''} />)}</g>}
        {ucs && !isIdentity(ucs) && <UcsIcon frame={ucs} toScreen={toScreen} />}
        {/* The drawing lays the orthophotos itself (CivilModule's marks, so sheets print them); the modelling lines lie over them here. */}
        {!(drawing && (planDrawing || siteView)) && orthophotos(nodes).filter((o) => !o.storeyId || o.storeyId === storey?.id).map((o) => {
          // The image's unit square onto its corners on screen: (1, 0) to the top right, (0, 1) to the bottom left.
          const [tl, tr, , bl] = o.corners.map(([x, y]) => toScreen({ x, y }));
          return <image key={`ortho:${o.id}`} href={o.image.url} x={0} y={0} width={1} height={1} preserveAspectRatio="none" opacity={o.opacity} className="plan-orthophoto"
            transform={`matrix(${tr.x - tl.x} ${tr.y - tl.y} ${bl.x - tl.x} ${bl.y - tl.y} ${tl.x} ${tl.y})`} />;
        })}
        <XrefCanvas links={underXrefs} view={view} size={size} rot={rot} onDark={onDark} opacityOf={xrefOpacityOf} />
        {refUses.filter((r) => !r.use.over && refDrawings[r.id]).map((r) => (
          <g key={`ref-${r.id}`} className="plan-reference" data-reference={r.id} style={{ opacity: r.use.opacity }} pointerEvents="none"><DrawingLayer drawing={refDrawings[r.id]} toScreen={toScreen} pxPerMetre={view.scale} onDark={onDark} screen={size} turnDeg={(rot * 180) / Math.PI} /></g>
        ))}
        {/* A linked DXF selected (in-app report #274): its extent framed, dashed, as one object. */}
        {xrefs.filter((x) => x.bounds && selected.includes(x.id)).map((x) => {
          const [x0, y0, x1, y1] = x.bounds!;
          const pts = [{ x: x0, y: y0 }, { x: x1, y: y0 }, { x: x1, y: y1 }, { x: x0, y: y1 }].map(toScreen);
          return <polygon key={`xref-sel-${x.id}`} className="plan-xref-selected" data-xref-selected={x.id} points={pts.map((q) => `${q.x},${q.y}`).join(' ')} fill="none" stroke="var(--accent)" strokeWidth={1.5} strokeDasharray="6 4" pointerEvents="none" />;
        })}
        {underDrawing && <g className="plan-underlay" aria-label="Underlay" style={{ opacity: underStyle.opacity, filter: underStyle.color ? 'url(#plan-underlay-tint)' : 'grayscale(1)' }}>
          {underStyle.color && <defs><filter id="plan-underlay-tint" colorInterpolationFilters="sRGB"><feColorMatrix type="matrix" values={tintMatrix(underStyle.color)} /></filter></defs>}<DrawingLayer drawing={underDrawing} toScreen={toScreen} pxPerMetre={view.scale} onDark={onDark} screen={size} turnDeg={(rot * 180) / Math.PI} /></g>}
        {drawing && (planDrawing || siteView) && <g className={fadesDrawing(scope, ownPlan) ? 'scoped-out' : inside ? 'drill-out' : undefined}><DrawingLayer drawing={drawing} toScreen={toScreen} pxPerMetre={view.scale} onDark={onDark} screen={size} turnDeg={(rot * 180) / Math.PI} /></g>}
        {/* References over the plan (U/O: O), never picked. */}
        {refUses.filter((r) => r.use.over && refDrawings[r.id]).map((r) => (
          <g key={`ref-over-${r.id}`} className="plan-reference over" data-reference={r.id} style={{ opacity: r.use.opacity }} pointerEvents="none"><DrawingLayer drawing={refDrawings[r.id]} toScreen={toScreen} pxPerMetre={view.scale} onDark={onDark} screen={size} turnDeg={(rot * 180) / Math.PI} /></g>
        ))}
        {overXrefs.length > 0 && <XrefCanvas links={overXrefs} view={view} size={size} rot={rot} onDark={onDark} opacityOf={xrefOpacityOf} />}
        <g className={`plan-items${drawing && (planDrawing || siteView) ? ' ghost' : ''}${scope ? ' scoped' : ''}${inside ? ' drilled' : ''}`}>
          {drawn.map(({ key, r, kind, d, closed, text, at, pattern }) => isPickArea(kind) && !shown.has(r.nodeId) ? null : kind === 'label' ? (
            <text key={key} x={at.x} y={at.y} className="plan-label">{text}</text>
          ) : (
            <path key={key} d={d} strokeDasharray={pattern && DASHES[pattern] ? DASHES[pattern].map((mm) => mm * (drawing?.scale ?? 100) / 1000 * view.scale).join(' ') : undefined}
              className={`plan-item ${kind}${closed ? ' closed' : ''}${r.editable ? '' : ' foreign'}${shown.has(r.nodeId) ? (onLockedLayer(nodes.get(r.nodeId), lockedLayers) ? ' selected locked-layer' : ' selected') : targets.has(r.nodeId) ? ' tag-target' : ''}${scope && pickable(nodes.get(r.nodeId)) ? ' in-scope' : ''}${inside?.has(r.nodeId) ? ' in-drill' : ''}`} />
          ))}
        </g>
        {hoverId && !shown.has(hoverId) && (
          <g className="plan-hover" aria-hidden="true">
            {(() => { const lit = new Set([hoverId, ...membersOf(hoverId)]); return drawn.filter((x) => x.kind !== 'label' && x.kind !== 'hit' && lit.has(x.r.nodeId)).map((x) => <path key={x.key} d={x.d} />); })()}
          </g>
        )}
        {peers.map((p) => {
          const theirs = new Set(p.presence.selection ?? []);
          return theirs.size === 0 ? null : (
            <g key={`peer:${p.id}`} className="plan-peer" style={{ stroke: p.color }} aria-label={`${p.name}'s selection`}>
              {drawn.filter((x) => x.kind !== 'label' && x.kind !== 'hit' && theirs.has(x.r.nodeId)).map((x) => <path key={x.key} d={x.d} />)}
            </g>
          );
        })}
        {peers.filter((p) => p.presence.view === 'plan' && p.presence.storeyId === storey?.id && p.presence.cursor).map((p) => {
          const c = toScreen({ x: p.presence.cursor![0], y: p.presence.cursor![1] });
          return (
            <g key={`cursor:${p.id}`} className="plan-peer-cursor" transform={`translate(${c.x} ${c.y})`} style={{ color: p.color }}>
              <path d="M0 0L0 14L4 10L7 17L9 16L6 9L11 9Z" />
              <text x={13} y={22}>{p.name}</text>
            </g>
          );
        })}
        {markPaths((linkedMarks ?? []).filter((m) => targets.size > 0 && markSelected(m.id, targetList) && !markSelected(m.id, shownList)), 'tag', toScreen).map((p) => (
          <path key={p.key} className="plan-mark tag-target" d={p.d} />
        ))}
        {hoverId && !markSelected(hoverId, shownList) && markPaths((linkedMarks ?? []).filter((m) => m.id === hoverId || markSelected(m.id, [hoverId])), 'hover', toScreen).map((p) => (
          <path key={p.key} className="plan-mark plan-hover-mark" aria-hidden="true" d={p.d} />
        ))}
        {markPaths((linkedMarks ?? []).filter((m) => markSelected(m.id, shownList)), 'sel', toScreen).map((p) => (
          <path key={p.key} className="plan-mark selected" d={p.d} />
        ))}
        {pts.map((p, i) => { const s = toScreen(p); return <circle key={i} cx={s.x} cy={s.y} r={3} className="plan-vertex" />; })}
        {/* Permanent or hover/selection arc & circle centerpoints (forum topic 293). */}
        {(() => {
          const activeItems = showArcCenters ? snapItems : snapItems.filter((r) => shown.has(r.nodeId) || r.nodeId === hoverId);
          if (!activeItems.length) return null;
          const centers = elementCenters(activeItems, nodes);
          if (!centers.length) return null;
          return (
            <g className="plan-arc-centers" aria-hidden="true" data-testid="arc-centers">
              {centers.map((c, i) => {
                const s = toScreen(c);
                return (
                  <g key={i} transform={`translate(${s.x} ${s.y})`}>
                    <line x1={-6} y1={0} x2={6} y2={0} stroke="var(--accent, #2563eb)" strokeWidth={1} opacity={0.8} />
                    <line x1={0} y1={-6} x2={0} y2={6} stroke="var(--accent, #2563eb)" strokeWidth={1} opacity={0.8} />
                    <circle cx={0} cy={0} r={3} fill="none" stroke="var(--accent, #2563eb)" strokeWidth={1} opacity={0.75} />
                  </g>
                );
              })}
            </g>
          );
        })()}
        {editor.render}
        <PlanOverlays toScreen={toScreen} toWorld={toWorld} scale={view.scale} rotation={rot} view={{ id: ownPlan ?? null, storeyId: storey?.id ?? null }} />
        {ghostTargets.map((gt) => {
          const sa = toScreen(gt.a);
          if (gt.kind === 'point' || !gt.b) {
            return (
              <g key={gt.id} className="mission-ghost" aria-hidden="true">
                <circle cx={sa.x} cy={sa.y} r={10} />
                <text x={sa.x + 14} y={sa.y + 4}>{gt.label}</text>
              </g>
            );
          }
          const sb = toScreen(gt.b);
          return (
            <g key={gt.id} className="mission-ghost" aria-hidden="true">
              <line x1={sa.x} y1={sa.y} x2={sb.x} y2={sb.y} />
              <text x={(sa.x + sb.x) / 2} y={(sa.y + sb.y) / 2 - 8} textAnchor="middle">{gt.label}</text>
            </g>
          );
        })}
        {magnets.map((mg, i) => {
          const sa = toScreen(mg.a), sm = toScreen(mg.mid), sb = toScreen(mg.b);
          return (
            <g key={`mag-${i}`} className="smart-magnet" aria-hidden="true">
              <line x1={sa.x} y1={sa.y} x2={sb.x} y2={sb.y} />
              <text x={(sa.x + sm.x) / 2} y={(sa.y + sm.y) / 2 - 6} textAnchor="middle">=</text>
              <text x={(sm.x + sb.x) / 2} y={(sm.y + sb.y) / 2 - 6} textAnchor="middle">=</text>
            </g>
          );
        })}
        {preview}
        {heldMeasure?.where === 'plan' && tool?.legLabels && pts.length === 0 && <g className="plan-preview"><MeasureMarks chain={heldMeasure.points} placed={heldMeasure.points.length} project={toScreen} held /></g>}
        {refLock && refServed && (() => {
          // The edge the segment is held to (forum topic 358), and its mark: ∥ or ⊥.
          const a = toScreen(refLock.a), b = toScreen(refLock.b);
          return (
            <g className="plan-ref-edge" data-testid="ref-edge" data-kind={refLock.kind}>
              <line x1={a.x} y1={a.y} x2={b.x} y2={b.y} />
              <text x={(a.x + b.x) / 2 + 6} y={(a.y + b.y) / 2 - 6}>{refLock.kind === 'parallel' ? '∥' : '⊥'}</text>
            </g>
          );
        })()}
        {refArming && refServed && hover && <text className="plan-ref-hint" x={toScreen(hover.point).x + 14} y={toScreen(hover.point).y - 14} data-testid="ref-arming">{refArming === 'parallel' ? '∥ ?' : '⊥ ?'}</text>}
        {refPt && (pts.length > 0 || cadAsks) && <DatumMark at={toScreen(refPt)} />}
        <Crosshair at={marker ?? (hover ? toScreen(hover.point) : null)} width={size.w} height={size.h} />
        {marker && hover && !hover.mode && (hover.kind === 'point' && !hover.guides.length
          ? <rect x={marker.x - 5} y={marker.y - 5} width={10} height={10} className="plan-snap point" />
          // The plus is where the pointer is not (a grid step, a guide): on it, it only doubled the cursor's own cross (Move, Copy).
          : (rawHover.current && Math.hypot(toScreen(rawHover.current).x - marker.x, toScreen(rawHover.current).y - marker.y) < 2) ? null : <path d={`M${marker.x - 6},${marker.y}H${marker.x + 6}M${marker.x},${marker.y - 6}V${marker.y + 6}`} className="plan-snap" />)}
        {marker && <CadOverlay aimed={hover} toScreen={toScreen} closeAt={closesAt} />}
        {box && <SelectRegion d={box} />}
        <MarqueeShape viewId={planViewOf} toScreen={toScreen} toWorld={toWorld} inRegion={planInRegion} />
      </svg>
      {/* A text edited on the drawing (forum topic 409). */}
      <InPlaceText toScreen={toScreen} pxPerMetre={view.scale} marks={drawing?.marks} viewIds={[ownPlan, storey ? `plan:${storey.id}` : null]} />
      {active && <LiveBox toScreen={toScreen} />}
      {active && <LiveBar />}
      <CommandLine />
    </div>
  );
}

/**
 * An input drawn as it is dragged or picked (`onDraft`, each step) and kept once when it is let go or the colour dialog closes
 * (`onCommit`, the browser's own change event): one undo step, not one per pixel (decision 2591).
 */
function CommitInput({ value, onDraft, onCommit, ...rest }: Omit<React.InputHTMLAttributes<HTMLInputElement>, 'value' | 'onChange'> & { value: string; onDraft: (v: string) => void; onCommit: (v: string) => void }) {
  const ref = useRef<HTMLInputElement>(null);
  const commit = useRef(onCommit);
  commit.current = onCommit;
  useEffect(() => {
    const el = ref.current;
    if (!el) return;
    const done = () => commit.current(el.value);
    el.addEventListener('change', done);
    return () => el.removeEventListener('change', done);
  }, []);
  return <input ref={ref} {...rest} value={value} onChange={(e) => onDraft(e.target.value)} />;
}
