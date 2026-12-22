/** Placed node supports: presets, six degrees of freedom, the query cache shared by the views and the properties, and the picks. */

import { useEffect } from 'react';
import { create } from 'zustand';
import { useUi } from '../../app/store';
import { query, useSession } from '../../engine/session';
import type { ToolInput } from '../../platform/module';
import { hiddenHere, useShownHere } from '../../viewport/cad/shown';
import { useClip3d } from '../../viewport/section3d';
import { useTemporary } from '../../viewport/temporary';
import { planeSpan } from './axisClip';
import { useResults } from './useResults';

export type DofState = 'held' | 'free' | 'spring';
/** `roller` holds UZ and slides in X and Y; `rollerAlongX` holds UY and UZ and slides along X only; `rollerAlongY` holds UX and UZ and slides along Y only. */
export type SupportPreset = 'fixed' | 'pinned' | 'roller' | 'rollerAlongX' | 'rollerAlongY' | 'custom';

export const DOF_NAMES = ['UX', 'UY', 'UZ', 'RX', 'RY', 'RZ'] as const;
export const DOF_UNITS = ['kN/m', 'kN/m', 'kN/m', 'kN·m/rad', 'kN·m/rad', 'kN·m/rad'] as const;
export const SUPPORT_PRESETS: { id: SupportPreset; label: string }[] = [
  { id: 'fixed', label: 'Fixed' },
  { id: 'pinned', label: 'Pinned' },
  { id: 'roller', label: 'Roller (allows X and Y)' },
  { id: 'rollerAlongX', label: 'Roller (allows X only)' },
  { id: 'rollerAlongY', label: 'Roller (allows Y only)' },
  { id: 'custom', label: 'Custom' },
];
export const DOF_STATES: { id: DofState; label: string }[] = [
  { id: 'held', label: 'Held' },
  { id: 'free', label: 'Free' },
  { id: 'spring', label: 'Spring' },
];
export const SUPPORT_COLOUR = '#0b7285';
export const DERIVED_COLOUR = '#6b7280';

export function presetStates(preset: SupportPreset): DofState[] {
  switch (preset) {
    case 'fixed': return ['held', 'held', 'held', 'held', 'held', 'held'];
    case 'pinned': return ['held', 'held', 'held', 'free', 'free', 'free'];
    case 'roller': return ['free', 'free', 'held', 'free', 'free', 'free'];
    case 'rollerAlongX': return ['free', 'held', 'held', 'free', 'free', 'free'];
    case 'rollerAlongY': return ['held', 'free', 'held', 'free', 'free', 'free'];
    default: return ['free', 'free', 'free', 'free', 'free', 'free'];
  }
}
export const presetSprings = (): (number | null)[] => [null, null, null, null, null, null];

export function kindOf(dofs: readonly string[], springs: readonly (number | null)[]): SupportPreset {
  if (dofs.some((s, i) => s === 'spring' && springs[i] != null)) return 'custom';
  if (dofs.every((s) => s === 'held')) return 'fixed';
  if (dofs.join() === 'held,held,held,free,free,free') return 'pinned';
  if (dofs.join() === 'free,free,held,free,free,free') return 'roller';
  if (dofs.join() === 'free,held,held,free,free,free') return 'rollerAlongX';
  if (dofs.join() === 'held,free,held,free,free,free') return 'rollerAlongY';
  return 'custom';
}
/** The engine's kind (fixed, pinned, roller, rollerAlongX, rollerAlongY, custom) as the preset the picker shows. */
export const presetOfKind = (kind: string | null | undefined): SupportPreset =>
  kind === 'fixed' || kind === 'pinned' || kind === 'rollerAlongX' || kind === 'rollerAlongY' ? kind : kind === 'roller' || kind === 'rollerZ' ? 'roller' : 'custom';

export const heldCount = (dofs: readonly string[]): number => dofs.filter((s) => s === 'held').length;

export function cleanSprings(dofs: readonly string[], springs: readonly (number | null)[]): (number | null)[] {
  return dofs.map((s, i) => (s === 'spring' && typeof springs[i] === 'number' && Number.isFinite(springs[i]) ? springs[i]! : null));
}

