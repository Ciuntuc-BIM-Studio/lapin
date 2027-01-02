/**
 * Studio (the old Lapin's, grown into a geometry editor: docs/plan-studio-editor.md):
 * solids from sketches drawn on a plan, a section, an elevation or a work
 * plane (any face picked in 3D), an extrusion, a sweep, a loft or a
 * revolution, each following its sketch; primitives placed with a click;
 * the steps a solid takes (push/pull, chamfer, fillet, shell, split, arrays,
 * 3D placement); live booleans between elements. EXTRUDE, SWEEP, REVOLVE and
 * LOFT are also command-line commands.
 */

import { path3dGrips, path3dGrips3d } from './path3dGrips';
import { setPartEditor } from '../../platform/partEditorBridge';
import { editPartOfType } from './parts/partEditing';
import { pulldownTool, splitTool as splitButton } from '../../shell/pulldown';
import { confirmAction } from '../../shell/prompts';
import {
  Boxes, FilePlus2, PackagePlus, PackageCheck, SquareDashedMousePointer, PackageMinus, PencilRuler, ArrowUpDown, ArrowUpToLine, ArrowRightToLine, Eraser, Keyboard, Rainbow, Ruler, Spline, CopyPlus, CornerUpRight, Slash, Redo2, ScanEye, SquarePen, CircleCheckBig, Circle, Hexagon, RectangleHorizontal, Blocks, Box, BrickWall, CircleDot, Cone, Container, Cylinder, Eye, FlipHorizontal2, Frame, Grid3x3, Layers2, Move3d, Octagon, PackageOpen, PenTool, Pyramid,
  ClipboardList, MousePointer2, MousePointerClick, RefreshCcw, Rotate3d, ScanSearch, RotateCw, Scissors, Slice, SquareMinus, SquarePlus, SquareRoundCorner, SquareSplitHorizontal, SquareSquare, SquareStack, Torus, TriangleRight, Unlink, Waypoints,
  Lightbulb,
  AppWindow,
} from 'lucide-react';
import { editSelectedPartInWindow, isPartWindow, newPart, startPartWindow } from './parts/partWindow';
import type { Grip, LapinModule, PlaceEntry, RefLine, RibbonGroupDef, ToolDef, ToolInput } from '../../platform/module';
import type { NodeDto } from '../../engine/protocol';
import { activate, findTool, gripsOf } from '../../platform/modules';
import { useFamilies, usePlaceFamily } from './families/familyApi';
import { openPlaceCatalog } from '../../shell/placeCatalogStore';
import { ellipseWhole, fromJson, polylines } from '../../viewport/cad/shapes';
import { notify, useUi } from '../../app/store';
import { typeIdOf } from '../../app/noType';
import { activeStorey, execute, query, useSession } from '../../engine/session';
import { executeSteps } from '../executeSteps';
import { ask, choiceField, lengthField, numberField } from '../../shell/AskBox';
import { formatLength, lengthText, unitName } from '../../engine/unitsStore';
import { editSketch } from './sketch';
import { FeatureCard, featureFieldKeys, takeUpTo } from './FeatureCard';
import { OperationsCard, hasTools } from './OperationsCard';
import { RefPlaneSection } from './RefPlaneSection';
import { HostedSection, showsHosting } from './HostedSection';
// DISSOCIATE and REHOST, the words of hosted or free (decision 3802).
import '../../viewport/hosting';
import { editPart, finishPart, isEditable, partPanels, registerEditMode } from './editMode';
import { EditPartSection, PartPlane3D, PartTreePanel } from './PartTree';
import { PartFlex3D, PartParamsPanel, PublishedParamsSection } from './PartParams';
import { PartsEditorBar } from './PartsEditorBar';
import { addStep, editedPlacedPart, stepRequest } from './partStepCalls';
import { panelTools } from './panelTools';
import { lightStringSelection } from './lightStringTool';
import { faceDrag, faceOrRegion, regionDrag } from './directTools';
import { clearRegionPicks } from './regionPicks';
import { regionsStep } from './extrudeRegions';
import { partsFromRegionsCommand, repickCommand, unlinkFromMaster } from './partsFromRegions';
import { SubPick3D } from './SubPick3D';
import { RegionPicks3D } from './RegionPicks3D';
import { SubMove3D } from './SubMove3D';
import { SubGizmo3D } from './SubGizmo3D';
import { setFilter } from '../../viewport/subPick';
import { registerPartsCatalog } from './parts/PartsCatalog';
import { PartSketch3D } from './PartSketchEdit';
import { ConstraintOverlay } from './ConstraintOverlay';
import { SketchChip } from './SketchChip';
import { constraintTool, DIMENSIONS, GEOMETRIC } from './constraintTools';
import { eqTool, makeDrivenTool, makeDrivingTool, recordConstraintsTool } from './draftConstraints';
import { SketchBar2D } from './SketchBar';
import { Board3D } from './Board3D';
import { SubDCard } from './SubDCard';
import { SubDEdit3D } from './SubDEdit3D';
import { SweepPath3D, followMeTool, path3dTool } from './followMe';
import { EdgePick3D } from './edgePick3d';
import { Path3D } from '../../viewport/Path3D';
import { enterCage, registerSubDEditMode } from './subdStore';
import { isSubD } from './subdModel';
import { DomeDialog } from './domes/DomeDialog';
import { DomeSection } from './domes/DomeSection';
import { DOME_CLASS, domeTool, pickDomeCells, placeDome } from './domes/domeTools';
import './boards';
import { COMMAND, DEFAULT_JUSTIFY, JUSTIFY, frontViewId, makesNative, nativeArgs, convertArgs, shapeFits, solidArgs, threePoints, viewOf, type ThickChoice, type ThickOp } from './thick';
import { cadLog, registerCommand, startCommand, type Step } from '../../viewport/cad/session';
import { solidBoolean } from '../../viewport/cad/vocabulary';
import { solidPlace, type SolidPlace } from './solidPlace';
import { booleanInPart, extrudeInPart, loftInPart, revolveInPart, sweepAlongEdges, sweepInPart } from './partSolidCommands';
import { usePartSketch } from './partSketchStore';
import { useCamera, type Vec3 } from '../../viewport/camera';
import { XYZ, beginAxisDrag, middleOf } from '../../viewport/axisDrag';
import { beginFaceSketch, frameOf, roundOnFace, snapPoints, type FaceShape } from '../../viewport/faceSketch';
import { startDirect, type DirectTool } from '../../viewport/sketch/direct';
import { directInputOn, switchDirectInput } from '../../viewport/sketch/directInput';
import { refreshRibbon } from '../../platform/ribbonTick';
import { finishSketch, lookAtPlane, setWorkPlane, useWorkPlane } from '../../viewport/sketch/sketch3d';
import { frameOfView } from '../../viewport/workPlane';
import { cancel as cancelCommand } from '../../viewport/cad/session';
import { toggleSketchupKeys, useDisplay } from '../../app/display';
import './familyLibrary';
// Lapin's own parts in the Library: a carcass, its pin holes, an adjustable shelf, and the kit of the two (decision 1233).
import './parts/builtinParts';
import { CutterSection } from './CutterSection';
import { BoardSection } from './BoardSection';
import { rotateGrainTool } from './rotateGrain';
import { hasModule } from '../../platform/brand';
import { createScheduleOf } from '../../shell/fieldSchedule';
import { PartsDialog } from './parts/PartsDialog';
import { BimifyDialog } from './BimifyDialog';
import { PartMemberSection } from './PartMembersSection';
import { addToPartRequest } from './partMembersModel';
import { SavePartDialog } from './SavePartDialog';
import './savePart';
import { partOf, isPlacedPart, PartFromSketchDialog, PartSection, placeFamilyTool, startPartFromSketch } from './families/FamilyTools';

/** The thickness and height last used, the next command's defaults. */
const last = { thickness: 0.2, height: 3 };

/**
 * RING, BOX and TWALL: pick the drafted shape, then (on a plan, native walls of the current wall type by default: their
 * height; a Studio solid, Solid keyword, or off a plan) the thickness and the height. Keywords set where the thickness lies
 * (Inside/Outside/Centre, or Left/Right/Centre), a box's Bottom and Top, and Native or Solid on a plan.
 */
