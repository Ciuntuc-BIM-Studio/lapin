/**
 * Direct modelling's drags (docs/plan-direct-3d-modelling.md, in-app idea #297): Push/Pull and DME on a face or on a
 * closed region of 2D outlines, started by their tools (index.tsx) or at once on what the selection filter picked
 * (SubPick3D.tsx, decision 3222); a Studio solid's edge filleted or chamfered from its pick.
 */

import { notify, useUi } from '../../app/store';
import { activeStorey, execute, query, useSession } from '../../engine/session';
import { hasModule } from '../../platform/brand';
import type { ToolInput } from '../../platform/module';
import { ask, choiceField, lengthField } from '../../shell/AskBox';
import { beginAxisDrag, middleOf } from '../../viewport/axisDrag';
import type { Vec3 } from '../../viewport/camera';
import { useWorkPlane } from '../../viewport/sketch/sketch3d';
import { workPlaneView } from '../../viewport/workPlane';
import { extrudeFaceArgs, extrudeRegionArgs, phaseChoices, rememberPhase, rememberedPhase, type PhaseRow, type RegionDto } from './directModel';
import { clearRegionPicks, rayOnPlane, regionChoices, regionPickArgs, type RegionMode, type RegionPick } from './regionPicks';
import { pushPullFeature } from './partsEditorModel';
import { addStep, editedPlacedPart } from './partStepCalls';

export type { RegionDto } from './directModel';

const v3 = (a: number[]): Vec3 => ({ x: a[0], y: a[1], z: a[2] });
type Pick = { id: string; point: number[]; normal: number[] };
type Face = { normal: Vec3; outline: Vec3[] };

const PUSHED: Record<string, string> = {
  depth: 'The extrusion is deeper or shallower: its depth changed.',
  sketch: 'The side moved: the sketch\'s edge under it went with it.',
  step: 'Done as a step of the solid: it is in its Studio steps, and redone when the sketch changes.',
  solid: 'A solid stands on the face, in its material: edit its distance in its properties.',
  cut: 'The face is pushed in: a cut the element is less, kept live.',
};

/** Push/Pull's other way, with Ctrl held (decision 3220). */
const NEW_SOLID = { label: 'New solid', hint: 'A new solid of the face: the original stays as it is (Ctrl)' };

/** A new solid of a face or a region (studio.extrudeNew), selected once made. */
async function extrudeNew(args: Record<string, unknown>): Promise<void> {
  const r = await execute('studio.extrudeNew', args) as { id?: string } | null;
  if (!r?.id) return;
  useUi.setState({ selected: [r.id], selection: r.id });
  notify('A new solid of its own: the original is unchanged. Its distance, class and phase are in its properties.');
}

/** The project's phases, when the edition has them (for the phase a new solid is created in), else none. */
async function projectPhases(): Promise<PhaseRow[] | null> {
  if (!hasModule('phases')) return null;
  const s = await query<{ phases?: PhaseRow[] }>('phases.settings').catch(() => null);
  return s?.phases?.length ? s.phases : null;
}

const phaseOption = (phases: PhaseRow[] | null) => (phases ? { options: { label: 'Phase', values: phaseChoices(phases), value: rememberedPhase(phases) } } : {});

/**
 * What a direct modelling click took: a body's flat face (a pick on an element, not a drafted line), else the closed
 * region of the outlines drafted on the work plane (the storey's plan, or the sketch's plane) where the click's ray meets
 * it (studio.regionAt, decision 3221); null with a word why.
 */