/** Change one degree of freedom's state; Spring starts at 1000 kN/m (or kN·m/rad) until edited. */
export function withDofState(dofs: readonly string[], springs: readonly (number | null)[], index: number, state: DofState): { dofs: DofState[]; springs: (number | null)[] } {
  const nextDofs = dofs.map((s, i) => (i === index ? state : s === 'held' || s === 'free' || s === 'spring' ? s : 'held')) as DofState[];
  const nextSprings = springs.slice();
  if (state === 'spring') { if (nextSprings[index] == null) nextSprings[index] = 1000; }
  else nextSprings[index] = null;
  return { dofs: nextDofs, springs: cleanSprings(nextDofs, nextSprings) };
}

export function parseStiffness(text: string): number | null | undefined {
  const t = text.trim().replace(',', '.');
  if (t === '') return null;
  const v = Number(t);
  return Number.isFinite(v) && v > 0 && v <= 1e12 ? v : undefined;
}

export interface PlacedSupportDto {
  id: string; name: string; at: number[]; hostId: string | null; hostName: string | null;
  node: string | null; nodeAt: number[] | null; detached: boolean; conflict?: boolean; overrides: string | null;
  kind: string; held: number; dofs: DofState[]; springs: (number | null)[]; compressionOnly: boolean;
  storeyId?: string | null;
}
export interface DerivedSupportDto {
  node: string; at: number[]; storeyId: string | null; kind: string; source: string | null; name: string; hostId: string | null;
}
export interface SupportNodeDto { node: string; at: number[]; storeyId: string | null; placed: string | null }
/** A bar's axis (its element's id, a polyline of points in metres): where a support may stand between nodes. Asked for with `analysis.supports {bars: true}`. */
export interface SupportBarDto { id: string; name: string; storeyId: string | null; points: number[][] }
export interface SupportsDto { supports: PlacedSupportDto[]; derived: DerivedSupportDto[]; nodes: SupportNodeDto[]; bars?: SupportBarDto[] }

/**
 * The placed support's state read straight from its entity's props, before analysis.supports answers: the entity is an
 * IfcStructuralPointConnection and its `appliedCondition` is IfcBoundaryNodeCondition's six values, `translational` and
 * `rotational` (X, Y, Z), each true (held), false (free) or the spring's stiffness.
 */
export function ownSupport(props: Record<string, unknown>): { dofs: DofState[]; springs: (number | null)[]; compressionOnly: boolean } {
  const c = props.appliedCondition as { translational?: unknown; rotational?: unknown } | null | undefined;
  const raw = [...(Array.isArray(c?.translational) ? c.translational : []), ...(Array.isArray(c?.rotational) ? c.rotational : [])];
  const dofs = DOF_NAMES.map((_, i): DofState => raw[i] === false ? 'free' : typeof raw[i] === 'number' ? 'spring' : 'held');
  const springs = dofs.map((s, i) => (s === 'spring' && Number.isFinite(raw[i]) ? raw[i] as number : null));
  return { dofs, springs, compressionOnly: props.compressionOnly === true };
}

/**
 * The Supports visibility toggle. `null` (the default) is automatic: the glyphs show while the Support tool is active or analysis
 * results are on the view, and are otherwise off (forum topic 602, decision 4286: they floated in every 3D view, with no way to
 * hide them until a run). A choice made with the toggle (true or false) overrides it.
 */
interface SupportView { show: boolean | null; setShow: (show: boolean | null) => void }
export const useSupportView = create<SupportView>((set) => ({
  show: null, setShow: (show) => set({ show }),
}));

/** Whether the support glyphs show: the explicit choice, else on only while the Support tool is active or analysis results are displayed. */
export const supportsShown = (choice: boolean | null, toolActive: boolean, resultsShown: boolean): boolean => choice ?? (toolActive || resultsShown);

