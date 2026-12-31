/**
 * EXTRUDE's Regions in the model (docs/plan-sketch-regions-parts.md §1, stage R1): instead of one closed outline, the regions the
 * drafted lines make, clicked inside on a plan or in 3D (on the level, a reference plane, a solid's face), by the one picking rule:
 * a click picks a region alone, Shift or Ctrl+click adds one or takes it off, Ctrl+Shift+click only takes off; Undo takes off the
 * last, Clear all; Enter goes on to the depth, with what they become (New, EACH, Join, Cut, Intersect). One command
 * (studio.extrudeRegions), one undo step.
 */

import { notify, useUi } from '../../app/store';
import { t as tr } from '../../i18n';
import { activeStorey, execute, query, useSession } from '../../engine/session';
import { formatLength, unitName } from '../../engine/unitsStore';
import { cadLog, type Step } from '../../viewport/cad/session';
import type { Shape } from '../../viewport/cad/shapes';
import { frameOfView, workPlaneView } from '../../viewport/workPlane';
import { useWorkPlane } from '../../viewport/sketch/sketch3d';
import type { RegionDto } from './directModel';
import { faceOrRegion, HOW } from './directTools';
import {
  applyRegionClick, clearRegionPicks, dropLastRegion, heldMods, picksLabel, regionChoices, regionPickArgs, setRegionPicks, useRegionPicks,
  type RegionMode, type RegionPick,
} from './regionPicks';

/** The view a click on a plan or on the level picks regions on: the storey's plan, or the sketch's plane. */
function workView(): string | null {
  const ui = useUi.getState();
  const v = workPlaneView({ selection: null, planViewId: ui.planViewId, storeyId: ui.storeyId ?? activeStorey()?.id ?? null, sketch: useWorkPlane.getState().plane?.planeId }, useSession.getState().nodes);
  return v?.id ?? null;
}

async function regionOn(viewId: string, point: number[]): Promise<RegionPick | null> {
  const r = await query<RegionDto | null>('studio.regionAt', { viewId, point }).catch(() => null);
  return r && r.outline.length >= 3 ? { viewId: r.viewId, point, normal: r.normal, outline: r.outline, holes: r.holes, area: r.area, storeyId: r.storeyId } : null;
}

/** A point of a view's canvas (its own x, y) in the world: on a plan the level's, on a reference plane its frame's. */
function onView(viewId: string, x: number, y: number): number[] {
  const f = frameOfView(viewId, useSession.getState().nodes);
  if (!f) return [x, y, 0];
  return [0, 1, 2].map((k) => {
    const c = (['x', 'y', 'z'] as const)[k]!;
    return f.origin[c] + f.right[c] * x + f.up[c] * y;
  });
}

/** The picks as the plan's preview draws them: each outline and hole, closed. */
export function picksShapes(picks: readonly RegionPick[]): Shape[] {
  return picks.flatMap((p) => [p.outline, ...p.holes].map((l): Shape => ({ type: 'polyline', pts: l.map((q) => ({ x: q[0]!, y: q[1]! })), closed: true })));
}

/**
 * The step that picks regions, then the depth. `cls` and the cut list are EXTRUDE's (its class word; the elements selected before
 * it, the target of Join, Cut and Intersect). In the Parts editor (`part`, stage R2) the regions are picked on the part's open
 * sketch and become bodies of the part (Join, Cut and Intersect the body before, as the part's other bodies); `then` takes the
 * picks and the mode instead of the depth (REVOLVE's axis).
 */
