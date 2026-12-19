/**
 * A beam placed off the plan, and its end heights dragged (docs/plan-slanted-members.md S2, decision 3783).
 *
 * - On a section, an elevation or a reference plane the Beam tool's two clicks are its reference line's ends in the model
 *   (`structure.addBeam` with `viewId`, `a`, `b`): the engine reads their plan points and heights through the view's plane and
 *   puts the beam on the storey holding its lower end. In the 3D view an end snapped off the level (a column's top, a beam's end,
 *   a roof's corner) gives its height; an end on the level takes the bar's offsets as in a plan.
 * - The bar's Reference line says which line of the section the clicks give (top, centre, bottom); Under the roof sets both tops
 *   under the roof over the beam once it is placed, less an offset, in the same step.
 * - A selected straight beam's two ends have height grips in 3D and in a section or an elevation that sees it along: each drag one
 *   `structure.setBeamEnds` step.
 */

import { create } from 'zustand';
import type { Grip, Grip3D, GripView, Vec2 } from '../../platform/module';
import type { NodeDto } from '../../engine/protocol';
import { num } from '../../engine/model';
import { useSession } from '../../engine/session';
import { LengthCell } from '../../shell/cells';

export type Insertion = 'top' | 'center' | 'bottom';

const KEY = 'lapin.beam.place';

interface BeamPlace { insertion: Insertion; underRoof: boolean; underOffset: number }

function read(): BeamPlace {
  try {
    const v = JSON.parse(localStorage.getItem(KEY) ?? 'null') as Partial<BeamPlace> | null;
    if (v && typeof v === 'object') {
      return {
        insertion: v.insertion === 'center' || v.insertion === 'bottom' ? v.insertion : 'top',
        underRoof: v.underRoof === true,
        underOffset: typeof v.underOffset === 'number' && Number.isFinite(v.underOffset) ? v.underOffset : 0,
      };
    }
  } catch { /* the defaults */ }
  return { insertion: 'top', underRoof: false, underOffset: 0 };
}

/** The Beam tool's reference line and Under the roof, kept on this computer. */
export const useBeamPlace = create<BeamPlace>(() => read());

export function setBeamPlace(next: Partial<BeamPlace>): void {
  const v = { ...useBeamPlace.getState(), ...next };
  try { localStorage.setItem(KEY, JSON.stringify(v)); } catch { /* kept for this session only */ }
  useBeamPlace.setState(v);
}

/** What addBeam is asked from the bar besides the points and heights: the reference line when not the top, and Under the roof. */
export function beamPlaceArgs(): Record<string, unknown> {
  const { insertion, underRoof, underOffset } = useBeamPlace.getState();
  const o: Record<string, unknown> = {};
  if (insertion !== 'top') o.insertion = insertion;
  if (underRoof) { o.under = 'roof'; if (underOffset) o.underOffset = underOffset; }
  return o;
}

/** Whether a view's drawing is a plane in the model off the plan, where a beam's two clicks carry their heights. */
export const placesInSpace = (view: NodeDto | undefined): boolean =>
  view?.type === 'LapinView' && (view.props.kind === 'section' || view.props.kind === 'elevation' || view.props.kind === 'plane');

/**
 * The model heights a 3D click gives a beam's ends: an end snapped off the level (more than a millimetre away) as `z1`/`z2`, an end on
 * the level none (the bar's offsets then).
 */
export function heightArgs(heights: readonly number[] | undefined, level: number): Record<string, unknown> {
  const o: Record<string, unknown> = {};
  if (!heights) return o;
  if (heights[0] != null && Math.abs(heights[0] - level) > 1e-3) o.z1 = Math.round(heights[0] * 1e6) / 1e6;
  if (heights[1] != null && Math.abs(heights[1] - level) > 1e-3) o.z2 = Math.round(heights[1] * 1e6) / 1e6;
  return o;
}

/** The Reference line and Under the roof fields in the Beam tool's bar. */
export function BeamPlaceOption() {
  const { insertion, underRoof, underOffset } = useBeamPlace();
  return (
    <>
      <label className={`cad-layer${insertion !== 'top' ? ' on' : ''}`} style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
        title="The line of the beam's section its heights and clicks give: its top, its centre or its bottom (a beam drawn by its soffit in a section).">
        <span>Reference line</span>
        <select value={insertion} data-testid="beam-insertion" onChange={(e) => setBeamPlace({ insertion: e.target.value as Insertion })}>
          <option value="top">Top</option>
          <option value="center">Centre</option>
          <option value="bottom">Bottom</option>
        </select>
      </label>
      <label className={`cad-layer${underRoof ? ' on' : ''}`} style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}
        title="Each beam placed goes under the roof over it: both its tops on the roof's underside at its ends, less the offset. Once, as it is placed: it does not follow the roof afterwards.">
        <input type="checkbox" checked={underRoof} data-testid="beam-under-roof" onChange={(e) => setBeamPlace({ underRoof: e.target.checked })} />
        <span>Under the roof</span>
        {underRoof && <LengthCell metres={underOffset} onCommit={(m) => setBeamPlace({ underOffset: typeof m === 'number' && Number.isFinite(m) ? m : 0 })} />}
      </label>
    </>
  );
}