/** `supportsShown` read from the stores. */
export function useSupportsShown(): boolean {
  const choice = useSupportView((s) => s.show);
  const tool = useUi((s) => isSupportTool(s.tool));
  const results = useResults((s) => !!s.run && s.show);
  return supportsShown(choice, tool, results);
}

/** The annotation category of Visibility / Graphics the support symbols belong to (decision 4302): shown unless a view hides it. */
export const SUPPORTS_CATEGORY = 'supports';

/** Whether a view draws the support symbols: a view whose Visibility / Graphics hides them never does, whatever the toggle says. */
export const supportsDrawn = (shown: boolean, hiddenByView: boolean): boolean => shown && !hiddenByView;

/** The annotation categories each view's graphics hide (`view.hiddenAnnotations`: its own, its set's or its style's set's), by view id. */
interface ViewAnnotations { hidden: Record<string, readonly string[]> }
export const useViewAnnotations = create<ViewAnnotations>(() => ({ hidden: {} }));

/** A view's hidden annotation categories asked of the engine again (kept as they were when it does not answer). */
export async function refreshViewAnnotations(viewId: string): Promise<void> {
  const r = await query<string[]>('view.hiddenAnnotations', { id: viewId });
  if (!Array.isArray(r)) return;
  const had = useViewAnnotations.getState().hidden[viewId];
  if (had && had.length === r.length && had.every((c, i) => c === r[i])) return;
  useViewAnnotations.setState((s) => ({ hidden: { ...s.hidden, [viewId]: r } }));
}

/**
 * Whether a view's Visibility / Graphics hides the support symbols (the Supports annotation category), asked again as the
 * model changes (the view's graphics, its set, its style) and only while `enabled` (the symbols would otherwise show).
 * `viewId`: a plan's, section's or elevation's view, `'3d'` or a saved 3D view's; null (a plan with no view of its own) hides nothing.
 */
export function useViewHidesSupports(viewId: string | null | undefined, enabled = true): boolean {
  const nodes = useSession((s) => s.nodes);
  const hidden = useViewAnnotations((s) => !!viewId && (s.hidden[viewId]?.includes(SUPPORTS_CATEGORY) ?? false));
  useEffect(() => {
    if (!enabled || !viewId) return;
    const timer = setTimeout(() => void refreshViewAnnotations(viewId), 60);
    return () => clearTimeout(timer);
  }, [enabled, viewId, nodes]);
  return enabled && hidden;
}

/** The support symbols as a view draws them: the toggle and the automatic rule (`useSupportsShown`), then the view's own graphics. */
export function useSupportsDrawn(viewId: string | null | undefined): boolean {
  const shown = useSupportsShown();
  return supportsDrawn(shown, useViewHidesSupports(viewId, shown));
}

/** The ids of the Supports group's tools: the split button (its old id, so a quick slot or a key bound to the Support tool still presses it) and one tool per preset. */
export const SUPPORT_TOOLS_ID = 'analysis.support';
export const supportToolId = (preset: SupportPreset): string => `analysis.support.${preset}`;
/** The Support tool is on whichever of its choices is. */
export const isSupportTool = (toolId: string | null | undefined): boolean =>
  toolId != null && SUPPORT_PRESETS.some((p) => toolId === supportToolId(p.id));

interface SupportCache { data: SupportsDto | null; at: unknown }
export const useSupportsCache = create<SupportCache>(() => ({ data: null, at: null }));
let inflight: { at: unknown; promise: Promise<void> } | null = null;

export function refreshSupports(at?: unknown): Promise<void> {
  const nodes = at ?? useSession.getState().nodes;
  const s = useSupportsCache.getState();
  if (s.at === nodes && s.data) return Promise.resolve();
  if (inflight?.at === nodes) return inflight.promise;
  const run = query<SupportsDto>('analysis.supports', { bars: true }).then((data) => {
    if (useSession.getState().nodes === nodes) useSupportsCache.setState({ data, at: nodes });
  }).catch(() => { /* a failed query leaves the last answer; the next model change asks again */ }).finally(() => {
    if (inflight?.at === nodes) inflight = null;
  });
  inflight = { at: nodes, promise: run };
  return run;
}