function thick(op: ThickOp): Step {
  const words = JUSTIFY[op];
  let justify = DEFAULT_JUSTIFY[op];
  let solid = false;
  let bottom = false;
  let top = false;
  const what = op === 'ring' ? 'a circle, an arc or a closed outline' : op === 'box' ? 'a rectangle, a closed polyline or a circle' : 'a line, a polyline or an arc';
  const choice = (thickness: number, height: number): ThickChoice => ({ op, justify, thickness, height, bottom, top });
  const run = async (command: string, args: Record<string, unknown>, done: string) => {
    const r = await execute(command, args) as { id?: string; ids?: string[] } | null;
    if (r) { cadLog(done); useUi.setState({ selected: r.ids ?? (r.id ? [r.id] : []), selection: r.ids?.[0] ?? r.id ?? null }); }
    return null;
  };
  const heightStep = (go: (h: number) => Promise<null>, prompt: string): Step => ({
    prompt: `${prompt} <${formatLength(last.height)}>`, want: 'none',
    value: (h) => { if (h !== 0) last.height = h; return go(h); },
    enter: () => go(last.height),
  });
  const pick = (): Step => ({
    prompt: `Pick ${what} [${Object.entries(words).map(([k, v]) => `${k}${v.slice(k.length)}`).join('/')}: ${justify}${op === 'box' ? `; Bottom ${bottom ? 'on' : 'off'}; Top ${top ? 'on' : 'off'}` : ''}; on a plan Native/Solid: ${solid ? 'solid' : 'native'}]`,
    want: 'pick',
    keywords: {
      ...Object.fromEntries(Object.entries(words).map(([k, v]) => [k, () => { justify = v; return pick(); }])),
      ...(op === 'box' ? { B: () => { bottom = !bottom; return pick(); }, T: () => { top = !top; return pick(); } } : {}),
      N: () => { solid = false; return pick(); },
      S: () => { solid = true; return pick(); },
    },
    pick: (hit) => {
      const nodes = useSession.getState().nodes;
      const draft = nodes.get(hit.id);
      const shape = draft?.props.shape as { type?: string; closed?: boolean } | undefined;
      if (!shapeFits(op, shape)) { cadLog(`That is not ${what}.`); return pick(); }
      const view = viewOf(typeof draft?.props.viewId === 'string' ? draft.props.viewId : undefined, nodes);
      if (makesNative(view.kind, solid)) {
        // No type is the Wall tool's own: walls laid along a shape take the project's type then.
        const typeId = typeIdOf(useUi.getState().wallTypeId);
        // Through Draft → Convert to…'s walls (audit S12), the drafting kept as these commands always kept it; one undo step.
        const viewId = typeof draft?.props.viewId === 'string' ? draft.props.viewId : null;
        if (viewId) return heightStep((h) => run('drafting.convert', convertArgs(viewId, hit.id, typeId, choice(last.thickness, h)), 'Walls laid along the shape, joined at its corners.'), `Wall height (${unitName()})`);
        return heightStep((h) => run('architecture.wallsAlong', nativeArgs(shape, view.storeyId ?? activeStorey()?.id ?? null, typeId, choice(last.thickness, h)), 'Walls laid along the shape, joined at its corners.'), `Wall height (${unitName()})`);
      }
      return {
        prompt: `Thickness (${unitName()}) <${formatLength(last.thickness)}>`, want: 'none',
        value: (t) => { if (t > 0) last.thickness = t; return heightStep((h) => run(COMMAND[op], solidArgs(hit.id, choice(last.thickness, h)), 'Made: it follows the shape and its plane.'), `Height (${unitName()}; negative: away from you)`); },
        enter: () => heightStep((h) => run(COMMAND[op], solidArgs(hit.id, choice(last.thickness, h)), 'Made: it follows the shape and its plane.'), `Height (${unitName()}; negative: away from you)`),
      };
    },
  });
  return pick();
}
registerCommand({ names: ['RING', 'RNG'], label: 'Ring', start: () => thick('ring') });
registerCommand({ names: ['BOX', 'BOXWALLS'], label: 'Box', start: () => thick('box') });
registerCommand({ names: ['TWALL', 'TW'], label: 'Wall strip', start: () => thick('wall') });

/** The new reference plane's view opened, to draw on. */
const openPlane = (r: unknown) => {
  const id = (r as { id?: string } | null)?.id;
  if (id) { useUi.setState({ view: 'drawing', drawingViewId: id, selection: id, selected: [id] }); notify('The reference plane is open: draw on it with Draft, then make solids on it with Studio.'); }
};

/** REFPLANE: a plane parallel to the view in front, a distance toward you (away when negative). */
function refPlane(): Step | null {
  const viewId = frontViewId(useUi.getState(), activeStorey()?.id ?? null, useSession.getState().nodes);
  if (!viewId) { cadLog('Open a plan, a section, an elevation or a reference plane first.'); return null; }
  const make = async (offset: number) => { openPlane(await execute('view.create', { kind: 'plane', fromView: viewId, offset })); return null; };
  return { prompt: `Offset from this view's plane (${unitName()}; negative: away from you) <0>`, want: 'none', value: make, enter: () => make(0) };
}
registerCommand({ names: ['REFPLANE', 'RPLANE'], label: 'Reference plane', start: refPlane });

/** A reference plane on the face picked in 3D: through the point, facing out of the face. */
const planeOnFace: ToolDef = {
  id: 'studio.planeOnFace', label: 'Plane on face', icon: SquareSquare,
  gesture: { kind: 'face', types: ['*'] },
  complete: async ({ entity, face }) => {
    if (!face?.normal || face.point.length < 3) { notify('Pick a face in the 3D view.'); return; }
    openPlane(await execute('view.create', { kind: 'plane', reuse: true, point: face.point, normal: face.normal, ...(entity ? { elementId: entity.id } : {}) }));
  },
};

/** A reference plane through three points picked on the model in 3D. */
let threePicked: number[][] = [];
const planeBy3: ToolDef = {
  id: 'studio.planeBy3', label: 'Plane by 3 points', icon: Frame,
  gesture: { kind: 'face', types: ['*'] },
  complete: async ({ face }) => {
    if (!face || face.point.length < 3) { notify('Pick the points in the 3D view, on the model.'); return; }
    threePicked = [...threePicked, face.point].slice(-3);
    if (threePicked.length < 3) { notify(threePicked.length === 1 ? 'First point threePicked: pick the second.' : 'Second point threePicked: pick the third.'); return; }
    const problem = threePoints(threePicked);
    const pts = threePicked;
    threePicked = [];
    if (problem) { notify(problem); return; }
    openPlane(await execute('view.create', { kind: 'plane', reuse: true, points: pts }));
  },
};

/** A solid just made from a sketch, selected: it lights up (and shows its sketch's grips), so one sees at once what came of it. */
const selectMade = (r: unknown) => {
  const id = (r as { id?: string } | null)?.id;
  if (id) useUi.setState({ selected: [id], selection: id });
  return r;
};

const CLASSES = ['PROXY', 'MEMBER', 'PLATE', 'COVERING', 'RAILING', 'STAIR', 'RAMP', 'CHIMNEY', 'FURNITURE', 'WALL', 'SLAB', 'COLUMN', 'BEAM', 'ROOF', 'FOOTING'];

/** The elements selected that are not drafted shapes (what an extrusion made to cut cuts). */
const selectedElements = (): string[] => {
  const nodes = useSession.getState().nodes;
  return useUi.getState().selected.filter((id) => { const n = nodes.get(id); return n && n.props.predefinedType !== 'DRAFT' && n.storeyId; });
};

/**
 * EXTRUDE: pick a closed outline, then a depth. At any step a class word (SLAB, WALL…), Symmetric (both ways
 * from the sketch), Taper (the sides lean in by an angle), TWist (the section turns by the far end, about its
 * middle) and SCale (its size at the far end), as a part's extrusion (decision 4349), Cut (the solid cuts the
 * elements selected before EXTRUDE and is not drawn itself).
 */
/** Where a 3D command runs (decision 3803): the model, or the part being edited (its open sketch, when one is). */
const solidWhere = (): SolidPlace => solidPlace(editedPlacedPart(), usePartSketch.getState().viewId);

function extrude(): Step | Promise<Step | null> {
  const where = solidWhere();
  if (where.kind === 'part') return extrudeInPart(where);
  let cls = 'PROXY';
  let symmetric = false;
  let taper = 0;
  let twist = 0;
  let scaleEnd = 1;
  const cut = selectedElements();
  let cutting = false;
  const opts = () => [`class ${cls}`, symmetric ? 'symmetric' : null, taper ? `taper ${taper}°` : null, twist ? `twist ${twist}°` : null, scaleEnd !== 1 ? `scale ${scaleEnd}` : null, cutting ? `cuts ${cut.length}` : null].filter(Boolean).join(', ');
  const kw = (next: () => Step): Record<string, () => Step> => ({
    ...Object.fromEntries(CLASSES.map((c) => [c, () => { cls = c; cadLog(`Class ${c}.`); return next(); }])),
    S: () => { symmetric = !symmetric; cadLog(symmetric ? 'Both ways from the sketch.' : 'One way from the sketch.'); return next(); },
    T: () => ({ prompt: 'Taper angle (°; positive leans in)', want: 'none', scalar: (v) => { taper = v; return next(); } }),
    TW: () => ({ prompt: 'Twist by the far end (°)', want: 'none', scalar: (v) => { twist = v; return next(); } }),
    SC: () => ({ prompt: 'Scale at the far end (1: as drawn)', want: 'none', scalar: (v) => { if (v > 0) scaleEnd = v; else cadLog('The scale at the end is more than 0.'); return next(); } }),
    CUT: () => {
      if (!cut.length) { cadLog('Select the elements to cut before EXTRUDE, then Cut.'); return next(); }
      cutting = !cutting; cadLog(cutting ? `It cuts the ${cut.length} element(s) selected, and is not drawn.` : 'It is a solid of its own.'); return next();
    },
  });
  const run = (profileId: string, depth: number) => execute('studio.extrude', {
    profileId, depth, class: cls, ...(symmetric ? { symmetric: true } : {}), ...(taper ? { taper } : {}), ...(twist ? { twist } : {}), ...(scaleEnd !== 1 ? { scaleEnd } : {}), ...(cutting ? { cut } : {}),
  }).then((r) => (cutting ? r : selectMade(r)));
  const pick = (): Step => ({
    // REgions (docs/plan-sketch-regions-parts.md R1): the regions the lines make, several at once, instead of one outline.
    prompt: `Pick a closed outline [${opts()}; REgions; Symmetric/Taper/TWist/SCale${cut.length ? '/Cut' : ''}]`, want: 'pick',
    keywords: { ...kw(pick), RE: () => regionsStep({ cls: () => cls, target: cut[0] ?? null, back: pick }) },
    pick: (hit) => {
      const depth = (): Step => ({
        prompt: `Depth (${unitName()}; negative: away from you) [${opts()}] <${formatLength(1)}>`, want: 'none', keywords: kw(depth),
        value: async (d) => { await run(hit.id, d); return null; },
        enter: async () => { await run(hit.id, 1); return null; },
      });
      return depth();
    },
  });
  return pick();
}

/**
 * SWEEP: pick the path, then the closed profile that travels along it. Where
 * the profile sits on the path is a keyword (Centre, Right, Left, Outside,
 * Inside: outside a closed outline for a pavement), the gap from the path a
 * typed value; End picks a profile it becomes on the way, Rail a second rail
 * it stretches to; TWist turns the section along the way, SCale grows it,
 * RIse lifts it (a circle that rises is a helix, TUrns times round). Corners
 * are mitred; a closed path makes one ring. With shapes selected that carry
 * roles (path, profile, end profile, rail), it runs on them at once.
 */
