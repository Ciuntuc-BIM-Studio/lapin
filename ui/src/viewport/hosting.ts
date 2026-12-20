/**
 * Hosted or free (docs/plan-unified-modelling.md §4.3, stage U4, decision 3802; forum topic 548, benlungu's hybrid): what is
 * drawn on a reference plane follows the plane, and a plane made on an element's face follows the element. DISSOCIATE (Rhino
 * style: LetGo) lets drafted shapes, solids and planes go free (`studio.dissociate`: onto a free, unlisted plane of their own at
 * the same place; a plane loses its host; a linked element is unlinked); REHOST (HostOn) hosts them on a plane, by its name, or
 * on a face clicked in the 3D view (`studio.rehost`), Project putting what lies off it onto it. The Properties row (Hosted on ·
 * Let go · Host on…) reads `hostingOf` and starts the same commands.
 */

import type { NodeDto } from '../engine/protocol';
import { execute, useSession } from '../engine/session';
import { useUi } from '../app/store';
import { cadLog, registerCommand, type Step } from './cad/session';
import { flatFaceOf } from './autoPlane';

type Nodes = ReadonlyMap<string, NodeDto>;

const isPlane = (n: NodeDto | undefined): boolean => n?.type === 'LapinView' && n.props.kind === 'plane';

/** A reference plane Dissociate made for what it let go: unlisted (not in the browser, the lists of planes nor the 3D view). */
export const isFreePlane = (n: NodeDto | undefined): boolean => isPlane(n) && n?.props.free === true;

/** The project's reference planes a user picks from: Dissociate's own free planes left out. */
export const listedPlanes = (nodes: Nodes): NodeDto[] => [...nodes.values()].filter((n) => isPlane(n) && !isFreePlane(n));

interface PlaneHost { id?: string; face?: string; label?: string }

/** What the Properties row says of a node: where it is hosted, and whether it can be let go. */
export type Hosting =
  | { kind: 'plane'; host: { id: string; name: string; face: string | null } | null; lost: boolean }
  | { kind: 'sketch'; plane: { id: string; name: string }; free: boolean; hosted: boolean }
  | { kind: 'element'; target: string };

/** The plane a drafted shape or a Studio solid lies on (a solid's by its profile), when it is a reference plane. */
function planeUnder(node: NodeDto, nodes: Nodes): NodeDto | null {
  const viewOf = (n: NodeDto | undefined) => (typeof n?.props.viewId === 'string' ? nodes.get(n.props.viewId) : undefined);
  if (node.type === 'IfcAnnotation') { const v = viewOf(node); return v && isPlane(v) ? v : null; }
  const sketch = typeof node.props.profile === 'string' ? nodes.get(node.props.profile) : typeof node.props.guide === 'string' ? nodes.get(node.props.guide) : undefined;
  const v = viewOf(sketch);
  return v && isPlane(v) ? v : null;
}

export function hostingOf(node: NodeDto, nodes: Nodes): Hosting | null {
  if (isPlane(node)) {
    if (isFreePlane(node)) return null;
    const h = node.props.host as PlaneHost | undefined;
    const host = h?.id ? { id: h.id, name: nodes.get(h.id)?.name ?? h.id, face: h.label ?? null } : null;
    return { kind: 'plane', host, lost: node.props.hostLost === true };
  }
  const plane = planeUnder(node, nodes);
  if (plane) return { kind: 'sketch', plane: { id: plane.id, name: plane.name }, free: isFreePlane(plane), hosted: !!(plane.props.host as PlaneHost | undefined)?.id };
  const lt = node.props.lockedTo as { kind?: string; tag?: string; id?: string; face?: string; label?: string } | undefined;
  if (lt?.kind === 'axis' && lt.tag) return { kind: 'element', target: `Axis ${lt.tag}` };
  // Locked to an element's named face (decision 4150): the element and the face.
  if (lt?.kind === 'face' && lt.id) return { kind: 'element', target: `${nodes.get(lt.id)?.name ?? lt.id} · ${lt.label ?? lt.face ?? ''}` };
  if (lt?.kind === 'plane' && lt.id) return { kind: 'element', target: nodes.get(lt.id)?.name ?? lt.id };
  return null;
}

/** The selection, or the node when it is not in it. */
export const hostTargets = (id: string): string[] => (useUi.getState().selected.includes(id) ? useUi.getState().selected : [id]);

/** Let go: one undo step for everything selected. */
export async function letGo(ids: string[]): Promise<void> {
  const r = await execute('studio.dissociate', { ids }) as { moved?: number; freed?: string[]; unlinked?: number } | null;
  if (!r) return;
  const parts = [r.moved ? `${r.moved} shape(s) on a plane of their own` : '', r.freed?.length ? `${r.freed.length} plane(s) free of their face` : '', r.unlinked ? `${r.unlinked} element(s) unlinked` : ''].filter(Boolean);
  cadLog(`Let go: ${parts.join(', ')}.`);
}

/** REHOST's step: a face clicked in 3D, or a plane by its name or number; Project toggles projecting what lies off it. */
export function rehostStep(ids: string[], project = false): Step {
  const run = async (target: Record<string, unknown>): Promise<null> => {
    const r = await execute('studio.rehost', { ids, ...target, ...(project ? { project: true } : {}) }) as { planeId?: string | null } | null;
    if (r) cadLog(`Hosted on ${r.planeId ? useSession.getState().nodes.get(r.planeId)?.name ?? r.planeId : 'the face'}.`);
    return null;
  };
  const planes = listedPlanes(useSession.getState().nodes);
  return {
    prompt: `Host on: click a face in the 3D view, or type a plane's name or number [Project${project ? ': on' : ''}]`,
    want: 'text',
    keywords: { P: () => rehostStep(ids, !project), PROJECT: () => rehostStep(ids, !project) },
    model: async (hit) => {
      const f = hit.id && hit.normal ? await flatFaceOf({ nodeId: hit.id, point: hit.point, normal: hit.normal }) : null;
      if (!f) { cadLog('There is no flat face there.'); return rehostStep(ids, project); }
      return run({ face: { id: f.id, point: [f.point.x, f.point.y, f.point.z], normal: [f.normal.x, f.normal.y, f.normal.z] } });
    },
    text: (t) => {
      const s = t.trim();
      const k = /^\d+$/.test(s) ? planes[Number(s) - 1] : planes.find((p) => p.name.toLowerCase() === s.toLowerCase()) ?? planes.find((p) => p.name.toLowerCase().startsWith(s.toLowerCase()));
      if (!k) { cadLog(`„${s}” is not a reference plane of the project.`); return rehostStep(ids, project); }
      return run({ planeId: k.id });
    },
  };
}

function dissociate(): null {
  const ids = useUi.getState().selected;
  if (!ids.length) { cadLog('Select the shapes, solids or planes to let go first.'); return null; }
  void letGo(ids);
  return null;
}

function rehost(): Step | null {
  const ids = useUi.getState().selected;
  if (!ids.length) { cadLog('Select the shapes, solids or planes to host first.'); return null; }
  listedPlanes(useSession.getState().nodes).forEach((p, i) => cadLog(`  ${i + 1}. ${p.name}`));
  return rehostStep(ids);
}

registerCommand({ names: ['DISSOCIATE'], label: 'Let go', start: dissociate });
registerCommand({ names: ['REHOST'], label: 'Host on', start: rehost });
