/** Architecture: layered walls and their types, doors and windows, floors, roofs, rooms and their colours. */

import { roomDividerGrips } from './roomDividerGrips';
import { CurtainSystemCellsDialog } from './CurtainSystemCellsDialog';
import { Armchair, ArrowDownToLine, Unlink, Magnet, PenTool, ArrowLeftRight, ArrowRightToLine, CornerDownRight, CornerUpRight, Layers3, Link2, Replace, Scissors, Settings2, Slash, Spline, Table2 } from 'lucide-react';
import { AttachRoofIcon, CurtainWallIcon, CurvedWallIcon, DetachRoofIcon, DoorIcon, DormerIcon, RoofCutoutIcon, RoofIcon, RampIcon, RoofWindowIcon, SlabIcon, SlabOpeningIcon, StairIcon, WallIcon, WallTypesIcon, WindowIcon } from '../../icons';
import type { Grip, GripView, LapinModule, RefLine, ToolDef, Vec2 } from '../../platform/module';
import { flipAcross, frameAt, holeGrips, holeRefs, outlineGrips, outlineRef, pathGrips, pathRef, toPairs, withEllipses, withSplit } from '../../viewport/gripKit';
import { architectureGrips3d, wallFaces, wallHeights, wallTopStep } from './grips3d';
import { bandAbout, registerPreviewOutline } from '../../viewport/cad/commandPreview';
import { profileFrame, profileGrips2d } from './wallProfileGrips';
import { arcOf, project, type Arc } from '../../viewport/arc';
import { arcsOf, fromPairs } from '../../viewport/contour';
import { FloorShapeBar, EllipseShapeBar, loopOf, toggleOutlineArcs, type EllipseEdgeJson } from '../../viewport/outlineShape';
import type { NodeDto } from '../../engine/protocol';
import { notify, notifyProblem, useUi } from '../../app/store';
import { CutoutToolProperties } from './CutoutTool';
import { useCutoutTool } from './roofCutout';
import { createScheduleOf } from '../../shell/fieldSchedule';
import { activeStorey, execute, query, useSession } from '../../engine/session';
import { cadLog, registerCommand, startCommand, type Step } from '../../viewport/cad/session';
import type { Shape } from '../../viewport/cad/shapes';
import { materialName, num, ofClass, relatingOf, typeLayers, typeOf, usageOf, usedLayers } from '../../engine/model';
import { alongShift, anchorFor, shiftedAlong } from '../../platform/anchor';
import { AnchorPicker } from '../../shell/AnchorPicker';
import { fillFlips, fillGhost, flipFillHand, useFillHand, type PanelLike } from './fillPlacing';
import { activate, useToolTick } from '../../platform/modules';
import { pulldownTool, splitTool } from '../../shell/pulldown';
import { gateGroup } from './gates/tools';
import { GateSection } from './gates/GateSection';
import { CLASS as GATE_CLASS, TYPE_CLASS as GATE_TYPE, gateGrips, overallOf, useGateTypesDialog } from './gates/gates';
import { drawsFlipped, setJoinStyle, setRememberLine, setWallExterior, setWallLine, setWallLineLayer, setWallLineOffset, spaceFlipped, toggleWallFlip, useWallPrefs, wallExterior, wallLineArgs, type WallLine } from './prefs';
import { follow, onToolDefault } from '../../app/toolDefaults';
import { UseForNew } from '../../shell/UseForNew';
import { LengthField } from '../../shell/cells';
import { axisFromReference, referenceArc } from '../../viewport/wallReference';
import { withJoinTargets } from './joinTarget';
import { cornerStep, wallCorners } from '../../viewport/wallCorners';
import { endAngleGrips, endJoined } from './wallEndAngle';
import { askLength } from '../../shell/AskBox';
import { WallLayers } from './WallLayers';
import { ARCHITECTURE_PROPERTIES, CLASS_PROPERTIES, WALL_PROPERTIES } from './wallRows';
import { asStructural } from './structuralTools';
import { mirrorLine, wallGhost } from './wallLine';
import { newWallSection } from './newWallSection';
import { WallDims } from './WallTempDims';
import { DimRefChoice } from '../../viewport/LineTempDims';
import { WallTopOption, wallTopArgs } from './WallTop';
import { WallSlantOption, wallSlantArgs } from './WallLeanFields';
import { JoinerySection } from './JoinerySection';
import { cornerLegGrips, cornerOf, cornerWindowPart } from './CornerWindow';
import { SlabSection } from './SlabSection';
import { FloorSlopesSection } from './FloorSlopesSection';
import { floorChannel, floorDrain, floorEdgeSlope, floorSlopeArrow, floorSlopeLine, floorSlopePoint, floorSlopeRegion, slopeRoom } from './floorSlopes';
import { LayerExtentsSection, hasLayerExtents } from './LayerExtentsSection';
import { editLayers, editingLayersOf, layerGrips } from './layerEdit';
import { SpaceLayoutPlan, spaceLayoutTool } from './spaceLayout/tool';
import { registerShellKeys, ShellPlan, shellTool } from './shell/tool';
import { Shell3D } from './shell/Shell3D';
import { wallHeightGrip } from './wallHeightGrip';
import { LayerEditDrawing, LayerEditPlan, LayerEditWatcher } from './LayerEditOverlays';
import { RoofSection } from './RoofSection';
import { roofOverhangGrips, roofSlopeGrips } from './roofEdges';
import { roofOpeningGrips, roofOpeningRefs } from './roofOpeningGrips';
import { DownpipeSection, downpipe, downpipeGrips } from './Downpipe';
import { railing, railingGrips, railingRefs } from './Railing';
import { registerContinuable, withContinue } from '../../viewport/cad/continuePath';

/** A railing's line in plan, for Continue path (forum topic 421, item 7). */
const railingLine = (n: NodeDto) => ((n.props.points as unknown[] | undefined) ?? []).filter((p): p is number[] => Array.isArray(p) && p.length >= 2).map((p) => ({ x: Number(p[0]), y: Number(p[1]) }));
registerContinuable((n) => (n.type === 'LapinRailing' ? railingLine(n) : null));
import { BALCONY, BalconySection, balcony, balconyConfigurator, balconyGrips, balconyOutline, balconySchedule, galleryEdge, stackBalconies, styleOf } from './Balconies';
import { StairSection, type StairNumbers } from './StairSection';
import { UnderStairDialog, openUnderStair } from './UnderStairDialog';
import { UnderStairSection } from './UnderStairSection';
import { dirOf, footFromTop } from './stairPlacement';
import { CurtainWallSection } from './CurtainWallSection';
import { CURTAIN_SYSTEM, CurtainSystemSection, curtainSystem, curtainSystemOnFace, curtainSystemTypes } from './CurtainSystems';
import { curtainBase, curtainGridGrips, curtainLineArgs, otherSide, setCurtainLine, useCurtainLine, type CurtainLine } from './curtainGrid';
import { RoomSection, RoomViewSection } from './RoomSection';
import { EgressDialog, EgressPropertySection, escapeCapacities } from './Egress';
import { roomGrips, roomRefs } from './rooms';
import { newElement, typedBy } from './NewElement';
import { NO_TYPE, setNoTypeLayer, typeArgs, type NoTypeKind } from '../../app/noType';
import { WallThumb, SlabThumb, JoineryThumb } from './Thumbs';
import { isWallOpening, wallOpening, WallOpeningSection } from './WallOpening';
import { headKind } from './openingShape';
import { openingTool } from './openingTool';
import { OpeningDims, OpeningDimsInView } from './TempDimensions';
import { alongConstrain, joineryJambGrips, wallOpeningGrips } from './wallOpeningGrips';
import { joinerySize } from './joinerySize';
import { ceilingGridGrips, gridSpecOf } from './ceilingGrid';
import { CeilingSection, CeilingTypesDialog, ceiling, ceilingDiffuser, ceilingInRoom, ceilingLight, ceilingTypes } from './Ceilings';
import { finishRoom, roomFinishSchedule, roomFinishes } from './roomFinishTools';
import { finishPainter, paintBrush, paintClear, paintEyedropper, splitLine, splitRect, surfaceFinishSchedule } from './finishPainter';
import { FinishPainterPanel } from './FinishPainterPanel';
import { hasPaintedFinishes, PaintedFinishesSection } from './PaintedFinishesSection';
import { EdgeFinishSection, SlabEdgeFinishDialog } from './SlabEdgeFinishDialog';
import { finishEdges } from './slabEdgeFinish';
import { WallSweepSection, WallSweepsOnWall, hasSweeps, revealSelected, sweepSelected, wallReveal, wallSweep, wallSweepSchedule } from './WallSweeps';
import { ClosuresDialog, closuresTool } from './Closures';
import { SkirtingSection, SkirtingTypesDialog, skirting, skirtingGrips, skirtingInRoom, skirtingSchedule, skirtingTypes } from './Skirtings';
import { area, areaAdd, areaLegend, areaOutline, areaSchemes, areaSubtract, buildingSummary } from './areaTools';
import { areaGrips } from './areas';
import { AreaSection, AreaViewSection, WallAreaRoleSection } from './AreaSection';
import { colorLegend, room, roomColors, roomDivider, roomDividerArc, roomDividerCircle, roomDividerPolyline, roomDividerRectangle, roomDividers, roomOutline, roomTag, updateRooms } from './roomTools';
import { sameKind } from '../../shell/params';
import { withAutoJoinMenus } from '../core/autoJoin';
import { arcAlias, chainTool, setChainMode, useChainMode } from '../core/chainTool';
import { PickedSourceOption, wallShapes } from './wallShapes';
import { SHADE, SHADE_TYPE, editShadeType, SunshadeSection, SunshadeTypesDialog, sunshade, rollerShutterSchedule, sunshadeAlong, sunshadeGrips, sunshadeSchedule, sunshadeTypes } from './Sunshades';
import { lazyPart } from '../../platform/lazyPart';
import { StairRailingPanel, railingPick } from './StairRailingPanel';
import './joineryBoard';
import { editStairSketch, newStairSketch, sketchStairs } from './stairSketchBoard';
import { registerDoubleClickEdits } from './doubleClickEdits';
const EnergyExportDialog = lazyPart(() => import('./EnergyExportDialog').then((m) => m.EnergyExportDialog), { title: 'Export energy model' });
const FieldScheduleDialog = lazyPart(() => import('./FieldScheduleDialog').then((m) => m.FieldScheduleDialog), { title: 'Field schedule' });
const FieldTemplatesDialog = lazyPart(() => import('./FieldTemplatesDialog').then((m) => m.FieldTemplatesDialog), { title: 'New schedule from a template' });

// Fetched the first time each is opened (platform/lazyPart.tsx).
const CurtainMembersDialog = lazyPart(() => import('./CurtainMembersDialog').then((m) => m.CurtainMembersDialog), { title: 'Curtain wall members' });
const CurtainCellsDialog = lazyPart(() => import('./CurtainCellsDialog').then((m) => m.CurtainCellsDialog), { title: 'Curtain wall panels, doors and windows' });
const CurtainGridDialog = lazyPart(() => import('./CurtainGridDialog').then((m) => m.CurtainGridDialog), { title: 'Curtain wall grid' });
const WallProfileDialog = lazyPart(() => import('./WallProfileDialog').then((m) => m.WallProfileDialog), { title: 'Wall profile' });
const GateTypesDialog = lazyPart(() => import('./gates/GateTypesDialog').then((m) => m.GateTypesDialog), { title: 'Gate types' });
const WallTypesDialog = lazyPart(() => import('./WallTypesDialog').then((m) => m.WallTypesDialog), { title: 'Wall types' });
const JoineryDialog = lazyPart(() => import('./JoineryDialog').then((m) => m.JoineryDialog), { title: 'Doors and windows' });
const JoineryStylesDialog = lazyPart(() => import('./JoineryStylesDialog').then((m) => m.JoineryStylesDialog), { title: 'Door and window styles' });
const SlabTypesDialog = lazyPart(() => import('./SlabTypesDialog').then((m) => m.SlabTypesDialog), { title: 'Floor types' });
const RoofDialog = lazyPart(() => import('./RoofDialog').then((m) => m.RoofDialog), { title: 'Roof' });
const RoofCutoutDialog = lazyPart(() => import('./RoofCutoutDialog').then((m) => m.RoofCutoutDialog), { title: 'Roof cut-out' });
const BalconyDialog = lazyPart(() => import('./BalconyDialog').then((m) => m.BalconyDialog), { title: 'Balcony' });
const StairTypesDialog = lazyPart(() => import('./StairTypesDialog').then((m) => m.StairTypesDialog), { title: 'Stair types' });
const CurtainSystemDialog = lazyPart(() => import('./CurtainSystems').then((m) => m.CurtainSystemDialog), { title: 'Curtain systems' });
const CurtainWallDialog = lazyPart(() => import('./CurtainWallDialog').then((m) => m.CurtainWallDialog), { title: 'Curtain walls' });
const AreaSchemesDialog = lazyPart(() => import('./AreaSchemesDialog').then((m) => m.AreaSchemesDialog), { title: 'Area schemes' });
const BuildingSummaryDialog = lazyPart(() => import('./BuildingSummaryDialog').then((m) => m.BuildingSummaryDialog), { title: 'Building summary' });
const RoomColorsDialog = lazyPart(() => import('./RoomColorsDialog').then((m) => m.RoomColorsDialog), { title: 'Room colours' });
const OpeningDialog = lazyPart(() => import('./OpeningDialog').then((m) => m.OpeningDialog), { title: 'Wall opening' });
const RoomFinishesDialog = lazyPart(() => import('./RoomFinishes').then((m) => m.RoomFinishesDialog), { title: 'Room finishes' });
const RoomTagDialog = lazyPart(() => import('./RoomTagDialog').then((m) => m.RoomTagDialog), { title: 'Room tag' });
const WallFromSolidsDialog = lazyPart(() => import('./WallFromSolidsDialog').then((m) => m.WallFromSolidsDialog), { title: 'Make a layered wall from solids' });

