/** Structural analysis: stage S0 (docs/plan-fem.md §8: load cases, loads on a plan, the combinations, the IFC Structural Analysis View) and S1b (§9.6: Run analysis, the results, the diagrams in 3D, the bars' releases). */

import { ArrowDown, ArrowDownToLine, FileUp, ListChecks, Play, Weight } from 'lucide-react';
import { SupportCustomIcon, SupportFixedIcon, SupportPinnedIcon, SupportRollerIcon, SupportRollerXIcon, SupportRollerYIcon } from '../../icons';
import type { LapinModule, ToolDef } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { lazyPart } from '../../platform/lazyPart';
import { areaLoadArgs, lineLoadArgs, pointLoadArgs } from './loads';
import { openImportTable } from '../core/tables/tables';
import { currentLoad, LoadOption, useLoadPrefs } from './prefs';
import { activate } from '../../platform/modules';
import { pulldownTool, splitTool } from '../../shell/pulldown';
import type { NodeDto } from '../../engine/protocol';
import { OccupancySection } from './OccupancySection';
import { BAR_CLASSES } from './results';
import { DESIGN_CLASSES } from './checks';
import { runAnalysis } from './useResults';
import { AnalysisWatch } from './watch';
import { AnalysisCard } from './AnalysisCard';
import { Analysis3D } from './Analysis3D';
import { Mode3D, ModeCard } from './Mode3D';
import { ShellContours3D } from './ShellContours3D';
import { ShellContoursPlan } from './ShellContours';
import { ReleasesSection } from './ReleasesSection';
import { ChecksProps } from './ChecksProps';
import { SupportSection } from './SupportSection';
import { NodeSupportSection } from './NodeSupportSection';
import { SupportOption } from './SupportOption';
import { Supports3D, SupportNodesDrawing, SupportNodesPlan } from './SupportOverlays';
import { supportTarget, SUPPORT_TOOLS_ID, supportToolId, type SupportPreset, type SupportsDto } from './nodeSupports';
import { query } from '../../engine/session';
import { SUPPORT_CLASSES } from './stability';
import { Utilisation3D } from './Utilisation3D';
import { UtilisationPlan } from './Utilisation3D';

// Fetched the first time it is opened (platform/lazyPart.tsx).
const LoadsDialog = lazyPart(() => import('./LoadsDialog').then((m) => m.LoadsDialog), { title: 'Loads' });

const ResultsDialog = lazyPart(() => import('./ResultsDialog').then((m) => m.ResultsDialog), { title: 'Analysis results' });

const AreaOption = () => <LoadOption kind="area" />;
const LineOption = () => <LoadOption kind="line" />;
const PointOption = () => <LoadOption kind="point" />;

/** The value typed in the bar, the case and the zone chosen; a message and null when the value does not read. */
function chosen(kind: 'area' | 'line' | 'point') {
  const l = currentLoad(kind);
  if (l.value == null) { notify('Type the load\'s value (more than 0) in the bar first.'); return null; }
  if (l.also == null) { notify('Type the moving load\'s other positions as dx, dy pairs separated by ;, or leave them empty.'); return null; }
  return { value: l.value, caseId: l.caseId, zone: l.zone, also: l.also };
}