const PLACES: Record<string, string> = { C: 'centre', R: 'right', L: 'left', O: 'outside', I: 'inside' };
function byRole(): Record<string, string> {
  const nodes = useSession.getState().nodes;
  const out: Record<string, string> = {};
  for (const id of useUi.getState().selected) { const r = nodes.get(id)?.props.role; if (typeof r === 'string' && !out[r]) out[r] = id; }
  return out;
}
function sweep(): Step | null | Promise<Step | null> {
  const where = solidWhere();
  if (where.kind === 'part') return sweepInPart(where);
  const roles = byRole();
  if (roles.path && roles.profile) {
    return execute('studio.sweep', { profileId: roles.profile, pathId: roles.path, ...(roles.endProfile ? { endProfileId: roles.endProfile } : {}), ...(roles.rail ? { railId: roles.rail } : {}) })
      .then((r) => { if (r) { selectMade(r); cadLog('Swept the selected profile along the selected path.'); } return null; });
  }
  let place = 'centre';
  let gap = 0;
  let endId: string | null = null;
  let railId: string | null = null;
  const shape: Record<string, number> = {};
  const run = async (path: { id: string }, profile: { id: string }) => {
    selectMade(await execute('studio.sweep', { profileId: profile.id, pathId: path.id, place, placeOffset: gap, ...shape, ...(endId ? { endProfileId: endId } : {}), ...(railId ? { railId } : {}) }));
    return null;
  };
  const number = (key: string, prompt: string, path: { id: string }): Step => ({ prompt, want: 'none', scalar: (v) => { shape[key] = v; return pickProfile(path); } });
  const length = (key: string, prompt: string, path: { id: string }): Step => ({ prompt, want: 'none', value: (v) => { shape[key] = v; return pickProfile(path); } });
  const extras = () => Object.entries(shape).map(([k, v]) => `${k} ${k === 'rise' ? lengthText(v) : v}`).join(', ');
  const pickProfile = (path: { id: string }): Step => ({
    prompt: `Pick the closed profile [Centre/Right/Left/Outside/Inside: ${place}; gap ${lengthText(gap)}; End profile${endId ? ' ✓' : ''}; RAil${railId ? ' ✓' : ''}; TWist/SCale/RIse/TUrns${extras() ? ': ' + extras() : ''}]`, want: 'pick', draftsIn3d: true,
    keywords: {
      ...Object.fromEntries(Object.entries(PLACES).map(([k, v]) => [k, () => { place = v; return pickProfile(path); }])),
      E: () => ({ prompt: 'Pick the profile it ends with', want: 'pick', draftsIn3d: true, pick: (h) => { endId = h.id; railId = null; return pickProfile(path); } }),
      RA: () => ({ prompt: 'Pick the second rail', want: 'pick', draftsIn3d: true, pick: (h) => { railId = h.id; endId = null; return pickProfile(path); } }),
      TW: () => number('twist', 'Twist by the end of the path (°)', path),
      SC: () => number('scaleEnd', 'Scale at the end (1: as drawn)', path),
      RI: () => length('rise', `Rise by the end of the path (${unitName()})`, path),
      TU: () => number('turns', 'Turns round a closed path that rises', path),
    },
    value: (v) => { gap = v; return pickProfile(path); },
    pick: (profile) => run(path, profile),
  });
  // Edges of other elements clicked in 3D (decision 3803): the sweep follows them, or Copy sweeps along a 3D path of its own.
  return { prompt: 'Pick the path (a line, polyline, arc or circle) [Edges: of an element, in 3D]', want: 'pick', draftsIn3d: true, keywords: { E: () => sweepAlongEdges(selectMade), EDGES: () => sweepAlongEdges(selectMade) }, pick: (path) => pickProfile(path) };
}

/**
 * LOFT: through the closed shapes selected, in the order they were selected (each on its own view: a plan of
 * another level, a section further on); a shape selected with the role rail bends it as a guide. Enter lofts
 * straight from one profile to the next, Smooth on a curve through them; Corners and Length choose how the profiles are lined up (corner i to corner i as drawn, or by length;
 * neither: corner to corner when every profile has as many corners, decision 4354).
 */
function loft(): Step | null | Promise<Step | null> {
  const where = solidWhere();
  if (where.kind === 'part') return loftInPart(where);
  const nodes = useSession.getState().nodes;
  const sel = useUi.getState().selected.filter((id) => nodes.get(id)?.props.predefinedType === 'DRAFT');
  const rail = sel.find((id) => nodes.get(id)?.props.role === 'rail');
  const ids = sel.filter((id) => id !== rail);
  if (ids.length < 2) { cadLog('Select two closed shapes at least, one on each view (a plan of each level, or sections), in order; a line with the role rail bends it; then LOFT.'); return null; }
  let match: 'index' | 'length' | null = null;
  const run = (smooth: boolean) => execute('studio.loft', { profileId: ids[0], profileIds: ids, ...(rail ? { railId: rail } : {}), ...(smooth ? { smooth: true } : {}), ...(match ? { match } : {}) })
    .then((r) => { if (r) selectMade(r); if (r) cadLog(`Lofted through ${ids.length} profiles${rail ? ' along the guide' : ''}${smooth ? ', smooth' : ''}${match === 'index' ? ', corner to corner' : match === 'length' ? ', by length' : ''}.`); return null; });
  const step = (): Step => ({
    prompt: `Loft through ${ids.length} profiles${rail ? ' along the guide' : ''} [Smooth/Corners${match === 'index' ? ' ✓' : ''}/Length${match === 'length' ? ' ✓' : ''}] <straight>`, want: 'none',
    keywords: {
      S: () => run(true),
      C: () => { match = match === 'index' ? null : 'index'; return step(); },
      L: () => { match = match === 'length' ? null : 'length'; return step(); },
    }, enter: () => run(false),
  });
  return step();
}
registerCommand({ names: ['LOFT', 'LO'], label: 'Loft', start: loft });
// Parts that follow a master sketch (plan-sketch-regions-parts R3): made from a plan's regions, regions picked again.
registerCommand({ names: ['MPR', 'PARTSFROMREGIONS'], label: 'Parts from regions', start: partsFromRegionsCommand });
registerCommand({ names: ['REPICK', 'REPICKREGIONS'], label: 'Re-pick regions', start: repickCommand });

/** REVOLVE: pick the closed profile, then the axis line, then the angle (Enter: all the way round). */
function revolve(): Step | Promise<Step | null> {
  const where = solidWhere();
  if (where.kind === 'part') return revolveInPart(where);
  return {
    prompt: 'Pick the closed profile', want: 'pick', draftsIn3d: true,
    pick: (profile) => ({
      prompt: 'Pick the axis (a line)', want: 'pick', draftsIn3d: true,
      pick: (axis) => ({
        prompt: 'Angle (degrees) <360>', want: 'none',
        scalar: async (a) => { selectMade(await execute('studio.revolve', { profileId: profile.id, axisId: axis.id, angle: a })); return null; },
        enter: async () => { selectMade(await execute('studio.revolve', { profileId: profile.id, axisId: axis.id, angle: 360 })); return null; },
      }),
    }),
  };
}

registerCommand({ names: ['EXTRUDE', 'EXT', 'EXTRUSION'], label: 'Extrude', start: extrude });
registerCommand({ names: ['SWEEP', 'SW'], label: 'Sweep', start: sweep });
registerCommand({ names: ['REVOLVE', 'REV'], label: 'Revolve', start: revolve });

/** The selection as a boolean: the first selected is the target, the others its tools. */
const boolean = (op: 'subtract' | 'union' | 'intersect'): ToolDef['run'] => () => {
  const [target, ...tools] = useUi.getState().selected;
  if (!target || !tools.length) { notify('Select the target first, then Shift-click the elements to combine with it.'); return; }
  void execute('studio.boolean', { target, tools, op }).then((r) => {
    if (!r) return;
    notify(op === 'subtract' ? `${tools.length} element(s) subtracted from the first selected. Both stay editable: the cut follows them.`
      : op === 'union' ? 'United into the first selected element. The others stay editable: Show operands, edit them, and the union follows.'
      : 'Only what the elements share is left, in the first selected element. The others stay editable through Show operands.');
  });
};

// UNION, SUBTRACT, INTERSECT and Rhino's Boolean words take the selection's Studio solids to the live boolean (drafted shapes keep theirs).
solidBoolean.run = (op) => {
  // In the Parts editor the bodies of the part (decision 3803): each tool becomes a Cut, Join or Intersect of the target.
  const part = editedPlacedPart();
  if (part) return booleanInPart(part, op);
  // Two at least (the target and a tool): one alone lets SUBTRACT ask for them by picking (in-app report #376).
  if (!selectedSolids().length || useUi.getState().selected.length < 2) return false;
  boolean(op)?.();
  return true;
};

const cmd = (id: string, label: string, icon: ToolDef['icon'], command: string): ToolDef => ({ id: `studio.${id}`, label, icon, run: () => void startCommand(command) });

const SOLID_CLASSES = ['IfcBuildingElementProxy', 'IfcMember', 'IfcPlate', 'IfcCovering', 'IfcRailing', 'IfcStair', 'IfcRamp', 'IfcChimney', 'IfcFurnishingElement'];
const isSolid = (n?: NodeDto) => !!n && SOLID_CLASSES.includes(n.type) && typeof n.props.operation === 'string';
/** The Studio solids selected; in the Parts editor, the part being edited (whatever its IFC class). */
const selectedSolids = (): string[] => {
  const edited = editedPlacedPart();
  if (edited) return [edited];
  const nodes = useSession.getState().nodes;
  return useUi.getState().selected.filter((id) => isSolid(nodes.get(id)));
};

