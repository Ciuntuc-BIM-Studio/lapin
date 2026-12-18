/**
 * CPLANE (Rhino's word; alias WP), the work plane by one command (docs/plan-unified-modelling.md §4.2, stage U2, decision 3801):
 * every way a plane is made today as its keywords, Face, 3Point, View, Elevation, Offset, World (Top, Front, Right), Named,
 * Previous and Auto. Each makes or picks a reference plane through `view.create {kind: plane, reuse: true}`, so a plane lying
 * there already is the one taken (never made twice) and a plane made is a plane listed. In the 3D view the plane becomes the
 * work plane the next commands draw on (the chip says it, × lets it go); in a 2D view the plane made is opened, as REFPLANE does.
 * UCS keeps its meaning in plans.
 */

import type { NodeDto } from '../engine/protocol';
import { activeStorey, execute, useSession } from '../engine/session';
import { useUi } from '../app/store';
import { cadLog, registerCommand, type Step } from './cad/session';
import { lookOf, useCamera, type Vec3 } from './camera';
import { clearWorkPlane, setWorkPlane, useWorkPlane } from './sketch/sketch3d';
import { flatFaceOf, facePlaneArgs } from './autoPlane';
import { planViewIdOf } from './storeyPlan';
import { workPlaneView } from './workPlane';

type Made = { id?: string; name?: string; reused?: boolean } | null;
const p3 = (v: Vec3) => [v.x, v.y, v.z];

/** Whether the 3D view is the one in front (the plane becomes the work plane there; elsewhere it is opened). */
const in3d = () => useUi.getState().view === '3d';

/** The plane the 3D view draws on now: the active work plane, the reference plane selected, else the storey's plan. */
export function currentPlaneView(nodes: ReadonlyMap<string, NodeDto> = useSession.getState().nodes): string | null {
  const ui = useUi.getState();
  if (!in3d()) return ui.view === 'drawing' ? ui.drawingViewId : ui.view === 'plan' ? (ui.planViewId ?? (activeStorey()?.id ? planViewIdOf(nodes, activeStorey()!.id, null) : null)) : null;
  return workPlaneView({ selection: ui.selection, planViewId: ui.planViewId, storeyId: ui.storeyId ?? activeStorey()?.id ?? null, sketch: useWorkPlane.getState().plane?.planeId }, nodes)?.id ?? null;
}

/** The plane made or found becomes the work plane (3D) or is opened (2D views); said on the command line. */
export function takePlane(r: Made): null {
  if (!r?.id) return null;
  const name = r.name ?? useSession.getState().nodes.get(r.id)?.name ?? r.id;
  if (in3d()) {
    setWorkPlane({ planeId: r.id, name, cplane: true });
    cadLog(`Work plane: ${name}${r.reused ? ' (the plane already there)' : ''}.`);
  } else {
    useUi.setState({ view: 'drawing', drawingViewId: r.id, selection: r.id, selected: [r.id] });
    cadLog(`Reference plane ${name} open: draw on it.`);
  }
  return null;
}

const make = async (args: Record<string, unknown>): Promise<null> => takePlane(await execute('view.create', { kind: 'plane', reuse: true, ...args }) as Made);

/** Face: a click on a flat face of the model in the 3D view; its plane, found again if made before. */
function face(): Step {
  return {
    prompt: 'Click a flat face in the 3D view', want: 'none',
    model: async (hit) => {
      const f = hit.id && hit.normal ? await flatFaceOf({ nodeId: hit.id, point: hit.point, normal: hit.normal }) : null;
      if (!f) { cadLog('There is no flat face there.'); return face(); }
      return takePlane(await execute('view.create', facePlaneArgs(f)) as Made);
    },
  };
}

/** 3Point: the origin, a point on the plane's x axis, a point on the plane (clicked on the model in 3D, or on the work plane). */
function threePoint(): Step {
  const pts: Vec3[] = [];
  const prompts = ['Origin of the plane', 'A point on its x axis', 'A point on the plane'];
  const next = (): Step => ({
    prompt: `${prompts[pts.length]} (click in the 3D view)`, want: 'none',
    model: (hit) => {
      pts.push(hit.point);
      if (pts.length < 3) return next();
      return make({ points: pts.map(p3) });
    },
  });
  return next();
}

/** View: in 3D a plane square to the camera through its target; in a 2D view the view's own plane. */
function viewPlane(): Promise<null> | null {
  if (in3d()) {
    const c = useCamera.getState();
    const d = lookOf(c);
    return make({ point: p3(c.target), normal: [-d.x, -d.y, -d.z] });
  }
  const id = currentPlaneView();
  if (!id) { cadLog('Open a plan, a section, an elevation or a reference plane first.'); return null; }
  return make({ fromView: id });
}

const DIRECTIONS: Record<string, string> = { N: 'north', S: 'south', E: 'east', W: 'west' };