export function regionsStep(o: {
  cls?: () => string; target: string | null; back: () => Step | null;
  part?: { viewId: string };
  then?: (picks: RegionPick[], mode: RegionMode, keys: Record<string, RegionMode>, labels: string) => Step | null | Promise<Step | null>;
  /** More keywords at the pick step (Make parts from regions' G), each given the step to come back to; and what the prompt adds. */
  more?: { keywords: Record<string, (again: () => Step) => Step>; prompt: () => string };
}): Step {
  const view = (): string | null => o.part?.viewId ?? workView();
  setRegionPicks([], 'extrude');
  const take = (lit: RegionPick | null): Step => {
    if (!lit) { cadLog('There is no closed region there: click inside lines that close round it.'); return pick(); }
    const s = useRegionPicks.getState();
    const r = applyRegionClick(s.picks, lit, heldMods());
    if (r.refused) cadLog(r.refused);
    setRegionPicks(r.picks, 'extrude');
    return pick();
  };
  const pick = (): Step => {
    const picks = useRegionPicks.getState().picks;
    return {
      prompt: `Click inside the regions (Shift or Ctrl+click adds or takes off; Ctrl+Shift takes off) [${picks.length ? picksLabel(picks) : 'none yet'}; Undo: the last off/Clear${o.more ? o.more.prompt() : ''}] — Enter: ${o.then ? 'go on' : 'the depth'}`,
      want: 'point',
      preview: () => picksShapes(useRegionPicks.getState().picks),
      point: async (p) => { const v = view(); return take(v ? await regionOn(v, onView(v, p.x, p.y)) : null); },
      model: async (hit) => {
        const node = hit.id ? useSession.getState().nodes.get(hit.id) : undefined;
        const at = [hit.point.x, hit.point.y, hit.point.z];
        if (!o.part && node && hit.normal && node.type !== 'IfcAnnotation') {
          const r = await faceOrRegion({ points: [], entity: node, face: { point: at, normal: [hit.normal.x, hit.normal.y, hit.normal.z] } }, true);
          if (r) return take(r.kind === 'face' ? r.region : r.pick);
        }
        const v = view();
        return take(v ? await regionOn(v, at) : null);
      },
      keywords: {
        U: () => { dropLastRegion(); return pick(); },
        C: () => { setRegionPicks([], 'extrude'); return pick(); },
        ...Object.fromEntries(Object.entries(o.more?.keywords ?? {}).map(([k, f]) => [k, () => f(pick)])),
      },
      enter: () => (useRegionPicks.getState().picks.length ? next() : (clearRegionPicks(), o.back())),
      escape: () => clearRegionPicks(),
    };
  };
  const next = (): Step | null | Promise<Step | null> => {
    const picks = useRegionPicks.getState().picks;
    if (!o.then) return depth();
    // In a part Join, Cut and Intersect are the body before's, there always.
    const choices = regionChoices(picks, 'part', 'extrude');
    const labels = choices.values.map((v) => v.label).join('/');
    return o.then(picks, choices.value, choices.keys, labels);
  };
  const depth = (): Step => {
    const picks = useRegionPicks.getState().picks;
    const choices = regionChoices(picks, o.part ? 'part' : o.target, 'extrude');
    let mode: RegionMode = choices.value;
    const run = async (d: number): Promise<null> => {
      const args: Record<string, unknown> = { picks: regionPickArgs(picks), distance: d, mode, ...(o.cls ? { class: o.cls() } : {}) };
      if (!o.part && (mode === 'join' || mode === 'cut' || mode === 'intersect') && !picks.some((p) => p.id) && o.target) args.target = o.target;
      clearRegionPicks();
      const r = await execute('studio.extrudeRegions', args) as { ids?: string[]; target?: string | null; profiles?: number; bodies?: string[] } | null;
      if (r?.bodies?.length) cadLog(r.bodies.length > 1 ? tr('Added to the part as {n} bodies.').replace('{n}', String(r.bodies.length)) : 'Added to the part as a body.');
      else if (r?.ids?.length) {
        const sel = r.target ? [r.target] : mode === 'each' ? r.ids : r.ids.slice(0, 1);
        useUi.setState({ selected: sel, selection: sel[0] ?? null });
        notify(HOW[mode] ?? 'Extruded.');
      }
      return null;
    };
    const words = (): Record<string, () => Step> => Object.fromEntries(Object.entries(choices.keys).map(([k, v]) => [k, () => { mode = v; return step(); }]));
    const step = (): Step => ({
      prompt: `Depth (${unitName()}; negative: the other way) [${choices.values.map((v) => (v.value === mode ? `${v.label} ✓` : v.label)).join('/')}: ${Object.keys(choices.keys).join('/')}] <${formatLength(1)}>`,
      want: 'none', keywords: words(),
      value: (d) => run(d), enter: () => run(1),
      escape: () => clearRegionPicks(),
    });
    return step();
  };
  return pick();
}