/** The drafted shapes a solid is made from: its profile, and its path or axis. */
const sources = (n: NodeDto): NodeDto[] => {
  const nodes = useSession.getState().nodes;
  return [n.props.profile, n.props.guide].filter((x): x is string => typeof x === 'string').map((id) => nodes.get(id)).filter((x): x is NodeDto => !!x);
};
/** A selected solid shows the grips of its sketch: dragging them reshapes the sketch, and the solid follows. */
const solidGrips = (n: NodeDto): Grip[] => (n.props.operation ? sources(n).flatMap((d) => gripsOf(d)) : []);
/** And the sketch itself, in its view. */
const solidRefs = (n: NodeDto): RefLine[] => (n.props.operation ? sources(n).flatMap((d) => {
  const sh = d.props.shape ? fromJson(d.props.shape as Record<string, unknown>) : null;
  const view = typeof d.props.viewId === 'string' ? d.props.viewId : undefined;
  if (!sh) return [];
  if (sh.type === 'line') return [{ points: [sh.a, sh.b], closed: false, kind: 'sketch' as const, view }];
  if (sh.type === 'polyline') return [{ points: sh.pts, closed: sh.closed, kind: 'sketch' as const, view }];
  if (sh.type === 'ellipse') return [{ points: polylines(sh)[0], closed: ellipseWhole(sh), kind: 'sketch' as const, view }];
  if (sh.type === 'spline') return [{ points: polylines(sh)[0], closed: sh.closed, kind: 'sketch' as const, view }];
  if (sh.type === 'circle') return [{ points: Array.from({ length: 48 }, (_, i) => ({ x: sh.c.x + Math.cos((i * Math.PI) / 24) * sh.r, y: sh.c.y + Math.sin((i * Math.PI) / 24) * sh.r })), closed: true, kind: 'sketch' as const, view }];
  const sweepAngle = (((sh.end - sh.start) % (2 * Math.PI)) + 2 * Math.PI) % (2 * Math.PI) || 2 * Math.PI;
  return [{ points: Array.from({ length: 25 }, (_, i) => ({ x: sh.c.x + Math.cos(sh.start + (sweepAngle * i) / 24) * sh.r, y: sh.c.y + Math.sin(sh.start + (sweepAngle * i) / 24) * sh.r })), closed: false, kind: 'sketch' as const, view }];
}) : []);

// ─── Tools on faces and edges, in 3D ───────────────────────────────────────

/** A face pick for the engine: the element, the point and the normal of the triangle hit (3D only). */
function picked(input: ToolInput): { id: string; point: number[]; normal: number[] } | null {
  const { entity, face } = input;
  if (!entity || !face?.normal) { notify('Pick the face in a 3D view: Studio works on the faces the body has.'); return null; }
  return { id: entity.id, point: face.point, normal: face.normal };
}
const faceGesture = (types: string[] = ['*']): ToolDef['gesture'] => ({ kind: 'face', types, query: 'studio.faceAt' });

const v3 = (a: number[]): Vec3 => ({ x: a[0], y: a[1], z: a[2] });
/** The flat face under a pick, as Studio names it (its plane's normal and its outline), or null with a word why. */
async function flatFace(p: { id: string; point: number[]; normal: number[] }): Promise<{ normal: Vec3; outline: Vec3[] } | null> {
  const face = await query<{ normal: number[]; outline: number[][] }>('studio.faceAt', p);
  if (!face || face.outline.length < 3) { notify('There is no flat face there.'); return null; }
  return { normal: v3(face.normal), outline: face.outline.map(v3) };
}


/**
 * Push/pull: the face picked is taken by the mouse along its normal, shown as it will come out (green where
 * it adds, red where it takes away) with its distance beside it, which can be typed; a click or Enter applies.
 */
const pushPull: ToolDef = {
  id: 'studio.pushPull', label: 'Push/Pull', icon: ArrowUpDown, shortcut: 'PU',
  // The click's ray too: where no body's face is under it, a closed region of the outlines drawn on the level (decision 3221).
  gesture: { kind: 'face', types: ['*'], query: 'studio.faceAt', ray: true },
  complete: async (input) => {
    const target = await faceOrRegion(input);
    if (!target) return;
    // A plain click: the region or face alone, as before (any regions Shift-picked let go; RegionPicks3D takes Shift and Ctrl clicks).
    clearRegionPicks();
    if (target.kind === 'region') await regionDrag('pushPull', target.region);
    else await faceDrag('pushPull', target.pick, target.face);
  },
};

/**
 * DME, Direct Modeling Extrude (BricsCAD's; in-app idea #297, decision 3220): the face picked (or the region of it round
 * the pick, or a closed region of the outlines drawn on the level) taken by the mouse along its normal into a new solid
 * of its own, the element it came from left unchanged; the chip chooses the phase it is created in (an extension New
 * beside an Existing slab), kept for the next one.
 */
const dme: ToolDef = {
  id: 'studio.dme', label: 'Extrude new solid (DME)', icon: CopyPlus, shortcut: 'DME',
  gesture: { kind: 'face', types: ['*'], query: 'studio.faceAt', ray: true },
  complete: async (input) => {
    const target = await faceOrRegion(input);
    if (!target) return;
    clearRegionPicks();
    if (target.kind === 'region') await regionDrag('dme', target.region);
    else await faceDrag('dme', target.pick, target.face);
  },
};

/** The 3D view's selection filter (decision 3222): its bar opened over the view, to pick faces, edges and boundaries. */
const selectFilter: ToolDef = {
  id: 'studio.selectFilter', label: 'Select faces and edges', icon: MousePointer2,
  run: () => {
    useUi.setState({ view: '3d', tool: null });
    setFilter({ open: true });
    notify('Faces, edges, vertices and boundaries: switch a mode on in the bar over the 3D view, then click what lights up.');
  },
};

const ON_FACE: Record<string, string> = {
  solid: 'A solid stands on the face, from the shape drawn on it: Push/Pull its end, or change the sketch, and it follows.',
  cut: 'Cut into the face, from the shape drawn on it: Push/Pull the pocket\'s floor to make it deeper or shallower.',
};

/**
 * A rectangle, a circle or a polygon drawn right on a face in 3D (decision 272): the click on the face is its first point,
 * the shape follows the mouse on the face; done, it is pushed or pulled at once (out a solid on the face, in a cut into it),
 * and Esc or 0 leaves it on the face as a sketch, to extrude later.
 */
const onFace = (shape: FaceShape, label: string, icon: ToolDef['icon'], shortcut: string): ToolDef => ({
  id: `studio.${shape}OnFace`, label, icon, shortcut,
  gesture: faceGesture(),
  complete: async (input) => {
    const p = picked(input);
    if (!p) return;
    const face = await flatFace(p);
    if (!face) return;
    const frame = frameOf(face.normal, face.outline);
    // The click is the first point: on the face's plane, at a corner or a middle close by, else to the centimetre.
    const at = v3(p.point);
    const reach = 0.03 * Math.max(...face.outline.map((q) => Math.hypot(q.x - at.x, q.y - at.y, q.z - at.z)), 0.1);
    const near = snapPoints(face.outline).find((s) => Math.hypot(s.at.x - at.x, s.at.y - at.y, s.at.z - at.z) < reach);
    beginFaceSketch({
      shape, pick: p, frame, outline: face.outline,
      done: (drawn) => {
        const args = 'center' in drawn
          ? { ...p, circle: { center: [drawn.center.x, drawn.center.y, drawn.center.z], radius: drawn.radius } }
          : { ...p, outline: drawn.outline.map((q) => [q.x, q.y, q.z]) };
        const keep = async () => { if (await execute('studio.onFace', args)) notify('The shape stays on the face as a sketch: extrude it later, or draw over it.'); };
        beginAxisDrag({
          title: 'Push/Pull', at: middleOf(drawn.outline), axes: [{ dir: face.normal }], preview: { kind: 'prism', outline: drawn.outline },
          hint: 'Out adds, in takes away', zero: true,
          cancel: () => void keep(),
          commit: async (d) => {
            if (Math.abs(d) < 1e-9) { await keep(); return; }
            const r = await execute('studio.onFace', { ...args, distance: d }) as { how?: string; id?: string } | null;
            if (!r) return;
            if (r.how === 'solid') selectMade(r);
            notify(ON_FACE[r.how ?? ''] ?? 'Done.');
          },
        });
      },
    }, near?.at ?? roundOnFace(frame, at));
  },
});

// ─── The 3D sketch (docs/plan-studio-sketch.md, decision 374) ──────────────

/**
 * Line, Rectangle, Circle, Offset: the command of that name (decision 3800), the same word the command line and Draft's button
 * start, in the view in front. In the 3D view with Direct input on (the switch below) the command is drawn SketchUp's way, by
 * the cursor's inference and the typed value (`viewport/sketch/directInput.ts` decides, on the word); off, it is the CAD command.
 */
const sketchTool = (direct: DirectTool, command: string, label: string, icon: ToolDef['icon'], shortcut: string): ToolDef => ({
  id: `studio.sketch.${direct}`, label, icon, shortcut,
  run: () => { void startCommand(command); },
});

/** Direct input (decision 3800): SketchUp's inference and typed value on the four drawing commands, in the view in front; kept for this computer. */
const directInputTool: ToolDef = {
  id: 'studio.directInput', label: 'Direct input', icon: MousePointerClick,
  lit: () => directInputOn(useUi.getState().view),
  run: () => {
    const on = switchDirectInput(useUi.getState().view);
    refreshRibbon();
    notify(on
      ? 'Direct input is on: Line, Rectangle, Circle and Offset take SketchUp\'s inference and typed values (1200,600 · r300 · 1200<30) as well as the command line\'s.'
      : 'Direct input is off: Line, Rectangle, Circle and Offset take the command line\'s snaps and typed values (@width,height).');
  },
};

/** A direct tool with no command line twin: the tape measure. */
const directTool = (direct: DirectTool, label: string, icon: ToolDef['icon'], shortcut: string): ToolDef => ({
  id: `studio.sketch.${direct}`, label, icon, shortcut,
  run: () => { useUi.setState({ view: '3d', tool: null }); cancelCommand(true); startDirect(direct); },
});

