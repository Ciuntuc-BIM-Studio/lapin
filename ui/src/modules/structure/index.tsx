/** Structure: columns (their capitals and drop panels), beams, strip and pad foundations, piles and pile caps (the engine's structure module). */

import { ArrowLeftRight, CornerDownRight, Grid3x3, Layers3, Slash } from 'lucide-react';
import { BeamIcon, ColumnIcon, CurvedBeamIcon, PadFootingIcon, PadsUnderColumnsIcon, PileCapIcon, PileIcon, PilesUnderFootingsIcon, StripFootingIcon } from '../../icons';
import { columnSnapPoints, underColumnsArgs } from './padLevel';
import type { Gesture, Grip, LapinModule, RefLine, ToolDef } from '../../platform/module';
import { flipAcross, pathGrips, pathRef, pt, withSplit } from '../../viewport/gripKit';
import { arcOf } from '../../viewport/arc';
import { num, typeOf, usageOf } from '../../engine/model';
import { BeamPlaceOption, beamGrips3d, beamPlaceArgs, beamSectionGrips, heightArgs, placesInSpace } from './beamPlace';
import { activate } from '../../platform/modules';
import { TypeOption, typeArg, useTypePick } from './typePick';
import { AnchorPicker } from '../../shell/AnchorPicker';
import { COLUMN_TOOL, columnBox, columnGhost, columnHeight, columnInsertion, leanFromTop, leanGhost } from './columnAnchor';
import type { NodeDto } from '../../engine/protocol';
import { notify, useUi } from '../../app/store';
import { ensureStorey, execute, useSession } from '../../engine/session';
import { StructureSection } from './StructureSection';
import { sameKind } from '../../shell/params';
import { lazyPart } from '../../platform/lazyPart';
import { StripOption, stripArgs, useStripPrefs, wallTypes } from './stripOptions';
import { withAutoJoinMenus } from '../core/autoJoin';
import { arcAlias, chainTool, setChainMode } from '../core/chainTool';
import { openTypeDialog } from '../../shell/typeToEdit';
import { DimRefChoice } from '../../viewport/LineTempDims';
import { MemberDims } from './MemberTempDims';
import { BeamToolProperties, ColumnToolProperties } from './toolProps';
import { BeamOffsetOption, BeamSlopeOption, ColumnLeanOption, ColumnOffsetOption, ColumnTopClickOption, ColumnTopOffsetOption, beamArgs, columnArgs, columnLeanArgs, columnTopArgs, useColumnTopClick } from './beamOptions';
import { PileCapOption, PileOffsetOption, capArgs, pileArgs, setPilePrefs, usePilePrefs } from './pileOptions';
import { underFootingsArgs, underFootingsIds } from './piles';
import { ask, numberField } from '../../shell/AskBox';
import { splitTool } from '../../shell/pulldown';
import { memberFramesSchedule, replaceFrameLines, trussFromLines } from './memberFrames';
import { MemberFrameSection } from './MemberFrameSection';

// Fetched the first time each is opened (platform/lazyPart.tsx).
const FoundationsUnderWallsDialog = lazyPart(() => import('./FoundationsUnderWallsDialog').then((m) => m.FoundationsUnderWallsDialog), { title: 'Foundations under walls' });
const StructureTypesDialog = lazyPart(() => import('./StructureTypesDialog').then((m) => m.StructureTypesDialog), { title: 'Structure types' });