/** Cached supports are valid only for the model revision they were queried for. */
export function freshSupports(data: SupportsDto | null, at: unknown, nodes: unknown): SupportsDto | null {
  return data && at === nodes ? data : null;
}

/** analysis.supports for the model's revision, asked once for every overlay and section that shows it. */
export function useSupportsData(enabled = true): SupportsDto | null {
  const nodes = useSession((s) => s.nodes);
  const data = useSupportsCache((s) => freshSupports(s.data, s.at, nodes));
  useEffect(() => { if (enabled) void refreshSupports(nodes); }, [enabled, nodes]);
  return enabled ? data : null;
}

/** The plan overlay's storey rule: a node without a storey shows in every plan. */
export const visibleOnStorey = (storeyId: string | null | undefined, viewStoreyId: string | null | undefined): boolean =>
  !viewStoreyId || !storeyId || storeyId === viewStoreyId;

/** Plan picks only see the active storey's nodes; 3D, section and elevation picks see every node. */
export function pickCandidates(nodes: readonly SupportNodeDto[], input: Pick<ToolInput, 'points' | 'heights' | 'frame'>, storeyId: string | null | undefined): readonly SupportNodeDto[] {
  const plan = !input.frame && input.heights == null;
  return plan ? nodes.filter((n) => visibleOnStorey(n.storeyId, storeyId)) : nodes;
}

export interface FrameClip { from: number; to: number | null }
export interface ViewFrameLike { origin: number[]; right: number[]; up: number[]; dir?: number[]; depth?: number; clip?: FrameClip | null; x0?: number; x1?: number }

function along(at: readonly number[], origin: readonly number[], axis: readonly number[]): number {
  return (at[0]! - origin[0]!) * (axis[0] ?? 0)
    + (at[1]! - origin[1]!) * (axis[1] ?? 0)
    + (at[2]! - origin[2]!) * (axis[2] ?? 0);
}

function inClip(depth: number, clip: FrameClip | null | undefined, fallbackDepth?: number | null): boolean {
  if (clip) return depth >= clip.from - 1e-6 && (clip.to == null || depth <= clip.to + 1e-6);
  if (fallbackDepth != null) return depth >= -1e-6 && depth <= fallbackDepth + 1e-6;
  return true;
}

/** Whether a point lies in a section's or elevation's visible interval along the frame's dir (none: unlimited). */
export function inFrameDepth(at: readonly number[], frame: ViewFrameLike): boolean {
  if (!frame.dir || (frame.clip == null && frame.depth == null)) return true;
  return inClip(along(at, frame.origin, frame.dir), frame.clip, frame.depth);
}

export interface DrawingFrameLike extends ViewFrameLike {
  origin: number[]; right: number[]; up: number[]; dir: number[]; x0: number; x1: number; clip?: FrameClip | null;
}
export interface DrawingFrameData {
  frame?: ViewFrameLike; clip?: FrameClip; depth?: number; frames?: DrawingFrameLike[];
}

/**
 * A model point shown on a drawing (section, elevation or developed section): its view coordinates when it falls in the
 * frame's visible depth clip, or null when it lies beyond it or off a developed piece. A section's clip is its depth
 * behind the cut; an elevation's is its bounds along its view direction.
 */
export function drawingPointsOf(drawing: DrawingFrameData | null | undefined, at: readonly number[]): { x: number; y: number }[] {
  if (!drawing) return [];
  if (drawing.frames?.length) {
    const hits: { x: number; y: number }[] = [];
    for (const f of drawing.frames) {
      if (!inClip(along(at, f.origin, f.dir), f.clip === null ? undefined : f.clip ?? drawing.clip, drawing.depth)) continue;
      const x = f.x0 + along(at, f.origin, f.right);
      if (x < f.x0 - 1e-6 || x > f.x1 + 1e-6) continue;
      hits.push({ x, y: along(at, f.origin, f.up) });
    }
    return hits;
  }
  const f = drawing.frame;
  if (!f?.dir) return [];
  if (!inClip(along(at, f.origin, f.dir), f.clip ?? drawing.clip, f.depth ?? drawing.depth)) return [];
  return [{ x: along(at, f.origin, f.right), y: along(at, f.origin, f.up) }];
}

