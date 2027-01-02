/** Core: always there — selecting, measuring, the views and how they look, materials and drafting standards. */

import { runSteps } from '../../viewport/grips';
import { LibraryImportHost } from '../../platform/ImportPreview';
import { StoreySection } from './StoreySection';
import { ImpactReview3D, ImpactReviewHost } from '../../viewport/ImpactReviewBar';
import { toggleMethodPalette } from '../../shell/MethodPalette';
import { toggleDrafts3d, toggleDragMove3d, cycleGizmoMode, setGizmoMode, toggleDxf3d, toggleDrillSelect, toggleGrid, toggleOrbitSelection, toggleZoomToCursor, useDisplay } from '../../app/display';
import { measure } from './measure';
import { calibrateTool } from './cloudCalibrate';
import { Aperture, AlignHorizontalDistributeCenter, AlignHorizontalJustifyCenter, AlignStartVertical, Columns3, Columns3Cog, ArrowLeftRight, CornerDownRight, CopyPlus, Slash, Scale, Braces, Tags, Pin, PinOff, Printer, PackageOpen, AppWindow, Boxes, ListTree, ArrowRightLeft, Bot, Box, BoxSelect, Cable, ClipboardCheck, Cloud, CloudFog, Compass, Copy, CopyCheck, Eye, EyeOff, ScanEye, ListFilter, FileStack, FileText, Filter, FlipHorizontal2, Focus, FolderOpen, FolderTree, Frame, Gauge, Grid3x3, Group, Hash, History, Info, Keyboard, Library, Layers, Layers3, LayoutGrid, Link2, MapPin, MessageSquare, MessageSquareText, MousePointer2, Move, Move3d, Orbit, Palette, PanelBottomClose, PanelLeft, PanelsTopLeft, PenLine, PenTool, PencilRuler, Pipette, RotateCw, Ruler, Scissors, Send, Shapes, SlidersHorizontal, Square, Table2, SquareDashed, Star, SquareMinus, SquareSplitHorizontal, SunMedium, Trash2, Ungroup, Wand2, ZoomIn, Building2, ListChecks, FileCheck2, MoveDiagonal2 } from 'lucide-react';
import { openTempDimProperties, TEMP_DIM_DIALOG } from '../../viewport/tempDimProps';
import { AngleDims } from '../../viewport/AngleTempDims';
import { LevelDimsInView } from './LevelDimsInView';
import { CopyToStoreysIcon, ElevationIcon, ModifyEditIcon, ModifyElementIcon, ModifyTransformIcon, MoveToStoreyIcon, ProfileIcon, SectionIcon } from '../../icons';
import { engineInBrowser, execute, executeRewriters, useSession } from '../../engine/session';
import { alongHost } from '../../platform/hostTargets';
import { notify } from '../../app/store';
import { t } from '../../i18n';
import { useRenderProfile } from '../../viewport/render3d';
import { toggleRendering } from '../../viewport/renderMode';
import { nextVisualStyle, xraySwitched, xrayNotice, XRAY_NOTICE } from '../../app/visualStyle';
import { ribbonTabs, similarFor } from '../../platform/modules';
import { openPulldown, pulldownTool, splitTool } from '../../shell/pulldown';
import { gizmoNotice } from '../../viewport/gizmoModel';
import { PlaceCatalogDialog, openPlaceCatalog } from '../../shell/PlaceCatalog';
import { corePlaceSources } from './placeSources';
import { registerCommand, startCommand } from '../../viewport/cad/session';
// ALIGN (Modify → Align, Revit's; forum topics 109, 170, 171).
import '../../viewport/cad/align';
// ALIGN in the 3D view: two faces (forum topic 421, decision 4041).
import { Align3DReference, align3dTool } from '../../viewport/cad/align3d';
import '../../viewport/cad/arrange';
// LAYERVIS (Draft → Layers, in-app idea #326).
import '../../viewport/cad/layerVisibility';
// FREEHAND (Draft → Draw, in-app idea #311).
import '../../viewport/cad/freehand';
// WIPEOUT and WIPEOUTFRAME (Draft → Draw, in-app report #310).
import '../../viewport/cad/wipeout';
import type { GripView, LapinModule, ToolDef } from '../../platform/module';
import { voidLabelGrips } from '../../platform/labelParts';
import { HATCH_ORIGIN_TYPES } from './hatchOrigin';
import { hatchOriginGrips } from './hatchOriginGrip';
import type { NodeDto } from '../../engine/protocol';
import { viewShowsField } from './planeFields';
import { closePane, setTool, splitPane, useUi } from '../../app/store';
import { isDesktop } from '../../engine/files';
import { setLocationShown, useLocation } from '../../app/location';
import { openViewWindow } from '../../app/windows';
import { assistantAvailable } from '../../assistant/available';
import { setLayout, showPropsTab, toggleFloat } from '../../app/panels';
import { toggleProjectMap } from '../../shell/projectMapState';
import { toggleToolColumn } from '../../shell/toolColumnState';
import { SheetSection } from './SheetSection';
import { DisciplinePicker } from './DisciplinePicker';
import { Visibility3D, VisibilityDialog, openVisibility } from './VisibilityDialog';
import { LinkedProjectsWatch, LinksDialog, LinksLook } from './LinksDialog';
import { LinkedElementPanel } from './LinkedElementPanel';
import { toggleClashMarks, toggleVoids2d, useClashMode } from './coordination/coordination';
import { hasModule } from '../../platform/brand';
import { openDocuments } from './documents/documents';
import { convertToNative } from './convertTools';
import { pinSelection } from './pinTools';
import { StructuralSection } from './StructuralSection';
import { markSelection, STRUCTURAL_CLASSES, STRUCTURAL_TYPES } from './structural';
import { MatchOptions, matchProperties } from './matchTool';
import { arraySelection } from './arrayTool';
import { GroupSection } from './GroupSection';
import { openGroupManager } from './groupRows';
import { XrefSection } from './XrefSection';
import { LayerSection } from './LayerSection';
import { filedClass } from './classLayersModel';
import { isLightish, LightSection } from './LightSection';
import { aimLight, placeAreaLight, placePointLight, placeSpotLight } from './placeLight';
import { ArrayCrumb, ArraySection, arrayOf } from './ArraySection';
import { arrayScopeParts, sourceEdit } from '../../platform/arrays';
import { arrayGrips } from './arrayGrips';
import { symbolControlGrips } from './symbols/symbolControls';
import './stretchTool';
import { SOLID_OPS, SOLID_OPS_ICON } from './solidOps';
import { AutoJoinSection } from './AutoJoinSection';
import { isPathElement } from './autoJoin';
import { addToDetailSet, editSelectedGroup, groupSelection, makeComponent, makeUnit, removeFromGroup, ungroupSelection } from './groupTools';
import { toggleRegion3d } from '../../viewport/select3d';
import { AttachmentsSection, attachable } from './AttachmentsSection';
import { PickGhost3D } from '../../viewport/pickGhost';
import { hideHere, isolateHere, resetHere } from '../../viewport/viewTemporary';
import { QuickSelectDialog } from './QuickSelectDialog';
import { FindByIdDialog } from './FindByIdDialog';
import { PurgePlanesDialog } from './PurgePlanesDialog';
import '../../viewport/cplane';
import { ElementGraphicsDialog } from './ElementGraphicsDialog';
import { ThermalSection } from './ThermalSection';
import { ThermalSettingsDialog } from './ThermalSettingsDialog';
import { THERMAL_CLASSES } from './thermal';
import { cropGrips } from './ViewCrop';
import { InsetSection, insetGrips, insetTool } from './insets';
import { CalloutSection, calloutCircleTool, calloutGrips, calloutPolygonTool, calloutTool } from './callouts';
import { PlanRegionSection, isPlanRegion, planRegionFromRoomTool, planRegionFromShapeTool, planRegionGrips, planRegionTool } from './planRegions';
import { NEW_DRAFTING_VIEW_HINT, newDraftingView } from '../../shell/draftingViews';
import { Storeys3DLooks } from './Storeys3D';
import { setStoreys3d, showAllStoreys3d } from '../../viewport/storeys3dActions';
import { ViewSettingsDialog, ViewSettingsSection, ViewStylesDialog } from './ViewSettings';
import { cutAtPlan, fitSectionBoxToSelection, toggleSectionBox } from '../../viewport/sectionBoxTools';
import { frontDiscipline } from './disciplines';
import { sectionByThreeClicks, sectionGrips, sectionPreview, sectionRefs, sectionTools } from './sections';
import { CameraSection, cameraGrips, cameraTool, is3dView, saveView3dTool } from './cameras';
import { ElevationDirectionSection, freeElevationTool, isDirectedElevation } from './freeElevation';
import { elevationFarGrips, sectionFarGrips, sectionFarLine } from './ViewDepth';
import { lazyPart } from '../../platform/lazyPart';
// Lapin Extensions: the content packs this module's libraries take (docs/plan-extensions.md).
import './extensionKinds';
import './libraryKinds';
import './boards';
import { MarkerSymbolSection, slotsFor } from './symbols/SlotPicker';
import { openImportTable } from './tables/tables';
import { MATERIAL_IMPORT } from './materialData';
import { FieldsInspectorDialog } from '../../shell/FieldsInspector';
// A section profile's board on the shared sketch canvas (audit S11 stage 2): registered at once, so a project reopened with one open shows it.
import './profileLibraries/profileBoard';
import { ReferenceModelBand } from './references/ReferenceModelBand';