const column: ToolDef = {
  id: 'structure.column', label: 'Column', icon: ColumnIcon, shortcut: 'CL',
  // The point of the column's box at the cursor (forum topic 226): its centre, a corner or an edge's middle; F4 steps through them.
  anchor: 'box',
  properties: ColumnToolProperties,
  // One click, or with the bar's Top by click two: the base point, then the top's (docs/plan-slanted-members.md S3–S4), the lean
  // shown as it would stand while the cursor moves.
  get gesture(): Gesture {
    return useColumnTopClick.getState().on
      ? { kind: 'twoPoints', hint: 'base point, then where its top stands', body: ({ a, b }) => { const o = columnInsertion(a); const l = leanFromTop(a, b, columnHeight()); return leanGhost(o, columnBox(), l.lean || null, l.toward, columnHeight()); } }
      : { kind: 'point', ghost: columnGhost };
  },
  mode: () => (useColumnTopClick.getState().on ? 'top' : 'point'),
  options: () => <><TypeOption kind="column" /><ColumnOffsetOption /><ColumnTopOffsetOption /><ColumnLeanOption /><ColumnTopClickOption /><AnchorPicker tool={COLUMN_TOOL} kind="box" /><DimRefChoice /></>,
  // The bar's Lean and Towards (docs/plan-slanted-members.md S3): the column leans from its base point; a top clicked gives both.
  complete: async ({ points: [c, top] }, ctx) => {
    const p = columnInsertion(c);
    const lean = top ? columnTopArgs(c, top, p) : columnLeanArgs();
    await ctx.execute('structure.addColumn', { storeyId: ctx.storeyId, x: p.x, y: p.y, ...typeArg('column'), ...columnArgs(), ...lean });
  },
};
const beam: ToolDef = chainTool({
  id: 'structure.beam', label: 'Beam', icon: BeamIcon, shortcut: 'BM', properties: BeamToolProperties, more: () => <><TypeOption kind="beam" /><BeamOffsetOption /><BeamSlopeOption /><BeamPlaceOption /><DimRefChoice /></>,
  // A straight beam takes the bar's End top or Slope (decision 3783); a curved one stays level (an arc cannot slope yet).
  // On a section, an elevation or a reference plane its clicks are its ends in the model; in 3D an end snapped off the level gives its height (S2).
  line: async (a, b, ctx, input) => {
    const ui = useUi.getState();
    const view = ctx.viewId ? useSession.getState().nodes.get(ctx.viewId) : undefined;
    if (ui.view === 'drawing' && placesInSpace(view)) {
      await ctx.execute('structure.addBeam', { viewId: ctx.viewId, storeyId: ctx.storeyId, a: [a.x, a.y], b: [b.x, b.y], ...typeArg('beam'), ...beamPlaceArgs() });
      return;
    }
    const level = num(useSession.getState().nodes.get(ctx.storeyId), 'elevation');
    await ctx.execute('structure.addBeam', { storeyId: ctx.storeyId, x1: a.x, y1: a.y, x2: b.x, y2: b.y, ...typeArg('beam'), ...beamArgs(a, b), ...(ui.view === '3d' ? heightArgs(input?.heights, level) : {}), ...beamPlaceArgs() });
  },
  arc: async (a, b, p, ctx) => { await ctx.execute('structure.addBeam', { storeyId: ctx.storeyId, x1: a.x, y1: a.y, x2: b.x, y2: b.y, x3: p.x, y3: p.y, ...typeArg('beam'), ...beamArgs() }); },
});
/** The old Curved beam: the Beam tool, in Arc. */
const curvedBeam: ToolDef = arcAlias({ id: 'structure.curvedBeam', label: 'Curved beam', icon: CurvedBeamIcon, shortcut: 'BC' }, beam);
const strip: ToolDef = chainTool({
  id: 'structure.strip', label: 'Strip footing', icon: StripFootingIcon, shortcut: 'SF', more: StripOption,
  line: async (a, b, ctx) => { await ctx.execute('structure.addStripFooting', { storeyId: ctx.storeyId, x1: a.x, y1: a.y, x2: b.x, y2: b.y, ...stripArgs(useSession.getState().nodes) }); },
  arc: async (a, b, p, ctx) => { await ctx.execute('structure.addStripFooting', { storeyId: ctx.storeyId, x1: a.x, y1: a.y, x2: b.x, y2: b.y, x3: p.x, y3: p.y, ...stripArgs(useSession.getState().nodes) }); },
});
/** The old Curved strip footing: the Strip footing tool, in Arc. */
const curvedStrip: ToolDef = arcAlias({ id: 'structure.curvedStrip', label: 'Curved strip footing', icon: StripFootingIcon, shortcut: 'CF' }, strip);
/** A pad footing: under a column it rises to the column's base (decision 507); it snaps to the columns of the storey above too, so a foundation plan puts it right under one. */
const pad: ToolDef = {
  id: 'structure.pad', label: 'Pad footing', icon: PadFootingIcon, shortcut: 'PF',
  gesture: { kind: 'point' },
  snapPoints: (storeyId) => columnSnapPoints(useSession.getState(), storeyId),
  options: () => <TypeOption kind="pad" />,
  complete: async ({ points: [p] }, ctx) => { await ctx.execute('structure.addPadFooting', { storeyId: ctx.storeyId, x: p.x, y: p.y, ...typeArg('pad') }); },
};
/** A pad footing under each selected column (else each of the plan's storey, or of the storey above it) that has none, in the infrastructure storey. */
const padsUnderColumns: ToolDef = {
  id: 'structure.padsUnderColumns', label: 'Pad footings under columns', icon: PadsUnderColumnsIcon,
  run: () => void ensureStorey().then((storeyId) => {
    const args = underColumnsArgs(useSession.getState(), useUi.getState().selected, storeyId);
    if (args) void execute('structure.padsUnderColumns', args);
  }),
};
/** A column on every grid crossing of the storey (none twice). */
/**
 * A pile (decision 1018): under a footing (a pile cap, a pad or a strip) it carries it, its head 100 mm into it, following it;
 * where none is over the point it hangs from its level by the bar's top offset.
 */