/** Elevation: the plane an elevation is drawn on, by the way it looks (its plane read where it is drawn, fixed or not). */
function elevation(): Step {
  const pick = (dir: string) => {
    const nodes = useSession.getState().nodes;
    const v = [...nodes.values()].find((n) => n.type === 'LapinView' && n.props.kind === 'elevation' && n.props.direction === dir);
    if (!v) { cadLog(`There is no ${dir} elevation: make one first (View → Elevation).`); return null; }
    return make({ fromView: v.id });
  };
  return {
    prompt: 'Which elevation [North/South/East/West]', want: 'none',
    keywords: Object.fromEntries(Object.entries(DIRECTIONS).map(([k, d]) => [k, () => pick(d)])),
  };
}

/** Offset: a plane parallel to the one drawn on now, a distance toward its viewer (away when negative). */
function offset(): Step | null {
  const id = currentPlaneView();
  if (!id) { cadLog('Choose a storey, or open a view, first.'); return null; }
  return { prompt: 'Offset from the current plane (negative: away from you)', want: 'none', value: (d) => make({ fromView: id, offset: d }) };
}

/** World: Top (the storey's level), Front (through the origin, facing −y), Right (through the origin, facing +x). */
function world(): Step {
  const top = (): null => {
    const storey = activeStorey();
    if (!storey) { cadLog('Choose a storey first.'); return null; }
    const nodes = useSession.getState().nodes;
    const id = planViewIdOf(nodes, storey.id, useUi.getState().planViewId);
    if (!in3d()) { useUi.setState({ view: 'plan', storeyId: storey.id }); cadLog(`Plan of ${storey.name} open.`); return null; }
    setWorkPlane({ planeId: id, name: storey.name, cplane: true });
    cadLog(`Work plane: ${storey.name}'s level.`);
    return null;
  };
  return {
    prompt: 'World plane [Top/Front/Right] <Top>', want: 'none', enter: top,
    keywords: {
      T: top,
      F: () => make({ name: 'Front', point: [0, 0, 0], normal: [0, -1, 0] }),
      R: () => make({ name: 'Right', point: [0, 0, 0], normal: [1, 0, 0] }),
    },
  };
}

/** The project's reference planes, in the browser's order. */
export const referencePlanes = (nodes: ReadonlyMap<string, NodeDto> = useSession.getState().nodes): NodeDto[] =>
  [...nodes.values()].filter((n) => n.type === 'LapinView' && n.props.kind === 'plane' && n.props.free !== true);

/** Named: one of the project's reference planes, by its name or its number in the list. */
function named(): Step | null {
  const planes = referencePlanes();
  if (!planes.length) { cadLog('The project has no reference plane yet: Face, 3Point, View or World make one.'); return null; }
  planes.forEach((p, i) => cadLog(`  ${i + 1}. ${p.name}`));
  return {
    prompt: 'Plane name or number', want: 'text',
    text: (t) => {
      const s = t.trim();
      const k = /^\d+$/.test(s) ? planes[Number(s) - 1] : planes.find((p) => p.name.toLowerCase() === s.toLowerCase()) ?? planes.find((p) => p.name.toLowerCase().startsWith(s.toLowerCase()));
      if (!k) { cadLog(`„${s}” is not a reference plane of the project.`); return named(); }
      return takePlane({ id: k.id, name: k.name });
    },
  };
}

/** Previous: the plane drawn on before this one. */
function previous(): null {
  const p = useWorkPlane.getState().previous;
  if (!p || !useSession.getState().nodes.has(p.planeId) && !p.planeId.startsWith('plan:')) { cadLog('There is no previous work plane.'); return null; }
  return takePlane({ id: p.planeId, name: p.name });
}

/** Auto: no named plane; the face under a command's first point chooses it, else the level. */
function auto(): null {
  clearWorkPlane();
  const ui = useUi.getState();
  const sel = ui.selection ? useSession.getState().nodes.get(ui.selection) : undefined;
  if (sel?.type === 'LapinView' && sel.props.kind === 'plane') useUi.setState({ selection: null, selected: [] });
  cadLog('Work plane: auto (the face under the first point, else the level).');
  return null;
}

/** CPLANE's first step: the way the plane is made. */
export function cplane(): Step {
  return {
    prompt: 'Work plane [Face/3Point/View/Elevation/Offset/World/Named/Previous/Auto] <Auto>', want: 'none',
    keywords: { F: face, '3': threePoint, '3P': threePoint, V: viewPlane, E: elevation, O: offset, W: world, N: named, P: previous, A: auto,
      FACE: face, '3POINT': threePoint, VIEW: viewPlane, ELEVATION: elevation, OFFSET: offset, WORLD: world, NAMED: named, PREVIOUS: previous, AUTO: auto },
    enter: auto,
  };
}

registerCommand({ names: ['CPLANE', 'WP'], label: 'Work plane', start: cplane });
