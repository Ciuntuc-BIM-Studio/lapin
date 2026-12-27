/**
 * Plan regions (forum topics 414 and 253, decision 1661, docs/plan-plan-regions.md): a part of a plan drawn with a view range
 * of its own, for split levels, mezzanines and storeys on a sloped site. View → Plan region (PR) draws its outline (a
 * polygon, a rectangle, a circle, or one taken with a click from the bar); From shape takes a closed drafted shape's outline
 * (the shape kept or removed, the bar's tick); From room takes a room's, pushed out to the walls' outer faces by default (or
 * their centres, or the room's inside). The engine draws the plan with the regions cut out and each region by its own range,
 * merged into one drawing (`view.addPlanRegion`, PlanRegions.cs). Its outline's grips reshape it; Properties sets its cut height
 * and range with the same rows as the plan's View range, and the storey it shows (forum topic 635, decision 4731): another
 * storey drawn inside its outline at that storey's own plan cut, halftone by default or in its own plan's graphics, in the
 * plan's view style or one of its own.
 */

import { useEffect, useState } from 'react';
import { create } from 'zustand';
import { Layers2, PenLine } from 'lucide-react';
import { RoomIcon } from '../../icons';
import { execute, query, useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import type { Grip, ToolContext, ToolDef, Vec2 } from '../../platform/module';
import { notify, useUi } from '../../app/store';
import { LengthField } from '../../shell/cells';
import { outlineGrips } from '../../viewport/gripKit';
import { arcsOf, fromPairs, toPairs } from '../../viewport/contour';
import { PLAIN_OUTLINE_METHODS, PlainShapeBar, toggleOutlineArcs } from '../../viewport/outlineShape';
import { formatLevel, useStandards } from '../../engine/unitsStore';
import { RANGE_PROBLEMS, RangeLevelOptions } from './ViewRangeDialog';
import { useViewStyles } from './viewStyles';
import { hasModule } from '../../platform/brand';
import { useRegionScope } from './regionScope';

export const PLAN_REGION = 'PLANREGION';

export const isPlanRegion = (n: NodeDto | undefined | null): boolean => n?.type === 'IfcAnnotation' && n.props.predefinedType === PLAN_REGION;

/** Where a region from a room reaches: the walls' outer faces (the default), their centres, or the room's own inside. */
export type RegionFace = 'outside' | 'centre' | 'inside';

/**
 * What the From shape and From room tools do: the shape removed once its outline is taken, how far a room's reaches, and the
 * rooms Shift-clicked so far (decision 4126): one region round all of them once a click without Shift ends the choice.
 */
export const usePlanRegionTool = create<{ removeShape: boolean; face: RegionFace; rooms: Vec2[] }>(() => ({ removeShape: false, face: 'outside', rooms: [] }));

/** Whether Shift is held now: a click with it adds a room to the From room tool's choice. */
let shiftHeld = false;
if (typeof window !== 'undefined') {
  const track = (e: KeyboardEvent) => { shiftHeld = e.shiftKey; };
  window.addEventListener('keydown', track);
  window.addEventListener('keyup', track);
  window.addEventListener('blur', () => { shiftHeld = false; });
  window.addEventListener('pointerdown', (e) => { shiftHeld = e.shiftKey; }, true);
}

/** A small cross at each room picked so far, so the choice shows on the plan. */
function pickedMarks(): Vec2[][] {
  const r = 0.25;
  return usePlanRegionTool.getState().rooms.flatMap((p) => [[{ x: p.x - r, y: p.y - r }, { x: p.x + r, y: p.y + r }], [{ x: p.x - r, y: p.y + r }, { x: p.x + r, y: p.y - r }]]);
}

/** Whether the tool works in a plan: a region is a plan's (a floor plan or a reflected ceiling plan). */
function inPlan(): boolean {
  if (useUi.getState().view === 'plan') return true;
  notify('A plan region is drawn on a plan: open a floor plan or a reflected ceiling plan.');
  return false;
}

/** The region made: selected, so its range is set in Properties. */
function made(r: unknown) {
  const ids = (r as { id?: string; ids?: string[] } | null);
  const all = ids?.ids ?? (ids?.id ? [ids.id] : []);
  if (all.length) useUi.setState({ selection: all[0], selected: all });
}

const tooltip = 'A part of this plan drawn with a view range of its own (a mezzanine, a split level, a part sunk into a sloped site)';

/** View → Plan region (PR): its outline drawn, as the bar says. */
export const planRegionTool: ToolDef = {
  id: 'view.planRegion', label: 'Plan region', icon: Layers2, shortcut: 'PR', tooltip,
  gesture: { kind: 'polygon', shapes: true },
  options: PlainShapeBar,
  methods: PLAIN_OUTLINE_METHODS,
  space: toggleOutlineArcs,
  complete: async ({ points, arcs }, ctx: ToolContext) => {
    if (points.length < 3 || !inPlan()) return;
    made(await ctx.execute('view.addPlanRegion', { viewId: ctx.viewId, outline: toPairs(points), ...(arcs?.some((a) => Math.abs(a) > 1e-9) ? { arcs } : {}) }));
  },
};

/** From shape: a click inside a closed drafted shape gives the region its outline. */
export const planRegionFromShapeTool: ToolDef = {
  id: 'view.planRegionFromShape', label: 'Plan region from shape', icon: PenLine, tooltip: `${tooltip}: the outline of a closed shape drafted on the plan`,
  gesture: { kind: 'point' },
  options: FromShapeBar,
  complete: async ({ points: [p] }, ctx) => {
    if (!p || !inPlan()) return;
    made(await ctx.execute('drafting.planRegionFromShape', { viewId: ctx.viewId, at: [p.x, p.y], ...(usePlanRegionTool.getState().removeShape ? { remove: true } : {}) }));
  },
};

/**
 * From room: a click inside a room gives the region its outline, pushed out to the walls round it; Shift-clicks add rooms first
 * (decision 4126), and the click without Shift that ends the choice makes one region round all of them, in one step.
 */
export const planRegionFromRoomTool: ToolDef = {
  id: 'view.planRegionFromRoom', label: 'Plan region from room', icon: RoomIcon, tooltip: `${tooltip}: a room's outline, to the walls round it; Shift-click to take several rooms`,
  gesture: { kind: 'point', ghost: () => pickedMarks() },
  options: FromRoomBar,
  complete: async ({ points: [p] }, ctx) => {
    if (!p || !inPlan()) return;
    if (shiftHeld) {
      usePlanRegionTool.setState((s) => ({ rooms: [...s.rooms, p] }));
      return;
    }
    const at = [...usePlanRegionTool.getState().rooms, p].map((q) => [q.x, q.y]);
    usePlanRegionTool.setState({ rooms: [] });
    made(await ctx.execute('architecture.planRegionFromRooms', { viewId: ctx.viewId, at, face: usePlanRegionTool.getState().face }));
  },
};

/** For tests: Shift held or not. */
export function setShiftHeldForTest(held: boolean) { shiftHeld = held; }

function FromShapeBar() {
  const removeShape = usePlanRegionTool((s) => s.removeShape);
  return (
    <label className="cad-toggle" title="The drafted shape is deleted once the region has taken its outline (in the same step)">
      <input type="checkbox" data-testid="plan-region-remove-shape" checked={removeShape} onChange={(e) => usePlanRegionTool.setState({ removeShape: e.target.checked })} /> Remove the shape
    </label>
  );
}

function FromRoomBar() {
  const face = usePlanRegionTool((s) => s.face);
  const rooms = usePlanRegionTool((s) => s.rooms.length);
  // The choice is the tool's while it is on: put away, it starts again.
  useEffect(() => () => usePlanRegionTool.setState({ rooms: [] }), []);
  return (
    <>
    {rooms > 0 && (
      <span className="cad-toggle" data-testid="plan-region-rooms" title="Click a last room without Shift to make one region round all of them">
        <span>Rooms picked:</span> <b>{rooms}</b>
        <button type="button" className="btn small" onClick={() => usePlanRegionTool.setState({ rooms: [] })}>Clear</button>
      </span>
    )}
    <select className="cad-layer on" data-testid="plan-region-face" value={face} title="How far the region reaches from the room: the walls round it drawn at the region's height too, or only the room"
      onChange={(e) => usePlanRegionTool.setState({ face: e.target.value as RegionFace })}>
      <option value="outside">to the walls' outer faces</option>
      <option value="centre">to the walls' centres</option>
      <option value="inside">the room's inside</option>
    </select>
    </>
  );
}

/** A region's outline grips: its corners, its edges' middles (a curved edge bent), and its middle to move it. */
export function planRegionGrips(node: NodeDto): Grip[] {
  if (!isPlanRegion(node)) return [];
  const pts = fromPairs(node.props.contour);
  if (pts.length < 3) return [];
  const view = typeof node.props.viewId === 'string' ? node.props.viewId : undefined;
  const grips = outlineGrips({ pts, arcs: arcsOf(node.props.arcs, pts.length) }, (o) => ({ command: 'view.updatePlanRegion', args: { id: node.id, outline: toPairs(o.pts), arcs: o.arcs ?? o.pts.map(() => 0) } }))
    .map((g) => ({ ...g, view }));
  const mid: Vec2 = { x: pts.reduce((s, p) => s + p.x, 0) / pts.length, y: pts.reduce((s, p) => s + p.y, 0) / pts.length };
  grips.push({ key: 'mid', kind: 'move', at: mid, view, title: 'Drag: move the region', step: (to) => ({ command: 'view.updatePlanRegion', args: { id: node.id, move: [to.x - mid.x, to.y - mid.y] } }) });
  return grips;
}

interface Edge { level: string; offset: number }
interface RegionDto {
  cutHeight: number; range: { top: Edge; bottom: Edge; depth: Edge }; custom: boolean; problems: string[]; resolved: { cut: number; top: number | null; bottom: number | null; depth: number | null }; area: number;
  /** The other storey it shows (decision 4731), its graphics and its own view style. */
  showsStorey?: string | null; showsGraphics?: 'halftone' | 'own'; showsStyle?: string | null;
}

/**
 * The tools kept to the region's outline (forum topic 635, decisions 4781–4784): rooms in its closed spaces, its rooms' dimensions,
 * its facades' dimensions, and Tag by category, each as the region draws it, one undo step each.
 */
function InsideRegion({ id }: { id: string }) {
  const run = (command: string, done: (r: Record<string, number>) => string) => void (execute(command, { region: id }) as Promise<Record<string, number> | null>).then((r) => { if (r) notify(done(r)); });
  const rooms = hasModule('architecture'), drafting = hasModule('drafting');
  if (!rooms && !drafting) return null;
  return (
    <div className="plan-region-tools" data-testid="plan-region-tools">
      <div className="muted small" title="Each works only inside the region's outline, on what the region draws: its own cut, or the other level it shows">Inside the region</div>
      <div className="row-buttons">
        {rooms && <button type="button" className="btn small" data-testid="plan-region-fill-rooms" title="A room in every space the walls close inside the region that has none yet"
          onClick={() => run('architecture.addRooms', (r) => (r.count ? 'Rooms placed in the region.' : 'Every closed space of the region has its room.'))}>Rooms</button>}
        {drafting && <button type="button" className="btn small" data-testid="plan-region-room-dims" title="The interior dimensions of the rooms inside the region"
          onClick={() => run('drafting.dimensionRooms', (r) => (r.rooms ? 'Rooms dimensioned in the region.' : 'No room inside the plan region to dimension: place rooms in it first (Architecture → Room, Within region).'))}>Room dimensions</button>}
        {drafting && <button type="button" className="btn small" data-testid="plan-region-exterior-dims" title="The exterior dimensions of the facades the region draws, cut to its outline"
          onClick={() => run('drafting.exteriorDimensions', (r) => (r.facades ? 'Facades dimensioned in the region.' : 'No exterior wall inside the plan region.'))}>Exterior dimensions</button>}
        {drafting && <button type="button" className="btn small" data-testid="plan-region-tag" title="Tag by category, inside the region only"
          onClick={() => { useRegionScope.setState({ region: id }); useUi.setState({ dialog: 'tagByCategory' }); }}>Tag by category…</button>}
      </div>
    </div>
  );
}

/** Properties of a plan region: its name, its cut height and its range (the plan's View range rows), and their problems. */
export function PlanRegionSection({ node }: { node: NodeDto }) {
  useStandards((s) => s.units);
  const nodes = useSession((s) => s.nodes);
  const [r, setR] = useState<RegionDto | null>(null);
  const [name, setName] = useState(node.name);
  useEffect(() => setName(node.name), [node.name]);
  useEffect(() => {
    let live = true;
    void query<RegionDto>('view.planRegion', { id: node.id }).then((x) => { if (live) setR(x); });
    return () => { live = false; };
  }, [node.id, nodes]);
  const styles = useViewStyles();
  if (!r) return null;
  const host = nodes.get(String(node.props.viewId ?? ''));
  const hostStorey = String(host?.props.storeyId ?? String(node.props.viewId ?? '').replace(/^plan:/, ''));
  const storeys = [...nodes.values()].filter((n) => n.type === 'IfcBuildingStorey').sort((a, b) => Number(a.props.elevation ?? 0) - Number(b.props.elevation ?? 0));
  const other = r.showsStorey ?? null;
  const fmt = (v: number | null) => (v == null ? 'unlimited' : formatLevel(v));
  const update = (patch: Record<string, unknown>) => void execute('view.updatePlanRegion', { id: node.id, ...patch });
  const set = (edge: 'top' | 'bottom' | 'depth', patch: Partial<Edge>) => update({ [edge]: { ...r.range[edge], ...patch } });
  const commitName = () => { if (name.trim() && name.trim() !== node.name) update({ name: name.trim() }); else setName(node.name); };
  const row = (edge: 'top' | 'bottom' | 'depth', label: string, at: number | null) => (
    <tr key={edge}>
      <td>{label}</td>
      <td><select data-testid={`plan-region-${edge}-level`} value={r.range[edge].level} disabled={!node.editable} onChange={(e) => set(edge, { level: e.target.value })}><RangeLevelOptions level={r.range[edge].level} nodes={nodes} /></select></td>
      <td><LengthField testId={`plan-region-${edge}-offset`} metres={r.range[edge].offset} readOnly={!node.editable || r.range[edge].level === 'unlimited'} onCommit={(m) => { if (m != null) set(edge, { offset: m }); }} /></td>
      <td className="muted small">{fmt(at)}</td>
    </tr>
  );
  return (
    <div className="plan-region" data-testid="plan-region-section">
      <dl className="fields">
        <dt>Name</dt>
        <dd><input className="cell" value={name} disabled={!node.editable} onChange={(e) => setName(e.target.value)} onBlur={commitName} onKeyDown={(e) => { if (e.key === 'Enter') commitName(); }} /></dd>
        <dt title="The storey drawn inside the region's outline: its plan's own, or another one (a floor below or above), cut at that storey's own plan cut">Shows level</dt>
        <dd><select data-testid="plan-region-storey" value={other ?? ''} disabled={!node.editable} onChange={(e) => update({ showsStorey: e.target.value || null })}>
          <option value="">this plan's level</option>
          {storeys.filter((n) => n.id !== hostStorey).map((n) => <option key={n.id} value={n.id}>{n.name}</option>)}
        </select></dd>
        {other && <>
          <dt title="Halftone: the other storey greyed, as a storey shown under the plan. Its own plan's: drawn as that storey's floor plan draws it (its visibility, graphics and style)">Graphics</dt>
          <dd><select data-testid="plan-region-graphics" value={r.showsGraphics ?? 'halftone'} disabled={!node.editable} onChange={(e) => update({ showsGraphics: e.target.value })}>
            <option value="halftone">halftone</option>
            <option value="own">its own plan's</option>
          </select></dd>
        </>}
        <dt title="The view style the region is drawn in (a view template): the plan's, or one of its own">View style</dt>
        <dd><select data-testid="plan-region-style" value={r.showsStyle ?? ''} disabled={!node.editable} onChange={(e) => update({ showsStyle: e.target.value || null })}>
          <option value="">{other && r.showsGraphics === 'own' ? "its own plan's" : "the plan's"}</option>
          {styles.map((st) => <option key={st.id} value={st.id}>{st.name}</option>)}
        </select></dd>
        {!other && <>
          <dt title="The region's own cut plane, over its plan's level">Cut height</dt>
          <dd><LengthField testId="plan-region-cut" metres={r.cutHeight} readOnly={!node.editable} onCommit={(m) => { if (m != null) update({ cutHeight: m }); }} /></dd>
        </>}
        {other && <>
          <dt title="The level's own plan cut: change it in that level's floor plan">Cut plane</dt>
          <dd className="num" data-testid="plan-region-storey-cut">{formatLevel(r.resolved.cut)}</dd>
        </>}
      </dl>
      {!other && <table className="layer-table">
        <thead><tr><th /><th>Level</th><th>Offset</th><th>At</th></tr></thead>
        <tbody>
          {row('top', 'Top', r.resolved.top)}
          <tr><td>Cut plane</td><td>this level</td><td className="num">{fmt(r.resolved.cut)}</td><td /></tr>
          {row('bottom', 'Bottom', r.resolved.bottom)}
          {row('depth', 'View depth', r.resolved.depth)}
        </tbody>
      </table>}
      {r.problems.length > 0 && <ul className="error-text">{r.problems.map((p) => <li key={p}>{RANGE_PROBLEMS[p] ?? p}</li>)}</ul>}
      {r.custom && !other && node.editable && <button type="button" className="btn small" onClick={() => update({ reset: true })}>Range back to the default</button>}
      <InsideRegion id={node.id} />
    </div>
  );
}