const pile: ToolDef = {
  id: 'structure.pile', label: 'Pile', icon: PileIcon, shortcut: 'PI',
  gesture: { kind: 'point' },
  options: () => <><TypeOption kind="pile" /><PileOffsetOption /></>,
  complete: async ({ points: [p] }, ctx) => { await ctx.execute('structure.addPile', { storeyId: ctx.storeyId, x: p.x, y: p.y, ...typeArg('pile'), ...pileArgs() }); },
};
/** A pile cap on piles along × across of the type picked, its top on the level (on a column's base when one stands over it), one step. */
const pileCap: ToolDef = {
  id: 'structure.pileCap', label: 'Pile cap', icon: PileCapIcon, shortcut: 'PK',
  gesture: { kind: 'point' },
  snapPoints: (storeyId) => columnSnapPoints(useSession.getState(), storeyId),
  options: () => <><TypeOption kind="pile" /><PileCapOption /></>,
  complete: async ({ points: [p] }, ctx) => { await ctx.execute('structure.addPileCap', { storeyId: ctx.storeyId, x: p.x, y: p.y, ...typeArg('pile'), ...capArgs() }); },
};
/** Piles under each selected pad footing or pile cap that has none: piles along × across, asked beside the cursor (the last kept). */
const pilesUnderFootings: ToolDef = {
  id: 'structure.pilesUnderFootings', label: 'Piles under footings', icon: PilesUnderFootingsIcon,
  run: () => {
    const ids = underFootingsIds(useSession.getState(), useUi.getState().selected);
    if (!ids) { notify('Select the pad footings or pile caps to put piles under.'); return; }
    const { underColumns, underRows } = usePilePrefs.getState();
    void ask('Piles under footings', [numberField('columns', 'Piles along', underColumns), numberField('rows', 'Piles across', underRows)]).then((r) => {
      if (!r) return;
      const columns = Number(r.columns), rows = Number(r.rows);
      setPilePrefs({ underColumns: columns, underRows: rows });
      void execute('structure.pilesUnderFootings', { ...underFootingsArgs(ids, columns, rows), ...typeArg('pile') });
    });
  },
};
const atGrid: ToolDef = {
  id: 'structure.columnsAtGrid', label: 'Columns at grid', icon: Grid3x3,
  run: () => void ensureStorey().then((storeyId) => storeyId && execute('structure.addColumnsAtGrid', { storeyId })),
};
/** The corners of the strip footings or beams selected: mitred, butt, or the other one through. Round an L corner a footing's outer layers are always mitred. */
const restyle = (label: string, id: string, icon: ToolDef['icon'], args: Record<string, unknown>): ToolDef => ({
  id, label, icon,
  run: () => {
    const nodes = useSession.getState().nodes;
    const ids = useUi.getState().selected.filter((x) => ['IfcFooting', 'IfcBeam'].includes(nodes.get(x)?.type ?? ''));
    if (!ids.length) { notify('Select the strip footings or beams whose corners to change.'); return; }
    void execute('structure.restyleJoins', { ids, ...args });
  },
});
const mitre = restyle('Mitre', 'structure.mitre', Slash, { style: 'mitre' });
const butt = restyle('Butt', 'structure.butt', CornerDownRight, { style: 'butt' });
const swap = restyle('Swap', 'structure.swap', ArrowLeftRight, { swap: true });