// Fetched the first time each is opened (platform/lazyPart.tsx).
const ProfileLibrariesDialog = lazyPart(() => import('./profileLibraries/ProfileLibrariesDialog').then((m) => m.ProfileLibrariesDialog), { title: 'Profile libraries' });
const InsetPickDialog = lazyPart(() => import('./InsetPickDialog').then((m) => m.InsetPickDialog), { title: 'Inset view' });
const ComponentsDialog = lazyPart(() => import('./ComponentsDialog').then((m) => m.ComponentsDialog), { title: 'Components' });
const SheetRemarksDialog = lazyPart(() => import('./cde/pdfRemarks/RemarksDialog').then((m) => m.RemarksDialog), { title: 'Remarks' });
const RemarksDialog = lazyPart(() => import('./remarks/RemarksDialog').then((m) => m.RemarksDialog), { title: 'Remarks' });
const ImportIfcDialog = lazyPart(() => import('./ImportIfcDialog').then((m) => m.ImportIfcDialog));
const MaterialsDialog = lazyPart(() => import('./MaterialsDialog').then((m) => m.MaterialsDialog), { title: 'Materials' });
const HatchPatternsDialog = lazyPart(() => import('./HatchPatternsDialog').then((m) => m.HatchPatternsDialog), { title: 'Hatch patterns' });
const MaterialGraphicsSetsDialog = lazyPart(() => import('./MaterialGraphicsSetsDialog').then((m) => m.MaterialGraphicsSetsDialog), { title: 'Material graphics sets' });
const MaterialStandardsDialog = lazyPart(() => import('./MaterialStandardsDialog').then((m) => m.MaterialStandardsDialog), { title: 'Material standards' });
const StandardsDialog = lazyPart(() => import('./StandardsDialog').then((m) => m.StandardsDialog), { title: 'Drafting standards' });
const BrowserSetsDialog = lazyPart(() => import('./BrowserSetsDialog').then((m) => m.BrowserSetsDialog), { title: 'Organize the browser' });
const ViewRangeDialog = lazyPart(() => import('./ViewRangeDialog').then((m) => m.ViewRangeDialog), { title: 'View range' });
const ObjectStylesDialog = lazyPart(() => import('./ObjectStylesDialog').then((m) => m.ObjectStylesDialog), { title: 'Object styles' });
const DxfStandardsDialog = lazyPart(() => import('./DxfStandardsDialog').then((m) => m.DxfStandardsDialog), { title: 'DXF export profiles' });
const LocationDialog = lazyPart(() => import('./LocationDialog').then((m) => m.LocationDialog), { title: 'Location' });
const CutOrderDialog = lazyPart(() => import('./CutOrderDialog').then((m) => m.CutOrderDialog), { title: 'Cut order' });
const MoveToStoreyDialog = lazyPart(() => import('./MoveToStoreyDialog').then((m) => m.MoveToStoreyDialog), { title: 'Move to storey' });
const ShopDrawingDialog = lazyPart(() => import('./ShopDrawingDialog').then((m) => m.ShopDrawingDialog), { title: 'Make drawing' });
// New levels… (issue #83): several storeys at once from their heights; the project browser's Levels and Annotate → Datum open it.
const LevelsDialog = lazyPart(() => import('./LevelsDialog').then((m) => m.LevelsDialog), { title: 'Levels' });
const NewLevelsDialog = lazyPart(() => import('./NewLevelsDialog').then((m) => m.NewLevelsDialog), { title: 'New levels' });
const CopyToStoreysDialog = lazyPart(() => import('./CopyToStoreysDialog').then((m) => m.CopyToStoreysDialog), { title: 'Copy to storeys' });
const FieldAliasesDialog = lazyPart(() => import('./FieldAliasesDialog').then((m) => m.FieldAliasesDialog), { title: 'Field names' });
const MarkRulesDialog = lazyPart(() => import('./MarkRulesDialog').then((m) => m.MarkRulesDialog), { title: 'Mark rules' });
const MapTypesDialog = lazyPart(() => import('./MapTypesDialog').then((m) => m.MapTypesDialog), { title: 'Map imported types' });
const TypePacksDialog = lazyPart(() => import('./TypePacksDialog').then((m) => m.TypePacksDialog), { title: 'Type packs' });
// File → Import types from a project… (issue #74): another .lapin's types, chosen and brought in.
const ProjectTypesDialog = lazyPart(() => import('./ProjectTypesDialog').then((m) => m.ProjectTypesDialog), { title: 'Import types from a project' });
const VersionsDialog = lazyPart(() => import('./VersionsDialog').then((m) => m.VersionsDialog), { title: 'Versions' });
const RemoteDialog = lazyPart(() => import('./RemoteDialog').then((m) => m.RemoteDialog), { title: 'Collaborate' });
const SaveToServerDialog = lazyPart(() => import('./RemoteDialog').then((m) => m.SaveToServerDialog), { title: 'Save to server' });
const OpenFromServerDialog = lazyPart(() => import('./RemoteDialog').then((m) => m.OpenFromServerDialog), { title: 'Open from server' });
const CdeAdminDialog = lazyPart(() => import('./CdeAdmin').then((m) => m.CdeAdminDialog), { title: 'Administration' });
const ExportMeshDialog = lazyPart(() => import('./ExportMeshDialog').then((m) => m.ExportMeshDialog), { title: 'Export 3D' });
const SendToBlenderDialog = lazyPart(() => import('./SendToBlenderDialog').then((m) => m.SendToBlenderDialog), { title: 'Send to Blender' });
const SendToRendererDialog = lazyPart(() => import('./SendToRendererDialog').then((m) => m.SendToRendererDialog), { title: 'Send to renderer' });
// Lapin for the browser (decision 482): the project as one .html, a viewer and the package.
const ExportHtmlDialog = lazyPart(() => import('./ExportHtmlDialog').then((m) => m.ExportHtmlDialog), { title: 'Lapin for the browser' });
// File → Export → Connect an AI agent…: the Help menu's dialog (the MCP bridge's commands and the Node check).
const ConnectAgentDialog = lazyPart(() => import('../../shell/ConnectAgentDialog').then((m) => m.ConnectAgentDialogHost), { title: 'Connect an AI agent' });
const ProjectFolderDialog = lazyPart(() => import('./cde/ProjectFolderDialog').then((m) => m.ProjectFolderDialog), { title: 'Project folder' });
const PublishDialog = lazyPart(() => import('./publish/PublishDialog').then((m) => m.PublishDialog), { title: 'Publish' });
const ReferencesDialog = lazyPart(() => import('./references/ReferencesDialog').then((m) => m.ReferencesDialog), { title: 'Reference documents' });
const IssueDialog = lazyPart(() => import('./cde/IssueDialog').then((m) => m.IssueDialog), { title: 'Issue' });
const CheckDialog = lazyPart(() => import('./cde/CheckDialog').then((m) => m.CheckDialog), { title: 'Check' });
// IDS 1.0 (docs/ids.md): the project's .ids files run over the model.
const IdsDialog = lazyPart(() => import('./ids/IdsPanel').then((m) => m.IdsDialog), { title: 'IDS' });
const CoordinationDialog = lazyPart(() => import('./coordination/CoordinationDialog').then((m) => m.CoordinationDialog), { title: 'Clash check' });
const DocumentsDialog = lazyPart(() => import('./documents/DocumentsDialog').then((m) => m.DocumentsDialog), { title: 'Documents' });
const ProjectInfoDialog = lazyPart(() => import('./documents/ProjectInfoForm').then((m) => m.ProjectInfoDialog), { title: 'Project information' });
const TemplatesDialog = lazyPart(() => import('./documents/TemplatesDialog').then((m) => m.TemplatesDialog), { title: 'Document templates' });
const ImportTableDialog = lazyPart(() => import('./tables/ImportTableDialog').then((m) => m.ImportTableDialog), { title: 'Import table' });
const SymbolsDialog = lazyPart(() => import('./symbols/SymbolsDialog').then((m) => m.SymbolsDialog), { title: 'Symbols' });
const RulesDialog = lazyPart(() => import('./rules/RulesDialog').then((m) => m.RulesDialog), { title: 'Rules' });
const ClassLayersDialog = lazyPart(() => import('./ClassLayersDialog').then((m) => m.ClassLayersDialog), { title: 'Layers by IFC class' });
const ClassificationsDialog = lazyPart(() => import('./classifications/ClassificationsDialog').then((m) => m.ClassificationsDialog), { title: 'Classifications' });
const SaveHatchDialog = lazyPart(() => import('./SaveHatchDialog').then((m) => m.SaveHatchDialog), { title: 'Save as hatch pattern' });
const SaveSymbolDialog = lazyPart(() => import('./symbols/SaveSymbolDialog').then((m) => m.SaveSymbolDialog), { title: 'Save as symbol' });
const TitleBlocksDialog = lazyPart(() => import('./titleBlocks/TitleBlocksDialog').then((m) => m.TitleBlocksDialog), { title: 'Title blocks' });
const TempDimPropertiesDialog = lazyPart(() => import('./TempDimPropertiesDialog').then((m) => m.TempDimPropertiesDialog), { title: 'Temporary dimension properties' });
const DisplayQualityDialog = lazyPart(() => import('./DisplayQualityDialog').then((m) => m.DisplayQualityDialog), { title: 'Display quality' });
const DisplayPrecisionDialog = lazyPart(() => import('./DisplayQualityDialog').then((m) => m.DisplayPrecisionDialog), { title: 'Display precision' });
const RenderQueueDialog = lazyPart(() => import('./RenderQueueDialog').then((m) => m.RenderQueueDialog), { title: 'Render queue' });
const RenderMovieDialog = lazyPart(() => import('./RenderMovieDialog').then((m) => m.RenderMovieDialog), { title: 'Panorama and video' });
const RenderDialog = lazyPart(() => import('./RenderDialog').then((m) => m.RenderDialog), { title: 'Render' });
const SunDialog = lazyPart(() => import('./SunDialog').then((m) => m.SunDialog), { title: 'Sun and shadows' });
const SunDefaultsDialog = lazyPart(() => import('./SunDialog').then((m) => m.SunDefaultsDialog), { title: 'Sun defaults' });
const ProfilesDialog = lazyPart(() => import('./ProfilesDialog').then((m) => m.ProfilesDialog), { title: 'Profiles' });
const SectionsDialog = lazyPart(() => import('./SectionsDialog').then((m) => m.SectionsDialog), { title: 'Section markers' });
const ExchangeExportDialog = lazyPart(() => import('./ExchangeExportDialog').then((m) => m.ExchangeExportDialog), { title: 'Export IFC, Fragments or BOS' });
// WBLOCK's dialog (in-app report #238, decision 1212): the selection as an IFC or DXF file of its own.
const ExportSelectionDialog = lazyPart(() => import('./ExportSelectionDialog').then((m) => m.ExportSelectionDialog), { title: 'Export selected objects' });
const JgExportDialog = lazyPart(() => import('./JgExportDialog').then((m) => m.JgExportDialog), { title: 'Export JG Structures' });
const PlanStoreysDialog = lazyPart(() => import('./PlanStoreys').then((m) => m.PlanStoreysDialog), { title: 'Storeys shown' });