/** The point shown on a drawing: the first matching developed piece when a node appears on several. */
export function drawingPointOf(drawing: DrawingFrameData | null | undefined, at: readonly number[]): { x: number; y: number } | null {
  return drawingPointsOf(drawing, at)[0] ?? null;
}

/**
 * A beam's axis as a section, elevation or developed piece draws it: for each frame, the runs of the axis inside its depth clip and
 * its span, in the drawing's coordinates. A beam longer than a piece has both ends outside it while its middle shows, so each chord is
 * cut at the limits before it is drawn (a column is a vertical run there). A frame the axis does not enter draws nothing.
 */
export function drawingAxisRuns(drawing: DrawingFrameData | null | undefined, points: readonly (readonly number[])[]): { x: number; y: number }[][] {
  if (!drawing) return [];
  const pieces: { f: ViewFrameLike & { dir?: number[] }; clip: FrameClip | null | undefined; depth: number | null | undefined; x0: number; x1: number }[] = [];
  if (drawing.frames?.length) {
    for (const f of drawing.frames) pieces.push({ f, clip: f.clip === null ? undefined : f.clip ?? drawing.clip, depth: drawing.depth, x0: f.x0, x1: f.x1 });
  } else if (drawing.frame?.dir) {
    const f = drawing.frame;
    pieces.push({ f, clip: f.clip ?? drawing.clip, depth: f.depth ?? drawing.depth, x0: 0, x1: Infinity });
  }
  const runs: { x: number; y: number }[][] = [];
  for (const { f, clip, depth, x0, x1 } of pieces) {
    // A developed piece draws from its own x0; a section's frame has no span, so it is unlimited and starts at its origin.
    const limits = { origin: f.origin, right: f.right, up: f.up, dir: f.dir, clip: clip ?? undefined, depth: depth ?? undefined, x0: Number.isFinite(x1) ? 0 : undefined, x1: Number.isFinite(x1) ? x1 - x0 : undefined };
    let run: { x: number; y: number }[] = [];
    // A beam seen end on is a point in a frame, nothing to draw along.
    const close = () => { if (run.some((q) => Math.hypot(q.x - run[0]!.x, q.y - run[0]!.y) > 1e-6)) runs.push(run); run = []; };
    for (let i = 0; i + 1 < points.length; i++) {
      const span = visibleSpan({ frame: limits }, points[i]!, points[i + 1]!);
      if (!span) { close(); continue; }
      const [a, b] = [lerp(points[i]!, points[i + 1]!, span[0]), lerp(points[i]!, points[i + 1]!, span[1])];
      const at = (p: number[]) => ({ x: (Number.isFinite(x1) ? x0 : 0) + along(p, f.origin, f.right), y: along(p, f.origin, f.up) });
      if (span[0] > 1e-9) close();
      if (run.length === 0) run.push(at(a));
      run.push(at(b));
      if (span[1] < 1 - 1e-9) close();
    }
    close();
  }
  return runs;
}

