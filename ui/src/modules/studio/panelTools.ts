/**
 * The panel tools of the Parts editor (decisions 3182, 3183; docs/plan-studio-furniture-panels.md §3): Panel from face, Vertical,
 * Horizontal and Frontal panel. A click in the 3D view sends its ray to the engine, which finds the face of the edited part's
 * driving body it meets (the body is a ghost, with no faces on screen to hit); then the thickness (Panel from face, previewed as a
 * dashed panel) or the shift in from the face (the others, the plane previewed moving in) is dragged or typed, and the panel made.
 */

import { Columns2, MoveRight, Rows2, Square, SquareDashed } from 'lucide-react';
import { notify } from '../../app/store';
import { execute, query, useSession } from '../../engine/session';
import type { ToolDef, ToolInput } from '../../platform/module';
import { beginAxisDrag, middleOf } from '../../viewport/axisDrag';
import { editedPlacedPart } from './partStepCalls';
import { PANEL_FACING, PANEL_THICKNESS, PANEL_TOOLS, faceProblem, grainEdgeRequest, inward, outlineOf, panelArgs, type DrivingFace, type PanelTool } from './panels';

const ICONS: Record<PanelTool, ToolDef['icon']> = { face: SquareDashed, vertical: Columns2, horizontal: Rows2, frontal: Square };

async function pick(tool: PanelTool, input: ToolInput): Promise<void> {
  const id = editedPlacedPart();
  if (!id) { notify('Open a part in the Parts editor first: panels are made from its driving body.'); return; }
  if (!input.ray) { notify('Click the face in a 3D view.'); return; }
  const face = await query<DrivingFace | null>('studio.drivingFaceAt', { id, origin: input.ray.origin, dir: input.ray.dir, ...(PANEL_FACING[tool] ? { facing: PANEL_FACING[tool] } : {}) });
  const problem = faceProblem(tool, face);
  if (problem || !face) { notify(problem ?? 'There is no face there.'); return; }
  const outline = outlineOf(face);
  const make = async (distance: number, option?: string) => {
    const r = await execute('studio.addPartPanel', panelArgs(tool, id, face, distance, option)) as { name?: string } | null;
    if (r?.name) notify('Panel made: change its thickness, shift, the panels it stops at and its insets in its row of the browser.');
    else { const e = useSession.getState().error; if (e) notify(e); }
  };
  if (tool === 'face') {
    beginAxisDrag({
      title: 'Panel from face', at: middleOf(outline), axes: [{ dir: inward(face) }], preview: { kind: 'panel', outline },
      start: PANEL_THICKNESS, hint: 'Thickness: in when positive, outside the face when negative',
      options: { label: 'Panel', values: [{ value: 'flush', label: 'On the face' }, { value: 'centre', label: 'Centred' }], value: 'flush' },
      commit: (d, _axis, option) => make(d, option),
    });
    return;
  }
  beginAxisDrag({
    title: PANEL_TOOLS.find((t) => t.tool === tool)!.label, at: middleOf(outline), axes: [{ dir: inward(face) }], preview: { kind: 'plane', outline },
    zero: true, hint: 'How far in from the face',
    commit: (d) => make(d),
  });
}

/**
 * Panel grain (decision 3188, stage S3): over a placed part's panel in 3D an arrow runs along the edge nearest the cursor
 * (`studio.panelGrainAt`); a click makes that edge lead the panel's grain in its part (`grainEdge`, one undo step), so the
 * texture and the part list follow it whatever the part's size.
 */
export const panelGrainTool: ToolDef = {
  id: 'studio.panelGrain', label: 'Panel grain', icon: MoveRight,
  tooltip: 'Hover a panel: an arrow shows the edge nearest the cursor. Click to run the grain along it. Esc to leave',
  gesture: { kind: 'face', types: ['*'], query: 'studio.panelGrainAt' },
  complete: async ({ entity, face }: ToolInput) => {
    if (!entity || !face?.normal) { notify('Pick a panel of a placed part.'); return; }
    const hit = await query<{ body: string; side: string } | null>('studio.panelGrainAt', { id: entity.id, point: face.point, normal: face.normal });
    if (!hit) { notify('Pick a panel of a placed part.'); return; }
    await execute('studio.updatePartBody', grainEdgeRequest(entity.id, hit));
    const e = useSession.getState().error;
    if (e) notify(e);
  },
};

/** The four panel tools: each picks a face of the driving body (through its ghost) in 3D; then Panel grain. */
export const panelTools: ToolDef[] = [...PANEL_TOOLS.map((t): ToolDef => ({
  id: t.id, label: t.label, icon: ICONS[t.tool], tooltip: t.hint,
  gesture: { kind: 'face', types: ['*'], ray: true },
  complete: (input: ToolInput) => pick(t.tool, input),
})), panelGrainTool];