/**
 * Every kind of type in one place (audit 2026-11-15: "Types" was on five tabs, each opening its own dialog): a list of the tools of
 * every tab's Types group (Wall types, Floor types, Doors & windows, Structure types, Furniture types…); each tab keeps its own group.
 */
const allTypesTool: ToolDef = {
  id: 'manage.types', label: 'All types', icon: Layers3,
  get items() {
    const seen = new Set<string>(['manage.types']);
    return ribbonTabs()
      .flatMap((t) => t.groups.filter((g) => g.label === 'Types').flatMap((g) => [...g.tools, ...(g.small ?? [])]))
      .flatMap((x) => (x.items?.length ? [...x.items] : [x]))
      .filter((t) => !seen.has(t.id) && !!seen.add(t.id));
  },
  run: () => openPulldown(allTypesTool),
};

/** Materials, Material graphics sets, and Material standards combined in one Manage dropdown (forum topic 296). */
/** Revit's Temporary Dimension Properties (decision 738), a per-user setting: its button is Annotate's; this id stays (T3 step 2). */
const manageTempDimensionsAlias: ToolDef = { id: 'manage.tempDimensions', label: 'Temporary dimensions…', icon: Ruler, run: openTempDimProperties };
// The project's settings split out of View → Render (T3 step 4b, decisions 2631, 2633): opened from Project settings → Project and
// Commands…, and from the dialogs they came out of; off the ribbon, whose Manage → Settings has the one Project settings button.
const manageDisplayPrecision: ToolDef = { id: 'manage.displayPrecision', label: 'Display precision', icon: Gauge, run: () => useUi.setState({ dialog: 'displayPrecision' }) };
const manageSunDefaults: ToolDef = { id: 'manage.sunDefaults', label: 'Sun defaults', icon: SunMedium, run: () => useUi.setState({ dialog: 'sunDefaults' }) };

const materialsTool: ToolDef = { id: 'manage.materials', label: 'Materials', icon: Palette, run: () => useUi.setState({ dialog: 'materials' }) };
const materialsMenuTool: ToolDef = pulldownTool('manage.materialsMenu', 'Materials', Palette, [
  materialsTool,
  { id: 'manage.materialGraphicsSets', label: 'Material graphics sets', icon: Palette, run: () => useUi.setState({ dialog: 'materialGraphicsSets' }) },
  { id: 'manage.materialStandards', label: 'Material standards', icon: Palette, run: () => useUi.setState({ dialog: 'materialStandards' }) },
]);

/** Create Similar: the selected element's tool, set up like it. */
/** Whether the selection is something Create similar can start from (an element of a class a module has a "similar" for). */
function canCreateSimilar(): boolean {
  const id = useUi.getState().selection;
  const node = id ? useSession.getState().nodes.get(id) : undefined;
  return !!node && !!similarFor(node);
}
function createSimilar() {
  const id = useUi.getState().selection;
  const node = id ? useSession.getState().nodes.get(id) : undefined;
  const f = node ? similarFor(node) : null;
  if (!node || !f) { notify('Select an element a tool places (a wall, a door, a column, a piece of furniture…) to make more like it.'); return; }
  f();
}

// Match properties (decision 490; AutoCAD's MATCHPROP, Revit's Match Type): MATCHTYPE, the older name, too.
registerCommand({ names: ['MATCHPROP', 'MA', 'MATCHTYPE', 'PAINTER'], label: 'Match properties', start: matchProperties, options: MatchOptions });
// Copy to storeys and Move to storey from the command line: their dialogs, on the selection.
registerCommand({ names: ['COPYSTOREY', 'COPYTOSTOREYS', 'COPYSTOREYS'], label: 'Copy to storeys', start: () => { useUi.setState({ dialog: 'copyToStoreys' }); } });
registerCommand({ names: ['LEVELS', 'RENAMELEVELS'], label: 'Levels', start: () => { useUi.setState({ dialog: 'levels' }); } });
registerCommand({ names: ['MOVESTOREY', 'MOVETOSTOREY'], label: 'Move to storey', start: () => { useUi.setState({ dialog: 'moveToStorey' }); } });

/**
 * Mitre, Butt and Swap on the corners of the selection, whatever it is (audit 2026-11-15, S13: one Joins group, not one per module): walls
 * go to the architecture module's restyleJoins, beams and strip footings to the structure module's. Steel's own Mitre and Fit join two
 * members into a cope or a fit, which is another thing, and stay in Steel.
 */
const JOIN_OWNERS: { command: string; classes: string[]; what: string }[] = [
  { command: 'architecture.restyleJoins', classes: ['IfcWall'], what: 'walls' },
  { command: 'structure.restyleJoins', classes: ['IfcFooting', 'IfcBeam'], what: 'strip footings or beams' },
];
function restyleJoins(args: Record<string, unknown>) {
  const nodes = useSession.getState().nodes;
  const selected = useUi.getState().selected;
  const calls = JOIN_OWNERS.map((o) => ({ o, ids: selected.filter((id) => o.classes.includes(nodes.get(id)?.type ?? '')) })).filter((c) => c.ids.length);
  if (!calls.length) { notify('Select the walls, beams or strip footings whose corners to change.'); return; }
  // Walls and beams together are one action: one undo step.
  void runSteps(calls.map((c) => ({ command: c.o.command, args: { ids: c.ids, ...args } })));
}
const joinTool = (label: string, id: string, icon: ToolDef['icon'], args: Record<string, unknown>): ToolDef => ({ id, label, icon, run: () => restyleJoins(args) });

/** The class's generic fields less the discipline, which the section shows as a choice of the known disciplines. */
const butDiscipline = (cls: string) => () => (useSession.getState().info?.nodeTypes.find((t) => t.type === cls)?.fields ?? []).map((f) => f.key).filter((k) => k !== 'discipline');
const viewFields = (node: NodeDto) => butDiscipline('LapinView')().filter((k) => viewShowsField(node.props.kind, k));

/** A schedule's discipline (in-app report #279): the browser lists it under that discipline's set, as a view or a sheet. */
function ScheduleDisciplineSection({ node }: { node: NodeDto }) {
  return <dl className="fields"><dt>Discipline</dt><dd><DisciplinePicker node={node} /></dd></dl>;
}

/** What the core keeps running while the workspace is open: the 3D's visibility and storeys shown, the links' looks. */
function CoreBackground() { return <><Visibility3D /><Storeys3DLooks /><LinksLook /><LinkedProjectsWatch /><LibraryImportHost /><ReferenceModelBand /><ImpactReviewHost /></>; }

/** Manage → Clash check…: the openings checked against MEP (a tab of Clash detection when the product has it, else a window of its own). */
const openingsCheck: ToolDef = {
  id: 'manage.openingsMep', label: 'Clash check…', icon: SquareDashed,
  run: () => { if (hasModule('clash')) { useClashMode.setState({ mode: 'openings' }); useUi.setState({ dialog: 'clashes' }); } else useUi.setState({ dialog: 'coordination' }); },
};

// An array's edit mode (decision 1183): its breadcrumb's item, and a command on its source alone sent as array.editSource.
arrayScopeParts.bar = ArrayCrumb;
executeRewriters.add(sourceEdit);

/**
 * The shared Modify group's tools. The group stands on the Architecture tab and, whole, in the right rail (decision 2450); the rail's
 * default folds the less used of them into three dropdowns (Transform, Edit, Element) beside the one-click Move, Copy, Rotate, Mirror,
 * Scale, Align, Trim/Extend and Delete, so it fits a window's height. Every tool keeps its id and place in Commands…, the command line and the keys.
 */