/**
 * Make a layered wall from solids (forum topic 101): the selected solids, one per layer, made one wall of a type with
 * those layers (architecture.wallFromSolids, its preview first). WFS on the command line; the right-click offers it too.
 */
const wallFromSolids: ToolDef = {
  id: 'architecture.wallFromSolids', label: 'Wall from solids', icon: Layers3, shortcut: 'WFS',
  run: () => {
    if (!useUi.getState().selected.length) { notify('Select the solids that make the wall (its layers), then Wall from solids.'); return; }
    useUi.setState({ dialog: 'wallFromSolids' });
  },
};

/** A wall made of solids it keeps hidden (forum topic 101): how many, and Show the original solids. */
function OriginalSolidsSection({ node }: { node: NodeDto }) {
  const nodes = useSession((s) => s.nodes);
  const count = [...nodes.values()].filter((n) => n.props.supersededBy === node.id).length;
  if (!count) return null;
  return (
    <div className="field-line">
      <span className="muted small"><span>{count}</span> <span>solid(s) it was made of, kept hidden</span></span>
      <button type="button" className="btn small" onClick={() => void execute('architecture.showOriginalSolids', { id: node.id })}>Show the original solids</button>
    </div>
  );
}
const hidesSolids = (node: NodeDto) => [...useSession.getState().nodes.values()].some((n) => n.props.supersededBy === node.id);

/**
 * Create similar's type for a wall or a floor: its type, else No type with its own build-up's thickness and its core's material
 * (forum chat, Akani 18.12.2026); a wall or floor with no layers of its own, the project's type as before.
 */
function similarType(n: NodeDto, kind: NoTypeKind): string | null {
  const s = useSession.getState();
  const type = typeOf(s, n.id);
  if (type) return type.id;
  const layers = usedLayers(s, n.id);
  if (!layers.length) return null;
  const core = layers.find((l) => l.core) ?? layers.reduce((a, b) => (b.thickness > a.thickness ? b : a));
  setNoTypeLayer(kind, { thickness: layers.reduce((t, l) => t + l.thickness, 0), material: materialName(s, core.material) });
  return NO_TYPE;
}

/** What every wall the Wall tool draws now takes: the type picked, the line it is drawn on, its join style, top and lean. */
const wallArgs = (ctx: { storeyId: string }): Record<string, unknown> => {
  const prefs = useWallPrefs.getState();
  // Its type, or No type with the layer chosen in Tool Properties (forum chat, Akani 18.12.2026).
  return { storeyId: ctx.storeyId, joinStyle: prefs.joinStyle, ...wallLineArgs(prefs), ...typeArgs(useUi.getState().wallTypeId, 'wall'), ...wallTopArgs(), ...wallSlantArgs() };
};
const wall: ToolDef = chainTool({
  id: 'architecture.wall', label: 'Wall', icon: WallIcon, shortcut: 'WA', properties: newElement('IfcWallType', 'wallTypeId', 'wallTypes', 'wall'), typed: typedBy('IfcWallType', 'wallTypeId', 'wallTypes', WallThumb, true),
  line: async (a, b, ctx) => {
    await ctx.execute('architecture.addWall', { ...wallArgs(ctx), x1: a.x, y1: a.y, x2: b.x, y2: b.y });
  },
  // An arc is drawn on the chosen line too (GitHub #63): its axis concentric with it.
  arc: async (a, b, p, ctx) => {
    const prefs = useWallPrefs.getState();
    await ctx.execute('architecture.addWall', { storeyId: ctx.storeyId, x1: a.x, y1: a.y, x2: b.x, y2: b.y, x3: p.x, y3: p.y, joinStyle: prefs.joinStyle, ...wallLineArgs(prefs), ...typeArgs(useUi.getState().wallTypeId, 'wall'), ...wallTopArgs(), ...wallSlantArgs() });
  },
  // Rectangle, Circle, Ellipse, Spline, Pick line, Pick shape, Between two lines (GitHub #68): walls all round or along, one step.
  extra: wallShapes(wallArgs),
  more: () => <><WallLineOption /><WallPickOption /><WallTopOption /><WallSlantOption /><DimRefChoice /></>,
  // The wall's body beside the line drawn, on the side it will be built (decision 692).
  body: (path) => { const { bands, left } = newWallSection(); return wallGhost(path, bands, left); },
  // Space: the line on the other side (Revit's Spacebar), before the first click or between clicks.
  space: flipWallLine,
  spaceHint: () => {
    const prefs = useWallPrefs.getState();
    if (prefs.line === 'layer') return 'the other side';
    const next = mirrorLine(prefs.line, prefs.lineOffset);
    if (next && next.line !== prefs.line) return `the other side (${LINE_NAMES[next.line]})`;
    if (next && Math.abs(next.lineOffset - prefs.lineOffset) > 1e-9) return 'the other side';
    // The core's centre: Space mirrors the wall across it (forum topic 238).
    return drawsFlipped(prefs) ? 'flip the wall back (exterior on the right)' : 'flip the wall (exterior on the left)';
  },
});

/** In Pick line and Pick shape (GitHub #68): what becomes of the drafted shape once walled. */
function WallPickOption() {
  const mode = useChainMode('architecture.wall');
  return mode === 'pickLine' || mode === 'pickShape' ? <PickedSourceOption /> : null;
}

/** The lines' names, as the bar's list writes them. */
const LINE_NAMES: Record<WallLine, string> = { core: 'Core centre', coreExterior: 'Core, exterior face', coreInterior: 'Core, interior face', exterior: 'Exterior face', interior: 'Interior face', offset: 'Offset from the core centre', layer: 'Layer face' };

/** The faces between the current type's layers (in-app report #210): face i between layer i and layer i + 1, counted from the exterior. */
function layerFaces(): { i: number; label: string }[] {
  const s = useSession.getState();
  const wanted = useUi.getState().wallTypeId;
  // No type: one layer, no face between layers.
  if (wanted === NO_TYPE) return [];
  const type = (wanted ? s.nodes.get(wanted) : undefined) ?? ofClass(s, 'IfcWallType')[0];
  const layers = type ? typeLayers(s, type.id) : [];
  const name = (l: (typeof layers)[number]) => l.name ?? materialName(s, l.material);
  return layers.length > 1 ? layers.slice(0, -1).map((l, i) => ({ i: i + 1, label: `${name(l)} | ${name(layers[i + 1])}` })) : [];
}

/**
 * Space while the Wall tool is on (decision 692): the line drawn on goes to the other side of the wall. The core's centre has no
 * other side, so there Space mirrors the wall across it instead, as Revit's Spacebar does (forum topic 238): its exterior goes to
 * the left as drawn, the ghost shows it, and the walls drawn next are built so, until Space again.
 */
function flipWallLine(): void {
  const { line, lineOffset, lineLayer } = useWallPrefs.getState();
  // A layer face: the face as far from the interior (report #210).
  if (line === 'layer') {
    const n = newWallSection().bands.length;
    setWallLineLayer(Math.max(0, n - lineLayer));
    useToolTick.setState((t) => ({ n: t.n + 1 }));
    return;
  }
  const next = mirrorLine(line, lineOffset);
  if (!next || (next.line === line && Math.abs(next.lineOffset - lineOffset) < 1e-9)) toggleWallFlip();
  else {
    if (next.line !== line) setWallLine(next.line);
    if (next.lineOffset !== lineOffset) setWallLineOffset(next.lineOffset);
  }
  useToolTick.setState((t) => ({ n: t.n + 1 }));
}

/**
 * The line a wall is drawn on, chosen in the command line's bar while the Wall tool is on (decision 237): a face, or an offset
 * from the core's centre; with "Remember reference line" ticked the walls drawn keep it as their reference line, the one they
 * are snapped, moved and grown by (forum topic 159, decision 685). Unticked, the line only places them, as before.
 */
function WallLineOption() {
  const { line, lineOffset, lineLayer, remember, flipped } = useWallPrefs();
  useSession((s) => s.version);
  useUi((s) => s.wallTypeId);
  const faces = layerFaces();
  const value = line === 'layer' ? `layer:${lineLayer}` : line;
  return (
    <>
      <select className={`cad-layer${line !== 'core' ? ' on' : ''}`} value={value} data-testid="wall-line" title="The line you click: the core's centre (the axis), a face of the core, a finish face, a face between two layers, or an offset from the core's centre; the exterior is the wall's right as you draw"
        onChange={(e) => {
          const v = e.target.value;
          if (v.startsWith('layer:')) { setWallLineLayer(Number(v.slice(6))); setWallLine('layer'); } else setWallLine(v as WallLine);
          useToolTick.setState((t) => ({ n: t.n + 1 }));
        }}>
        <option value="core">Core centre</option>
        <option value="coreExterior">Core, exterior face</option>
        <option value="coreInterior">Core, interior face</option>
        <option value="exterior">Exterior face</option>
        <option value="interior">Interior face</option>
        {faces.map((f) => <option key={f.i} value={`layer:${f.i}`}>{`Layer face: ${f.label}`}</option>)}
        {line === 'layer' && !faces.some((f) => f.i === lineLayer) && <option value={`layer:${lineLayer}`}>Layer face</option>}
        <option value="offset">Offset from the core centre</option>
      </select>
      <button type="button" className={`btn small${spaceFlipped({ line, lineOffset, flipped }) ? ' on' : ''}`} data-action="wall-line-flip" aria-pressed={spaceFlipped({ line, lineOffset, flipped })} onClick={flipWallLine}
        title="Space: the same line on the other side of the wall (the exterior and interior faces swap, an offset changes sign); on the core centre, the wall mirrored across it (its exterior to the left). The wall's ghost shows where it will be built">Other side (Space)</button>
      <WallExteriorOption />
      {line === 'offset' && (
        <LengthField metres={lineOffset} testId="wall-line-offset" style={{ width: 80 }} title="How far the line you click lies from the core's centre: positive to the left as you draw, negative to the right (the exterior)"
          onCommit={(m) => { if (m != null) { setWallLineOffset(m); useToolTick.setState((t) => ({ n: t.n + 1 })); } }} />
      )}
      <label className={`cad-layer${remember ? ' on' : ''}`} title="The walls keep this line as their reference line: they are snapped and moved by it, and grow round it when their thickness or type changes. Unticked, the line only places them."
        style={{ display: 'inline-flex', alignItems: 'center', gap: 4, fontWeight: 600 }}>
        <input type="checkbox" data-testid="wall-remember-line" checked={remember} onChange={(e) => setRememberLine(e.target.checked)} />
        <span>Remember reference line</span>
      </label>
    </>
  );
}

/**
 * The side the walls' exterior goes as drawn (forum topic 598, audit P11): Right, Lapin's way (draw round a building anticlockwise),
 * or Left (clockwise), on whichever line they are drawn; Space on the core's centre changes it too. ★ Use for new keeps it with
 * the project (audit P13), so every session of it starts so.
 */