/** Variants of one element under one button (forum topic 439, docs/plan-ui-consolidation.md T1): a click presses the tool shown, the arrow lists the others; each keeps its id and letters. */
const columnTools: ToolDef = splitTool('structure.columnTools', [column, atGrid]);
/** A strip foundation under each wall selected (else of the active storey), on its core (decision 5253). */
const footingsUnderWalls: ToolDef = { id: 'structure.footingsUnderWalls', label: 'Foundations under walls', icon: StripFootingIcon, run: () => useUi.setState({ dialog: 'footingsUnderWalls' }) };
const padTools: ToolDef = splitTool('structure.padTools', [pad, padsUnderColumns]);
const pileTools: ToolDef = splitTool('structure.pileTools', [pile, pileCap, pilesUnderFootings]);

const types: ToolDef = { id: 'structure.types', label: 'Structure types', icon: Layers3, run: () => useUi.setState({ dialog: 'structureTypes' }) };

/**
 * The ends of a beam or a strip foundation, to drag (a joined corner moves
 * with it), a curved beam's arc, and a flip arrow across it: a beam's section
 * mirrored, a strip foundation's layers to the other face.
 */
function memberGrips(node: NodeDto): Grip[] {
  const c = arcOf(node.props);
  if (!c) return [];
  const beam = node.type === 'IfcBeam';
  return [
    // Insert new node on the edge palette splits it there (forum topic 375).
    ...withSplit(withAutoJoinMenus(node.id, node.props, pathGrips(c, (s, e, rise) => ({ command: 'structure.updatePath', args: { id: node.id, x1: s.x, y1: s.y, x2: e.x, y2: e.y, arc: rise, detachJoinedEnds: true } }))), node.id),
    flipAcross(c, (beam ? node.props.flipped : usageOf(useSession.getState(), node.id)?.negative) ? 1 : -1, beam ? 'Flip: mirror the section across the axis' : 'Flip: swap the foundation\'s faces', () => ({ command: 'structure.flip', args: { ids: sameKind(node) } })),
  ];
}
const pathRefs = (node: NodeDto): RefLine[] => { const c = arcOf(node.props); return c ? [pathRef(c)] : []; };
/** A column (or a pile, through its own command): its point, and a handle 0.8 m out along its rotation that turns it. */
const pointGrip = (node: NodeDto): Grip[] => pointGrips(node, 'structure.updateColumn');
function pointGrips(node: NodeDto, command: string): Grip[] {
  const at = pt(node.props.at);
  if (!at) return [];
  const rot = (Number(node.props.rotation ?? 0) * Math.PI) / 180;
  const handle = { x: at.x + Math.cos(rot) * 0.8, y: at.y + Math.sin(rot) * 0.8 };
  return [
    { key: 'at', kind: 'centre', at, step: (p) => ({ command, args: { id: node.id, x: p.x, y: p.y } }) },
    { key: 'rotate', kind: 'rotate', at: handle, step: (p) => ({ command, args: { id: node.id, rotation: Math.round(((Math.atan2(p.y - at.y, p.x - at.x) * 180) / Math.PI) * 100) / 100 } }) },
  ];
}