const cases: ToolDef = { id: 'analysis.cases', label: 'Load cases…', icon: ListChecks, run: () => useUi.setState({ dialog: 'analysisLoads' }) };
const importLoads: ToolDef = { id: 'analysis.importLoads', label: 'Import loads…', icon: FileUp, run: () => openImportTable('analysis.loads', 'Import loads') };
const importCases: ToolDef = { id: 'analysis.importCases', label: 'Import load cases…', icon: FileUp, run: () => openImportTable('analysis.cases', 'Import load cases') };
const runTool: ToolDef = { id: 'analysis.run', label: 'Run analysis', icon: Play, run: () => void runAnalysis() };
const area: ToolDef = {
  id: 'analysis.areaLoad', label: 'Area load', icon: ArrowDownToLine, options: AreaOption,
  gesture: { kind: 'polygon' },
  complete: async ({ points }, ctx) => { const c = chosen('area'); if (c) await ctx.execute('analysis.addAreaLoad', areaLoadArgs(ctx.storeyId, points, c.value, c.caseId, c.zone)); },
};
const line: ToolDef = {
  id: 'analysis.lineLoad', label: 'Line load', icon: Weight, options: LineOption,
  gesture: { kind: 'twoPoints', repeat: true },
  complete: async ({ points: [a, b] }, ctx) => { const c = chosen('line'); if (c) await ctx.execute('analysis.addLineLoad', lineLoadArgs(ctx.storeyId, a, b, c.value, c.caseId, c.zone)); },
};
const point: ToolDef = {
  id: 'analysis.pointLoad', label: 'Point load', icon: ArrowDown, options: PointOption,
  gesture: { kind: 'point' },
  complete: async ({ points: [p] }, ctx) => { const c = chosen('point'); if (c) await ctx.execute('analysis.addPointLoad', pointLoadArgs(ctx.storeyId, p, c.value, c.caseId, c.zone, c.also)); },
};
/** One choice of the Support tool: a node, or a point of a beam, picked in a view gets a support with this preset (the tool's bar names it). */
const supportChoice = (preset: SupportPreset, label: string, icon: ToolDef['icon']): ToolDef => ({
  id: supportToolId(preset), label, icon, options: () => <SupportOption preset={preset} />,
  gesture: { kind: 'point' },
  complete: async (input, ctx) => {
    const data = await query<SupportsDto>('analysis.supports', { bars: true });
    const target = data ? supportTarget(data, input, ctx.storeyId) : null;
    if (!target) { notify('Pick an analysis node or a point on a beam to place the support on.'); return; }
    // A node is placed by its id; a point on a beam between its nodes by that point and the beam, which the analysis cuts there.
    await ctx.execute('analysis.placeSupport', target.kind === 'node' ? { node: target.node, preset } : { at: target.at, host: target.host, preset });
  },
});
const supportChoices: ToolDef[] = [
  supportChoice('fixed', 'Fixed support', SupportFixedIcon),
  supportChoice('pinned', 'Pinned support', SupportPinnedIcon),
  supportChoice('roller', 'Roller (allows X and Y)', SupportRollerIcon),
  supportChoice('rollerAlongX', 'Roller (allows X only)', SupportRollerXIcon),
  supportChoice('rollerAlongY', 'Roller (allows Y only)', SupportRollerYIcon),
  supportChoice('custom', 'Custom support', SupportCustomIcon),
];

/** Create similar on a load: its tool with its value, case and zone (the value as the bar shows it). */
const likeLoad = (kind: 'area' | 'line' | 'point', tool: ToolDef) => (n: NodeDto) => {
  const p = useLoadPrefs.getState();
  const value = typeof n.props.value === 'number' ? String(Math.abs(n.props.value)) : p.values[kind];
  useLoadPrefs.setState({ values: { ...p.values, [kind]: value }, caseId: typeof n.props.caseId === 'string' ? n.props.caseId : p.caseId, zone: typeof n.props.zone === 'string' ? n.props.zone : null });
  activate(tool);
};

/** Forum topic 439, tabs step: the three kinds of load under one button, the two imports under another; each keeps its id and letters. */
const loadTools: ToolDef = splitTool('analysis.loadTools', [area, line, point]);
/** The Supports group's one button, split as the loads' is: its arrow lists Fixed, Pinned, the three Rollers and Custom. It keeps the Support tool's old id, so a quick slot or a key bound to it still presses the choice shown. */
const supportTools: ToolDef = splitTool(SUPPORT_TOOLS_ID, supportChoices);
const importTools: ToolDef = pulldownTool('analysis.importTools', 'Import loads…', importLoads.icon, [importLoads, importCases]);

const analysis: LapinModule = {
  id: 'analysis',
  name: 'Structural analysis',
  summary: 'Load cases, loads, EN 1990 combinations, the linear static analysis of frames with its diagrams, and the IFC Structural Analysis View.',
  tabs: [{
    // The Structure tab's group.
    id: 'structure', label: 'Structure', order: 30, include: ['groups'],
    groups: [{ label: 'Loads', tools: [cases, loadTools, runTool], small: [importTools] }, { label: 'Supports', tools: [supportTools] }],
  }],
  dialogs: { analysisLoads: LoadsDialog, analysisResults: ResultsDialog },
  similar: { IfcStructuralPlanarAction: likeLoad('area', area), IfcStructuralCurveAction: likeLoad('line', line), IfcStructuralPointAction: likeLoad('point', point) },
  background: AnalysisWatch,
  overlays: [AnalysisCard, ModeCard],
  overlays3d: [Analysis3D, ShellContours3D, Utilisation3D, Mode3D, Supports3D],
  planOverlays: [ShellContoursPlan, UtilisationPlan, SupportNodesPlan],
  drawingOverlays: [SupportNodesDrawing],
  propertySections: [
    { id: 'occupancy', label: 'Imposed load', classes: ['IfcSpace'], component: OccupancySection },
    { id: 'analysis', label: 'Analysis', classes: [...BAR_CLASSES], component: ReleasesSection },
    { id: 'analysisSupport', label: 'Analysis support', classes: [...SUPPORT_CLASSES], component: SupportSection },
    { id: 'analysisNodeSupport', label: 'Node support', classes: ['IfcStructuralPointConnection'], component: NodeSupportSection },
    { id: 'analysisChecks', label: 'Design checks', classes: [...BAR_CLASSES, ...DESIGN_CLASSES], component: ChecksProps },
  ],
};

export default analysis;