/** Erase guides: the tape measure's guide lines and points, all at once (one step). */
const eraseGuides: ToolDef = {
  id: 'studio.eraseGuides', label: 'Erase guides', icon: Eraser,
  run: () => { void execute('studio.clearGuides', {}).then((r) => { const n = (r as { removed?: number } | null)?.removed ?? 0; notify(n ? `${n} guide(s) erased.` : 'There are no guides.'); }); },
};

/** Follow Me (decisions 376, 1177) and the 3D polyline (decision 1178): followMe.tsx. */
const followMe: ToolDef = { ...followMeTool, icon: Spline };
const path3d: ToolDef = { ...path3dTool, icon: Waypoints };

/** SketchUp's one-letter shortcuts in the 3D view, switched on or off (kept for this computer). */
const sketchupKeys: ToolDef = {
  id: 'studio.sketchupKeys', label: 'SketchUp shortcuts', icon: Keyboard,
  run: () => { toggleSketchupKeys(); notify(useDisplay.getState().sketchupKeys ? 'SketchUp shortcuts on in the 3D view: L line, R rectangle, C circle, A arc, P push/pull, F offset, T tape, M move, E erase, Space select.' : 'SketchUp shortcuts off: the two-letter shortcuts only.'); },
};

/** A command line edit on the sketch's work plane in 3D (or the storey's level when none is active): TRIM, EXTEND, FILLET. */
const sketchCad = (id: string, command: string, label: string, icon: ToolDef['icon']): ToolDef => ({
  id: `studio.sketch.${id}`, label, icon,
  run: () => { void startCommand(command); },
});

/** Sketch on face: the face's plane (the same one the direct tools store on) made the active work plane, lit. */
const sketchOnFace: ToolDef = {
  id: 'studio.sketchOnFace', label: 'Sketch on face', icon: SquarePen, shortcut: 'KF',
  gesture: faceGesture(),
  complete: async (input) => {
    const p = picked(input);
    if (!p) return;
    const face = await flatFace(p);
    if (!face) return;
    const r = await execute('studio.onFace', p) as { planeId?: string; name?: string } | null;
    if (!r?.planeId) return;
    useUi.setState({ tool: null });
    setWorkPlane({ planeId: r.planeId, name: r.name ?? 'Face', pick: p, outline: face.outline });
    notify('Sketching on the face: draw with Line, Rectangle, Circle or Arc (or the command line), then Finish sketch.');
  },
};

/** The reference plane selected made the active work plane (a plane of its own, not a face's). */
const sketchOnPlane: ToolDef = {
  id: 'studio.sketchOnPlane', label: 'Sketch on plane', icon: SquareSquare,
  run: () => {
    const sel = useUi.getState().selection;
    const n = sel ? useSession.getState().nodes.get(sel) : undefined;
    if (n?.type !== 'LapinView' || n.props.kind !== 'plane') { notify('Select a reference plane first (in the 3D view or the browser), or use Sketch on face.'); return; }
    useUi.setState({ view: '3d' });
    setWorkPlane({ planeId: n.id, name: n.name });
  },
};

/** The active work plane's frame, or the selected reference plane's. */
const activePlane = () => {
  const nodes = useSession.getState().nodes;
  const wp = useWorkPlane.getState().plane;
  const sel = useUi.getState().selection;
  const id = wp?.planeId ?? (sel && nodes.get(sel)?.props.kind === 'plane' ? sel : null);
  return id ? { frame: frameOfView(id, nodes), outline: wp?.outline } : null;
};

const finishSketchTool: ToolDef = {
  id: 'studio.finishSketch', label: 'Finish sketch', icon: CircleCheckBig, shortcut: 'KE',
  run: () => {
    const wp = useWorkPlane.getState().plane;
    if (!wp) { notify('No sketch is open: Sketch on face starts one.'); return; }
    const frame = frameOfView(wp.planeId, useSession.getState().nodes);
    void finishSketch(frame, wp.pick ? null : activeStorey()?.id ?? null, () => cancelCommand(true));
  },
};

const lookAtPlaneTool: ToolDef = {
  id: 'studio.lookAtPlane', label: 'Look at plane', icon: ScanEye, shortcut: 'KP',
  run: () => {
    const a = activePlane();
    if (!a?.frame) { notify('Sketch on a face, or select a reference plane, to look at it.'); return; }
    useUi.setState({ view: '3d' });
    lookAtPlane(a.frame.normal, a.outline?.length ? middleOf(a.outline) : a.frame.origin);
  },
};


/** Chamfer or fillet: the edge nearest the pick on the face picked (Shift: every edge round that face). */
const roundTool = (op: 'chamfer' | 'fillet'): ToolDef => ({
  id: `studio.${op}`, label: op === 'chamfer' ? 'Chamfer edge' : 'Fillet edge', icon: op === 'chamfer' ? Octagon : SquareRoundCorner, shortcut: op === 'chamfer' ? 'CE' : 'FE',
  gesture: faceGesture(SOLID_CLASSES),
  complete: async (input) => {
    const p = picked(input);
    if (!p) return;
    const n = useSession.getState().nodes.get(p.id);
    if (!isSolid(n) && editedPlacedPart() !== p.id) { notify('Chamfers and fillets go on Studio solids: make the element one first (Make Studio solid).'); return; }
    const r = await ask(op === 'chamfer' ? 'Chamfer' : 'Fillet', [
      lengthField('size', op === 'chamfer' ? 'Distance' : 'Radius', 0.05),
      choiceField('which', 'Edges', 'edge', [{ value: 'edge', label: 'the edge picked' }, { value: 'face', label: 'all round the face' }]),
    ]);
    if (!r || !(Number(r.size) > 0)) return;
    await addStep({ id: p.id, feature: { op, [op === 'chamfer' ? 'distance' : 'radius']: r.size, point: p.point, normal: p.normal, ...(r.which === 'face' ? { face: true } : {}) } });
  },
});

/** Split or slice by a plane parallel to the face picked: the plane is dragged into the solid (or typed), shown where it cuts. */
const splitTool = (keep: 'split' | 'slice'): ToolDef => ({
  id: `studio.${keep}`, label: keep === 'split' ? 'Split' : 'Slice', icon: keep === 'split' ? Scissors : Slice,
  gesture: faceGesture(),
  complete: async (input) => {
    const p = picked(input);
    if (!p) return;
    const target = selectedSolids()[0] ?? (isSolid(useSession.getState().nodes.get(p.id)) ? p.id : null);
    if (!target) { notify('Select the Studio solid first, then pick the face whose plane cuts it (a face of the solid itself, or of any element).'); return; }
    const face = await flatFace(p);
    if (!face) return;
    const into = { x: -face.normal.x, y: -face.normal.y, z: -face.normal.z };
    beginAxisDrag({
      title: keep === 'split' ? 'Split' : 'Slice', at: middleOf(face.outline), axes: [{ dir: into }], preview: { kind: 'plane', outline: face.outline },
      start: target === p.id ? 0.5 : 0, zero: true, hint: 'The plane, into the face',
      ...(keep === 'slice' ? { options: { label: 'Keep', value: 'back', values: [{ value: 'back', label: 'Keep behind' }, { value: 'front', label: 'Keep in front' }] } } : {}),
      commit: async (d, _axis, side) => {
        const point = [face.outline[0].x + into.x * d, face.outline[0].y + into.y * d, face.outline[0].z + into.z * d];
        const normal = [face.normal.x, face.normal.y, face.normal.z];
        if (keep === 'split') {
          const s = await execute('studio.split', { id: target, point, normal }) as { ids?: string[] } | null;
          if (s?.ids) { useUi.setState({ selected: s.ids, selection: s.ids[1] }); notify('Split in two: both keep the sketch, so changing it changes both.'); }
        } else await addStep({ id: target, feature: { op: 'slice', point, normal, keep: side ?? 'back' } });
      },
    });
  },
});

/** Turned in 3D about the edge picked. */
const rotate3d: ToolDef = {
  id: 'studio.rotate3d', label: 'Rotate 3D', icon: Rotate3d,
  gesture: faceGesture(SOLID_CLASSES),
  complete: async (input) => {
    const p = picked(input);
    if (!p) return;
    const r = await ask('Rotate about the edge picked', [numberField('angle', 'Angle (°)', 90)]);
    if (!r) return;
    await addStep({ id: p.id, feature: { op: 'rotate', angle: r.angle, point: p.point, normal: p.normal } });
  },
};

/** Mirrored in the plane of the face picked (of the solid, or of any element). */
const mirror3d: ToolDef = {
  id: 'studio.mirror3d', label: 'Mirror 3D', icon: FlipHorizontal2,
  gesture: faceGesture(),
  complete: async (input) => {
    const p = picked(input);
    if (!p) return;
    const target = selectedSolids()[0] ?? (isSolid(useSession.getState().nodes.get(p.id)) ? p.id : null);
    if (!target) { notify('Select the Studio solid first, then pick the face it is mirrored in.'); return; }
    await addStep({ id: target, feature: { op: 'mirror', point: p.point, normal: p.normal, onId: p.id } });
  },
};

/** The selected Studio solids, each a step: a shell, an array, a move. */
const onSolids = (label: string, run: (ids: string[]) => Promise<void>): (() => void) => () => {
  const ids = selectedSolids();
  if (!ids.length) { notify(`Select the Studio solids first, then ${label}.`); return; }
  void run(ids);
};

const shell: ToolDef = {
  id: 'studio.shell', label: 'Shell', icon: PackageOpen,
  run: onSolids('Shell', async (ids) => {
    const r = await ask('Shell', [
      lengthField('t', 'Wall thickness', 0.05),
      choiceField('open', 'Left open', 'end', [{ value: 'end', label: 'at its end (the top of one drawn in plan)' }, { value: 'start', label: 'at its sketch' }, { value: 'both', label: 'at both ends' }, { value: 'none', label: 'nowhere (closed)' }]),
    ]);
    if (r && Number(r.t) > 0) await addStep({ ids, feature: { op: 'shell', thickness: r.t, open: r.open } });
  }),
};