const modifyTools: ToolDef[] = [
    // Revit's Align (forum topics 109, 170, 171): a reference line, then the parallel line on the element to bring onto it.
    { id: 'modify.align', label: 'Align', icon: AlignStartVertical, shortcut: 'AL', run: () => void startCommand('ALIGN') },
    // The selection lined up or spread evenly (forum topic 395, decision 1270): one undo step.
    { id: 'modify.arrange', label: 'Align and distribute', alsoCalled: ['Distribute'], icon: AlignHorizontalDistributeCenter, shortcut: 'AD', run: () => void startCommand('ARRANGE') },
    { id: 'modify.move', label: 'Move', icon: Move, run: () => void startCommand('MOVE') },
    // A crossing window's points moved by a vector, what lies wholly inside moved whole (GitHub #130, decision 1370).
    { id: 'modify.stretch', label: 'Stretch', icon: MoveDiagonal2, run: () => void startCommand('STRETCH') },
    { id: 'modify.copy', label: 'Copy', icon: Copy, run: () => void startCommand('COPY') },
    { id: 'modify.rotate', label: 'Rotate', icon: RotateCw, run: () => void startCommand('ROTATEREF') },
    { id: 'modify.mirror', label: 'Mirror', icon: FlipHorizontal2, run: () => void startCommand('MIRROR') },
    // Copies in a row or round a centre, any element alike (decision 448).
    { id: 'modify.array', label: 'Array', icon: Grid3x3, run: () => void arraySelection() },
    // CAD's edits on elements (audit 2026-11-15, §6): walls, beams and strip footings brought to a boundary, split, copied
    // parallel; floors and ceilings trimmed or split by a line. The command line's TRIMEXTEND, SPLITELEMENT and OFFSET.
    { id: 'modify.trimExtend', label: 'Trim/Extend elements', icon: Scissors, run: () => void startCommand('TRIMEXTEND') },
    { id: 'modify.split', label: 'Split element', icon: SquareSplitHorizontal, run: () => void startCommand('SPLITELEMENT') },
    { id: 'modify.offset', label: 'Offset element', alsoCalled: ['Offset'], icon: CopyPlus, run: () => void startCommand('OFFSET') },
    { id: 'modify.delete', label: 'Delete', alsoCalled: ['Erase'], icon: Trash2, run: () => void startCommand('ERASE') },
    // Pinned where it is, as Revit pins (decision 449): not moved, turned, mirrored nor deleted until unpinned.
    { id: 'modify.pin', label: 'Pin', icon: Pin, run: () => void pinSelection(true) },
    { id: 'modify.unpin', label: 'Unpin', icon: PinOff, shortcut: 'UP', run: () => void pinSelection(false) },
    // The Structural tick on the selection (docs/plan-structural-usage.md): said load-bearing, or said not.
    { id: 'modify.structural', label: 'Structural', icon: Columns3, run: () => void markSelection(true) },
    { id: 'modify.notStructural', label: 'Not structural', icon: Columns3Cog, run: () => void markSelection(false) },
    { id: 'modify.similar', label: 'Create similar', icon: CopyCheck, shortcut: 'CS', enabled: canCreateSimilar, run: createSimilar },
    { id: 'modify.match', label: 'Match properties', icon: Pipette, shortcut: 'MA', run: () => void startCommand('MATCHPROP') },
    // A door, a window, a device or a wall-hung piece in the middle of the clear span it is in along its host (docs/plan-hosting.md H1).
    { id: 'modify.centerOnHost', label: 'Center on host', icon: AlignHorizontalJustifyCenter, run: () => void centerOnHost() },
    { id: 'modify.moveToStorey', label: 'Move to storey', icon: MoveToStoreyIcon, run: () => useUi.setState({ dialog: 'moveToStorey' }) },
    // ArchiCAD's copy to stories (a tester's wish): the selection onto several storeys at once; COPYSTOREY on the command line.
    { id: 'modify.copyToStoreys', label: 'Copy to storeys', icon: CopyToStoreysIcon, run: () => useUi.setState({ dialog: 'copyToStoreys' }) },
    // Archicad's Solid Element Operations on any elements (GitHub #130, decision 1371), when the edition has Studio.
    ...(hasModule('studio') ? [pulldownTool('modify.solidOps', 'Solid operations', SOLID_OPS_ICON, SOLID_OPS)] : []),
    // Imported references made Lapin elements, or Studio solids (decision 214).
    { id: 'modify.convertToNative', label: 'Convert to native', icon: Wand2, shortcut: 'NV', run: () => void convertToNative() },
];
/** Center on host for the selection's doors, windows, openings and wall-hosted pieces; told when nothing selected has a host along it. */
async function centerOnHost(): Promise<void> {
  const ids = alongHost(useUi.getState().selected, useSession.getState().nodes);
  if (!ids.length) { notify(t('Select a door, a window or a piece hosted on a wall first.')); return; }
  await execute('host.center', { ids });
}
const modifyById = (ids: readonly string[]): ToolDef[] => ids.flatMap((id) => modifyTools.filter((t) => t.id === id));
/** The right rail's dropdowns: tools of one kind under a button, each pressed as itself (off the ribbon, like the legacy tools). */
const railDropdowns: ToolDef[] = [
  pulldownTool('modify.railTransform', 'Transform', ModifyTransformIcon, modifyById(['modify.stretch', 'modify.array', 'modify.offset'])),
  pulldownTool('modify.railEdit', 'Edit', ModifyEditIcon, modifyById(['modify.arrange', 'modify.split', 'modify.match'])),
  pulldownTool('modify.railElement', 'Element', ModifyElementIcon, modifyById(['modify.pin', 'modify.unpin', 'modify.structural', 'modify.notStructural', 'modify.similar', 'modify.centerOnHost', 'modify.moveToStorey', 'modify.copyToStoreys', 'modify.convertToNative'])),
];

/**
 * Settings buttons that went into Manage → Project settings… (T3 step 5, decision 2640): off the ribbon, still tools, so Commands…, a
 * quick slot, My tools, a shortcut and the guide's scenes keep reaching them by their ids. Project settings lists each one.
 */
const movedToProjectSettings: ToolDef[] = [
        { id: 'manage.dxfProfiles', label: 'DXF export profiles', icon: Layers, run: () => useUi.setState({ dialog: 'dxfStandards' }) },
        { id: 'manage.cutOrder', label: 'Cut order', icon: Scissors, run: () => useUi.setState({ dialog: 'cutOrder' }) },
        { id: 'manage.classLayers', label: 'Layers by IFC class', icon: Layers, run: () => useUi.setState({ dialog: 'classLayers' }) },
        { id: 'manage.fieldAliases', label: 'Field names', icon: Braces, run: () => useUi.setState({ dialog: 'fieldAliases' }) },
        { id: 'manage.markRules', label: 'Mark rules', icon: Tags, run: () => useUi.setState({ dialog: 'markRules' }) },
        { id: 'manage.thermalSettings', label: 'Thermal settings', icon: Gauge, run: () => useUi.setState({ dialog: 'thermalSettings' }) },
        { id: 'manage.mapTypes', label: 'Map imported types', icon: ArrowRightLeft, run: () => useUi.setState({ dialog: 'mapTypes' }) },
        { id: 'manage.typePacks', label: 'Type packs', icon: PackageOpen, run: () => useUi.setState({ dialog: 'typePacks' }) },
        { id: 'manage.documentTemplates', label: 'Document templates…', icon: FileStack, run: () => useUi.setState({ dialog: 'documentTemplates' }) },
        { id: 'manage.titleBlocks', label: 'Title blocks…', icon: PanelBottomClose, run: () => useUi.setState({ dialog: 'titleBlocks' }) },
        { id: 'manage.symbols', label: 'Symbols…', icon: Shapes, run: () => openPlaceCatalog('symbols') },
        { id: 'manage.rules', label: 'Rules…', icon: Scale, run: () => useUi.setState({ dialog: 'rules' }) },
        { id: 'manage.classifications', label: 'Classifications…', icon: Tags, run: () => useUi.setState({ dialog: 'classifications' }) },
        { id: 'manage.projectFolder', label: 'Project folder', icon: FolderOpen, run: () => useUi.setState({ dialog: 'projectFolder' }) },
];

// The render tools, on View → Render and on the Render tab (forum topic 660, decision 5043: shortcuts, nothing moved).
const displayQualityTool: ToolDef = { id: 'view.displayQuality', label: 'Display quality', icon: Gauge, run: () => useUi.setState({ dialog: 'displayQuality' }) };
const renderTool: ToolDef = { id: 'view.render', label: 'Render', icon: Aperture, run: () => {
  if (useRenderProfile.getState().profile === 'drawing' || useRenderProfile.getState().profile === 'diagram') { notify('Rendering needs the medium or realistic view: View → Display quality.'); return; }
  if (useUi.getState().view !== '3d') useUi.setState({ view: '3d' });
  toggleRendering();
} };
const renderSettingsTool: ToolDef = { id: 'view.renderSettings', label: 'Render settings', icon: Aperture, run: () => useUi.setState({ dialog: 'render' }) };
const renderMovieTool: ToolDef = { id: 'view.renderMovie', label: 'Panorama and video', icon: Aperture, run: () => useUi.setState({ dialog: 'renderMovie' }) };
const renderQueueTool: ToolDef = { id: 'view.renderQueue', label: 'Render queue', icon: Aperture, run: () => useUi.setState({ dialog: 'renderQueue' }) };
// The 3D view's sun on a day and an hour, lighting it with its shadows (docs/plan-visualisation.md), kept with the view (decision 2630); its sky too.
const sunTool: ToolDef = { id: 'view.sun', label: 'Sun and shadows', icon: SunMedium, run: () => useUi.setState({ dialog: 'sun' }) };
// File → Export's Send to renderer and Send to Blender (desktop only: the browser has no file or folder to keep), as Render tab buttons.
const sendToRendererTool: ToolDef = { id: 'render.sendToRenderer', label: 'Send to renderer', icon: Send, tooltip: 'A live file Twinmotion or D5 reloads (File → Export)', run: () => useUi.setState({ dialog: 'sendToRenderer' }) };
const sendToBlenderTool: ToolDef = { id: 'render.sendToBlender', label: 'Send to Blender', icon: Send, tooltip: 'The model written into a folder the Lapin LiveSync add-on reloads (File → Export)', run: () => useUi.setState({ dialog: 'sendToBlender' }) };