export async function faceOrRegion(input: ToolInput, quiet = false): Promise<{ kind: 'face'; pick: Pick; face: Face; region: RegionPick } | { kind: 'region'; region: RegionDto; pick: RegionPick } | null> {
  const { entity, face } = input;
  if (entity && face?.normal && entity.type !== 'IfcAnnotation') {
    const pick = { id: entity.id, point: face.point, normal: face.normal };
    const flat = await query<{ normal: number[]; outline: number[][]; holes?: number[][][]; area?: number }>('studio.faceAt', pick).catch(() => null);
    if (flat && flat.outline.length >= 3) {
      const region: RegionPick = { id: entity.id, name: entity.name, point: face.point, normal: face.normal, outline: flat.outline, holes: flat.holes ?? [], area: flat.area ?? ringArea(flat.outline, flat.normal) - (flat.holes ?? []).reduce((a, h) => a + ringArea(h, flat.normal), 0) };
      return { kind: 'face', pick, face: { normal: v3(flat.normal), outline: flat.outline.map(v3) }, region };
    }
  }
  if (input.ray) {
    const ui = useUi.getState();
    const view = workPlaneView({ selection: null, planViewId: ui.planViewId, storeyId: ui.storeyId ?? activeStorey()?.id ?? null, sketch: useWorkPlane.getState().plane?.planeId }, useSession.getState().nodes);
    const region = view ? await query<RegionDto | null>('studio.regionAt', { viewId: view.id, ray: input.ray }).catch(() => null) : null;
    if (region && region.outline.length >= 3) {
      const point = rayOnPlane(input.ray, region.normal, region.outline[0]!) ?? region.outline[0]!;
      return { kind: 'region', region, pick: { viewId: region.viewId, point, normal: region.normal, outline: region.outline, holes: region.holes, area: region.area, storeyId: region.storeyId } };
    }
  }
  if (!quiet) notify(entity && entity.type !== 'IfcAnnotation' ? 'There is no flat face there.' : 'Pick a face, or click inside a closed outline drawn on the level.');
  return null;
}

/** A flat ring's area seen along its normal (Newell's), for a face's area the engine did not send. */
function ringArea(ring: number[][], n: number[]): number {
  let x = 0, y = 0, z = 0;
  for (let i = 0; i < ring.length; i++) {
    const p = ring[i]!, q = ring[(i + 1) % ring.length]!;
    x += (p[1] - q[1]) * (p[2] + q[2]); y += (p[2] - q[2]) * (p[0] + q[0]); z += (p[0] - q[0]) * (p[1] + q[1]);
  }
  const l = Math.hypot(n[0], n[1], n[2]) || 1;
  return Math.abs(x * n[0] + y * n[1] + z * n[2]) / 2 / l;
}

/** What the picks became, said once made (studio.extrudeRegions' `how`). */
export const HOW: Record<string, string> = {
  new: 'One new solid of the regions picked: neighbours merged, an island left out a hole.',
  each: 'A solid for each separate outline of the regions picked.',
  join: 'Joined to the solid: a live union, kept in its operations.',
  cut: 'Cut from the solid: a live subtraction, kept in its operations.',
  intersect: 'Intersected with the solid: only what they share is kept, live.',
};

/**
 * Several regions picked (docs/plan-sketch-regions-parts.md R1) taken by the mouse along their plane's normal: one distance, and
 * in the bar (or typed: J, CUT, INT, NEW, EACH) what they become; one command (studio.extrudeRegions), one undo step, Adjust last
 * after it with the distance.
 */
export async function regionsDrag(tool: 'pushPull' | 'dme', picks: RegionPick[]): Promise<void> {
  if (!picks.length) return;
  const selected = useUi.getState().selected.find((id) => { const n = useSession.getState().nodes.get(id); return n && n.storeyId && n.type !== 'IfcAnnotation'; }) ?? null;
  const choices = regionChoices(picks, selected, tool);
  const phases = tool === 'dme' ? await projectPhases() : null;
  const rings = picks.map((p) => p.outline.map(v3));
  const target = picks.find((p) => p.id)?.id ?? selected;
  beginAxisDrag({
    title: tool === 'dme' ? 'Extrude new solid' : 'Push/Pull', at: middleOf(rings.flat()), axes: [{ dir: v3(picks[0]!.normal) }],
    preview: { kind: 'prism', outline: rings[0]!, more: rings.slice(1) },
    hint: 'The regions picked: neighbours merged into one outline, islands left out as holes', ...phaseOption(phases),
    choice: { label: 'Make', values: choices.values, value: choices.value, keys: choices.keys },
    commit: async (d, _axis, phase, _alt, choice) => {
      if (phases) rememberPhase(phase);
      const mode = (choice ?? choices.value) as RegionMode;
      clearRegionPicks();
      const args: Record<string, unknown> = { picks: regionPickArgs(picks), distance: d, mode, ...(phase ? { phase } : {}) };
      if ((mode === 'join' || mode === 'cut' || mode === 'intersect') && !picks.some((p) => p.id) && target) args.target = target;
      const r = await execute('studio.extrudeRegions', args) as { ids?: string[]; how?: string; target?: string | null } | null;
      if (!r?.ids?.length) return;
      const sel = r.target ? [r.target] : r.ids.slice(0, r.how === 'each' ? undefined : 1);
      useUi.setState({ selected: sel, selection: sel[0] ?? null });
      notify(HOW[r.how ?? ''] ?? 'Extruded.');
    },
  });
}