const structure: LapinModule = {
  id: 'structure',
  name: 'Structure',
  summary: 'Columns with capitals and drop panels, beams, strip and pad foundations, piles and pile caps, ring beams, lintels.',
  tabs: [{
    // Architecture's walls and floors drawn structural (docs/plan-structural-usage.md), when it is in the product.
    id: 'structure', label: 'Structure', order: 30, include: ['structuralBuild', 'groups', 'joins'],
    groups: [
      { label: 'Frame', tools: [columnTools, beam] },
      // Members from lines (decision 3266): a truss or a frame drawn as lines, one element.
      { label: 'Trusses', tools: [splitTool('structure.trussTools', [trussFromLines, replaceFrameLines, memberFramesSchedule])] },
      { label: 'Foundation', tools: [splitTool('structure.stripTools', [strip, footingsUnderWalls]), padTools, pileTools] },
      { label: 'Types', tools: [types] },
    ],
  }],
  legacyTools: [curvedBeam, curvedStrip, mitre, butt, swap],
  hotbar: [column, beam],
  propertySections: [
    { id: 'structure', label: 'Structure', classes: ['IfcColumn', 'IfcBeam', 'IfcFooting', 'IfcPile'], component: StructureSection },
    { id: 'memberFrame', label: 'Members', classes: ['LapinMemberFrame'], component: MemberFrameSection },
  ],
  dialogs: { structureTypes: StructureTypesDialog, footingsUnderWalls: FoundationsUnderWallsDialog },
  // Edit type… (decision 735): the dialog opened on the element's type.
  editType: Object.fromEntries(['IfcColumnType', 'IfcBeamType', 'IfcFootingType', 'IfcPileType'].map((c) => [c, (id: string) => openTypeDialog('structureTypes', id)])),
  // A selected column's or beam's temporary dimensions, read-only while one is placed or drawn (decision 733).
  planOverlays: [MemberDims],
  // A sloped beam's end heights (S2): dragged in 3D and in a section or an elevation that sees it along.
  grips3d: { IfcBeam: beamGrips3d },
  grips: { IfcBeam: (n, v) => [...memberGrips(n), ...beamSectionGrips(n, v)], IfcFooting: (n) => (n.props.start ? memberGrips(n) : []), IfcColumn: pointGrip, IfcPile: (n) => pointGrips(n, 'structure.updatePile') },
  references: { IfcBeam: pathRefs, IfcFooting: (n) => (n.props.start ? pathRefs(n) : []) },
  // Create similar: the element's tool with its type (a beam's or a strip's arc too; a strip with its wall when its type has one).
  similar: {
    IfcColumn: (n) => { useTypePick.setState({ column: typeOf(useSession.getState(), n.id)?.id ?? null }); activate(column); },
    IfcBeam: (n) => { useTypePick.setState({ beam: typeOf(useSession.getState(), n.id)?.id ?? null }); setChainMode(beam.id, Math.abs(arcOf(n.props)?.rise ?? 0) > 1e-6 ? 'arc' : 'line'); activate(beam); },
    IfcFooting: (n) => {
      const type = typeOf(useSession.getState(), n.id);
      // A pile cap: the Pile cap tool with its piles' type (its own type follows its size).
      if (n.props.predefinedType === 'PILE_CAP') { activate(pileCap); return; }
      if (!n.props.start) { useTypePick.setState({ pad: type?.id ?? null }); activate(pad); return; }
      const withWall = !!type && wallTypes(useSession.getState().nodes).some((t) => t.id === type.id);
      useStripPrefs.setState(withWall ? { wall: true, typeId: type!.id } : { wall: false, typeId: useStripPrefs.getState().typeId });
      setChainMode(strip.id, Math.abs(arcOf(n.props)?.rise ?? 0) > 1e-6 ? 'arc' : 'line');
      activate(strip);
    },
    IfcPile: (n) => { useTypePick.setState({ pile: typeOf(useSession.getState(), n.id)?.id ?? null }); activate(pile); },
  },
  setType: {
    IfcColumn: (ids, typeId) => execute('structure.setType', { ids, typeId }),
    IfcBeam: (ids, typeId) => execute('structure.setType', { ids, typeId }),
    IfcFooting: (ids, typeId) => execute('structure.setType', { ids, typeId }),
    IfcPile: (ids, typeId) => execute('structure.setType', { ids, typeId }),
  },
};

export default structure;