function WallExteriorOption() {
  const flipped = useWallPrefs((s) => s.flipped);
  const side = wallExterior({ flipped });
  return (
    <>
      <button type="button" className={`btn small${flipped ? ' on' : ''}`} data-action="wall-exterior" data-testid="wall-exterior" aria-pressed={flipped}
        title="The side of the wall its exterior goes as you draw: on your right (draw round a building anticlockwise) or on your left (clockwise). The ghost shows its layers that way round"
        onClick={() => { toggleWallFlip(); useToolTick.setState((t) => ({ n: t.n + 1 })); }}>{side === 'left' ? 'Exterior: left' : 'Exterior: right'}</button>
      <UseForNew field="wallExterior" value={side} builtin="right" compact testId="wall-exterior-use-for-new" />
    </>
  );
}

// The Wall tool's exterior side follows the project's (audit P13): Left when the project keeps it, from each project opened.
onToolDefault('wallExterior', follow<'right' | 'left'>(() => wallExterior(useWallPrefs.getState()), setWallExterior, 'right'));

/** The old Curved wall: the Wall tool, in Arc. */
const curvedWall: ToolDef = arcAlias({ id: 'architecture.curvedWall', label: 'Curved wall', icon: CurvedWallIcon, shortcut: 'WC' }, wall);
/** A curtain wall: two points (chained), or an arc (its start, its end, a point it passes through), of the type picked in the configurator, else the project's first. */
const curtainWall: ToolDef = chainTool({
  id: 'architecture.curtainWall', label: 'Curtain wall', icon: CurtainWallIcon, shortcut: 'CW', properties: newElement('IfcCurtainWallType', 'curtainTypeId', 'curtainWalls'), typed: typedBy('IfcCurtainWallType', 'curtainTypeId', 'curtainWalls'),
  // Drawn on the line chosen in the bar (decision 1174): its centre, a face or an offset; the wall keeps it.
  line: async (a, b, ctx) => {
    const typeId = useUi.getState().curtainTypeId;
    await ctx.execute('architecture.addCurtainWall', { storeyId: ctx.storeyId, x1: a.x, y1: a.y, x2: b.x, y2: b.y, ...curtainLineArgs(useCurtainLine.getState()), ...(typeId ? { typeId } : {}) });
  },
  arc: async (a, b, p, ctx) => {
    const typeId = useUi.getState().curtainTypeId;
    await ctx.execute('architecture.addCurtainWall', { storeyId: ctx.storeyId, x1: a.x, y1: a.y, x2: b.x, y2: b.y, x3: p.x, y3: p.y, ...curtainLineArgs(useCurtainLine.getState()), ...(typeId ? { typeId } : {}) });
  },
  more: () => <CurtainLineOption />,
  space: flipCurtainLine,
  spaceHint: () => 'the other side',
});

/** Space with the Curtain wall tool: the same line on the other side (the faces swap, an offset changes sign). */
function flipCurtainLine(): void {
  const next = otherSide(useCurtainLine.getState());
  setCurtainLine(next.line, next.offset);
  useToolTick.setState((t) => ({ n: t.n + 1 }));
}

/** The line a curtain wall is drawn on, in the command line's bar while the tool is on (decision 1174); the walls keep it. */
function CurtainLineOption() {
  const { line, offset } = useCurtainLine();
  return (
    <>
      <select className={`cad-layer${line !== 'centre' ? ' on' : ''}`} value={line} data-testid="curtain-line" title="The line you click: the curtain wall's centre, its exterior or interior face (the exterior is its right as you draw), or an offset; the curtain wall keeps it as its reference line"
        onChange={(e) => { setCurtainLine(e.target.value as CurtainLine); useToolTick.setState((t) => ({ n: t.n + 1 })); }}>
        <option value="centre">Centre</option>
        <option value="exteriorFace">Exterior face</option>
        <option value="interiorFace">Interior face</option>
        <option value="offset">Offset from the centre</option>
      </select>
      {line === 'offset' && (
        <LengthField metres={offset} testId="curtain-line-offset" style={{ width: 80 }} title="How far the line you click lies from the curtain wall's centre: positive to the left as you draw, negative to the right (the exterior)"
          onCommit={(m) => { if (m != null) { setCurtainLine('offset', m); useToolTick.setState((t) => ({ n: t.n + 1 })); } }} />
      )}
      <button type="button" className="btn small" data-action="curtain-line-flip" onClick={flipCurtainLine} title="Space: the same line on the other side (the faces swap, an offset changes sign)">Other side (Space)</button>
    </>
  );
}
/**
 * Curtain walls from the drafted lines, polylines, arcs and circles selected on a plan, in one click (forum topic 282): Convert
 * to… → Curtain walls, one per segment and one per arc, of the type picked in the configurator, on the plan's storey; the lines go.
 */
export async function curtainWallsFromLines(): Promise<void> {
  const { selectedDrafting, convertDrafting } = await import('../drafting/convert/convert');
  const chosen = await selectedDrafting('Select drafted lines, polylines or arcs on a plan first, then click Curtain walls from lines.');
  if (!chosen) return;
  const typeId = useUi.getState().curtainTypeId;
  const r = await convertDrafting(chosen.viewId, { ids: chosen.ids, converter: 'curtainWalls', options: typeId ? { typeId } : {} }, false);
  if ('error' in r) { notifyProblem(r.error); return; }
  notify(curtainWallsMadeMessage(r.ids.length, r.skipped ?? 0));
}
/** What Curtain walls from lines made, in words. */
export const curtainWallsMadeMessage = (made: number, skipped: number): string =>
  skipped ? `${made} curtain walls made from the lines, ${skipped} pieces under 100 mm left out.` : `${made} curtain walls made from the lines.`;
const curtainFromLines: ToolDef = { id: 'architecture.curtainFromLines', label: 'Curtain walls from lines', icon: Replace, run: () => void curtainWallsFromLines() };
const curtainTypes: ToolDef = { id: 'architecture.curtainTypes', label: 'Curtain walls', icon: Settings2, run: () => useUi.setState({ dialog: 'curtainWalls' }) };

/** The selected walls. */
const selectedWalls = () => {
  const nodes = useSession.getState().nodes;
  return useUi.getState().selected.filter((id) => nodes.get(id)?.type === 'IfcWall');
};

/** Two walls joined, carried on to where their axes meet however far apart (forum topic 249): a corner, or a T onto a wall's run. */
const joinPair = (a: string, b: string) => execute('architecture.joinWalls', { a, b, style: useWallPrefs.getState().joinStyle, extend: true });
const isWall = (id: string) => useSession.getState().nodes.get(id)?.type === 'IfcWall';
/**
 * JOINWALLS (JW): click a wall, then the wall to join it to, again and again until Enter or Esc. A wall already selected is
 * the first; two selected are joined at once. Walls that do not reach each other are carried on to their corner (forum topic 249).
 */
function joinWallsCommand(first?: string): Step {
  const firstStep = (): Step => ({
    prompt: 'Click the first wall (Enter to finish)', want: 'pick', hover: true, elementsFirst: isWall,
    hint: 'Join walls: click the first wall, then the wall to join it to · Enter finishes',
    pick: () => { cadLog('Click a wall.'); return firstStep(); },
    pickElement: (id) => (isWall(id) ? second(id) : (cadLog('Click a wall.'), firstStep())),
    element: (id) => (isWall(id) ? second(id) : (cadLog('Click a wall.'), firstStep())),
    enter: () => null,
  });
  const take = async (a: string, b: string): Promise<Step> => {
    if (!isWall(b)) { cadLog('Click a wall.'); return second(a); }
    if (b === a) { cadLog('Click another wall.'); return second(a); }
    await joinPair(a, b);
    return firstStep();
  };
  const second = (a: string): Step => ({
    prompt: 'Click the wall to join it to (Enter for another pair)', want: 'pick', hover: true, elementsFirst: isWall,
    hint: 'Click the wall to join it to: both are carried on to where they meet · Esc cancels',
    pick: () => { cadLog('Click a wall.'); return second(a); },
    pickElement: (b) => take(a, b),
    element: (b) => take(a, b),
    enter: () => firstStep(),
  });
  return first ? second(first) : firstStep();
}
// A wall in the halftone of Trim, Extend and Fillet (decision 1792): its two faces about the axis the engine's preview gives; a new
// one (a fillet's curved wall) takes the faces of the wall it is made like.
registerPreviewOutline('IfcWall', (n, like) => { const c = arcOf(n.props); if (!c) return null; const f = wallFaces(like ?? n); return [bandAbout(c, f.left, f.right)]; });

registerCommand({ names: ['JOINWALLS'], label: 'Join walls', start: () => {
  const walls = selectedWalls();
  return joinWallsCommand(walls.length === 1 ? walls[0] : undefined);
} });
const join: ToolDef = {
  id: 'architecture.join', label: 'Join walls', icon: Link2, shortcut: 'JW',
  run: () => {
    const walls = selectedWalls();
    if (walls.length === 2) { void joinPair(walls[0], walls[1]); return; }
    void startCommand('JOINWALLS');
  },
};
const restyle = (label: string, id: string, icon: ToolDef['icon'], args: Record<string, unknown>): ToolDef => ({
  id, label, icon,
  run: () => {
    const ids = selectedWalls();
    if (!ids.length) { notify('Select the walls whose corners to change.'); return; }
    void execute('architecture.restyleJoins', { ids, ...args });
  },
});
// Their buttons are core's Joins group now (core.mitre, butt, swap, on walls, beams and strip footings); the ids stay, off the ribbon.
const mitre = restyle('Mitre', 'architecture.mitre', Slash, { style: 'mitre' });
const butt = restyle('Butt', 'architecture.butt', CornerDownRight, { style: 'butt' });
const swap = restyle('Swap', 'architecture.swap', ArrowLeftRight, { swap: true });
/** Fillet and chamfer on walls and railings (a user's request): the command line's FILLET and CHAMFER, which take two walls, a railing's corner or two railings as well as drafted lines. */
const filletTool: ToolDef = { id: 'architecture.fillet', label: 'Fillet', icon: Spline, run: () => void startCommand('FILLET') };
const chamferTool: ToolDef = { id: 'architecture.chamfer', label: 'Chamfer', icon: CornerUpRight, run: () => void startCommand('CHAMFER') };
// The walls' Trim and Extend (forum #109) became Modify → Trim/Extend elements (audit 2026-11-15, §6): their ids stay, as aliases.
const trimTool: ToolDef = { id: 'architecture.trim', label: 'Trim/Extend elements', icon: Scissors, run: () => void startCommand('TRIMEXTEND') };
const extendTool: ToolDef = { id: 'architecture.extend', label: 'Trim/Extend elements', icon: ArrowRightToLine, run: () => void startCommand('TRIMEXTEND') };
/**
 * The project's join capture distance (forum topic 366, decision 1076): how near a wall's end must come to another wall's body to
 * be joined. A new project has 20 mm; one made before has none and keeps taking ends within twice the thicker wall's thickness.
 */
export async function setJoinCaptureDistance(): Promise<void> {
  const project = [...useSession.getState().nodes.values()].find((n) => n.type === 'IfcProject');
  const now = typeof project?.props.joinCapture === 'number' ? project.props.joinCapture : null;
  if (now == null) notify('This project joins an end within twice the thicker wall\'s thickness of a corner, as projects made before did. A distance set here joins ends only where they touch a wall, or come that near.');
  const v = await askLength('Join capture distance', 'An end joins a wall it touches or comes within', now ?? 0.02);
  if (v == null || v < 0) return;
  await execute('element.setJoinCapture', { project: v });
}
const joinCapture: ToolDef = { id: 'architecture.joinCapture', label: 'Join capture distance…', icon: Magnet, run: () => void setJoinCaptureDistance() };
const mitreNew: ToolDef = {
  id: 'architecture.mitreNew', label: 'Mitre new corners', icon: Slash,
  run: () => {
    const next = useWallPrefs.getState().joinStyle === 'mitre' ? 'butt' : 'mitre';
    setJoinStyle(next);
    notify(next === 'mitre' ? 'New corners are mitred.' : 'New corners are butt: one wall runs through.');
  },
};

/**
 * A wall's ends, to drag (a joined corner moves with it), its arc's middle on
 * a curved one, and a flip arrow on its exterior face (its right one, the left
 * once flipped) that swaps its faces.
 */
/** A wall's or floor's grips: its layers' edges in "Edit layers" (forum topic 89), else its own. */
const withLayers = (own: (node: NodeDto, view?: GripView) => Grip[]) => (node: NodeDto, view?: GripView): Grip[] => {
  const data = editingLayersOf(node);
  return data ? [...layerGrips(node, data, view), ...(node.type === 'IfcWall' ? wallHeightGrip(node, view) : [])] : own(node, view);
};