/** The nearest analysis node to a picked point (in a plan: plan distance; in a section or elevation: projected on its plane; in 3D: all three). */
export function nearestSupportNode(nodes: readonly SupportNodeDto[], input: Pick<ToolInput, 'points' | 'heights' | 'frame'>, reach = 0.5): SupportNodeDto | null {
  const p = input.points[0];
  if (!p) return null;
  let best: { n: SupportNodeDto; d: number; z: number } | null = null;
  for (const n of nodes) {
    const at = n.at;
    let d: number;
    if (input.frame) {
      if (!inFrameDepth(at, input.frame)) continue;
      const o = input.frame.origin, r = input.frame.right, u = input.frame.up;
      const d3 = [at[0]! - o[0]!, at[1]! - o[1]!, at[2]! - o[2]!];
      const px = d3[0]! * r[0]! + d3[1]! * r[1]! + d3[2]! * r[2]!;
      if ((input.frame.x0 != null && px < input.frame.x0 - 1e-6) || (input.frame.x1 != null && px > input.frame.x1 + 1e-6)) continue;
      const py = d3[0]! * u[0]! + d3[1]! * u[1]! + d3[2]! * u[2]!;
      d = Math.hypot(px - p.x, py - p.y);
    } else if (input.heights?.[0] != null) {
      d = Math.hypot(at[0]! - p.x, at[1]! - p.y, at[2]! - input.heights[0]);
    } else {
      d = Math.hypot(at[0]! - p.x, at[1]! - p.y);
    }
    if (d > reach) continue;
    if (!best || d < best.d - 1e-9 || (Math.abs(d - best.d) <= 1e-9 && at[2]! < best.z)) best = { n, d, z: at[2]! };
  }
  return best?.n ?? null;
}

/** Screen position of a support glyph: a resolved node when there is one, else its anchor. */
export const supportAt = (s: Pick<PlacedSupportDto, 'at' | 'nodeAt'>): number[] => s.nodeAt ?? s.at;

/** How close (m) a pick must be to an analysis node for the support to take that node rather than the beam's point under the pick. */
export const NODE_SNAP = 0.15;

/** The bars the view in front shows: not those its drawing hides (a plan's) or Hide and Isolate took out of 3D. */
export function shownBars(bars: readonly SupportBarDto[] | undefined): SupportBarDto[] {
  const { hidden, isolated } = useTemporary.getState();
  return (bars ?? []).filter((b) => !hiddenHere(b.id) && !hidden.has(b.id) && (!isolated || isolated.has(b.id)));
}

/** shownBars, drawn again when the view's drawing or the temporary hiding changes. */
export function useShownBars(bars: readonly SupportBarDto[] | undefined): SupportBarDto[] {
  useShownHere((s) => s.version);
  useTemporary((t) => t);
  return shownBars(bars);
}

/** Where a pick puts a support: on an analysis node, or on a bar's axis between its nodes (the analysis cuts the bar there). */
export type SupportTarget = { kind: 'node'; node: string } | { kind: 'bar'; host: string; at: number[] };

/** Where a point is in the picking view: a plan's (x, y), a section's or elevation's (x, y) on its frame, or 3D's (x, y, z); null when the view does not show it. */
function viewOf(input: Pick<ToolInput, 'heights' | 'frame'>, at: readonly number[]): number[] | null {
  if (input.frame) {
    if (!inFrameDepth(at, input.frame)) return null;
    const o = input.frame.origin, r = input.frame.right, u = input.frame.up;
    const d3 = [at[0]! - o[0]!, at[1]! - o[1]!, at[2]! - o[2]!];
    const px = d3[0]! * r[0]! + d3[1]! * r[1]! + d3[2]! * r[2]!;
    if ((input.frame.x0 != null && px < input.frame.x0 - 1e-6) || (input.frame.x1 != null && px > input.frame.x1 + 1e-6)) return null;
    return [px, d3[0]! * u[0]! + d3[1]! * u[1]! + d3[2]! * u[2]!];
  }
  return input.heights?.[0] != null ? [at[0]!, at[1]!, at[2]!] : [at[0]!, at[1]!];
}

/**
 * The part of the segment a to b that the view shows, as the parameters (0 at a, 1 at b) of where it enters and leaves. A section,
 * elevation or developed piece shows its depth along the frame's direction within the visible clip, and its place along the piece within
 * its span; the 3D view what its clipping planes keep (a section box, a section, the cut above the storeys); a plan shows every segment
 * whole. Null when none of it shows. Both ends of a long beam may lie outside the piece while its middle is in.
 */