/**
 * The selection split: the Studio solids (which take a step of their own) and everything else Move moves (a reference, an
 * imported mesh's furniture, a group, a wall), which an array copies and Move 3D moves as elements (decision 448).
 */
const solidsAndOthers = (): { solids: string[]; others: string[] } => {
  // In the Parts editor the step belongs to the part being edited, and nothing else is moved or copied.
  const edited = editedPlacedPart();
  if (edited) return { solids: [edited], others: [] };
  const nodes = useSession.getState().nodes;
  const selected = useUi.getState().selected;
  return {
    solids: selected.filter((id) => isSolid(nodes.get(id))),
    others: selected.filter((id) => { const n = nodes.get(id); return !!n && !isSolid(n) && (!!n.storeyId || n.type === 'IfcGroup') && n.props.predefinedType !== 'DRAFT'; }),
  };
};

/** Copies of a placed part hung along a line: a light string (the Christmas model's gap 3; lightStringTool.ts). */
const lightStringTool: ToolDef = { id: 'studio.lightString', label: 'Light string', icon: Lightbulb, run: () => void lightStringSelection() };

const array: ToolDef = {
  id: 'studio.array', label: 'Array', icon: Grid3x3,
  run: () => {
    const { solids, others } = solidsAndOthers();
    if (!solids.length && !others.length) { notify('Select what to array first, then Array.'); return; }
    void (async () => {
      // Rows past one make it a grid (forum 90): the copies are then its columns.
      const r = await ask('Array in a row or a grid', [numberField('count', 'Copies (with the first; in a grid, the columns)', 3), lengthField('dx', 'Step x', 1), lengthField('dy', 'Step y', 0), lengthField('dz', 'Step z', 0),
        numberField('rows', 'Rows (in a grid)', 1), lengthField('rx', 'Row step x (in a grid)', 0), lengthField('ry', 'Row step y (in a grid)', 1)]);
      if (!r) return;
      const rows = Math.max(1, Math.round(Number(r.rows)));
      const step = [r.dx, r.dy, r.dz], rowStep = [r.rx, r.ry, 0];
      await executeSteps([
        ...(solids.length ? [stepRequest({ ids: solids, feature: { op: 'array', count: r.count, step, ...(rows > 1 ? { rows, rowStep } : {}) } })] : []),
        ...(others.length ? [{ command: 'element.array', args: rows > 1 ? { ids: others, kind: 'grid', count: r.count, step, rows, rowStep } : { ids: others, count: r.count, step } }] : []),
      ]);
    })();
  },
};

const polarArray: ToolDef = {
  id: 'studio.polarArray', label: 'Polar array', icon: RotateCw,
  run: () => {
    const { solids, others } = solidsAndOthers();
    if (!solids.length && !others.length) { notify('Select what to array first, then Polar array.'); return; }
    void (async () => {
      const r = await ask('Array round an upright', [numberField('count', 'Copies (with the first)', 6), numberField('angle', 'Angle filled (°)', 360), lengthField('cx', 'Centre x', 0), lengthField('cy', 'Centre y', 0)]);
      if (!r) return;
      await executeSteps([
        ...(solids.length ? [stepRequest({ ids: solids, feature: { op: 'array', kind: 'polar', count: r.count, angle: r.angle, centre: [r.cx, r.cy, 0], axis: [0, 0, 1] } })] : []),
        ...(others.length ? [{ command: 'element.array', args: { ids: others, kind: 'polar', count: r.count, angle: r.angle, center: [r.cx, r.cy] } }] : []),
      ]);
    })();
  },
};

/**
 * Move 3D: arrows along x, y and z on the selection in the 3D view, one dragged (or a distance typed) moves it as a step;
 * elsewhere the three distances asked. A Studio solid takes a move step; anything else is moved as Move moves it, its
 * height by the z part.
 */
const move3d: ToolDef = {
  id: 'studio.move3d', label: 'Move 3D', icon: Move3d,
  run: () => {
    const { solids, others } = solidsAndOthers();
    const ids = [...solids, ...others];
    if (!ids.length) { notify('Select what to move first, then Move 3D.'); return; }
    const move = async (by: number[]) => {
      await executeSteps([
        ...(solids.length ? [stepRequest({ ids: solids, feature: { op: 'move', by } })] : []),
        ...(others.length ? [{ command: 'element.transform', args: { ids: others, op: 'move', by: [by[0], by[1]], up: by[2] } }] : []),
      ]);
    };
    void (async () => {
      const box = useUi.getState().view === '3d' ? useCamera.getState().api?.boxOf?.(ids) : null;
      if (box) {
        const at = { x: (box.min.x + box.max.x) / 2, y: (box.min.y + box.max.y) / 2, z: (box.min.z + box.max.z) / 2 };
        beginAxisDrag({
          title: 'Move 3D', at, axes: XYZ, preview: { kind: 'box', min: box.min, max: box.max },
          commit: async (d, axis) => { await move([0, 1, 2].map((k) => (k === axis ? d : 0))); },
        });
        return;
      }
      const r = await ask('Move in 3D', [lengthField('dx', 'x', 0), lengthField('dy', 'y', 0), lengthField('dz', 'z (up)', 1)]);
      if (r) await move([Number(r.dx), Number(r.dy), Number(r.dz)]);
    })();
  },
};

/** The selected elements (walls, references, imported meshes…) made into Studio solids that take steps. */
const makeSolid: ToolDef = {
  id: 'studio.fromElement', label: 'Make Studio solid', icon: Blocks,
  run: async () => {
    const nodes = useSession.getState().nodes;
    const ids = useUi.getState().selected.filter((id) => { const n = nodes.get(id); return n && n.storeyId && n.props.predefinedType !== 'DRAFT' && !isSolid(n); });
    if (!ids.length) { notify('Select the elements to make into Studio solids (a reference from IFC, an imported mesh, a wall…).'); return; }
    if (!(await confirmAction('Make {length} element(s) into Studio solids? Each takes the element\'s place, name and IFC class, its body as it is now; what made it (a wall\'s type and layers, a reference\'s file) is not kept.', { length: ids.length }))) return;
    void execute('studio.fromElement', { ids }).then((r) => { const made = (r as { ids?: string[] } | null)?.ids; if (made?.length) { useUi.setState({ selected: made, selection: made[0] }); notify(`${made.length} Studio solid(s): push/pull, fillet, shell and the rest work on them now.`); } });
  },
};

/** An extrusion run up to the face picked (of another element): it follows that face as it moves. */
const upTo: ToolDef = {
  id: 'studio.upTo', label: 'Extrude up to face', icon: ArrowUpToLine,
  gesture: faceGesture(),
  complete: async (input) => {
    const p = picked(input);
    if (!p) return;
    const nodes = useSession.getState().nodes;
    const id = takeUpTo() ?? selectedSolids().find((x) => nodes.get(x)?.props.operation === 'extrude');
    if (!id) { notify('Select the extrusion first, then pick the face it runs up to.'); return; }
    if (id === p.id) { notify('Pick a face of another element.'); return; }
    if (await execute('studio.setUpTo', { id, upTo: p })) { useUi.setState({ tool: null, selection: id, selected: [id] }); notify('The extrusion runs up to that face, and follows it.'); }
  },
};

/** A primitive placed with a click (in plan or on the ground in 3D), on the active storey; its sizes are in its properties. */
const primitive = (shape: string, label: string, icon: ToolDef['icon']): ToolDef => ({
  id: `studio.primitive.${shape}`, label, icon,
  gesture: { kind: 'point' },
  complete: async ({ points }, ctx) => {
    const at = points[0];
    if (!at) return;
    const r = await ctx.execute('studio.primitive', { shape, at: [at.x, at.y], storeyId: ctx.storeyId || activeStorey()?.id }) as { id?: string } | null;
    if (r?.id) useUi.setState({ selection: r.id, selected: [r.id] });
  },
});


/** A SubD solid placed with a click (in plan or on the ground in 3D), on the active storey: a box, a cylinder (8 sides) or an open plane grid; its cage is edited in 3D (Tab). */
const subdShape = (shape: 'box' | 'cylinder' | 'plane', label: string, icon: ToolDef['icon']): ToolDef => ({
  id: `studio.subd.${shape}`, label, icon,
  gesture: { kind: 'point' },
  complete: async ({ points }, ctx) => {
    const at = points[0];
    if (!at) return;
    const r = await ctx.execute('studio.subdCreate', { shape, at: [at.x, at.y], storeyId: ctx.storeyId || activeStorey()?.id }) as { id?: string } | null;
    if (r?.id) { useUi.setState({ tool: null, selection: r.id, selected: [r.id] }); notify('Select it and press Tab (or Edit cage on its card) to shape the cage in 3D.'); }
  },
});

/** The selected Studio solid's body as a SubD cage (it stays; the cage is a new solid beside it): small ones only. */
const subdFromSolid: ToolDef = {
  id: 'studio.subd.fromSolid', label: 'SubD from solid', icon: Blocks,
  run: () => {
    const nodes = useSession.getState().nodes;
    const id = useUi.getState().selected.find((i) => isSolid(nodes.get(i)));
    if (!id) { notify('Select a Studio solid first: its faces become the cage of a SubD solid.'); return; }
    void execute('studio.subdCreate', { shape: 'fromSolid', sourceId: id }).then((r) => {
      const made = (r as { id?: string } | null)?.id;
      if (made) { useUi.setState({ selection: made, selected: [made] }); notify('A SubD solid made of its faces: Tab shapes the cage in 3D.'); } else if (useSession.getState().error) notify(useSession.getState().error!);
    });
  },
};

/** Edit cage: the selected SubD solid's cage in 3D (Tab, or a double click on it). */
const editCageTool: ToolDef = { id: 'studio.subd.edit', label: 'Edit cage', icon: Spline, run: () => { enterCage(); } };