function wallGrips(node: NodeDto, view?: GripView): Grip[] {
  const c = arcOf(node.props);
  if (!c) return [];
  // In an elevation or section that sees it square on: its top's points and edges (forum topic 392, decision 1219).
  if (view?.frame && (view.frame.up[2] ?? 0) > 0.5) {
    const h = wallHeights(node);
    const pf = profileFrame(node, h.base, h.height);
    return pf ? profileGrips2d(pf, view, (by) => wallTopStep(node, by)) : [];
  }
  const flipped = usageOf(useSession.getState(), node.id)?.negative ?? false;
  // A wall that keeps a reference line (decision 685) is dragged by it: its grips on that line, the axis following at its distance.
  const ref = referenceArc(node.props);
  const update = (s: Vec2, e: Vec2, rise: number) => {
    const axis = ref ? axisFromReference({ a: s, b: e, rise }, ref.left) : { a: s, b: e, rise };
    return { command: 'architecture.updateWall', args: { id: node.id, x1: axis.a.x, y1: axis.a.y, x2: axis.b.x, y2: axis.b.y, arc: axis.rise, detachJoinedEnds: true } };
  };
  // The axis end a grip on the reference line stands for (the grip is on the axis when the wall keeps none).
  const line = ref?.arc ?? c;
  const axisAt = (end: 'start' | 'end', at: Vec2): Vec2 => {
    if (!ref) return at;
    const axis = axisFromReference(end === 'start' ? { a: at, b: line.b, rise: 0 } : { a: line.a, b: at, rise: 0 }, ref.left);
    return end === 'start' ? axis.a : axis.b;
  };
  const ends = Math.abs(c.rise) > 1e-6 ? pathGrips(line, update) : withJoinTargets(node.id, pathGrips(line, update), axisAt);
  // One grip at each L corner it makes, where the two walls' reference lines meet (forum topic 366, decision 1077); only where that is
  // not already an end grip (walls without reference lines have their corner grip there).
  const s = useSession.getState();
  const corners = wallCorners(s.nodes, s.relations, node.id)
    .filter((k) => [line.a, line.b].every((p) => Math.hypot(p.x - k.at.x, p.y - k.at.y) > 1e-6))
    .map((k, i): Grip => ({ key: `corner${i}`, kind: 'vertex', at: k.at, stretch: false, title: 'Corner: drag it, both walls follow', step: (to) => cornerStep(k, to) }));
  return [
    ...corners,
    // Insert new node on the edge palette splits the wall there (forum topic 375).
    ...withSplit(withWallCorners(node, line, withAutoJoinMenus(node.id, node.props, ends)), node.id),
    flipAcross(c, flipped ? 1 : -1, 'Flip: swap the wall\'s faces (its exterior goes to the other side)', () => ({ command: 'architecture.flipWall', args: { ids: sameKind(node) } })),
    // In-app report #307 (decision 3340): each free end's cut line, dragged round the end to bevel it.
    ...endAngleGrips(node.id, c, node.props, wallFaces(node), (end) => !endJoined(node.id, c, end, s.nodes, s.relations.values(),
      (n) => { const f = wallFaces(n); return f.left - f.right; }, (n) => (n.type === 'IfcWall' ? arcOf(n.props) : null))),
  ];
}
/**
 * A wall's end joined to another wall at a corner (their ends there): its grip's right-click offers "Fillet corner…" and
 * "Chamfer corner…", the two walls trimmed to a curved (or straight) wall between them (architecture.filletWalls, one undo
 * step); offered disabled when either is curved.
 */
export function withWallCorners(node: NodeDto, c: Arc, grips: Grip[]): Grip[] {
  const s = useSession.getState();
  const joined: { id: string; a: Vec2; b: Vec2; curved: boolean }[] = [];
  for (const r of s.relations.values()) {
    if (r.class !== 'IfcRelConnectsPathElements' || (r.relating !== node.id && !r.related.includes(node.id))) continue;
    const other = s.nodes.get(r.relating === node.id ? r.related[0] : r.relating);
    const oc = other?.type === 'IfcWall' ? arcOf(other.props) : null;
    if (other && oc) joined.push({ id: other.id, a: oc.a, b: oc.b, curved: Math.abs(oc.rise) > 1e-6 });
  }
  const at = (end: Vec2) => {
    let best: { id: string; curved: boolean; d: number } | null = null;
    for (const j of joined) {
      const d = Math.min(Math.hypot(j.a.x - end.x, j.a.y - end.y), Math.hypot(j.b.x - end.x, j.b.y - end.y));
      if (d < 1 && (!best || d < best.d)) best = { id: j.id, curved: j.curved, d };
    }
    return best;
  };
  return grips.map((g) => {
    if (g.key !== 'start' && g.key !== 'end') return g;
    const other = at(g.key === 'start' ? c.a : c.b);
    if (!other) return g;
    return {
      ...g,
      corner: {
        straight: !other.curved && Math.abs(c.rise) <= 1e-6,
        fillet: (radius: number) => ({ command: 'architecture.filletWalls', args: { a: node.id, b: other.id, radius } }),
        chamfer: (distance: number) => ({ command: 'architecture.chamferWalls', args: { a: node.id, b: other.id, distance } }),
      },
    };
  });
}
const pathRefs = (node: NodeDto): RefLine[] => { const c = arcOf(node.props); return c ? [pathRef(c)] : []; };
/** A wall's axis with the way it was drawn and its faces, R and L, as the Wall types dialog's legend shows them (report #79). */
const wallRefs = (node: NodeDto): RefLine[] => {
  const ref = referenceArc(node.props);
  // And the reference line it keeps (decision 685), drawn solid beside the dashed axis.
  return [...pathRefs(node).map((r) => ({ ...r, faces: true })), ...(ref ? [{ ...pathRef(ref.arc), kind: 'reference' as const }] : [])];
};

/**
 * A door or window: dragged along its wall by its middle, widened by either
 * jamb (its own size, forum topic 140), and four flip arrows round it: along
 * the wall the hand (hinges on the other side), across it the side (opening
 * to the other face).
 */
function joineryGrips(node: NodeDto): Grip[] {
  const s = useSession.getState();
  // A corner window's leg (forum topic 677): its far jamb alone; it stays at its corner, its exterior the corner's outside.
  if (cornerOf(node)) return cornerLegGrips(node);
  const opening = relatingOf(s, node.id, 'IfcRelFillsElement');
  const wall = opening ? relatingOf(s, opening.id, 'IfcRelVoidsElement') : null;
  const c = wall ? arcOf(wall.props) : null;
  if (!opening || !c) return [];
  const f = frameAt(c, num(opening, 'along'));
  // With several selected, an arrow flips them all (#74).
  const hand = () => ({ command: 'architecture.flipJoinery', args: { ids: sameKind(node, ['IfcDoor', 'IfcWindow']), axis: 'x' } });
  const side = () => ({ command: 'architecture.flipJoinery', args: { ids: sameKind(node, ['IfcDoor', 'IfcWindow']), axis: 'y' } });
  const arrow = (key: string, d: { x: number; y: number }, title: string, click: () => { command: string; args: Record<string, unknown> }): Grip =>
    ({ key, kind: 'flip', at: f.at, dir: d, title, click });
  return [
    { key: 'along', kind: 'centre', at: f.at, title: 'Drag along the wall', step: (to) => ({ command: 'architecture.moveOpening', args: { id: opening.id, along: project(c, to) } }),
      constrain: alongConstrain(wall!.id, c, joinerySize(node.props, typeOf(s, node.id)?.props.spec as { width?: number } | undefined).width) },
    arrow('hand+', f.along, 'Flip the hand: hinges on the other side', hand),
    arrow('hand-', { x: -f.along.x, y: -f.along.y }, 'Flip the hand: hinges on the other side', hand),
    arrow('side+', f.left, 'Flip the side: opens to the other face', side),
    arrow('side-', { x: -f.left.x, y: -f.left.y }, 'Flip the side: opens to the other face', side),
    ...joineryJambGrips(opening.id, c, num(opening, 'along'), joinerySize(node.props, typeOf(s, node.id)?.props.spec as { width?: number } | undefined).width),
  ];
}

/** An opening: a floor's by its outline; a bare wall opening along its wall and by its jambs, as a window (decision 312). */
function openingGrips(node: NodeDto): Grip[] {
  if (node.props.contour) return contourGrips('architecture.updateSlabOpening')(node);
  if (!isWallOpening(node)) return [];
  const wall = relatingOf(useSession.getState(), node.id, 'IfcRelVoidsElement');
  const c = wall ? arcOf(wall.props) : null;
  return c && wall ? wallOpeningGrips(node.id, c, num(node, 'along'), num(node, 'width'), wall.id) : [];
}

/**
 * A curtain wall: its ends, its middle, its arc, on the reference line it keeps (decision 1174; the axis following at its distance),
 * a flip arrow (out of the building to the other side), and once its grid is unlocked a grip on each grid line (decision 1175).
 */
function curtainGrips(node: NodeDto, view?: GripView): Grip[] {
  const c = arcOf(node.props);
  if (!c) return [];
  const ref = referenceArc(node.props);
  const update = (s: Vec2, e: Vec2, rise: number) => {
    const axis = ref ? axisFromReference({ a: s, b: e, rise }, ref.left) : { a: s, b: e, rise };
    return { command: 'architecture.updateCurtainWall', args: { id: node.id, x1: axis.a.x, y1: axis.a.y, x2: axis.b.x, y2: axis.b.y, arc: axis.rise } };
  };
  const flipped = node.props.flipped === true;
  return [
    ...pathGrips(ref?.arc ?? c, update),
    flipAcross(c, flipped ? 1 : -1, 'Flip: out of the building to the other side', () => ({ command: 'architecture.flipCurtainWall', args: { ids: sameKind(node) } })),
    ...curtainGridGrips(node, c, curtainBase(node, useSession.getState().nodes), view),
  ];
}
/** A curtain wall's axis, and the reference line it keeps beside it (decision 1174). */
const curtainRefs = (node: NodeDto): RefLine[] => {
  const ref = referenceArc(node.props);
  return [...pathRefs(node), ...(ref ? [{ ...pathRef(ref.arc), kind: 'reference' as const }] : [])];
};
/**
 * A slab, floor opening, ceiling or roof: its outline's vertices and edges (a roof's edge rules follow its edges). Their
 * edges may be arcs and their corners rounded or cut (forum topic 97, stage 2; forum topic 160 for roofs).
 */
function contourGrips(command: string, withEdges = false) {
  return (node: NodeDto): Grip[] => {
    const pts = fromPairs(node.props.contour);
    if (pts.length < 3) return [];
    const edges = withEdges && Array.isArray(node.props.edges) && node.props.edges.length === pts.length ? (node.props.edges as unknown[]) : undefined;
    const curved = !node.props.stairId;
    const arcs = curved ? arcsOf(node.props.arcs, pts.length) : undefined;
    const outline = outlineGrips({ pts, edges, arcs }, (o) => ({ command, args: { id: node.id, points: toPairs(o.pts), ...(o.edges ? { edges: o.edges } : {}), ...(curved ? { arcs: o.arcs ?? o.pts.map(() => 0) } : {}) } }),
      curved ? {
        fillet: (index, radius) => ({ command: 'architecture.roundCorner', args: { id: node.id, index, radius } }),
        chamfer: (index, distance) => ({ command: 'architecture.chamferCorner', args: { id: node.id, index, distance } }),
      } : undefined);
    // Elliptical edges go to "Offset outline" (audit S4): the curve at the distance from an ellipse, laid in chords by the engine.
    // A floor's or a ceiling's own holes (audit S4).
    return [...withEllipses(outline, node.props.ellipses, pts.length),
      ...holeGrips(node.id, node.props.holes, node.props.holeArcs, (holes, holeArcs) => ({ command, args: { id: node.id, holes, holeArcs } }), 'architecture', node.props.holeEllipses)];
  };
}
/**
 * A roof: its outline, and each roof window's and dormer's grips (decisions 251 and 280): the middle moves it, a window's
 * edges and corners and a dormer's sides resize it on its slope (refused where it would not fit); Ctrl/⌘-click, Delete
 * over a grip or its right-click menu takes it out.
 */