function visibleSpan(input: Pick<ToolInput, 'frame' | 'heights'>, a: readonly number[], b: readonly number[]): [number, number] | null {
  const f = input.frame;
  if (!f) return input.heights?.[0] != null ? planeSpan(a, b, useClip3d.getState().planes) : [0, 1];
  let [t0, t1] = [0, 1];
  // Each limit is linear along the segment: g(t) = ga + (gb - ga)·t must stay within [lo, hi].
  const limit = (ga: number, gb: number, lo: number, hi: number): boolean => {
    const slope = gb - ga;
    if (Math.abs(slope) < 1e-12) return ga >= lo - 1e-6 && ga <= hi + 1e-6;
    const [ta, tb] = [(lo - ga) / slope, (hi - ga) / slope];
    t0 = Math.max(t0, Math.min(ta, tb));
    t1 = Math.min(t1, Math.max(ta, tb));
    return t0 <= t1;
  };
  if (f.dir && (f.clip != null || f.depth != null)) {
    const [lo, hi] = f.clip ? [f.clip.from, f.clip.to ?? Infinity] : [0, f.depth!];
    if (!limit(along(a, f.origin, f.dir), along(b, f.origin, f.dir), lo, hi)) return null;
  }
  if (f.x0 != null || f.x1 != null) {
    if (!limit(along(a, f.origin, f.right), along(b, f.origin, f.right), f.x0 ?? -Infinity, f.x1 ?? Infinity)) return null;
  }
  return [Math.max(0, t0), Math.min(1, t1)];
}

const lerp = (a: readonly number[], b: readonly number[], t: number): number[] => a.map((v, k) => v + (b[k]! - v) * t);

/** How far (m) from a beam's axis a node still belongs to the beam: the engine's own tolerance for a support on an axis. */
const AXIS_TOLERANCE = 0.01;

/** The distance (m) of a point to the segment a to b, in 3D. */
function distanceToSegment(p: readonly number[], a: readonly number[], b: readonly number[]): number {
  const ab = b.map((v, k) => v - a[k]!);
  const l2 = ab.reduce((sum, v) => sum + v * v, 0);
  const t = l2 < 1e-12 ? 0 : Math.min(1, Math.max(0, ab.reduce((sum, v, k) => sum + v * (p[k]! - a[k]!), 0) / l2));
  return Math.hypot(...ab.map((v, k) => a[k]! + v * t - p[k]!));
}

/**
 * The bar axis nearest a picked point and the point of it under the pick, in the way the pick reads it (a plan's x and y, a section's
 * frame, 3D's x, y and height), within `reach` metres. A plan sees the displayed storey's bars only, and no column (its axis is a point
 * there); a section, elevation or developed piece the part of a bar within its clip and span, and 3D the part its clipping planes keep.
 * The point lies on the axis itself (or on its end, within the node snap of it), so it is the support's anchor.
 */
export function nearestBarPoint(bars: readonly SupportBarDto[], input: Pick<ToolInput, 'points' | 'heights' | 'frame'>, storeyId: string | null | undefined, reach = 0.5): { host: string; at: number[] } | null {
  const bar = nearestBar(bars, input, storeyId, reach);
  return bar ? { host: bar.host, at: bar.at } : null;
}