/** Parts of the user's own (docs/plan-user-extensibility.md §5.6, audit S6; families were parts): the place tool, the manager dialog, and one made from drafted outlines. */
// The catalogue on the parts (S15); its Parts… button opens the manager.
/** 3D to BIM (decision 1193): the selected solids classed by their shape, confirmed, and made native where they fit. */
const bimifyTool: ToolDef = { id: 'studio.bimify', label: 'Classify and convert', icon: ScanSearch, shortcut: 'BF', run: () => useUi.setState({ dialog: 'bimify' }) };
/** Layers named by IFC class (decision 1400): the mapping, and elements moved to their class's layer. */
const classLayersTool: ToolDef = { id: 'studio.classLayers', label: 'Layers by IFC class', icon: Layers2, run: () => useUi.setState({ dialog: 'classLayers' }) };
const partsDialogTool: ToolDef = { id: 'studio.parts', label: 'Parts…', icon: Boxes, run: () => openPlaceCatalog('parts') };
// The part list (decision 1573, docs/plan-woodworking.md §3.3): every board of the placed parts, a schedule in the project browser.
const partListTool: ToolDef = {
  id: 'studio.partList', label: 'Part list', icon: ClipboardList,
  run: () => void createScheduleOf('partList').then((r) => { if (r) notify('Part list made: it is in the project browser, under Schedules.'); }),
};
const partFromSketch: ToolDef = { id: 'studio.partFromSketch', label: 'Part from sketch…', icon: PackagePlus, run: startPartFromSketch };
const partsFromRegionsTool: ToolDef = { id: 'studio.partsFromRegions', label: 'Parts from regions', icon: SquareDashedMousePointer, run: () => void startCommand('MPR') };
const unlinkMasterTool: ToolDef = { id: 'studio.unlinkPartMaster', label: 'Unlink from master', icon: Unlink, run: () => void unlinkFromMaster() };
const repickTool: ToolDef = { id: 'studio.repickPartRegions', label: 'Re-pick regions', icon: SquareDashedMousePointer, run: () => void startCommand('REPICK') };
// The old ids stay tools (not on the ribbon) so shortcuts, quick slots and saved interfaces that name them keep working.
const legacyFamilyTools: ToolDef[] = [
  { ...placeFamilyTool, id: 'studio.family', label: 'Part' },
  { ...partsDialogTool, id: 'studio.families', label: 'Parts…' },
  { ...partFromSketch, id: 'studio.familyFromSketch' },
];

/** The Place catalogue's parts (S15): the project's, each a click from the Part tool set to it. */
function usePartEntries(): PlaceEntry[] {
  const { families } = useFamilies();
  return families.map((f): PlaceEntry => ({
    key: `part:${f.id}`, name: f.name, group: 'This project', about: f.uses ? `${f.uses} placed` : undefined, thumb: <Boxes size={26} strokeWidth={1.3} />,
    place: () => { usePlaceFamily.setState({ familyId: f.id, values: {}, rotation: 0, mirror: false }); if (useUi.getState().tool !== placeFamilyTool.id) activate(placeFamilyTool); },
  }));
}

/** Add to part: the placed part and the other elements selected, the elements become the part's own (in every object of it). */
const addToPart: ToolDef = {
  id: 'studio.addToPart', label: 'Add to part', icon: PackagePlus, run: () => {
    const st = useSession.getState();
    const req = addToPartRequest(useUi.getState().selected, st.nodes);
    if ('notice' in req) { notify(req.notice); return; }
    void execute('studio.addPartMembers', req).then((r) => {
      const err = useSession.getState().error;
      if (err) notify(err);
      else if (r) notify('The elements are part of the part now: edit them in the Parts editor (Tab).');
    });
  },
};

/**
 * Save as part (decision 3805, stage U7; Rhino's Block): the selection made in place becomes one placed part. Part from sketch and
 * Add to part sit under its arrow (their ids stay, and Part from sketch stays on the Draft tab too); Explode part is the way back.
 */
const savePartTool: ToolDef = {
  id: 'studio.savePart', label: 'Save as part', icon: PackageCheck,
  tooltip: 'Save the selection as one placed part: solids become bodies, closed drafts bodies or cuts, elements members (SAVEPART)', run: () => void startCommand('SAVEPART'),
};
const explodePartTool: ToolDef = {
  id: 'studio.explodePart', label: 'Explode part', icon: PackageMinus,
  tooltip: 'Break a placed part into plain Studio solids and elements; the part stays in the project (EXPLODEPART)', run: () => void startCommand('EXPLODEPART'),
};
const savePartSplit: ToolDef = splitButton('studio.more.savePart', [savePartTool, partFromSketch, addToPart]);

registerSubDEditMode();
registerEditMode();
// Other modules open a part in the Parts editor through the platform (the shell's Edit body, decision 3752).
setPartEditor(editPartOfType);
// The Parts editor window (docs/plan-parts-editor-window.md): this window is one when it was started on a part document.
if (isPartWindow()) startPartWindow();
registerPartsCatalog();
Object.assign(partPanels, { browser: PartTreePanel, properties: PartParamsPanel, head: PartsEditorBar });
// Edit in place (decision 5303): today's Parts editor in the project's view, on Tab and a double click too.
const editPartTool: ToolDef = { id: 'studio.editPart', label: 'Edit in place', icon: PencilRuler, tooltip: 'Edit the selected part here, in the project\'s view (Tab, or a double click on it)', run: () => { useUi.setState({ view: '3d' }); editPart(); } };
// Edit part (decision 5298): the part in the Parts editor window, a model of its own, back in the project by Load into project.
const editPartWindowTool: ToolDef = { id: 'studio.editPartWindow', label: 'Edit part', icon: AppWindow, tooltip: 'Open the selected part in the Parts editor window: edited apart from the project, then loaded into it', run: () => void editSelectedPartInWindow() };
// New part… (decision 5298, stage P5; no templates): the Parts editor window on a new part, every tool whatever its class; in place where no window opens.
const newPartTool: ToolDef = { id: 'studio.newPart', label: 'New part…', icon: FilePlus2, tooltip: 'A new part in the Parts editor window: no template, every tool; loaded into the project when it is ready',
  run: () => void newPart((id) => editPartOfType(id)) };
const finishPartTool: ToolDef = { id: 'studio.finishPart', label: 'Finish part', icon: CircleCheckBig, run: () => void finishPart() };

/** One Constraints group for the Draft and Studio tabs (decision 3804): constraints, dimensions, Make driving/driven, EQ, Record constraints. */
function constraintsGroup(): RibbonGroupDef {
  return {
    label: 'Constraints',
    tools: [
      pulldownTool('studio.more.geometric', 'Geometric', constraintTool(GEOMETRIC[0]).icon, GEOMETRIC.map(constraintTool)),
      pulldownTool('studio.more.dimensions', 'Dimensions', constraintTool(DIMENSIONS[0]).icon, DIMENSIONS.map(constraintTool)),
    ],
    small: [makeDrivingTool, makeDrivenTool, eqTool, recordConstraintsTool],
  };
}