/** A ceiling: its outline, and its grid's origin and turn (report 184, decision 1271). */
const ceilingGrips = (node: NodeDto): Grip[] => [...contourGrips('architecture.updateCeiling')(node), ...ceilingGridGrips(node, gridSpecOf(typeOf(useSession.getState(), node.id)))];
const roofGrips = (node: NodeDto): Grip[] => [...contourGrips('architecture.updateRoof', true)(node), ...roofSlopeGrips(node), ...roofOverhangGrips(node), ...roofOpeningGrips(node)];
const contourRefs = (node: NodeDto): RefLine[] => {
  const pts = fromPairs(node.props.contour);
  if (pts.length < 3) return [];
  // Elliptical edges (audit S4) along their ellipses.
  const ellipses = Array.isArray(node.props.ellipses) && node.props.ellipses.length === pts.length ? (node.props.ellipses as (EllipseEdgeJson | null)[]) : undefined;
  const outer: RefLine = ellipses ? { points: loopOf({ pts, arcs: arcsOf(node.props.arcs, pts.length), ellipses }), closed: true, kind: 'outline' } : outlineRef(pts, arcsOf(node.props.arcs, pts.length));
  // Holes with elliptical edges (audit §18 leftovers) along their ellipses too.
  const holeEllipses = Array.isArray(node.props.holeEllipses) ? (node.props.holeEllipses as unknown[]) : [];
  const holes = holeRefs(node.props.holes, node.props.holeArcs).map((ref, k) => {
    const el = holeEllipses[k];
    const corners = Array.isArray(node.props.holes) ? fromPairs((node.props.holes as unknown[])[k]) : [];
    return Array.isArray(el) && el.length === corners.length && corners.length >= 3
      ? { ...ref, points: loopOf({ pts: corners, arcs: arcsOf(Array.isArray(node.props.holeArcs) ? (node.props.holeArcs as unknown[])[k] : undefined, corners.length), ellipses: el as (EllipseEdgeJson | null)[] }) }
      : ref;
  });
  return [outer, ...holes];
};

/**
 * The Attach tools' ghost in 3D (docs/plan-attach-to.md §4.3): the selected elements of these classes with their end on the
 * element under the cursor, as `element.attachPreview` builds it (nothing written); none when nothing selected would attach.
 */
export function attachGhost(classes: string[], end: 'top' | 'bottom', entity: NodeDto): { query: string; args: Record<string, unknown> } | null {
  const nodes = useSession.getState().nodes;
  const ids = useUi.getState().selected.filter((id) => id !== entity.id && classes.includes(nodes.get(id)?.type ?? ''));
  return ids.length ? { query: 'element.attachPreview', args: { ids, end, targets: [entity.id] } } : null;
}

/**
 * The selected walls rise to the underside of the element clicked, from any
 * storey, cut along it: a roof by its slopes, and any other body (a Studio
 * solid, a slab, a beam, an element imported from IFC) by its underside.
 */
const attachRoof: ToolDef = {
  id: 'architecture.attachRoof', label: 'Attach to roof', icon: AttachRoofIcon, shortcut: 'AR',
  gesture: {
    kind: 'pick', types: ['IfcRoof', 'IfcSlab', 'IfcBeam', 'IfcBuildingElementProxy', 'IfcCovering', 'IfcPlate', 'IfcMember', 'IfcBuildingElementPart', 'IfcStair', 'IfcRamp', 'IfcFooting', 'IfcColumn', 'IfcRailing'],
    // In 3D, the walls' new tops under the element the cursor is over, as the engine would build them.
    hover3d: (entity) => attachGhost(['IfcWall', 'IfcCurtainWall'], 'top', entity),
  },
  complete: async ({ entity }) => {
    const ids = useUi.getState().selected.filter((id) => ['IfcWall', 'IfcCurtainWall'].includes(useSession.getState().nodes.get(id)?.type ?? ''));
    if (!entity) return;
    if (!ids.length) { notify('Select the walls first, then click the roof, or any body over them, they go up to.'); return; }
    await execute('architecture.attachToRoof', { ids, roofIds: [entity.id] });
    if (useSession.getState().error) return;
    notify(entity.type === 'IfcRoof' ? `${ids.length} wall(s) attached to the roof.` : `${ids.length} wall(s) rise to the underside of ${entity.name}.`);
  },
};
/** The selected walls keep their own height, whatever roof is over them. */
const detachRoof: ToolDef = {
  id: 'architecture.detachRoof', label: 'Detach from roof', icon: DetachRoofIcon,
  run: () => {
    const ids = useUi.getState().selected.filter((id) => ['IfcWall', 'IfcCurtainWall'].includes(useSession.getState().nodes.get(id)?.type ?? ''));
    if (!ids.length) { notify('Select the walls to detach from the roof.'); return; }
    void execute('architecture.detachFromRoof', { ids }).then(() => { if (!useSession.getState().error) notify(`${ids.length} wall(s) keep their own height.`); });
  },
};
/**
 * The selected walls stand on the element clicked (GitHub #34, decision 1351): a floor, a beam, a footing, a stair, a roof, the
 * terrain, another wall, any body under them; they go down to its top face where it is under their base and are cut by it where
 * it rises into them, and follow it when it changes. Each element clicked is added to what they already stand on (a stepped footing
 * in pieces); Detach bottom lets them all go.
 */
const BOTTOM_TARGETS = ['IfcSlab', 'IfcBeam', 'IfcFooting', 'IfcStair', 'IfcRamp', 'IfcRoof', 'IfcWall', 'IfcGeographicElement', 'IfcBuildingElementProxy', 'IfcCovering', 'IfcPlate', 'IfcMember', 'IfcBuildingElementPart', 'IfcColumn', 'IfcRailing'];
const attachBottom: ToolDef = {
  id: 'architecture.attachBottom', label: 'Attach bottom', icon: ArrowDownToLine, shortcut: 'AB',
  // In 3D, the walls' new bottoms on the element the cursor is over (as if they stood on it alone), as the engine would build them.
  gesture: { kind: 'pick', types: BOTTOM_TARGETS, hover3d: (entity) => attachGhost(['IfcWall'], 'bottom', entity) },
  complete: async ({ entity }) => {
    const ids = useUi.getState().selected.filter((id) => useSession.getState().nodes.get(id)?.type === 'IfcWall' && id !== entity?.id);
    if (!entity) return;
    if (!ids.length) { notify('Select the walls first, then click the floor, footing or body they stand on.'); return; }
    await execute('element.attachTo', { ids, end: 'bottom', targets: [entity.id], add: true });
    if (useSession.getState().error) return;
    notify(`${ids.length} wall(s) stand on ${entity.name}.`);
  },
};
/** The selected walls stand on their own base again. */
const detachBottom: ToolDef = {
  id: 'architecture.detachBottom', label: 'Detach bottom', icon: Unlink,
  run: () => {
    const ids = useUi.getState().selected.filter((id) => useSession.getState().nodes.get(id)?.type === 'IfcWall');
    if (!ids.length) { notify('Select the walls whose bottom to detach.'); return; }
    void execute('element.detach', { ids, end: 'bottom' }).then(() => { if (!useSession.getState().error) notify(`${ids.length} wall(s) stand on their own base.`); });
  },
};
const wallTypes: ToolDef = { id: 'architecture.wallTypes', label: 'Wall types', icon: WallTypesIcon, run: () => useUi.setState({ dialog: 'wallTypes' }) };
/** The command line's bar while a door or window is being placed. */
function FillPlacingHint() {
  const flipped = useFillHand((s) => s.flipped);
  return <button type="button" className="btn small" data-action="fill-hand" aria-pressed={flipped} title="The side of the wall the cursor is on is the side it opens to" onClick={flipFillHand}>{flipped ? 'Other hand (Space)' : 'Hand (Space)'}</button>;
}
/** The door or window type a tool places: the one chosen (`wanted`, in the configurator), else the project's first. */
function resolveFillType(kind: 'door' | 'window') {
  const s = useSession.getState();
  const wanted = (kind === 'door' ? useUi.getState().doorTypeId : useUi.getState().windowTypeId) ?? null;
  const type = (wanted ? s.nodes.get(wanted) : undefined) ?? ofClass(s, kind === 'door' ? 'IfcDoorType' : 'IfcWindowType')[0];
  return { wanted, type, s };
}
/** A door's or window's width: its type's, else a default. */
const fillWidth = (kind: 'door' | 'window', type: { props: Record<string, unknown> } | undefined): number =>
  (type?.props.spec as { width?: number } | undefined)?.width ?? (kind === 'door' ? 0.9 : 1.2);
/** How far along the wall the opening's centre lies from the cursor: the anchor edge is at the cursor. */
function fillShift(kind: 'door' | 'window', wall: { props: Record<string, unknown> }, at: Vec2, width: number): number {
  const arc = arcOf(wall.props);
  return arc ? alongShift(arc, project(arc, at), width, anchorFor(`architecture.${kind}`).h) : 0;
}
/** The cursor's point moved to the opening's centre (its anchor at the cursor). */
function anchoredAt(kind: 'door' | 'window', wall: { props: Record<string, unknown> }, at: Vec2, width: number): Vec2 {
  const arc = arcOf(wall.props);
  return arc ? shiftedAlong(arc, at, fillShift(kind, wall, at, width)) : at;
}
/** A door or window: click a wall where it goes (the type: the one picked in the configurator, else the project's first). */
const fillTool = (kind: 'door' | 'window', label: string, icon: ToolDef['icon'], shortcut: string): ToolDef => ({
  id: `architecture.${kind}`, label, icon, shortcut,
  properties: kind === 'door' ? newElement('IfcDoorType', 'doorTypeId', 'joinery') : newElement('IfcWindowType', 'windowTypeId', 'joinery'),
  typed: kind === 'door' ? typedBy('IfcDoorType', 'doorTypeId', 'joinery', JoineryThumb) : typedBy('IfcWindowType', 'windowTypeId', 'joinery', JoineryThumb),
  // Space: the other hand; the side of the wall the cursor is on: the side it opens to, shown before the click.
  space: flipFillHand,
  // The opening's edge at the cursor (forum topic 226): its left edge, centre or right edge, as the selector or F4 has it.
  anchor: 'along',
  options: () => <><FillPlacingHint /><AnchorPicker tool={`architecture.${kind}`} kind="along" /></>,
  gesture: {
    kind: 'pick', types: ['IfcWall'], reach: 40,
    // What a module that drives a wall is asked, as the cursor moves: whether this fits there.
    placing: (wall, at) => {
      const { type } = resolveFillType(kind);
      const width = fillWidth(kind, type);
      return { kind, width, typeId: type?.id ?? null, shift: fillShift(kind, wall, at, width) };
    },
    ghost: (wall, at0) => {
      const { type, s } = resolveFillType(kind);
      const at = anchoredAt(kind, wall, at0, fillWidth(kind, type));
      const spec = type?.props.spec as { width?: number; columns?: number[]; panels?: PanelLike[] } | undefined;
      const shape = spec?.width ? { width: spec.width, columns: spec.columns, panels: spec.panels }
        : kind === 'door' ? { width: 0.9, panels: [{ operation: 'swing-left' }] } : { width: 1.2, panels: [{ operation: 'fixed' }] };
      const wallType = typeOf(s, wall.id);
      const thickness = (wallType ? typeLayers(s, wallType.id) : []).reduce((a, l) => a + l.thickness, 0) || 0.25;
      return fillGhost(wall.props, at, thickness, shape, useFillHand.getState().flipped);
    },
  },
  complete: async ({ points: [p0], entity }, ctx) => {
    if (!entity) return;
    const typeId = resolveFillType(kind).wanted;
    // The cursor stands at the opening's anchor; it is put where its centre goes (forum topic 226).
    const p = anchoredAt(kind, entity, p0, fillWidth(kind, resolveFillType(kind).type));
    await ctx.execute(kind === 'door' ? 'architecture.addDoor' : 'architecture.addWindow', {
      wallId: entity.id, x: p.x, y: p.y, ...fillFlips(arcOf(entity.props), p, useFillHand.getState().flipped), ...(typeId ? { typeId } : {}),
    });
  },
});
const doorPart = fillTool('door', 'Door', DoorIcon, 'DR');
const windowPart = fillTool('window', 'Window', WindowIcon, 'WN');
/**
 * A bay, bow or box window (report #60): click a wall. The type picked in the configurator when it projects, else the
 * project's first that does, else one made from Lapin's first bay style (a 45° bay).
 */