/**
 * Push/Pull (out adds, in takes away; Ctrl or the bar's New solid: a new solid, decision 3220) or DME (always a new solid,
 * the phase in its bar) on a face.
 */
export async function faceDrag(mode: 'pushPull' | 'dme', p: Pick, face: Face): Promise<void> {
  if (mode === 'dme') {
    const phases = await projectPhases();
    beginAxisDrag({
      title: 'Extrude new solid', at: middleOf(face.outline), axes: [{ dir: face.normal }], preview: { kind: 'prism', outline: face.outline },
      hint: 'A new solid of its own: the original stays as it is', newSolid: true, ...phaseOption(phases),
      commit: async (d, _axis, phase) => {
        rememberPhase(phase);
        await extrudeNew(extrudeFaceArgs(p, d, phase || undefined));
      },
    });
    return;
  }
  beginAxisDrag({
    title: 'Push/Pull', at: middleOf(face.outline), axes: [{ dir: face.normal }], preview: { kind: 'prism', outline: face.outline },
    hint: 'Out adds, in takes away',
    // Ctrl + Push/Pull (in-app idea #297, decision 3220): a new solid of the face, the original left as it was.
    alternate: NEW_SOLID,
    commit: async (d, _axis, _option, asNew) => {
      if (asNew) { await extrudeNew(extrudeFaceArgs(p, d)); return; }
      // In the Parts editor the push is a step of the part, in every object of it.
      if (editedPlacedPart() === p.id) {
        if (Math.abs(d) < 1e-6) return;
        if (await addStep({ feature: pushPullFeature(p, face.outline[0], d) })) notify('Done as a step of the part: every object of it has it.');
        return;
      }
      const r = await execute('studio.pushPull', { ...p, distance: d }) as { how?: string } | null;
      if (r) notify(PUSHED[r.how ?? ''] ?? 'Pushed or pulled.');
    },
  });
}

/**
 * A closed region of 2D outlines taken by the mouse along its plane's normal into a new solid (decision 3221): on a region
 * nothing is modified, so Push/Pull and DME both make a solid of their own there; DME's bar offers the phase.
 */
export async function regionDrag(mode: 'pushPull' | 'dme', region: RegionDto): Promise<void> {
  const phases = mode === 'dme' ? await projectPhases() : null;
  const outline = region.outline.map(v3);
  beginAxisDrag({
    title: mode === 'dme' ? 'Extrude new solid' : 'Push/Pull', at: middleOf(outline), axes: [{ dir: v3(region.normal) }], preview: { kind: 'prism', outline },
    hint: 'The closed region becomes a new solid', newSolid: true, ...phaseOption(phases),
    commit: async (d, _axis, phase) => {
      if (phases) rememberPhase(phase);
      await extrudeNew(extrudeRegionArgs(region, d, phase || undefined));
    },
  });
}

/** A picked edge of a Studio solid filleted or chamfered (decision 3222): its size asked, a step of the solid. */
export async function edgeStep(e: { id: string; point: number[]; normal: number[]; a: number[]; b: number[] }, op: 'fillet' | 'chamfer'): Promise<void> {
  const n = useSession.getState().nodes.get(e.id);
  if (typeof n?.props.operation !== 'string' && editedPlacedPart() !== e.id) { notify('Chamfers and fillets go on Studio solids: make the element one first (Make Studio solid).'); return; }
  const r = await ask(op === 'chamfer' ? 'Chamfer' : 'Fillet', [
    lengthField('size', op === 'chamfer' ? 'Distance' : 'Radius', 0.05),
    choiceField('which', 'Edges', 'edge', [{ value: 'edge', label: 'the edge picked' }, { value: 'face', label: 'all round the face' }]),
  ]);
  if (!r || !(Number(r.size) > 0)) return;
  // The edge's middle, on the face it was picked from: the step finds the edge again from there.
  const mid = [0, 1, 2].map((k) => (e.a[k] + e.b[k]) / 2);
  await addStep({ id: e.id, feature: { op, [op === 'chamfer' ? 'distance' : 'radius']: r.size, point: mid, normal: e.normal, ...(r.which === 'face' ? { face: true } : {}) } });
}