// ─── The end heights' grips ───

const pt2 = (v: unknown): Vec2 | null => (Array.isArray(v) && typeof v[0] === 'number' && typeof v[1] === 'number' ? { x: v[0], y: v[1] } : null);

/**
 * A straight beam's two ends on its reference line in the model: the top of its storey (where the level above starts) plus each
 * end's offset; null for a curved beam (it cannot slope yet) or one with no storey.
 */
export function beamEnds(node: NodeDto): { a: { x: number; y: number; z: number }; b: { x: number; y: number; z: number } } | null {
  const s = pt2(node.props.start), e = pt2(node.props.end);
  if (!s || !e || (typeof node.props.arc === 'number' && Math.abs(node.props.arc) > 1e-9)) return null;
  const storey = node.storeyId ? useSession.getState().nodes.get(node.storeyId) : undefined;
  if (!storey) return null;
  const top = num(storey, 'elevation') + num(storey, 'height', 3);
  const t0 = typeof node.props.topOffset === 'number' ? node.props.topOffset : 0;
  const t1 = typeof node.props.topOffsetEnd === 'number' ? node.props.topOffsetEnd : t0;
  return { a: { ...s, z: top + t0 }, b: { ...e, z: top + t1 } };
}

const endStep = (id: string, which: 'z1' | 'z2', z: number) => ({ command: 'structure.setBeamEnds', args: { ids: [id], [which]: Math.round(z * 1e6) / 1e6 } });

/** In 3D: a grip at each end of a straight beam's reference line, dragged up or down (its end's height; one step). */
export function beamGrips3d(node: NodeDto): Grip3D[] {
  const ends = beamEnds(node);
  if (!ends) return [];
  return (['a', 'b'] as const).map((k) => {
    const p = ends[k];
    const which = k === 'a' ? 'z1' : 'z2';
    return {
      key: `beamEnd:${k}`, at: p, dir: { x: 0, y: 0, z: 1 }, kind: 'height' as const,
      title: k === 'a' ? 'Beam start: drag up or down, its height (the beam slopes)' : 'Beam end: drag up or down, its height (the beam slopes)',
      step: (by: number) => (Math.abs(by) < 1e-9 ? null : endStep(node.id, which, p.z + by)),
    };
  });
}

/**
 * In a section or an elevation that sees a straight beam along (not end on, its up the world's): a grip at each end of its
 * reference line, kept upright while dragged, its height the drag's.
 */
export function beamSectionGrips(node: NodeDto, view: GripView | undefined): Grip[] {
  const f = view?.frame;
  if (!f || view?.developed) return [];
  const up = f.up[2] ?? 0;
  if (up < 0.99) return [];
  const ends = beamEnds(node);
  if (!ends) return [];
  const dx = ends.b.x - ends.a.x, dy = ends.b.y - ends.a.y;
  const run = Math.hypot(dx, dy);
  if (run < 1e-6 || Math.abs((dx * f.right[0] + dy * f.right[1]) / run) < Math.sin((10 * Math.PI) / 180)) return [];
  const toView = (p: { x: number; y: number; z: number }): Vec2 => {
    const o = [p.x - f.origin[0], p.y - f.origin[1], p.z - (f.origin[2] ?? 0)];
    return { x: o[0] * f.right[0] + o[1] * f.right[1] + o[2] * (f.right[2] ?? 0), y: o[0] * f.up[0] + o[1] * f.up[1] + o[2] * up };
  };
  return (['a', 'b'] as const).map((k) => {
    const p = ends[k];
    const at = toView(p);
    const which = k === 'a' ? 'z1' : 'z2';
    return {
      key: `beamEnd:${k}`, kind: 'height' as const, at, ...(view?.view ? { view: view.view } : {}),
      title: k === 'a' ? 'Beam start: drag up or down, its height (the beam slopes)' : 'Beam end: drag up or down, its height (the beam slopes)',
      constrain: (q: Vec2) => ({ x: at.x, y: q.y }),
      step: (q: Vec2) => (Math.abs(q.y - at.y) < 1e-9 ? null : endStep(node.id, which, p.z + (q.y - at.y) / up)),
    };
  });
}