const bayWindowPart: ToolDef = {
  id: 'architecture.bayWindow', label: 'Bay window', icon: WindowIcon, shortcut: 'BW',
  gesture: { kind: 'pick', types: ['IfcWall'] },
  complete: async ({ points: [p], entity }, ctx) => {
    if (!entity) return;
    const s = useSession.getState();
    const projects = (id?: string | null) => { const n = id ? s.nodes.get(id) : undefined; return n?.type === 'IfcWindowType' && Boolean((n.props.spec as { bay?: unknown } | undefined)?.bay); };
    const picked = useUi.getState().windowTypeId;
    let typeId = projects(picked) ? picked : [...s.nodes.values()].find((n) => projects(n.id))?.id ?? null;
    if (!typeId) {
      const style = (s.info?.catalogs['architecture.bayStyles'] as unknown as { spec: unknown }[] | undefined)?.[0];
      if (!style) return;
      const r = (await ctx.execute('architecture.createJoineryType', { spec: style.spec })) as { id?: string } | null;
      typeId = r?.id ?? null;
    }
    if (!typeId) return;
    useUi.setState({ windowTypeId: typeId });
    await ctx.execute('architecture.addWindow', { wallId: entity.id, x: p.x, y: p.y, typeId });
  },
};
const joineryTypes: ToolDef = { id: 'architecture.joineryTypes', label: 'Doors & windows', icon: Settings2, run: () => useUi.setState({ dialog: 'joinery' }) };
/** The door and window type manager (forum topic 313, decision 943): classification and plan symbols by level of development. */
const joineryStyles: ToolDef = { id: 'architecture.joineryStyles', label: 'Door & window styles', icon: Settings2, run: () => useUi.setState({ dialog: 'joineryStyles' }) };
/**
 * A floor: click its corners, then the first one again (or Enter); its bar draws it as a rectangle, a circle, a polygon whose
 * edges may be arcs (Space), or inside the walls clicked in (forum topic 97).
 */
const slab: ToolDef = {
  id: 'architecture.slab', label: 'Floor', icon: SlabIcon, shortcut: 'SB', properties: newElement('IfcSlabType', 'slabTypeId', 'slabTypes', 'slab'), typed: typedBy('IfcSlabType', 'slabTypeId', 'slabTypes', SlabThumb, true),
  gesture: { kind: 'polygon', shapes: true },
  options: FloorShapeBar,
  space: toggleOutlineArcs,
  complete: async ({ points, arcs, ellipses }, ctx) => {
    const where = points.length === 1 ? { x: points[0].x, y: points[0].y } : { points: points.map((p) => [p.x, p.y]), ...(arcs ? { arcs } : {}), ...(ellipses ? { ellipses } : {}) };
    // Its type, or No type with the layer chosen in Tool Properties (forum chat, Akani 18.12.2026).
    await ctx.execute('architecture.addSlab', { storeyId: ctx.storeyId, ...where, ...typeArgs(useUi.getState().slabTypeId, 'slab') });
  },
};
/** A roof: click the wall line's corners, then the first one again (or Enter); it sits on the storey's top, in the style picked. */
const roof: ToolDef = {
  id: 'architecture.roof', label: 'Roof', icon: RoofIcon, shortcut: 'RF',
  gesture: { kind: 'polygon' },
  complete: async ({ points }, ctx) => {
    const style = useUi.getState().roofStyle;
    await ctx.execute('architecture.addRoof', { storeyId: ctx.storeyId, points: points.map((p) => [p.x, p.y]), ...(style ? { style } : {}) });
  },
};
/** An opening through a floor (a stairwell, a shaft): its outline, inside the floor. */
const slabOpeningPart: ToolDef = {
  id: 'architecture.slabOpening', label: 'Floor opening', icon: SlabOpeningIcon, shortcut: 'SH',
  gesture: { kind: 'polygon', shapes: true },
  options: EllipseShapeBar,
  space: toggleOutlineArcs,
  complete: async ({ points, arcs, ellipses }, ctx) => {
    if (points.length < 3) return;
    await ctx.execute('architecture.addSlabOpening', { storeyId: ctx.storeyId, points: points.map((p) => [p.x, p.y]), ...(arcs ? { arcs } : {}), ...(ellipses ? { ellipses } : {}) });
  },
};
/**
 * A hole in a floor's or a ceiling's own outline (audit S4): its outline drawn inside it (the floor or ceiling selected, else the
 * floor, then the ceiling, that holds it); part of the element, edited with its grips, not an opening of its own.
 */
const outlineHolePart: ToolDef = {
  id: 'architecture.outlineHole', label: 'Hole in the outline', icon: SlabOpeningIcon,
  gesture: { kind: 'polygon', shapes: true },
  // Its edges may run along an ellipse (audit §18 leftovers): the Ellipse source too.
  options: EllipseShapeBar,
  space: toggleOutlineArcs,
  complete: async ({ points, arcs, ellipses }, ctx) => {
    if (points.length < 3) return;
    const { selected } = useUi.getState();
    const host = selected.length === 1 ? useSession.getState().nodes.get(selected[0]) : undefined;
    const id = host && (host.type === 'IfcSlab' || host.type === 'LapinCeiling' || host.type === CURTAIN_SYSTEM) ? host.id : undefined;
    await ctx.execute('architecture.addOutlineHole', { storeyId: ctx.storeyId, points: points.map((p) => [p.x, p.y]), ...(arcs ? { arcs } : {}), ...(ellipses ? { ellipses } : {}), ...(id ? { id } : {}) });
  },
};
/**
 * Join roofs (in-app report #366, decision 4314): the selected roof is trimmed to the roof clicked, its main roof, where they
 * meet, whatever the automatic pick would say; one undo step. The roof's Properties give the pick back (Automatic).
 */
const joinRoofs: ToolDef = {
  id: 'architecture.joinRoofs', label: 'Join roofs', icon: AttachRoofIcon,
  gesture: { kind: 'pick', types: ['IfcRoof'] },
  complete: async ({ entity }) => {
    const roof = useUi.getState().selected.map((id) => useSession.getState().nodes.get(id)).find((n) => n?.type === 'IfcRoof' && n.id !== entity?.id);
    if (!entity) return;
    if (!roof) { notify('Select the roof to trim first, then click the main roof it meets.'); return; }
    await execute('architecture.joinRoofs', { roofId: roof.id, mainId: entity.id });
    if (useSession.getState().error) return;
    notify('Joined: the selected roof is trimmed to the roof clicked where they meet.');
  },
};
/** The roof configurator, on the roof selected (decision 231). */
const roofConfigurator: ToolDef = {
  id: 'architecture.roofConfigurator', label: 'Roof configurator', icon: Settings2,
  run: () => {
    const { selected } = useUi.getState();
    const roof = selected.map((id) => useSession.getState().nodes.get(id)).find((n) => n?.type === 'IfcRoof');
    if (!roof) { notify('Select a roof first, then open the roof configurator.'); return; }
    useUi.setState({ dialog: 'roof', roofId: roof.id });
  },
};

/** A roof window, or a dormer: a click on a slope of a roof (refused where it does not fit). */
const roofOpening = (kind: 'window' | 'dormer'): ToolDef => ({
  id: `architecture.roof${kind === 'window' ? 'Window' : 'Dormer'}`, label: kind === 'window' ? 'Roof window' : 'Dormer', icon: kind === 'window' ? RoofWindowIcon : DormerIcon,
  gesture: { kind: 'point' },
  complete: async ({ points: [p] }, ctx) => { await ctx.execute('architecture.addRoofOpening', { kind, x: p.x, y: p.y }); },
});
/**
 * A roof cut-out (decision 1155): a recessed balcony, its front line's middle where a slope is clicked (on the eave when it
 * opens onto it), with the settings in the tool's Properties; then its own settings open on it.
 */
const roofCutout: ToolDef = {
  id: 'architecture.roofCutout', label: 'Roof cut-out', icon: RoofCutoutIcon,
  gesture: { kind: 'point' },
  properties: CutoutToolProperties,
  complete: async ({ points: [p] }, ctx) => {
    const r = await ctx.execute('architecture.addRoofOpening', { kind: 'cutout', x: p.x, y: p.y, ...useCutoutTool.getState() }) as { roofId?: string; id?: string } | null;
    if (r?.roofId && r.id) notify('Roof cut-out placed: select the roof to set it up (its row in Properties, or the Roof configurator’s Openings).');
  },
};
/**
 * The one Opening tool (S14): door, window, bay window or an opening of a shape in a wall, an opening in a floor, a roof window or
 * a dormer. The kinds' old tools are its aliases (legacyTools); Create similar and the quick slots start them.
 */
const { tool: opening, aliases: openingAliases } = openingTool({
  door: doorPart, window: windowPart, bayWindow: bayWindowPart, cornerWindow: cornerWindowPart, opening: wallOpening, floor: slabOpeningPart, outlineHole: outlineHolePart,
  roofWindow: roofOpening('window'), dormer: roofOpening('dormer'), roofCutout,
});
const aliasOf = (id: string) => openingAliases.find((t) => t.id === id)!;
const door = aliasOf('architecture.door');
const window_ = aliasOf('architecture.window');

/**
 * STAIR: the foot (the centre of the first riser), the direction of the first
 * flight, and, for an L or a U, which way it turns; the type the configurator
 * picked (else the project's first). The footprint the engine works out
 * follows the cursor.
 */