const core: LapinModule = {
  id: 'core',
  name: 'Core',
  summary: 'Project, views, selection and measuring.',
  // The modify tools have no tab of their own: the modelling tabs include them (Architecture, Structure).
  // The old Clash check… button, when Clash detection is the one window.
  // Calibrate scale (G2 of docs/plan-gaussian-splats.md): started from a cloud's row or the 3D view's menu, not from the ribbon.
  legacyTools: [align3dTool, manageTempDimensionsAlias, manageDisplayPrecision, manageSunDefaults, ...movedToProjectSettings, ...railDropdowns, ...(hasModule('clash') ? [openingsCheck] : []), calibrateTool],
  sharedGroups: {
    // The corners of walls, beams and strip footings (S13): the tab's own Joins group (a wall's Join, the new-corner style) goes with it.
    joins: { label: 'Joins', tools: [joinTool('Mitre', 'core.mitre', Slash, { style: 'mitre' }), joinTool('Butt', 'core.butt', CornerDownRight, { style: 'butt' }), joinTool('Swap', 'core.swap', ArrowLeftRight, { swap: true })] },
    modify: { label: 'Modify', tools: [], small: modifyTools },
    // The group tools in a panel of their own (a tester's wish, forum topic 257); their ids stay the ones the shortcuts and My tools know.
    groups: { label: 'Group', tools: [
      { id: 'modify.group', label: 'Create group', icon: Group, shortcut: 'GP', run: () => void groupSelection() },
    ], small: [
      { id: 'modify.component', label: 'Make component', icon: Boxes, shortcut: 'CK', run: () => void makeComponent() },
      { id: 'modify.unit', label: 'Make apartment type', icon: Building2, shortcut: 'CU', run: () => void makeUnit() },
      { id: 'modify.detailSet', label: 'Add to detail set', icon: PenLine, shortcut: 'DS', run: () => void addToDetailSet() },
      { id: 'modify.ungroup', label: 'Ungroup', icon: Ungroup, shortcut: 'UG', run: () => void ungroupSelection() },
      { id: 'modify.editGroup', label: 'Edit group', icon: PencilRuler, shortcut: 'EG', run: editSelectedGroup },
      { id: 'modify.removeFromGroup', label: 'Remove from group', icon: SquareMinus, run: () => void removeFromGroup() },
    ] },
  },
  tabs: [{
    id: 'manage', label: 'Manage', order: 80,
    groups: [
      { label: 'Settings', tools: [
        // The index over the project's settings dialogs below and in the groups after (T3 step 3): nothing stored in it, every button stays.
        // Levels…: every level's name, base, height and plan range in one table (decision 2783); also at the project browser's Levels label.
        { id: 'manage.levels', label: 'Levels…', icon: Layers, run: () => useUi.setState({ dialog: 'levels' }) },
        { id: 'manage.projectSettings', label: 'Project settings…', icon: SlidersHorizontal, run: () => useUi.setState({ dialog: 'projectSettings' }) },
        materialsMenuTool,
        allTypesTool,
        { id: 'manage.standards', label: 'Drafting standards', icon: Hash, run: () => useUi.setState({ dialog: 'standards' }) },
        { id: 'manage.hatchPatterns', label: 'Hatch patterns', icon: Grid3x3, run: () => useUi.setState({ dialog: 'hatchPatterns' }) },
        { id: 'manage.objectStyles', label: 'Object styles', icon: PenTool, run: () => useUi.setState({ dialog: 'objectStyles' }) },
        { id: 'manage.location', label: 'Location', icon: MapPin, run: () => useUi.setState({ dialog: 'location' }) },
        // The reference planes nothing uses, removed on the user's choice (decision 3801).
        { id: 'manage.purgePlanes', label: 'Purge unused planes', icon: Trash2, run: () => useUi.setState({ dialog: 'purgePlanes' }) },
        // Layers named by IFC class, the mapping the office's (decision 1400; in-app idea #232).
        { id: 'manage.viewStyles', label: 'View styles', icon: SlidersHorizontal, run: () => useUi.setState({ dialog: 'viewStyles' }) },
        { id: 'manage.viewFilters', label: 'View filters', icon: Filter, run: () => openVisibility('filters') },
        // The project's 2D profiles: what wall sweeps, reveals and strip footings are swept with (decision 297).
        pulldownTool('manage.profileTools', 'Profiles', ProfileIcon, [{ id: 'manage.profiles', label: 'Profiles', icon: ProfileIcon, run: () => useUi.setState({ dialog: 'profiles' }) },
        // Cross-section profiles from libraries: Lapin's EN set, the user's tables and IFC files, a firm's folders (docs/plan-profile-libraries.md).
        { id: 'manage.profileLibraries', label: 'Profile libraries', icon: Library, run: () => useUi.setState({ dialog: 'profileLibraries' }) }]),
      ] },
      { label: 'Files', tools: [
        { id: 'manage.links', label: 'Links', icon: Link2, run: () => useUi.setState({ dialog: 'links' }) },
        // The groups and linked files shown, grey or invisible, for the project and per view (in-app report #269): the browser's Groups tab.
        { id: 'manage.groupManager', label: 'Group Manager', icon: Group, run: () => openGroupManager() },
        // The catalogue on the components (S15); its Components… button opens the list that renames and selects them.
        { id: 'manage.components', label: 'Components', icon: Boxes, run: () => openPlaceCatalog('components') },
        { id: 'manage.versions', label: 'Versions', icon: History, run: () => useUi.setState({ dialog: 'versions' }) },
        // The types imports made replaced by the project's own, the choice remembered (docs/spec-ifc.md, Î9).
        // The names the office gives to fields, read by schedules, tags and formulas (docs/plan-user-extensibility.md §11.4).
        // The marks the user builds per category: prefix, pattern of live text, suffix, numbers (decision 737).
        // Types of any kind out of the project as a .lapintypes (a types extension's file) and into it from one (docs/plan-extensions.md, §9.3).
      ] },
      // The written documents (docs/plan-documents.md): the project's information they read, and the documents from templates.
      { label: 'Documents', tools: [
        { id: 'manage.projectInfo', label: 'Project information…', icon: Info, run: () => useUi.setState({ dialog: 'projectInfo' }) },
        { id: 'manage.documents', label: 'Documents…', icon: FileText, run: () => openDocuments() },
        // The templates by where they are kept (Lapin's, the project's, this computer's), their company style (stage 4).
        // The sheets' title blocks: Lapin's, the project's and this computer's, drawn in the designer with live fields (decision 340).
        // The symbols: Lapin's, the project's and this computer's, drawn in the symbol editor, placed on views (docs/plan-user-extensibility.md §3).
        // Everything that can be placed, from every module, with one search (S15).
        { id: 'manage.placeCatalog', label: 'Place from catalogue…', icon: LayoutGrid, run: () => openPlaceCatalog() },
        // The norms the configurators read as data: stair limits, reinforcement steels and diameters, the roofs' least pitches (§5.4); every value indicative.
        // Classification systems the user brings (Uniclass, OmniClass, CCI, the office's), keynotes and shared parameters (§7.3).
        // Any table (loads, load cases, property values) read from a CSV or Excel file or pasted cells, its columns mapped, previewed and imported in one step (§7.1).
        { id: 'manage.importTable', label: 'Import table…', icon: Table2, run: () => openImportTable() },
        { id: 'manage.importProperties', label: 'Import property values…', icon: Table2, run: () => openImportTable('core.properties', 'Import property values') },
        // The materials' data (parameters, property sets) from a table, matched by name or id (forum #251).
        { id: 'manage.importMaterialData', label: 'Import material data…', icon: Table2, run: () => openImportTable(MATERIAL_IMPORT.target, MATERIAL_IMPORT.title, MATERIAL_IMPORT.defaults) },
      ] },
      // The project folder as a CDE (docs/plan-cde.md): the folder and its naming, the pre-issue checks, the issue.
      { label: 'Issue', tools: [
        // The documents the project receives (certificates, permits, studies, consultants' models), with their folders and validity (docs/plan-cde-references.md).
        { id: 'manage.references', label: 'Reference documents…', icon: FileCheck2, run: () => useUi.setState({ dialog: 'references' }) },
        { id: 'manage.check', label: 'Check', icon: ClipboardCheck, run: () => useUi.setState({ dialog: 'cdeCheck' }) },
        // Information requirements as buildingSMART IDS 1.0 files, checked on the model (docs/ids.md).
        { id: 'manage.ids', label: 'IDS…', icon: ListChecks, run: () => useUi.setState({ dialog: 'ids' }) },
        // Publish sets: named choices of sheets and views exported again in one step, as PDF and DXF (forum topic 225).
        { id: 'manage.publish', label: 'Publish…', icon: Printer, run: () => useUi.setState({ dialog: 'publish' }) },
        { id: 'manage.issue', label: 'Issue…', icon: Send, run: () => useUi.setState({ dialog: 'cdeIssue' }) },
        // The remarks on the model, exchanged as BCF (docs/plan-cde.md, stage 2).
        { id: 'manage.remarks', label: 'Model remarks…', icon: MessageSquareText, run: () => useUi.setState({ dialog: 'remarks' }) },
        // The reviewers' PDF annotations read back as remarks on the sheets (stage 3).
        { id: 'manage.sheetRemarks', label: 'Sheet remarks…', icon: MessageSquare, run: () => useUi.setState({ dialog: 'cdeRemarks' }) },
      ] },
      // Openings as solid voids and MEP checked against them (a tester's request, decision 289), run only when asked, as a report (decision 293).
      // With the clash module there is one window, Clash detection, whose Openings for MEP tab is this check (S2): its button is the module's.
      { label: 'Coordination', tools: hasModule('clash') ? [] : [openingsCheck] },
    ],
  }, {
    // Render (forum topic 660, decision 5043): the rendering tools gathered in one tab as shortcuts (nothing moved from View, Manage
    // or File): the camera, the light (Sun and sky; the light objects join its group), the materials, the render and its outputs.
    id: 'render', label: 'Render', order: 85,
    groups: [
      { label: 'Camera', tools: [cameraTool, saveView3dTool] },
      // Lights for rendering, apart from MEP (forum topic 660, decisions 5063-5066, 5068): a point, a spot aimed at a point, a panel; aimed again.
      { label: 'Lighting', tools: [sunTool, splitTool('render.placeLight', [placePointLight, placeSpotLight, placeAreaLight, aimLight])] },
      { label: 'Materials', tools: [materialsTool] },
      { label: 'Render', tools: [renderTool, renderSettingsTool, renderMovieTool, renderQueueTool, displayQualityTool] },
      { label: 'Send', shown: () => !engineInBrowser, tools: [sendToRendererTool, sendToBlenderTool] },
    ],
  }, {
    id: 'view', label: 'View', order: 90,
    groups: [
      { label: 'Views', tools: [
        { id: 'view.3d', label: '3D', icon: Box, run: () => useUi.setState({ view: '3d' }) },
        { id: 'view.plan', label: 'Plan', icon: Square, run: () => useUi.setState({ view: 'plan' }) },
        // A camera put in plan, its own 3D view (forum topic 660, decision 5040).
        cameraTool,
        // Three clicks (forum topic 247): its start, its end, then the side it looks to, shown by arrows as the pointer moves.
        { id: 'view.section', label: 'Section', icon: SectionIcon, shortcut: 'SE',
          gesture: { kind: 'threePoints', preview: sectionPreview, hint: 'click its start, its end, then the side it looks to · Esc cancels' },
          complete: async ({ points: [a, b, c] }, ctx) => {
            if (!a || !b) return;
            const { start, end } = sectionByThreeClicks(a, b, c);
            const r = await ctx.execute('view.create', { kind: 'section', start: [start.x, start.y], end: [end.x, end.y], discipline: frontDiscipline() }) as { id?: string } | null;
            if (r?.id) useUi.setState({ view: 'drawing', drawingViewId: r.id, tool: null });
          } },
        ...sectionTools,
        { id: 'view.elevations', label: 'Elevations', icon: ElevationIcon, run: () => void (async () => {
          const discipline = frontDiscipline();
          await runSteps(['south', 'east', 'north', 'west'].map((direction) => ({ command: 'view.create', args: { kind: 'elevation', direction, discipline } })));
        })() },
        // An elevation in any direction (in-app report #319): drawn in plan as a section is, its marker on the line drawn.
        freeElevationTool,
        // Another view drawn in this one, live, at its own scale (decision 576): for details, as rebar's sections across.
        insetTool,
        // A detail of an area of the view, at a larger scale (forum topic 107): a view of its own, marked here with its number and sheet.
        splitTool('view.calloutTools', [calloutTool, calloutCircleTool, calloutPolygonTool]),
        // A part of a plan with a view range of its own (forum topics 414 and 253, decision 1661): drawn, from a drafted shape, from a room.
        splitTool('view.planRegionTools', [planRegionTool, planRegionFromShapeTool, planRegionFromRoomTool]),
        // A drawing space of its own, apart from every level, for details drawn by hand (forum topic 548, decision 3874).
        { id: 'view.drafting', label: 'Drafting view', icon: PencilRuler, tooltip: NEW_DRAFTING_VIEW_HINT, run: () => void newDraftingView(frontDiscipline()) },
      ] },
      { label: 'Cut', tools: [
        splitTool('view.sectionBoxTools', [{ id: 'view.sectionBox', label: 'Section box', icon: BoxSelect, shortcut: 'BX', run: toggleSectionBox },
        { id: 'view.sectionBoxFitSelection', label: 'Section box: fit to selection', icon: BoxSelect, run: fitSectionBoxToSelection }]),
        { id: 'view.cutAtPlan', label: 'Cut at plan', icon: Scissors, run: () => void cutAtPlan() },
      ] },
      // Display quality, rendering and the sun stand before Graphics, whose many tools run past the window's edge (window of 1536 px: the render tools were out of reach).
      { label: 'Render', tools: [
        displayQualityTool,
        // The 3D view rendered by path tracing, and its image saved (docs/plan-render.md, S4): the medium and realistic views.
        splitTool('view.renderTools', [renderTool, renderSettingsTool, renderMovieTool, renderQueueTool]),
        sunTool,
      ] },
      { label: 'Graphics', tools: [
        { id: 'view.layers', label: 'Visibility', icon: Layers3, shortcut: 'VV', run: () => useUi.setState({ dialog: 'visibility' }) },
        { id: 'view.range', label: 'View range', icon: Ruler, run: () => useUi.setState({ dialog: 'viewRange' }) },
        { id: 'view.settings', label: 'View settings', icon: SlidersHorizontal, run: () => useUi.setState({ dialog: 'viewSettings' }) },
        { id: 'view.storeys', label: 'Storeys shown', icon: Layers, run: () => useUi.setState({ dialog: 'planStoreys' }) },
        { id: 'view.keyPlan', label: 'Key plan', icon: Compass, run: () => useUi.setState((s) => ({ keyPlan: !s.keyPlan })) },
        { id: 'view.split', label: 'Split', icon: SquareSplitHorizontal, run: () => { const s = useUi.getState(); if (s.panes.length > 1) closePane(1); else splitPane('row'); } },
        { id: 'view.window', label: 'New window', icon: AppWindow, run: () => { const s = useUi.getState(); if (isDesktop()) void openViewWindow(s.panes[s.pane]); else notify('A view in a window of its own needs the desktop app.'); } },
        // Shaded → edges → X-ray → wireframe (report #142); X-ray is also a button of its own.
        { id: 'view.style', label: 'Visual style', icon: Eye, run: () => { const next = nextVisualStyle(useUi.getState().visualStyle); useUi.setState({ visualStyle: next }); if (next === 'xray') notify(XRAY_NOTICE); } },
        { id: 'view.xray', label: 'X-ray', icon: ScanEye, run: () => { const next = xraySwitched(useUi.getState().visualStyle); useUi.setState({ visualStyle: next }); notify(xrayNotice(next)); } },
        { id: 'view.fog', label: 'Fog', icon: CloudFog, run: () => useUi.setState((s) => ({ fog: !s.fog })) },
        // For the eyes only (decision 247): the plan's background grid (F7) and every line one pixel (TL); sheets and PDFs keep their pens.
        { id: 'view.grid', label: 'Grid', icon: Grid3x3, run: toggleGrid },
        // The internal origin, the project base point and the survey point in plans and 3D (decision 445): the project's switch, one undo step.
        { id: 'view.locationPoints', label: 'Coordinate points', icon: MapPin, run: () => { const shown = !useLocation.getState().loc.show; void setLocationShown(shown); notify(shown ? 'The internal origin, the base point and the survey point are shown in plans and 3D.' : 'The project\'s points are hidden.'); } },
        // Thin lines lives in the status/command bar toggle (THIN, shortcut TL) to save ribbon space (forum topic 296).
        // The shapes drafted on plans, sections and reference planes, as lines on their planes in 3D (decision 312).
        { id: 'view.drafts3d', label: 'Drafts in 3D', icon: PenLine, run: toggleDrafts3d },
        // An imported DXF's drawing on its view's plane in 3D (decision 382), on by default; each import and link has its own switch too.
        { id: 'view.dxf3d', label: 'DXF in 3D', icon: PenLine, run: () => { toggleDxf3d(); notify(useDisplay.getState().dxf3d ? 'Imported DXF drawings are shown in 3D on their views\' planes.' : 'Imported DXF drawings are hidden in 3D.'); } },
        // Navigating in 3D (report #89, viewport/navigate3d.ts): the wheel zooms to the point under the cursor, a drag orbits round the selection; kept on this computer.
        // Zoom to area (forum topic 391, viewport/zoomArea.ts): a box over the 3D view, the camera goes there; the same ZOOM as a plan's window.
        { id: 'view.zoomArea', label: 'Zoom region', icon: ZoomIn, run: () => void startCommand('ZOOM') },
        { id: 'view.zoomToCursor', label: 'Zoom to cursor', icon: ZoomIn, run: () => { toggleZoomToCursor(); notify(useDisplay.getState().zoomToCursor ? 'The wheel zooms to the point under the cursor.' : 'The wheel zooms to the middle of the 3D view.'); } },
        { id: 'view.orbitSelection', label: 'Orbit around selection', icon: Orbit, run: () => { toggleOrbitSelection(); notify(useDisplay.getState().orbitSelection ? 'The 3D view orbits round the selection, or the point under the cursor.' : 'The 3D view orbits round its middle.'); } },
        // A selected element pressed, held still a moment and dragged in 3D moves, snapped (docs/plan-3d-modelling.md, report #104); off, the drag orbits.
        { id: 'view.dragMove3d', label: 'Drag to move in 3D', icon: Move, run: () => { toggleDragMove3d(); notify(useDisplay.getState().dragMove3d ? 'A selected element held still for a moment in 3D, then dragged, moves, snapped to the others.' : 'A drag in 3D orbits, even on the selection.'); } },
        // The gizmo on the selection in 3D (in-app idea #322, forum topic 541; docs/plan-gizmo-universal.md): off, in Studio (the default) or always; Move, Copy and Rotate show their own handles whatever the mode.
        splitTool('view.gizmoTools', [
          { id: 'view.gizmo3d', label: 'Gizmo: next mode', icon: Move3d, run: () => { cycleGizmoMode(); notify(gizmoNotice(useDisplay.getState().gizmoMode)); } },
          { id: 'view.gizmoOff', label: 'Gizmo: off', icon: Move3d, run: () => { setGizmoMode('off'); notify(gizmoNotice('off')); } },
          { id: 'view.gizmoStudio', label: 'Gizmo: in Studio', icon: Move3d, run: () => { setGizmoMode('studio'); notify(gizmoNotice('studio')); } },
          { id: 'view.gizmoAlways', label: 'Gizmo: always', icon: Move3d, run: () => { setGizmoMode('always'); notify(gizmoNotice('always')); } },
        ]),
        // Drill-down picking (platform/assemblies.ts): a part picks its whole first, then a level deeper each click; off by default, kept on this computer.
        { id: 'view.drillSelect', label: 'Drill into assemblies', icon: ListTree, run: () => { toggleDrillSelect(); notify(useDisplay.getState().drillSelect ? 'A click picks the whole first, then its parts one level at a time; Esc steps back up.' : 'A click picks the element under the cursor (a group\'s member, its group).'); } },
        // The drawing methods palette (forum topic 352, decision 1021): a drawing tool's methods as icons over the view; kept on this computer.
        { id: 'view.methodPalette', label: 'Drawing methods palette', icon: Shapes, run: toggleMethodPalette },
        // The reference planes' quads in 3D (docs/plan-studio-thick.md); their marks in plans and sections stay.
        { id: 'view.refPlanes', label: 'Reference planes', icon: Frame, run: () => useUi.setState((s) => ({ refPlanes: !s.refPlanes })) },
        // The cutter bodies' ghosts in 3D (decision 1233): hidden, they still cut; nothing is deleted or stored.
        { id: 'view.cutters', label: 'Cutters', icon: Scissors, run: () => {
          useUi.setState((s) => ({ cutters: !s.cutters }));
          notify(useUi.getState().cutters ? 'Cutters shown in 3D: their edges in orange, through what hides them.' : 'Cutters hidden in 3D: they still cut their assembly.');
        } },
        // Which sections are marked in the view in front, by layer (docs/sections.md, decision 223).
        { id: 'view.sections', label: 'Sections…', icon: SectionIcon, run: () => useUi.setState({ dialog: 'sections' }) },
        // The reinforcement as tubes in 3D (docs/plan-rebar.md, decision 221): asked of the engine while on, freed when off.
        { id: 'view.rebar3d', label: 'Bars in 3D', icon: Cable, run: () => { void import('../../viewport/rebar3d').then(({ toggleRebar3d }) => toggleRebar3d()); } },
        // The openings as translucent voids in 3D (decision 289): asked of the engine while on. In a plan, section or
        // elevation the view in front draws them itself, crossed and marked, as it prints them (decision 290).
        { id: 'view.openingVoids', label: 'Opening voids', icon: SquareDashed, run: () => {
          const s = useUi.getState();
          if (s.view === '3d') useUi.setState({ openingVoids: !s.openingVoids });
          else void toggleVoids2d();
        } },
        // The clash report's open clashes as red clouds with their numbers in the plan, section or elevation in front (decision 293), on the screen only.
        { id: 'view.clashMarks', label: 'Clash marks', icon: Cloud, run: () => void toggleClashMarks().then((on) => { if (on == null) notify('Open a plan, section or elevation to mark the clashes in.'); }) },
      ] },
      // Which side the project browser and the properties stand on (decision 427, report #123); kept on this computer.
      { label: 'Panels', tools: [pulldownTool('view.panels', 'Browser left, Properties right', PanelsTopLeft, [
        { id: 'view.panels.default', label: 'Browser left, Properties right', icon: PanelsTopLeft, run: () => { setLayout('default'); notify('The project browser stands on the left and the properties on the right.'); } },
        { id: 'view.panels.swapped', label: 'Browser right, Properties left', icon: PanelsTopLeft, run: () => { setLayout('swapped'); notify('The project browser stands on the right and the properties on the left.'); } },
        { id: 'view.panels.bothLeft', label: 'Both panels on the left', icon: PanelsTopLeft, run: () => { setLayout('bothLeft'); notify('The project browser and the properties are stacked on the left; drag the divider between them.'); } },
        { id: 'view.panels.bothRight', label: 'Both panels on the right', icon: PanelsTopLeft, run: () => { setLayout('bothRight'); notify('The project browser and the properties are stacked on the right; drag the divider between them.'); } },
        // Dragging a header moves a panel (decision 755); these are the keyboard way to float a panel or dock it back.
        { id: 'view.panels.floatBrowser', label: 'Float or dock the project browser', icon: PanelsTopLeft, run: () => toggleFloat('browser', { w: window.innerWidth, h: window.innerHeight }) },
        { id: 'view.panels.floatProps', label: 'Float or dock the properties', icon: PanelsTopLeft, run: () => toggleFloat('props', { w: window.innerWidth, h: window.innerHeight }) },
        // The project map (docs/plan-archicad-interface.md, A4): the levels, views and sheets as one tree, a window over the view.
        { id: 'view.panels.projectMap', label: 'Project map', icon: FolderTree, run: toggleProjectMap },
        // The tool column (A3): the ribbon's tools by function in a column at the left edge.
        { id: 'view.panels.toolColumn', label: 'Tool column', icon: PanelLeft, run: toggleToolColumn },
      ])] },
      // Selecting and clearing up in 3D (docs/groups.md): a region, and hiding for now, with Revit's keys.
      { label: 'Select', tools: [
        { id: 'view.selectRegion', label: 'Select region', icon: BoxSelect, shortcut: 'SR', run: () => { if (useUi.getState().view !== '3d') useUi.setState({ view: '3d' }); toggleRegion3d(); } },
        // Archicad's Marquee (forum topic 488, decision 3131): a rectangle or polygon kept on a plan or a 2D view, selecting what is in it.
        { id: 'view.marquee', label: 'Marquee', icon: SquareDashed, shortcut: 'MQ', tooltip: 'Draw a rectangle or polygon that stays on the plan and selects what is in it', run: () => void startCommand('MARQUEE') },
        // In a plan, section or elevation in front, its own temporary hide and isolate (forum topic 73).
        splitTool('view.hideTools', [{ id: 'view.hide', label: 'Hide', icon: EyeOff, shortcut: 'HH', run: hideHere },
        { id: 'view.isolate', label: 'Isolate', icon: Focus, shortcut: 'HI', run: isolateHere },
        { id: 'view.unhide', label: 'Show all', icon: Eye, shortcut: 'HR', run: resetHere }]),
        // Elements by class, type, storey, material or a property, in the view in front or the project (forum topic 73).
        { id: 'view.quickSelect', label: 'Quick select', icon: ListFilter, shortcut: 'QS', run: () => useUi.setState({ dialog: 'quickSelect' }) },
        // One GlobalId or a pasted list: selected and shown, in the view in front or the first view that shows them (issue #160).
        { id: 'view.findById', label: 'Find by GlobalId', icon: Hash, run: () => useUi.setState({ dialog: 'findById' }) },
      ], small: [
        { id: 'view.graphicsVg', label: 'Graphics (VG)', icon: Layers3, shortcut: 'VG', run: () => useUi.setState({ dialog: 'visibility' }) },
        // The 3D view in front's storeys (report #29): the active storey alone, with those below, or every storey again.
        pulldownTool('view.storeys3d', 'Active storey only in 3D', Layers, [{ id: 'view.3dActiveStorey', label: 'Active storey only in 3D', icon: Layers, run: () => void setStoreys3d({ mode: 'active' }) },
        { id: 'view.3dStoreyAndBelow', label: 'Active storey and below in 3D', icon: Layers, run: () => void setStoreys3d({ mode: 'below' }) },
        { id: 'view.3dAllStoreys', label: 'All storeys in 3D', icon: Layers, run: () => void showAllStoreys3d() }]),
      ] },
      // The same ids as the app's own commands (app/commands.ts): one entry in the shortcuts, its keys in the tooltip.
      { label: 'Interface', tools: [
        { id: 'app.interface', label: 'Interface…', icon: PanelsTopLeft, run: () => useUi.setState({ dialog: 'interface' }) },
        { id: 'app.preferences', label: 'Preferences…', icon: SlidersHorizontal, run: () => useUi.setState({ dialog: 'preferences' }) },
        { id: 'app.shortcuts', label: 'Keyboard shortcuts…', icon: Keyboard, run: () => useUi.setState({ dialog: 'shortcuts' }) },
        { id: 'app.quickTools', label: 'Quick tools…', icon: LayoutGrid, run: () => useUi.setState({ dialog: 'quickTools' }) },
        { id: 'app.myTools', label: 'Customize My tools…', icon: Star, run: () => useUi.setState({ dialog: 'myTools' }) },
        // The model assistant (docs/plan-assistant.md): the desktop's only, absent from the web build.
        ...(import.meta.env.VITE_ENGINE !== 'worker' && assistantAvailable()
          ? [{ id: 'app.assistant', label: 'Assistant', icon: Bot, run: () => showPropsTab('assistant') }] : []),
      ] },
    ],
  }],
  // An opening void's label is held by its opening (a roof window's by its roof) where a view draws the voids (decision 292).
  grips: {
    LapinView: (n, v) => [...sectionGrips(n, v), ...sectionFarGrips(n), ...elevationFarGrips(n, v), ...cropGrips(n), ...cameraGrips(n, v)], LapinInset: insetGrips, LapinCallout: (n, v) => calloutGrips(n, v), IfcOpeningElement: voidLabelGrips, IfcAnnotation: planRegionGrips,
    // Where an element's hatch starts, dragged in a plan, an elevation or a section (stage 3 of the material graphics).
    ...Object.fromEntries([...HATCH_ORIGIN_TYPES].filter((c) => c !== 'IfcRoof').map((c) => [c, (n: NodeDto, v?: GripView) => hatchOriginGrips(n, v)])),
    IfcRoof: (n, v) => [...voidLabelGrips(n, v), ...hatchOriginGrips(n, v)],
    // An array's start and end on its first item (forum topic 381, decision 1176), in a plan.
    // And a placed symbol's controls (GitHub #69, decision 1373), clicked to set its fields, turn or flip it.
    '*': (n, v) => [...(v?.frame ? [] : arrayGrips(n, useSession.getState().nodes)), ...symbolControlGrips(n, useSession.getState().nodes)],
  },
  references: { LapinView: (n) => [...sectionRefs(n), ...sectionFarLine(n)] },
  placeSources: corePlaceSources,
  // An element of a link held apart, selected by its key (linkId#GlobalId): read-only, from its source (docs/plan-federation-chunks.md, S2b).
  subSelectionPanels: { LapinLink: LinkedElementPanel },
  dialogs: { classLayers: ClassLayersDialog, insetPick: InsetPickDialog, placeCatalog: PlaceCatalogDialog, components: ComponentsDialog, importIfc: ImportIfcDialog, materials: MaterialsDialog, standards: StandardsDialog, materialStandards: MaterialStandardsDialog, materialGraphicsSets: MaterialGraphicsSetsDialog, hatchPatterns: HatchPatternsDialog, visibility: VisibilityDialog, viewRange: ViewRangeDialog, objectStyles: ObjectStylesDialog, dxfStandards: DxfStandardsDialog, location: LocationDialog, cutOrder: CutOrderDialog, moveToStorey: MoveToStoreyDialog, copyToStoreys: CopyToStoreysDialog, newLevels: NewLevelsDialog, levels: LevelsDialog, shopDrawing: ShopDrawingDialog, browserSets: BrowserSetsDialog, links: LinksDialog, versions: VersionsDialog, remote: RemoteDialog, remoteSave: SaveToServerDialog, remoteClone: OpenFromServerDialog, cdeAdmin: CdeAdminDialog, mapTypes: MapTypesDialog, fieldAliases: FieldAliasesDialog, markRules: MarkRulesDialog, typePacks: TypePacksDialog, projectTypes: ProjectTypesDialog, planStoreys: PlanStoreysDialog, viewSettings: ViewSettingsDialog, viewStyles: ViewStylesDialog, exportMesh: ExportMeshDialog, sendToRenderer: SendToRendererDialog, sendToBlender: SendToBlenderDialog, exportHtml: ExportHtmlDialog, connectAgent: ConnectAgentDialog, projectFolder: ProjectFolderDialog, references: ReferencesDialog, cdeIssue: IssueDialog, publish: PublishDialog, documents: DocumentsDialog, documentTemplates: TemplatesDialog, titleBlocks: TitleBlocksDialog, symbols: SymbolsDialog, rules: RulesDialog, classifications: ClassificationsDialog, importTable: ImportTableDialog, saveSymbol: SaveSymbolDialog, saveHatch: SaveHatchDialog, projectInfo: ProjectInfoDialog, cdeCheck: CheckDialog, ids: IdsDialog, remarks: RemarksDialog, cdeRemarks: SheetRemarksDialog, displayQuality: DisplayQualityDialog, displayPrecision: DisplayPrecisionDialog, sunDefaults: SunDefaultsDialog, render: RenderDialog, renderMovie: RenderMovieDialog, renderQueue: RenderQueueDialog, [TEMP_DIM_DIALOG]: TempDimPropertiesDialog, sun: SunDialog, exportExchange: ExchangeExportDialog, exportSelection: ExportSelectionDialog, exportJg: JgExportDialog, sections: SectionsDialog, coordination: CoordinationDialog, profiles: ProfilesDialog, profileLibraries: ProfileLibrariesDialog, quickSelect: QuickSelectDialog, findById: FindByIdDialog, purgePlanes: PurgePlanesDialog, fieldsInspector: FieldsInspectorDialog, elementGraphics: ElementGraphicsDialog, thermalSettings: ThermalSettingsDialog },
  background: CoreBackground,
  // Angular temporary dimensions (decision 738): the angle a straight wall or beam selected makes where it meets another, and the segment's while one is drawn.
  planOverlays: [AngleDims],
  // A level selected in a section or an elevation: its distances to the levels below and above and its marker's number, typed to move it (forum topic 404, decision 4984).
  drawingOverlays: [LevelDimsInView],
  // A level move under review (forum topic 404): where the reshaped elements would stand.
  // A pick tool's ghost in 3D (an Attach tool: the ends as the engine would build them on the element under the cursor).
  overlays3d: [ImpactReview3D, Align3DReference, PickGhost3D],
  propertySections: [
    { id: 'group', label: 'Group', classes: ['IfcGroup'], component: GroupSection },
    // A linked DXF selected in a plan (in-app report #274): its placement, display, layers and file.
    { id: 'xref', label: 'Linked DXF', classes: ['LapinLink'], shows: (n) => n.props.kind === 'xref', component: XrefSection, replacesFields: () => true },
    // The element's layer (decision 1400): a group only once it is classed as one element.
    { id: 'layer', label: 'Layer', classes: ['*'], shows: (n) => filedClass(n.type) && (n.type !== 'IfcGroup' || typeof n.props.ifcClass === 'string' || typeof n.props.layer === 'string'), component: LayerSection },
    // What a light fixture, a lamp or a glowing element gives off (docs/plan-render.md, S2).
    { id: 'light', label: 'Light', classes: ['*'], shows: isLightish, component: LightSection },
    // U-value and R from the layers (EN ISO 6946; issue #67).
    { id: 'thermal', label: 'Thermal', classes: THERMAL_CLASSES, component: ThermalSection },
    // What its top and bottom are attached to (docs/plan-attach-to.md §4.4), the classes that attach the engine's.
    { id: 'attachments', label: 'Attached', classes: ['*'], shows: (n) => attachable(n.type), component: AttachmentsSection },
    { id: 'array', label: 'Array', classes: ['*'], shows: (n) => arrayOf(n, useSession.getState().nodes) !== null, component: ArraySection },
    // Each end joining automatically or not (the forum's topic #50, decision 546).
    // Structural (load-bearing), ticked, cleared or by rule (docs/plan-structural-usage.md, decision 866).
    { id: 'structural', label: 'Structural', classes: [...STRUCTURAL_CLASSES, ...STRUCTURAL_TYPES], component: StructuralSection },
    { id: 'autoJoin', label: 'Joins', classes: ['IfcWall', 'IfcBeam', 'IfcFooting'], shows: (n) => isPathElement(n.props), component: AutoJoinSection },
    { id: 'titleBlock', label: 'Title block', classes: ['LapinSheet'], component: SheetSection, fieldKeys: butDiscipline('LapinSheet') },
    { id: 'scheduleDiscipline', label: 'Discipline', classes: ['LapinSchedule'], component: ScheduleDisciplineSection, fieldKeys: butDiscipline('LapinSchedule') },
    { id: 'storeyLevels', label: 'Levels', classes: ['IfcBuildingStorey'], component: StoreySection, replacesFields: () => true },
    // An elevation's direction (in-app report #319): north, south, east, west or custom with its angle (view.setDirection, its marker turned with it).
    { id: 'elevationView', label: 'Direction', classes: ['LapinView'], shows: isDirectedElevation, component: ElevationDirectionSection },
    // Any 3D view's camera (forum topic 660, decision 5042): its projection and field of view; a saved one's eye and target.
    { id: 'camera', label: 'Camera', classes: ['LapinView'], shows: is3dView, component: CameraSection },
    { id: 'viewSettings', label: 'View settings', classes: ['LapinView'], component: ViewSettingsSection, fieldKeys: viewFields },
    { id: 'inset', label: 'Inset view', classes: ['LapinInset'], component: InsetSection, replacesFields: () => true },
    { id: 'callout', label: 'Detail callout', classes: ['LapinCallout'], component: CalloutSection, replacesFields: () => true },
    { id: 'planRegion', label: 'Plan region', classes: ['IfcAnnotation'], shows: isPlanRegion, component: PlanRegionSection, replacesFields: () => true },
    // The symbol a section, an elevation, a grid axis, a level, a callout or a view is marked with (docs/plan-user-extensibility.md §3.3).
    { id: 'markerSymbol', label: 'Marker symbol', classes: ['LapinView', 'IfcGrid', 'IfcBuildingStorey', 'LapinInset', 'LapinCallout', 'IfcAnnotation'], shows: (n) => slotsFor(n).length > 0, component: MarkerSymbolSection },
  ],
  hotbar: [
    { id: 'select', label: 'Select', icon: MousePointer2, shortcut: 'Esc', run: () => setTool(null) },
    measure,
  ],
};

export default core;