/** nearestBarPoint with the axis of the bar it found: bars of one element (a framed roof's) share the element's id, so the id does not tell which. */
function nearestBar(bars: readonly SupportBarDto[], input: Pick<ToolInput, 'points' | 'heights' | 'frame'>, storeyId: string | null | undefined, reach: number): { host: string; at: number[]; axis: number[][] } | null {
  const p = input.points[0];
  if (!p) return null;
  const plan = !input.frame && input.heights == null;
  const target = input.heights?.[0] != null ? [p.x, p.y, input.heights[0]] : [p.x, p.y];
  let best: { host: string; at: number[]; d: number; ends: number[][]; axis: number[][] } | null = null;
  for (const bar of bars) {
    if (plan && !visibleOnStorey(bar.storeyId, storeyId)) continue;
    for (let i = 0; i + 1 < bar.points.length; i++) {
      // Only the part of the segment the view shows is picked.
      const span = visibleSpan(input, bar.points[i]!, bar.points[i + 1]!);
      if (!span) continue;
      const a = lerp(bar.points[i]!, bar.points[i + 1]!, span[0]), b = lerp(bar.points[i]!, bar.points[i + 1]!, span[1]);
      const va = viewOf(input, a), vb = viewOf(input, b);
      if (!va || !vb) continue;
      const ab = vb.map((v, k) => v - va[k]!);
      const l2 = ab.reduce((sum, v) => sum + v * v, 0);
      if (l2 < 1e-12) continue;
      const t = Math.min(1, Math.max(0, ab.reduce((sum, v, k) => sum + v * (target[k]! - va[k]!), 0) / l2));
      const d = Math.hypot(...ab.map((v, k) => va[k]! + v * t - target[k]!));
      if (d > reach || (best && d >= best.d - 1e-9)) continue;
      best = { host: bar.id, at: a.map((v, k) => v + (b[k]! - v) * t), d, ends: [bar.points[0]!, bar.points[bar.points.length - 1]!], axis: bar.points };
    }
  }
  if (!best) return null;
  // Near an end of the bar the support goes on the end itself (the engine finds its node there): a plan lists only its own storey's nodes,
  // and the nodes of a beam under a slab belong to the storey above.
  const end = best.ends.find((e) => viewOf(input, e) != null && Math.hypot(...e.map((v, k) => v - best!.at[k]!)) <= NODE_SNAP);
  return { host: best.host, at: end ? [...end] : best.at, axis: best.axis };
}

/**
 * The arguments of `analysis.placeSupport` for a target: a node by its id and the point where it was read (node ids are ranks, which a
 * support cut into a beam by another caller shifts, and the engine refuses an id that is no longer there), a point on a beam by that
 * point and the beam, which the analysis cuts there.
 */
export function placeSupportArgs(data: Pick<SupportsDto, 'nodes'>, target: SupportTarget, preset: string): Record<string, unknown> {
  if (target.kind === 'bar') return { at: target.at, host: target.host, preset };
  const node = data.nodes.find((n) => n.node === target.node);
  return node ? { node: target.node, nodeAt: node.at, preset } : { node: target.node, preset };
}

/**
 * What a pick of the Support tool places a support on: an analysis node within `NODE_SNAP` of it; else the point of a beam's axis under it
 * (a node within the snap of that point wins: the support stands there); else the nearest node within reach. A beam is cut at its supports,
 * so a support may stand anywhere along it.
 */
export function supportTarget(data: SupportsDto, input: Pick<ToolInput, 'points' | 'heights' | 'frame'>, storeyId: string | null | undefined, reach = 0.5): SupportTarget | null {
  const nodes = pickCandidates(data.nodes, input, storeyId);
  const snapped = nearestSupportNode(nodes, input, NODE_SNAP);
  if (snapped) return { kind: 'node', node: snapped.node };
  const bar = nearestBar(data.bars ?? [], input, storeyId, reach);
  if (bar) {
    const dist = (n: SupportNodeDto) => Math.hypot(n.at[0]! - bar.at[0]!, n.at[1]! - bar.at[1]!, n.at[2]! - bar.at[2]!);
    // A node close to the point on the beam is that point's. Of the pick's own candidates (the displayed storey's in a plan, the shown ones
    // in a section) any within the snap counts; of the other storeys' only those on the beam's own axis (a beam under a slab has the
    // storey above's nodes, and a second support must never land a few centimetres from one), never an unrelated element's node beside it.
    const axis = bar.axis;
    const onAxis = (n: SupportNodeDto) => axis.some((p, i) => i + 1 < axis.length && distanceToSegment(n.at, p, axis[i + 1]!) <= AXIS_TOLERANCE);
    const near = data.nodes.filter((n) => dist(n) <= NODE_SNAP && viewOf(input, n.at) != null && (nodes.includes(n) || onAxis(n))).sort((a, b) => dist(a) - dist(b))[0];
    return near ? { kind: 'node', node: near.node } : { kind: 'bar', host: bar.host, at: bar.at };
  }
  const node = nearestSupportNode(nodes, input, reach);
  return node ? { kind: 'node', node: node.node } : null;
}