function stairCommand(library?: string, ramp = false): Step {
  // The plan's storey: the one chosen, else the one a new project's plan shows (the ground floor).
  const storeyId = useUi.getState().storeyId ?? activeStorey()?.id ?? null;
  if (!storeyId) { notify(ramp ? 'Open a plan to place a ramp.' : 'Open a plan to place a stair.'); return { prompt: '', want: 'none' }; }
  // Entrance steps come from the library (the project gets its copy of the type with the first one placed); a stair, from the type picked;
  // a ramp from the ramp type picked, else the library's ramp.
  const typeId = library ? undefined : ramp ? useUi.getState().rampTypeId ?? undefined : useUi.getState().stairTypeId ?? undefined;
  if (ramp && !typeId) library = 'ramp';
  const which = typeId ? { typeId } : library ? { library } : {};
  const byTop = library === 'entrance' || library === 'entrance-ramp';
  const plans: Record<string, StairNumbers | null> = { left: null, right: null };
  for (const turn of ['left', 'right']) void query<StairNumbers>('architecture.stairPlan', { storeyId, ...which, turn }).then((p) => { plans[turn] = p; });
  const footprint = (turn: string, at: Vec2, dir: Vec2): Shape[] => {
    const p = plans[turn] ?? plans.left;
    if (!p) return [];
    const px = (x: number, y: number): Vec2 => ({ x: at.x + dir.x * x - dir.y * y, y: at.y + dir.y * x + dir.x * y });
    const shapes: Shape[] = p.outlines.map((o) => ({ type: 'polyline', pts: Array.from({ length: o.points.length / 2 }, (_, i) => px(o.points[2 * i], o.points[2 * i + 1])), closed: true }));
    for (const l of p.risersLines) shapes.push({ type: 'line', a: px(l[0], l[1]), b: px(l[2], l[3]) });
    return shapes;
  };
  const place = async (at: Vec2, dir: Vec2, turn: string) => {
    const r = await execute('architecture.addStair', { storeyId, ...which, x: at.x, y: at.y, x2: at.x + dir.x, y2: at.y + dir.y, turn }) as { id?: string } | null;
    if (r?.id) useUi.setState({ selection: r.id, selected: [r.id] });
    return null;
  };
  if (byTop) {
    // By the top: the middle of the porch's edge, then the way down; the foot is a run away.
    const run = () => (plans.left ?? plans.right)?.run ?? 0;
    return {
      prompt: ramp ? 'Top of the ramp: click the middle of the porch edge (or the door sill)' : 'Top of the steps: click the middle of the porch edge (or the door sill)', want: 'point',
      point: (top) => ({
        prompt: ramp ? 'The way down: click on the side the ramp goes out to' : 'The way down: click on the side the steps go out to', want: 'point', base: top,
        preview: (c) => { const { foot, up } = footFromTop(top, c, run()); return footprint('left', foot, up); },
        point: (c) => { const { foot, up } = footFromTop(top, c, run()); return place(foot, up, 'left'); },
      }),
    };
  }
  return {
    prompt: ramp ? 'Foot of the ramp: click the middle of its lower end' : 'Foot of the stair: click the centre of the first riser', want: 'point',
    point: (a) => ({
      prompt: 'Direction of the first flight', want: 'point', base: a,
      preview: (c) => footprint('left', a, dirOf(a, c)),
      point: (b) => {
        const dir = dirOf(a, b);
        const turns = ['l', 'u', 'square'].includes((plans.left ?? plans.right)?.shape ?? '');
        if (!turns) return place(a, dir, 'left');
        const side = (c: Vec2) => ((c.x - a.x) * dir.y - (c.y - a.y) * dir.x) > 0 ? 'right' : 'left';
        return {
          prompt: 'Which way does it turn? Click left or right of the flight', want: 'point', base: a,
          preview: (c) => footprint(side(c), a, dir),
          point: (c) => place(a, dir, side(c)),
        };
      },
    }),
  };
}
registerCommand({ names: ['STAIR', 'ST'], label: 'Stair', start: () => stairCommand() });
registerCommand({ names: ['STEPS'], label: 'Entrance steps', start: () => stairCommand('entrance') });
registerCommand({ names: ['RAMP', 'RU'], label: 'Ramp', start: () => stairCommand(undefined, true) });
registerCommand({ names: ['ENTRANCERAMP'], label: 'Entrance ramp', start: () => stairCommand('entrance-ramp', true) });
const stair: ToolDef = { id: 'architecture.stair', label: 'Stair', icon: StairIcon, shortcut: 'ST', typed: typedBy('IfcStairType', 'stairTypeId', 'stairTypes'), run: () => void startCommand('STAIR') };
registerCommand({ names: ['STAIRSKETCH', 'STS'], label: 'Stair by sketch', start: () => { void newStairSketch(); return { prompt: '', want: 'none' }; } });
/** A stair drawn by sketch (users asked for Revit's, 19.11.2026): its sides, its risers and its path on a board of its own. */
const stairBySketch: ToolDef = { id: 'architecture.stairBySketch', label: 'Stair by sketch', icon: PenTool, run: () => void newStairSketch() };
/** The selected stair's sketch opened again (or a sketch begun for a stair of its type's shape). */
const editStairSketchTool: ToolDef = {
  id: 'architecture.editStairSketch', label: 'Edit stair sketch', icon: PenTool,
  run: () => {
    const id = useUi.getState().selection;
    if (!id || useSession.getState().nodes.get(id)?.type !== 'IfcStair') { notify('Select a stair first: its sketch opens on a plan of its own.'); return; }
    void editStairSketch(id);
  },
};
const entranceSteps: ToolDef = { id: 'architecture.entranceSteps', label: 'Entrance steps', icon: StairIcon, run: () => void startCommand('STEPS') };
const ramp: ToolDef = { id: 'architecture.ramp', label: 'Ramp', icon: RampIcon, shortcut: 'RU', typed: typedBy('IfcRampType', 'rampTypeId', 'stairTypes'), run: () => void startCommand('RAMP') };
const entranceRamp: ToolDef = { id: 'architecture.entranceRamp', label: 'Entrance ramp', icon: RampIcon, run: () => void startCommand('ENTRANCERAMP') };
const stairTypes: ToolDef = { id: 'architecture.stairTypes', label: 'Stair types', icon: Settings2, run: () => useUi.setState({ dialog: 'stairTypes' }) };
/** The space under a stair (a tester's report, #71): the configurator on the space or the stair selected. */
const underStair: ToolDef = {
  id: 'architecture.underStair', label: 'Under-stair space', icon: Armchair,
  run: () => {
    const nodes = useSession.getState().nodes;
    const picked = useUi.getState().selected.map((id) => nodes.get(id)).find((n) => n?.type === 'IfcStair' || n?.type === 'LapinUnderStair');
    if (!picked) { notify('Select a stair first, then furnish the space under it.'); return; }
    if (picked.type === 'LapinUnderStair') openUnderStair(String(picked.props.host), picked.id);
    else openUnderStair(picked.id);
  },
};
/** The window sills' schedule (forum topic 178, decision 736): each kind of sill, how many and on which windows, for their supplier. */
const windowSillSchedule: ToolDef = {
  id: 'architecture.windowSillSchedule', label: 'Window sill schedule', icon: Table2,
  run: () => void createScheduleOf('windowSills').then((r) => { if (r) notify('Window sill schedule made: it is in the project browser, under Schedules.'); }),
};
const underStairSchedule: ToolDef = {
  id: 'architecture.underStairSchedule', label: 'Under-stair schedule', icon: Table2,
  run: () => void execute('architecture.createSchedule', { kind: 'underStairs' }).then((r) => { if (r) notify('Under-stair schedule made: it is in the project browser, under Schedules.'); }),
};
/** The treads and risers to order (in-app report #213, decision 1302): each piece's size as made, its finish, how many, its steps. */
const stairPiecesSchedule: ToolDef = {
  id: 'architecture.stairPiecesSchedule', label: 'Tread and riser schedule', icon: Table2,
  run: () => void createScheduleOf('stairPieces').then((r) => { if (r) notify('Tread and riser schedule made: it is in the project browser, under Schedules.'); }),
};
const slabTypes: ToolDef = { id: 'architecture.slabTypes', label: 'Floor types', icon: Layers3, run: () => useUi.setState({ dialog: 'slabTypes' }) };
/** All architecture building element type managers gathered into one Ribbon dropdown (forum topic 296). */
const buildingElementTypes: ToolDef = pulldownTool('architecture.buildingElementTypes', 'Building element types', Layers3, [
  wallTypes, closuresTool, slabTypes, joineryTypes, joineryStyles, curtainTypes, curtainSystemTypes, sunshadeTypes, windowSillSchedule, stairTypes, ceilingTypes, skirtingTypes,
]);
/**
 * Wall and Roof as split buttons (forum topic 439, decision 2421): the button presses the tool it shows (Wall, or the variant
 * picked last, forum topic 296), the arrow opens the variants. The tools keep their ids, letters and places in Commands… and My tools.
 */
const wallTools: ToolDef = splitTool('architecture.wallTools', [wall, curvedWall, wallFromSolids]);
const roofTools: ToolDef = splitTool('architecture.roofTools', [roof, roofConfigurator, joinRoofs]);
// Join walls with its variants (the user's answer 10.12.2026): Mitre new corners and the capture distance keep their ids.
const joinTools: ToolDef = splitTool('architecture.joinTools', [join, mitreNew, joinCapture]);
/** Fillet & Chamfer dropdown (forum topic 296: selecting an item makes it the active tool). */
const filletChamferTools: ToolDef = pulldownTool('architecture.filletChamfer', 'Fillet', filletTool.icon, [
  filletTool, chamferTool,
]);

/**
 * Variants of one element gathered under one button (forum topic 439, docs/plan-ui-consolidation.md T1). The main tools stay
 * large, one click away; each pulldown shows the variant picked last, and every tool keeps its id, letters, place in
 * Commands… and My tools (`allTools` counts a pulldown's items). A pulldown takes its first tool's name and icon, so it
 * needs no new string.
 */
const curtainTools: ToolDef = pulldownTool('architecture.curtainTools', 'Curtain wall', curtainWall.icon, [curtainWall, curtainFromLines, curtainSystem, curtainSystemOnFace]);
const attachRoofTools: ToolDef = pulldownTool('architecture.attachRoofTools', 'Attach to roof', attachRoof.icon, [attachRoof, detachRoof]);
const attachBottomTools: ToolDef = pulldownTool('architecture.attachBottomTools', 'Attach bottom', attachBottom.icon, [attachBottom, detachBottom]);
const areaEditTools: ToolDef = pulldownTool('architecture.areaTools', 'Area by outline', areaOutline.icon, [areaOutline, areaAdd, areaSubtract]);
const areaReports: ToolDef = pulldownTool('architecture.areaReports', 'Area schemes', areaSchemes.icon, [areaSchemes, buildingSummary]);
const slopeMarkTools: ToolDef = pulldownTool('architecture.slopeMarks', 'Level point', floorSlopePoint.icon, [floorSlopePoint, floorSlopeLine, floorSlopeArrow, floorSlopeRegion]);
const entranceTools: ToolDef = pulldownTool('architecture.entranceTools', 'Entrance steps', entranceSteps.icon, [entranceSteps, entranceRamp]);
const stairScheduleTools: ToolDef = pulldownTool('architecture.stairSchedules', 'Under-stair schedule', underStairSchedule.icon, [underStairSchedule, stairPiecesSchedule]);
// Forum topic 439, tabs step: the balcony's three ways to be drawn, a sweep or reveal drawn or put on the selected walls; the interior's painter, ceilings, skirtings.
const balconyTools: ToolDef = splitTool('architecture.balconyTools', [balcony, balconyOutline, galleryEdge]);
const sweepTools: ToolDef = splitTool('architecture.sweepTools', [wallSweep, sweepSelected]);
const revealTools: ToolDef = splitTool('architecture.revealTools', [wallReveal, revealSelected]);
const painterTools: ToolDef = splitTool('architecture.painterTools', [finishPainter, paintBrush, paintEyedropper, paintClear]);
const paintSplitTools: ToolDef = pulldownTool('architecture.paintSplitTools', 'Split by rectangle', splitRect.icon, [splitRect, splitLine]);
const ceilingTools: ToolDef = splitTool('architecture.ceilingTools', [ceiling, ceilingInRoom]);
const ceilingFixtureTools: ToolDef = pulldownTool('architecture.ceilingFixtures', 'Light panel', ceilingLight.icon, [ceilingLight, ceilingDiffuser]);
const skirtingTools: ToolDef = splitTool('architecture.skirtingTools', [skirtingInRoom, skirting]);
const sunshadeScheduleTools: ToolDef = pulldownTool('architecture.sunshadeSchedules', 'Sunshade schedule', sunshadeSchedule.icon, [sunshadeSchedule, rollerShutterSchedule]);