const studio: LapinModule = {
  id: 'studio',
  name: 'Studio',
  summary: 'Free-form solids: sketches on any face, extrude, sweep, loft, revolve, primitives, push/pull, fillets, shells, arrays and live booleans.',
  tabs: [
    // Beside Save as symbol: closed drafting made a family.
    // The Constraints group on the Draft tab too (decision 3804): the same tools as Studio's, on a plan's, section's, elevation's drafts.
    { id: 'draft', label: 'Draft', order: 10, groups: [{ label: 'Part', tools: [partFromSketch, partsFromRegionsTool, unlinkMasterTool, repickTool] }, constraintsGroup()] },
    // Rotate grain beside the furniture (decision 2880), where the cabinetmaker works: the Interior tab, when the edition has it.
    ...(hasModule('furniture') ? [{ id: 'interior', label: 'Interior', order: 25, i18nCtx: 'furniture', groups: [{ label: 'Boards', tools: [rotateGrainTool] }] }] : []),
    {
    id: 'studio', label: 'Studio', order: 50, include: ['groups'],
    groups: [
      // Fewer groups than the tools (audit S14: about eighty on one tab): the tools used most stay buttons, the rest gathered under
      // pulldowns; each keeps its id, letters and place in My tools.
      // The Draw group is Draft's vocabulary (decision 3800): the same four buttons, one switch (Direct input) for their SketchUp way;
      // the Work plane group is where a sketch's plane is chosen (decision 3801).
      {
        label: 'Draw',
        tools: [sketchTool('line', 'LINE', 'Line', Slash, 'KL'), sketchTool('rect', 'RECTANGLE', 'Rectangle', RectangleHorizontal, 'KR'), sketchTool('circle', 'CIRCLE', 'Circle', Circle, 'KC'),
          // Two arcs, each one thing whatever the work plane (decision 377): SketchUp's by its chord and bulge, CAD's ARC through three points.
          pulldownTool('studio.more.arcs', 'Arcs', Rainbow, [directTool('arc', '2-point arc', Rainbow, 'KA'),
            { id: 'studio.sketch.arc3', label: '3-point arc', icon: Redo2, run: () => { void startCommand('ARC'); } }]),
          sketchTool('offset', 'OFFSET', 'Offset', CopyPlus, 'KO')],
        small: [directInputTool, sketchCad('pline', 'PLINE', 'Polyline', Waypoints),
          pulldownTool('studio.more.sketchEdits', 'Sketch edits', Scissors, [sketchCad('trim', 'TRIM', 'Trim', Scissors), sketchCad('extend', 'EXTEND', 'Extend', ArrowRightToLine), sketchCad('fillet', 'FILLET', 'Fillet', CornerUpRight),
            directTool('tape', 'Tape measure', Ruler, 'KM'), eraseGuides, followMe, path3d, sketchupKeys])],
      },
      {
        label: 'Work plane',
        tools: [],
        small: [sketchOnFace, sketchOnPlane, finishSketchTool, lookAtPlaneTool,
          pulldownTool('studio.more.workPlanes', 'Work planes', SquareStack, [cmd('cplane', 'Work plane (CPLANE)', SquareStack, 'CPLANE'), cmd('refPlane', 'Plane from view', SquareStack, 'REFPLANE'), planeOnFace, planeBy3,
            { id: 'studio.purgePlanes', label: 'Purge unused planes', icon: Eraser, run: () => useUi.setState({ dialog: 'purgePlanes' }) }]),
          pulldownTool('studio.more.onFace', 'On face', Hexagon, [onFace('rect', 'Rectangle on face', RectangleHorizontal, 'FRE'), onFace('circle', 'Circle on face', Circle, 'FCI'), onFace('polygon', 'Polygon on face', Hexagon, 'FPL')])],
      },
      constraintsGroup(),
      {
        label: 'Solids',
        tools: [cmd('extrude', 'Extrude', Box, 'EXTRUDE'), cmd('sweep', 'Sweep', Waypoints, 'SWEEP'), cmd('revolve', 'Revolve', RefreshCcw, 'REVOLVE'), cmd('loft', 'Loft', Layers2, 'LOFT')],
        small: [{ id: 'studio.editSketch', label: 'Edit sketch', icon: PenTool, run: () => void editSketch() },
          pulldownTool('studio.more.thick', 'Thick', Container, [cmd('ring', 'Ring', Cylinder, 'RING'), cmd('box', 'Box', Container, 'BOX'), cmd('wallStrip', 'Wall strip', BrickWall, 'TWALL')]),
          pulldownTool('studio.more.primitives', 'Primitives', Cone, [primitive('box', 'Cuboid', Box), primitive('cylinder', 'Cylinder', Cylinder), primitive('sphere', 'Sphere', CircleDot), primitive('cone', 'Cone', Cone),
            primitive('torus', 'Torus', Torus), primitive('wedge', 'Wedge', TriangleRight), primitive('pyramid', 'Pyramid', Pyramid)]),
          pulldownTool('studio.more.subd', 'SubD', Spline, [subdShape('box', 'SubD box', Box), subdShape('cylinder', 'SubD cylinder', Cylinder), subdShape('plane', 'SubD plane', Grid3x3), subdFromSolid, editCageTool]),
          // Domes and panelled shells (decision 1138): the configurator, its place tool, and the cells picked on a dome.
          pulldownTool('studio.more.domes', 'Domes', domeTool.icon, [domeTool, placeDome, pickDomeCells])],
      },
      { label: 'Parts', tools: [placeFamilyTool, partsDialogTool, savePartSplit, editPartWindowTool, editPartTool, finishPartTool], small: [newPartTool, explodePartTool, partListTool, rotateGrainTool,
        // Panels from the edited part's driving body (decisions 3182, 3183; forum topics 491, 493).
        pulldownTool('studio.more.panels', 'Panels', panelTools[0].icon, panelTools)] },
      // Free solids made BIM (decision 1193; in-app idea #232).
      { label: 'BIM', tools: [bimifyTool], small: [classLayersTool] },
      {
        label: 'Modify',
        tools: [pushPull, dme, pulldownTool('studio.more.round', 'Fillet', roundTool('fillet').icon, [roundTool('fillet'), roundTool('chamfer')]), shell],
        small: [upTo, selectFilter, pulldownTool('studio.more.splitSlice', splitTool('split').label, splitTool('split').icon, [splitTool('split'), splitTool('slice')]), makeSolid,
          pulldownTool('studio.more.arrays', 'Arrays', Grid3x3, [array, polarArray, lightStringTool]),
          pulldownTool('studio.more.transform', 'Move, rotate, mirror', Move3d, [move3d, rotate3d, mirror3d])],
      },
      {
        label: 'Boolean',
        tools: [
          { id: 'studio.subtract', label: 'Subtract', icon: SquareMinus, run: boolean('subtract') },
          { id: 'studio.union', label: 'Union', icon: SquarePlus, run: boolean('union') },
          { id: 'studio.intersect', label: 'Intersect', icon: SquareSplitHorizontal, run: boolean('intersect') },
        ],
        small: [
          { id: 'studio.operands', label: 'Show operands', icon: Eye, run: () => { const id = useUi.getState().selection; if (id) void execute('studio.operands', { id }); else notify('Select a united or intersected element: its operands are shown for editing, or hidden again.'); } },
          { id: 'studio.removeBoolean', label: 'Remove operation', icon: Unlink, run: () => { const ids = useUi.getState().selected; if (!ids.length) { notify('Select the elements whose operation goes.'); return; } void execute('studio.removeBoolean', { ids }).then((r) => r && notify((r as { removed: number }).removed ? 'Operation removed: the elements are separate again.' : 'The selected elements take part in no boolean operation.')); } },
        ],
      },
    ],
  }],
  // File → Import → Import STEP… (docs/plan-studio-parametric.md X2): a STEP file's solids as Studio body solids.
  fileActions: [{ id: 'studio.importStep', section: 'import', label: 'Import STEP…', run: () => { void import('./stepImport').then((m) => m.importStep()); } }],
  dialogs: { savePart: SavePartDialog, parts: PartsDialog, families: PartsDialog, partFromSketch: PartFromSketchDialog, familyFromSketch: PartFromSketchDialog, dome: DomeDialog, bimify: BimifyDialog },
  legacyTools: legacyFamilyTools,
  propertySections: [
    { id: 'studioFamily', label: 'Part', classes: SOLID_CLASSES, shows: isPlacedPart, component: PartSection },
    { id: 'studioPartMember', label: 'Part', classes: ['*'], shows: (n) => typeof n.props.partKey === 'string', component: PartMemberSection },
    { id: 'studioParams', label: 'Parameters', classes: SOLID_CLASSES, shows: isPlacedPart, component: PublishedParamsSection },
    // Cutter bodies (decision 1233): whether it cuts its assembly, what it cuts or what cuts it, what it follows, Insert into.
    { id: 'studioCutter', label: 'Cutter', classes: SOLID_CLASSES, shows: isSolid, component: CutterSection },
    // Its grain, part type and boards (decision 1573).
    { id: 'studioBoard', label: 'Board', classes: SOLID_CLASSES, shows: isSolid, component: BoardSection },
    { id: 'studioEditPart', label: 'Part', classes: SOLID_CLASSES, shows: isEditable, component: EditPartSection },
    { id: 'studioSubD', label: 'SubD', classes: SOLID_CLASSES, shows: isSubD, component: SubDCard },
    { id: 'studioDome', label: 'Dome', classes: [DOME_CLASS], component: DomeSection },
    { id: 'studioFeature', label: 'Studio', classes: SOLID_CLASSES, component: FeatureCard, fieldKeys: featureFieldKeys },
    { id: 'studioRefPlane', label: 'Reference plane', classes: ['LapinView'], component: RefPlaneSection },
    // Hosted or free (decision 3802): what it follows, Let go, Host on…; a drafted shape, a solid, a plane, a linked element.
    { id: 'studioHosted', label: 'Hosted on', classes: ['*'], shows: showsHosting, component: HostedSection },
    // Any element some solid cuts, unites or intersects: those solids listed, selectable even when never drawn.
    { id: 'studioOperations', label: 'Boolean', classes: ['*'], shows: hasTools, component: OperationsCard },
  ],
  overlays: [SketchChip, SketchBar2D],
  planOverlays: [ConstraintOverlay],
  drawingOverlays: [ConstraintOverlay],
  overlays3d: [SubPick3D, RegionPicks3D, SubMove3D, SubGizmo3D, PartPlane3D, PartFlex3D, PartSketch3D, Board3D, SubDEdit3D, Path3D, SweepPath3D, EdgePick3D],
  // The 3D view's gizmo (in-app idea #322, forum topic 541): a Studio solid turns about any axis and scales, each a step of
  // its own (`rotate`, `scale`; given in the model, `world`), all the selected solids in the one step.
  gizmo3d: {
    owns: isSolid,
    turn: (ids, centre, axis, degrees) => execute('studio.addFeature', { ids, feature: { op: 'rotate', centre: [centre.x, centre.y, centre.z], axis: [axis.x, axis.y, axis.z], angle: degrees, world: true } }),
    scale: (ids, centre, factor, axis) => execute('studio.addFeature', { ids, feature: { op: 'scale', centre: [centre.x, centre.y, centre.z], factor, ...(axis ? { axis: [axis.x, axis.y, axis.z] } : {}), world: true } }),
  },
  // Create similar: a placed part's Part tool with its part, values, turn and hand; a primitive's tool of its shape.
  placeSources: [{ id: 'parts', label: 'Parts', order: 40, useEntries: usePartEntries, manage: { label: 'Parts…', run: () => useUi.setState({ dialog: 'parts' }) } }],
  similarFor: (n) => {
    if (isPlacedPart(n)) {
      const familyId = partOf(n.id);
      if (!familyId) return null;
      const values = Object.fromEntries(Object.entries((n.props.values as Record<string, unknown> | undefined) ?? {}).map(([k, v]) => [k, String(v)]));
      return () => {
        usePlaceFamily.setState({ familyId, values, rotation: Number(n.props.rotation ?? 0) || 0, mirror: n.props.mirror === true });
        if (useUi.getState().tool !== placeFamilyTool.id) activate(placeFamilyTool);
      };
    }
    const tool = n.props.operation === 'primitive' && typeof n.props.shape === 'string' ? findTool(`studio.primitive.${n.props.shape}`) : null;
    return tool ? () => activate(tool) : null;
  },
  // A 3D path's points (studio.updatePath3d): in plan across, in 3D up and across; a solid swept along it follows.
  grips: { ...Object.fromEntries(SOLID_CLASSES.map((c) => [c, solidGrips])), LapinPath3D: path3dGrips },
  grips3d: { LapinPath3D: path3dGrips3d },
  references: Object.fromEntries(SOLID_CLASSES.map((c) => [c, solidRefs])),
};

export default studio;