const architecture: LapinModule = {
  id: 'architecture',
  name: 'Architecture',
  summary: 'Layered walls and their joins, doors and windows, floors, roofs and rooms.',
  // The edges of the wall or floor edited in "Edit layers", kept in step with the model (forum topic 89).
  background: LayerEditWatcher,
  tabs: [{
    id: 'architecture', label: 'Architecture', order: 20, include: ['modify', 'groups', 'joins'],
    groups: [
      { label: 'Build', tools: [wallTools, opening, slab, roofTools], small: [curtainTools, downpipe, railing] },
      { label: 'Types', tools: [buildingElementTypes] },
      // Sunshades (report #56): on a window, along a facade; their schedule.
      { label: 'Sunshades', tools: [sunshade], small: [sunshadeAlong, sunshadeScheduleTools] },
      // Profiles swept along a wall's face: added (a cornice, a band) or taken out (a reveal), decision 297.
      { label: 'Sweeps', tools: [sweepTools, revealTools], small: [wallSweepSchedule] },
      { label: 'Joins', tools: [joinTools], small: [filletChamferTools, attachRoofTools, attachBottomTools, editLayers] },
      { label: 'Room', tools: [room], small: [roomOutline, roomDividers, updateRooms, roomTag, escapeCapacities, spaceLayoutTool, shellTool] },
      // Area plans (forum topic 385, decision 1192): areas of a scheme from the walls or drawn, the schemes, a legend.
      { label: 'Area', tools: [area], small: [areaEditTools, areaReports, areaLegend] },
      // Floor slopes and falls (forum topic 157, docs/plan-floor-slopes.md): drains, edge slopes, level points and lines, regions, a room's.
      { label: 'Slopes', tools: [floorDrain, floorEdgeSlope], small: [slopeRoom, floorChannel, slopeMarkTools] },
      { label: 'Circulation', tools: [stair, ramp, stairTypes], small: [...(sketchStairs() ? [stairBySketch] : []), entranceTools, underStair, stairScheduleTools] },
      // Balconies (a tester's report, #96): by a wall's face in a style, by outline, a gallery's edge; the configurator, stacking, the schedule.
      { label: 'Balconies', tools: [balconyTools, balconyConfigurator], small: [stackBalconies, balconySchedule] },
    ],
  }, {
    // Finishes, after Architecture: what lines a room (its floor, walls and ceiling by a finish of its own, false ceilings, skirtings). Other modules add their groups by this id.
    // Interior (decision 367): finishes and furniture on one tab; the furniture's "Table" is a piece of furniture there.
    id: 'interior', label: 'Interior', order: 25, include: ['groups'], i18nCtx: 'furniture',
    groups: [
      { label: 'Room', tools: [finishRoom], small: [roomFinishes, roomFinishSchedule] },
      // The finish painter (forum topic 83): faces of walls, floors and columns painted, inside and out.
      { label: 'Painter', tools: [painterTools], small: [paintSplitTools, finishEdges, surfaceFinishSchedule] },
      { label: 'Ceiling', tools: [ceilingTools], small: [ceilingFixtureTools, ceilingTypes] },
      { label: 'Skirtings', tools: [skirtingTools], small: [skirtingTypes, skirtingSchedule] },
    ],
  }, {
    // Into Site: gates with their piers on a line (report #57), after the landscape.
    id: 'site', label: 'Site', order: 40,
    groups: [gateGroup],
  }, {
    // Into View: the room colours by the other graphics.
    id: 'view', label: 'View', order: 90,
    groups: [{ label: 'Rooms', tools: [roomColors] }],
  }, {
    // Into Annotate: the colour legend of a plan's rooms.
    id: 'annotate', label: 'Annotate', order: 60,
    groups: [{ label: 'Rooms', tools: [colorLegend] }],
  }],
  // The Structure tab's Wall and Floor (docs/plan-structural-usage.md): the same tools, what they draw marked Structural.
  sharedGroups: { structuralBuild: { label: 'Walls and floors', tools: [asStructural(wall, 'structure.wall', 'Structural wall'), asStructural(slab, 'structure.floor', 'Structural floor')] } },
  legacyTools: [curvedWall, roomDividerArc, mitre, butt, swap, trimTool, extendTool, ...openingAliases, editStairSketchTool],
  hotbar: [wall, door, window_, slab, roof],
  // The wall's panel built from descriptor files (forum topic 571): props/properties.json says what each property is, props/wall.json where it goes.
  propertyRegistry: ARCHITECTURE_PROPERTIES,
  propertyLayouts: [WALL_PROPERTIES, ...CLASS_PROPERTIES],
  propertySections: [
    { id: 'wall', label: 'Wall', classes: ['IfcWall'], component: WallLayers },
    { id: 'originalSolids', label: 'Made from solids', classes: ['IfcWall'], shows: hidesSolids, component: OriginalSolidsSection },
    { id: 'wallSweeps', label: 'Sweeps and reveals', classes: ['IfcWall'], shows: hasSweeps, component: WallSweepsOnWall },
    { id: 'wallSweep', label: 'Wall sweep', classes: ['LapinWallSweep'], component: WallSweepSection },
    { id: 'joinery', label: 'Door or window', classes: ['IfcDoor', 'IfcWindow'], component: JoinerySection },
    { id: 'wallOpening', label: 'Opening', classes: ['IfcOpeningElement'], shows: isWallOpening, component: WallOpeningSection },
    { id: 'slab', label: 'Floor', classes: ['IfcSlab'], component: SlabSection },
    { id: 'floorSlopes', label: 'Slopes', classes: ['IfcSlab'], component: FloorSlopesSection },
    { id: 'layerExtents', label: 'Layer extents', classes: ['IfcWall', 'IfcSlab', 'IfcWallType', 'IfcSlabType'], shows: hasLayerExtents, component: LayerExtentsSection },
    // A floor's edges and soffit finished as the facade is (forum topic 390, decision 1204).
    { id: 'edgeFinish', label: 'Edge finish', classes: ['IfcSlab'], component: EdgeFinishSection },
    { id: 'paintedFinishes', label: 'Painted finishes', classes: ['IfcWall', 'IfcSlab', 'IfcColumn', 'IfcBeam'], shows: hasPaintedFinishes, component: PaintedFinishesSection },
    { id: 'downpipe', label: 'Downpipe', classes: ['LapinDownpipe'], component: DownpipeSection },
    { id: 'roof', label: 'Roof', classes: ['IfcRoof'], component: RoofSection },
    { id: 'stair', label: 'Stair', classes: ['IfcStair', 'IfcRamp'], component: StairSection },
    { id: 'balcony', label: 'Balcony', classes: [BALCONY], component: BalconySection },
    { id: 'underStair', label: 'Under-stair space', classes: ['LapinUnderStair'], component: UnderStairSection },
    { id: 'ceiling', label: 'Ceiling', classes: ['LapinCeiling'], component: CeilingSection },
    { id: 'skirting', label: 'Skirting', classes: ['LapinSkirting'], component: SkirtingSection },
    { id: 'curtainWall', label: 'Curtain wall', classes: ['IfcCurtainWall'], component: CurtainWallSection },
    { id: 'curtainSystem', label: 'Curtain system', classes: [CURTAIN_SYSTEM], component: CurtainSystemSection },
    { id: 'sunshade', label: 'Sunshade', classes: [SHADE], component: SunshadeSection, replacesFields: () => true },
    { id: 'room', label: 'Room', classes: ['IfcSpace'], component: RoomSection, replacesFields: () => true },
    // Escape routes, stage E1 (decisions 1870–1876): a door's exit, a room's occupants, a stair's protection.
    { id: 'egress', label: 'Escape', classes: ['IfcDoor', 'IfcSpace', 'IfcStair'], component: EgressPropertySection },
    { id: 'roomColors', label: 'Room colours', classes: ['LapinView'], component: RoomViewSection },
    { id: 'area', label: 'Area', classes: ['LapinArea'], component: AreaSection },
    // A wall's role for area plans (stage 3 of docs/plan-area-plans.md): worked out, its type's, or its own.
    { id: 'areaRole', label: 'Area role', classes: ['IfcWall', 'IfcCurtainWall'], component: WallAreaRoleSection },
    { id: 'areaPlan', label: 'Area plan', classes: ['LapinView'], component: AreaViewSection },
    { id: 'gate', label: 'Gate', classes: [GATE_CLASS], component: GateSection },
  ],
  // A stair's railing selected on its own (forum topic 102): stairId#railing:left, by a click on it in a plan or in 3D.
  subSelectionPanels: { IfcStair: StairRailingPanel },
  subSelectionPick: { IfcStair: railingPick },
  dialogs: { wallOpening: OpeningDialog, wallProfile: WallProfileDialog, curtainMembers: CurtainMembersDialog, curtainCells: CurtainCellsDialog, curtainGrid: CurtainGridDialog, roof: RoofDialog, roofCutout: RoofCutoutDialog, wallTypes: WallTypesDialog, closures: ClosuresDialog, slabTypes: SlabTypesDialog, joinery: JoineryDialog, joineryStyles: JoineryStylesDialog, stairTypes: StairTypesDialog, ceilingTypes: CeilingTypesDialog, skirtingTypes: SkirtingTypesDialog, roomFinishes: RoomFinishesDialog, curtainWalls: CurtainWallDialog, curtainSystems: CurtainSystemDialog, curtainSystemCells: CurtainSystemCellsDialog, roomColors: RoomColorsDialog, areaSchemes: AreaSchemesDialog, buildingSummary: BuildingSummaryDialog, roomTag: RoomTagDialog, underStair: UnderStairDialog, sunshades: SunshadeTypesDialog, balcony: BalconyDialog, gateTypes: GateTypesDialog, fieldSchedule: FieldScheduleDialog, fieldTemplates: FieldTemplatesDialog, wallFromSolids: WallFromSolidsDialog, slabEdgeFinish: SlabEdgeFinishDialog, exportEnergy: EnergyExportDialog, egress: EgressDialog },
  // In "Edit layers" (forum topic 89) a wall's or floor's grips are its layers' edges.
  grips: { IfcVirtualElement: roomDividerGrips, IfcWall: withLayers(wallGrips), IfcDoor: joineryGrips, IfcWindow: joineryGrips, IfcCurtainWall: curtainGrips, [CURTAIN_SYSTEM]: contourGrips('architecture.updateCurtainSystem'), IfcSlab: withLayers(contourGrips('architecture.updateSlab')), LapinCeiling: ceilingGrips, IfcOpeningElement: openingGrips, IfcRoof: roofGrips, IfcSpace: roomGrips, LapinArea: areaGrips, LapinDownpipe: downpipeGrips, LapinRailing: (n: NodeDto, view?: GripView) => withContinue(railingGrips(n), n.id, railingLine(n), view), LapinSkirting: skirtingGrips, [SHADE]: sunshadeGrips, [BALCONY]: balconyGrips,
    [GATE_CLASS]: (n: NodeDto) => {
      const { nodes, relations } = useSession.getState();
      const kinds = (useSession.getState().info?.catalogs['architecture.gateKinds'] ?? []) as unknown as Parameters<typeof overallOf>[1];
      return gateGrips(n, overallOf(relatingOf({ nodes, relations }, n.id, 'IfcRelDefinesByType') ?? undefined, kinds));
    },
  },
  // A door's, window's or wall opening's temporary dimensions (decision 511).
  // And a wall's (decision 693), selected or being drawn.
  planOverlays: [OpeningDims, WallDims, LayerEditPlan, SpaceLayoutPlan, ShellPlan],
  // The shell's body in 3D while its edit mode is on (decision 3750); nothing otherwise.
  overlays3d: [Shell3D],
  overlays: [FinishPainterPanel],
  drawingOverlays: [OpeningDimsInView, LayerEditDrawing],
  grips3d: architectureGrips3d,
  references: { IfcWall: wallRefs, IfcCurtainWall: curtainRefs, [CURTAIN_SYSTEM]: contourRefs, IfcSlab: contourRefs, IfcOpeningElement: contourRefs, IfcRoof: (n) => [...contourRefs(n), ...roofOpeningRefs(n)], IfcSpace: roomRefs, LapinRailing: railingRefs },
  similar: {
    IfcWall: (n) => { useUi.setState({ wallTypeId: similarType(n, 'wall') }); setChainMode(wall.id, Math.abs(arcOf(n.props)?.rise ?? 0) > 1e-6 ? 'arc' : 'line'); activate(wall); },
    IfcSlab: (n) => { useUi.setState({ slabTypeId: similarType(n, 'slab') }); activate(slab); },
    IfcDoor: (n) => { useUi.setState({ doorTypeId: typeOf(useSession.getState(), n.id)?.id ?? null }); activate(door); },
    IfcWindow: (n) => { useUi.setState({ windowTypeId: typeOf(useSession.getState(), n.id)?.id ?? null }); activate(window_); },
    // An opening alone in a wall: the Opening tool set to an opening of its shape and size; a floor's: set to a floor opening.
    IfcOpeningElement: (n) => {
      if (isWallOpening(n)) {
        const v = (k: string, d: number) => (typeof n.props[k] === 'number' ? (n.props[k] as number) : d);
        const shape = headKind(n.props.shape);
        useUi.setState({ openingSize: { width: v('width', 1), height: v('height', 2), sill: v('sill', 0), shape, rise: typeof n.props.rise === 'number' ? n.props.rise : null } });
        activate(aliasOf('architecture.wallOpening'));
      } else if (relatingOf(useSession.getState(), n.id, 'IfcRelVoidsElement')?.type === 'IfcSlab') activate(aliasOf('architecture.slabOpening'));
      else notify('A door\'s or window\'s opening: select the door or window to make more like it.');
    },
    IfcRoof: (n) => { useUi.setState({ roofStyle: typeof n.props.style === 'string' ? n.props.style : null }); activate(roof); },
    IfcCurtainWall: (n) => { useUi.setState({ curtainTypeId: typeOf(useSession.getState(), n.id)?.id ?? null }); activate(curtainWall); },
    [CURTAIN_SYSTEM]: (n) => { useUi.setState({ curtainSystemTypeId: typeOf(useSession.getState(), n.id)?.id ?? null }); activate(curtainSystem); },
    IfcSpace: (n) => activate(n.props.auto === false ? roomOutline : room),
    LapinArea: (n) => activate(n.props.auto === false ? areaOutline : area),
    // Create similar on a room separation line: the same kind of line again.
    IfcVirtualElement: (n) => {
      const t = (n.props.shape as { type?: string; closed?: boolean } | undefined);
      activate(t?.type === 'arc' ? roomDividerArc : t?.type === 'circle' ? roomDividerCircle : t?.type === 'polyline' ? (t.closed ? roomDividerRectangle : roomDividerPolyline) : roomDivider);
    },
    [BALCONY]: (n) => { useUi.setState({ balconyStyle: styleOf(n) || null }); activate(n.props.kind === 'mezzanine' ? galleryEdge : n.props.contour ? balconyOutline : balcony); },
  },
  // Edit type… (decision 735) on a sunshade or a gate: its own dialog on its type (the others: their placing tool's dialog).
  editType: { [SHADE_TYPE]: (id) => editShadeType(id), [GATE_TYPE]: (id) => { useGateTypesDialog.setState({ typeId: id }); useUi.setState({ dialog: 'gateTypes' }); } },
  setType: {
    IfcWall: (ids, typeId) => execute('architecture.setWallType', { ids, typeId }),
    IfcSlab: (ids, typeId) => execute('architecture.setSlabType', { ids, typeId }),
    IfcRoof: (ids, typeId) => execute('architecture.setRoofType', { ids, typeId }),
    IfcDoor: (ids, typeId) => execute('architecture.setJoineryType', { ids, typeId }),
    IfcWindow: (ids, typeId) => execute('architecture.setJoineryType', { ids, typeId }),
    IfcCurtainWall: (ids, typeId) => execute('architecture.setCurtainWallType', { ids, typeId }),
    [CURTAIN_SYSTEM]: (ids, typeId) => execute('architecture.setCurtainSystemType', { ids, typeId }),
    [SHADE]: (ids, typeId) => execute('architecture.setSunshadeType', { ids, typeId }),
    [GATE_CLASS]: (ids, typeId) => execute('architecture.setGateType', { ids, typeId }),
  },
};

// A double click on a roof, a balcony, a stair, a curtain wall, a door or a window opens what it is edited in (forum topic 383).
registerDoubleClickEdits();
registerShellKeys();

export default architecture;
