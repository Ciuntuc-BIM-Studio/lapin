/**
 * Detect from scan (docs/plan-scan-to-bim.md, S1, S2 and S4): walls, slabs, doors, windows, bare openings, columns, beams,
 * stairs, ramps, pipes and ducts found in the linked point clouds by the engine's `scan` module, listed as candidates, previewed as ghosts over the plan's slice and in 3D,
 * accepted (one undo step) or rejected. An opening goes into its wall: one accepted before, one of the model's, or one in the
 * same batch (the engine makes the walls first).
 * The candidates live here, in the session, never in the model; the engine draws nothing, the views draw what `scan.preview`
 * returns. The pure parts (grouping, batching, the exterior-thickness prompt, outlines and prisms) are exported for tests.
 */

import { create } from 'zustand';
import { engine, engineInBrowser, execute, query, useSession } from '../../engine/session';
import { notify, select, useUi } from '../../app/store';
import { refreshPropertySections } from '../../platform/modules';
import { useScan, type ElementDeviation } from './scan';
import type { VisionHint } from './vision';

export type OpeningKind = 'door' | 'window' | 'opening';
export type MemberKind = 'column' | 'beam' | 'stair' | 'ramp' | 'pipe' | 'duct';
export type CandidateKind = 'wall' | 'slab' | OpeningKind | MemberKind;

export const OPENING_KINDS: readonly OpeningKind[] = ['door', 'window', 'opening'];
export const isOpening = (k: CandidateKind | undefined): k is OpeningKind => k === 'door' || k === 'window' || k === 'opening';
/** Pipes and ducts: runs of a system the person chooses (the mep module), never a service guessed. */
export const isRun = (k: CandidateKind | undefined): k is 'pipe' | 'duct' => k === 'pipe' || k === 'duct';
/** A pipe standing upright (a riser): listed, not made from the scan yet. */
export const isRiser = (c: Pick<Candidate, 'kind' | 'vertical'>): boolean => c.kind === 'pipe' && c.vertical === true;

/** How well a candidate's faces fit its points: the engine's own verdict (ok within the tolerance, else check). */
export interface Fit { points: number; mean: number; p95: number; verdict: 'ok' | 'check' }

export interface Candidate {
  id: string; kind: CandidateKind; confidence: number; deviation: Fit | null; storey: string | null; notes: string[];
  // Walls
  start?: number[]; end?: number[]; length?: number; thickness?: number | null; single?: boolean;
  base?: number; top?: number | null; height?: number; faces?: number | null; snapped?: boolean;
  // Slabs
  outline?: [number, number][]; bottom?: number | null; area?: number;
  // Doors, windows, openings: their wall candidate, the model's wall they lie in (when one), their middle on the wall's axis,
  // their size, sill and head; the frame scanned (from the interior face), the reveals' depth.
  wall?: string; host?: string | null; at?: [number, number]; along?: number; width?: number; sill?: number; head?: number;
  floor?: boolean; bothFaces?: boolean; frame?: { fromInterior: number; fromAxis: number | null } | null; reveal?: number | null;
  wallThickness?: number | null; frameCover?: number; leafCover?: number;
  // Stage S4. A column: round or rectangular (width along its rotation, depth across), its diameter when round. A beam or a
  // duct: start and end in plan, width, depth (a duct: height), bottom. A pipe: start and end in 3D ([x, y, z]), diameter, slope.
  // A stair: risers, riser height, going, run, direction (°), whether a floor or a landing was found at its ends; a ramp: its slope.
  shape?: 'round' | 'rectangular'; diameter?: number | null; rotation?: number; depth?: number; arc?: number | null; sides?: number;
  vertical?: boolean; slope?: number | null; risers?: number; riserHeight?: number; going?: number; run?: number; direction?: number;
  floorAtFoot?: boolean; floorAtTop?: boolean; landingAtTop?: boolean;
}

export interface Level { z: number; kind: string; area: number; points: number }

export interface DetectResult {
  candidates: Candidate[]; levels: Level[]; proposedStoreys?: number[]; mainDirection: number | null;
  planes: number; points: number; notes: string[]; seconds: number;
}

export interface PreviewItem {
  id: string; kind: CandidateKind; accepted: boolean | string | null; wall?: string;
  start?: [number, number]; end?: [number, number]; thickness?: number | null; single?: boolean; base?: number; height?: number;
  outline: [number, number][]; top?: number | null; bottom?: number | null;
  /** A pipe's axis in 3D and its radius; a stair's treads, each its outline in plan and its height. */
  axis?: [number, number, number][]; radius?: number; treads?: { outline: [number, number][]; z: number }[];
}

export interface ZoneLink { id: string; name: string; state: string; visible: boolean; box?: number[]; crop?: unknown; points?: number }
export interface ZoneStorey { id: string; name: string; elevation: number; top: number; points: number }
export interface ZonesDto { links: ZoneLink[]; storeys: ZoneStorey[] }

export interface AcceptedElement { candidate: string; id: string; kind: CandidateKind; type: string | null; deviation: ElementDeviation }
export interface AcceptResult { elements: AcceptedElement[]; tolerance: number; notes: string[] }

export type ZoneChoice = 'all' | 'storey' | 'crop';

interface DetectState {
  zone: ZoneChoice; walls: boolean; slabs: boolean; doors: boolean; windows: boolean; openings: boolean; manhattan: boolean;
  /** Stage S4: columns, beams, stairs (and ramps), pipes and ducts. */
  columns: boolean; beams: boolean; stairs: boolean; pipes: boolean;
  /** The system the pipes and ducts go in (one of the project's), else '' and the service of a new one, else ''. */
  system: string; service: string;
  candidates: Candidate[]; levels: Level[]; proposed: number[]; mainDirection: number | null; notes: string[]; seconds: number | null; points: number | null;
  ticked: Record<string, boolean>;
  /** The candidate row clicked: highlighted in the views. */
  focus: string | null;
  /** The type each candidate is to be made in (a wall, door or window type id), else '' (the project's nearest). */
  types: Record<string, string>;
  /** What an opening is to be made as, where the person changed what the engine found. */
  kindOver: Record<string, OpeningKind>;
  slabType: string;
  createTypes: boolean;
  /** The thickness asked once a batch for the walls seen from one side (m); null until answered. */
  exteriorThickness: number | null;
  previews: Record<string, PreviewItem>;
  /** Stage S5: what a local vision model says each candidate looks like (a hint, never applied alone), and those it is looking at. */
  hints: Record<string, VisionHint>;
  looking: string[];
  running: boolean; accepting: boolean;
  error: string | null;
}

const empty = (): Pick<DetectState, 'candidates' | 'levels' | 'proposed' | 'mainDirection' | 'notes' | 'seconds' | 'points' | 'ticked' | 'focus' | 'types' | 'kindOver' | 'previews' | 'hints' | 'looking' | 'error'> =>
  ({ candidates: [], levels: [], proposed: [], mainDirection: null, notes: [], seconds: null, points: null, ticked: {}, focus: null, types: {}, kindOver: {}, previews: {}, hints: {}, looking: [], error: null });

export const useDetect = create<DetectState>(() => ({
  zone: 'all', walls: true, slabs: true, doors: true, windows: true, openings: true, manhattan: true,
  // Pipes and ducts off by default: each batch of them asks which system they belong to, and they are the slowest to look for.
  columns: true, beams: true, stairs: true, pipes: false, system: '', service: '', ...empty(),
  slabType: '', createTypes: true, exteriorThickness: null, running: false, accepting: false,
}));

// ---- Pure parts ----

/** What a candidate is to be made as: an opening's kind as the person set it, else the engine's. */
export function kindOf(c: Candidate, kindOver: Record<string, OpeningKind> = {}): CandidateKind {
  return isOpening(c.kind) ? kindOver[c.id] ?? c.kind : c.kind;
}

/**
 * The candidates by kind (an opening by the kind it is to be made as), walls, slabs, doors, windows and openings, each from
 * the most to the least confident (the engine's order kept for ties).
 */
export type GroupKey = 'walls' | 'slabs' | 'doors' | 'windows' | 'openings' | 'columns' | 'beams' | 'stairs' | 'pipes';
export function groupCandidates(list: readonly Candidate[], kindOver: Record<string, OpeningKind> = {}): Record<GroupKey, Candidate[]> {
  const by = (a: Candidate, b: Candidate) => b.confidence - a.confidence;
  const of = (...k: CandidateKind[]) => list.filter((c) => k.includes(kindOf(c, kindOver))).sort(by);
  return {
    walls: of('wall'), slabs: of('slab'), doors: of('door'), windows: of('window'), openings: of('opening'),
    columns: of('column'), beams: of('beam'), stairs: of('stair', 'ramp'), pipes: of('pipe', 'duct'),
  };
}

/** The pipes and ducts of a batch that need a system named (or a service for a new one) before the engine takes them. */
export function needsSystem(batch: readonly Candidate[], s: { system: string; service: string }): boolean {
  return !s.system && !s.service && batch.some((c) => isRun(c.kind));
}

/** The rectangular ducts of a batch going into a system that carries no air: the engine refuses them. */
export const AIR_SERVICES = ['supplyAir', 'extractAir'] as const;

/** The ticked candidates, in the list's order. */
export function tickedOf(list: readonly Candidate[], ticked: Record<string, boolean>): Candidate[] {
  return list.filter((c) => ticked[c.id]);
}

/**
 * The ticked walls seen from one side with no thickness of their own and no type chosen for them: the batch must ask for
 * their thickness once (user's answer 3, 08.12.2026), and the engine refuses the batch until `exteriorThickness` is given.
 */
export function oneSided(list: readonly Candidate[], types: Record<string, string>): Candidate[] {
  return list.filter((c) => c.kind === 'wall' && c.single === true && c.thickness == null && !types[c.id]);
}

/** Whether the batch needs the exterior thickness asked, given the answer so far. */
export function needsExteriorAnswer(batch: readonly Candidate[], types: Record<string, string>, answer: number | null): boolean {
  return answer == null && oneSided(batch, types).length > 0;
}

/** A thickness typed in millimetres, as metres: null when it is not between 30 mm and 1500 mm (the engine's bounds). */
export function parseThicknessMm(text: string): number | null {
  const mm = Number(text.trim().replace(',', '.'));
  if (!Number.isFinite(mm) || mm < 30 || mm > 1500) return null;
  return mm / 1000;
}

/**
 * The openings of a batch whose wall is neither in the batch, nor accepted before, nor one of the model's: the engine refuses
 * the batch until their walls are ticked too (or accepted first).
 */
export function wallsMissing(batch: readonly Candidate[], previews: Record<string, Pick<PreviewItem, 'accepted'>>): Candidate[] {
  const inBatch = new Set(batch.map((c) => c.id));
  return batch.filter((c) => isOpening(c.kind) && !c.host && !!c.wall && !inBatch.has(c.wall) && !previews[c.wall]?.accepted);
}

/**
 * The `scan.accept` arguments of a batch: per-candidate types (and an opening's kind, where the person changed it) as
 * overrides, the slab type, the one exterior answer. A type chosen for an opening goes with it only while it is a door or a
 * window of that kind.
 */
export function acceptArgs(batch: readonly Candidate[], s: { types: Record<string, string>; kindOver?: Record<string, OpeningKind>; slabType: string; createTypes: boolean; exteriorThickness: number | null; system?: string; service?: string }): Record<string, unknown> {
  const overrides: Record<string, { type?: string; kind?: OpeningKind }> = {};
  for (const c of batch) {
    if ((c.kind === 'wall' || c.kind === 'column' || c.kind === 'beam' || c.kind === 'stair' || c.kind === 'ramp') && s.types[c.id]) overrides[c.id] = { type: s.types[c.id]! };
    if (!isOpening(c.kind)) continue;
    const kind = kindOf(c, s.kindOver);
    const o: { type?: string; kind?: OpeningKind } = {};
    if (kind !== c.kind) o.kind = kind as OpeningKind;
    if (kind !== 'opening' && s.types[c.id]) o.type = s.types[c.id]!;
    if (o.kind || o.type) overrides[c.id] = o;
  }
  const args: Record<string, unknown> = { candidates: batch.map((c) => c.id), createTypes: s.createTypes };
  if (Object.keys(overrides).length) args.overrides = overrides;
  if (s.slabType && batch.some((c) => c.kind === 'slab')) args.slabType = s.slabType;
  if (s.exteriorThickness != null && oneSided(batch, s.types).length > 0) args.exteriorThickness = s.exteriorThickness;
  if (batch.some((c) => isRun(c.kind))) {
    if (s.system) args.system = s.system;
    else if (s.service) args.service = s.service;
  }
  return args;
}

/** A preview item's outline as a closed list of plan points (the first point not repeated); a wall's axis when it has no outline. */
export function previewPolyline(p: PreviewItem): { x: number; y: number }[] {
  const pts = (p.outline ?? []).map(([x, y]) => ({ x, y }));
  if (pts.length >= 2) {
    const a = pts[0]!, b = pts[pts.length - 1]!;
    return pts.length > 2 && Math.hypot(a.x - b.x, a.y - b.y) < 1e-9 ? pts.slice(0, -1) : pts;
  }
  if (p.start && p.end) return [{ x: p.start[0], y: p.start[1] }, { x: p.end[0], y: p.end[1] }];
  return [];
}

/** An SVG path (`d`) of the outline through `map`, closed; '' under three points. */
export function outlinePath(p: PreviewItem, map: (pt: { x: number; y: number }) => { x: number; y: number }): string {
  const pts = previewPolyline(p);
  if (pts.length < 3) return '';
  return `M${pts.map((q) => { const s = map(q); return `${s.x.toFixed(1)} ${s.y.toFixed(1)}`; }).join('L')}Z`;
}

/** The axis of a wall preview as two plan points; null for a slab or an opening. */
export function previewAxis(p: PreviewItem): [{ x: number; y: number }, { x: number; y: number }] | null {
  if (p.kind !== 'wall' || !p.start || !p.end) return null;
  return [{ x: p.start[0], y: p.start[1] }, { x: p.end[0], y: p.end[1] }];
}

/** The z range a preview item occupies (m): a wall base to base + height; a slab bottom to top, or 0.2 m under a lone top, over a lone bottom. */
export function previewZ(p: PreviewItem): [number, number] | null {
  if (p.kind !== 'slab') return p.base == null || p.height == null ? null : [p.base, p.base + p.height];
  const { top, bottom } = p;
  if (top != null && bottom != null) return [Math.min(top, bottom), Math.max(top, bottom)];
  if (top != null) return [top - 0.2, top];
  if (bottom != null) return [bottom, bottom + 0.2];
  return null;
}

/** Whether a preview item shows on a plan of the storey: its candidate's suggested storey is that one. */
export function onStorey(c: Candidate | undefined, storeyId: string | null): boolean {
  return !!c && (c.storey == null || storeyId == null || c.storey === storeyId);
}

/**
 * The faces of a prism over a polygon between z0 and z1 as triangle positions (x, y, z per vertex): the sides as quads, the
 * top and bottom fanned from the first point (outlines of walls are convex rectangles; a slab's fan is a ghost only).
 */
export function prismTriangles(pts: readonly { x: number; y: number }[], z0: number, z1: number): number[] {
  const out: number[] = [];
  const n = pts.length;
  if (n < 3 || !(z1 > z0)) return out;
  const v = (i: number, z: number) => out.push(pts[i]!.x, pts[i]!.y, z);
  for (let i = 0; i < n; i++) {
    const j = (i + 1) % n;
    v(i, z0); v(j, z0); v(j, z1);
    v(i, z0); v(j, z1); v(i, z1);
  }
  for (let i = 1; i + 1 < n; i++) { v(0, z1); v(i, z1); v(i + 1, z1); v(0, z0); v(i + 1, z0); v(i, z0); }
  return out;
}

/** A confidence 0–1 as a whole percentage. */
export const confidencePercent = (c: number): string => `${Math.round(Math.max(0, Math.min(1, c)) * 100)} %`;

// ---- Asking the engine ----

/** The kinds a detection asks for, from the panel's ticks. */
export const kindsOf = (s: Pick<DetectState, 'walls' | 'slabs' | 'doors' | 'windows' | 'openings'> & Partial<Pick<DetectState, 'columns' | 'beams' | 'stairs' | 'pipes'>>): CandidateKind[] => [
  ...(s.walls ? ['wall' as const] : []), ...(s.slabs ? ['slab' as const] : []),
  ...(s.doors ? ['door' as const] : []), ...(s.windows ? ['window' as const] : []), ...(s.openings ? ['opening' as const] : []),
  ...(s.columns ? ['column' as const] : []), ...(s.beams ? ['beam' as const] : []), ...(s.stairs ? ['stair' as const] : []),
  ...(s.pipes ? ['pipe' as const, 'duct' as const] : []),
];

export async function zones(): Promise<ZonesDto | null> { return query<ZonesDto>('scan.zones', {}); }

/** The first shown cloud's crop box, when one is cropped: the zone "crop box". */
export function cropBoxOf(z: ZonesDto | null): number[] | null {
  const l = z?.links.find((x) => x.visible && x.state === 'ready' && x.crop && x.box && x.box.length === 6);
  return l?.box ?? null;
}

/** Detects candidates in the zone chosen; replaces the list. */
export async function detect(storeyId: string | null): Promise<void> {
  const s = useDetect.getState();
  const kinds = kindsOf(s);
  if (kinds.length === 0) { notify('Choose what to detect: walls, slabs, doors, windows, openings, columns, beams, stairs or pipes.'); return; }
  const args: Record<string, unknown> = { kinds, manhattan: s.manhattan };
  if (s.zone === 'storey') {
    if (!storeyId) { notify('The project has no storey to take the band of.'); return; }
    args.storey = storeyId;
  } else if (s.zone === 'crop') {
    const box = cropBoxOf(await zones());
    if (!box) { notify('No point cloud shown is cropped: crop one first, or detect the whole cloud.'); return; }
    args.box = box;
  }
  useDetect.setState({ running: true, error: null });
  try {
    const r = await query<DetectResult>('scan.detect', args);
    if (!r) { useDetect.setState({ error: 'The scan could not be read.', ...clearList() }); return; }
    loadDetection(r);
    await refreshPreviews();
  } finally {
    useDetect.setState({ running: false });
  }
}

const clearList = () => ({ candidates: [], levels: [], notes: [], ticked: {}, previews: {}, focus: null });

/**
 * A detection's result as the list (the panel's, the ghosts', the assistant's): those that fit the scan within the tolerance
 * ticked; the choices of the last list (types, kinds, the exterior answer) start again.
 */
export function loadDetection(r: DetectResult): void {
  const ticked: Record<string, boolean> = {};
  // A riser is listed, not ticked: it is not made from the scan yet.
  for (const c of r.candidates) ticked[c.id] = c.deviation?.verdict !== 'check' && !isRiser(c);
  useDetect.setState({
    candidates: r.candidates, proposed: r.proposedStoreys ?? [], levels: r.levels ?? [], mainDirection: r.mainDirection, notes: r.notes ?? [], seconds: r.seconds, points: r.points,
    ticked, focus: null, types: {}, kindOver: {}, previews: {}, hints: {}, exteriorThickness: null, error: null,
  });
}

/**
 * A detection round one candidate (the assistant's "that is a column, not a wall"): its candidates added to the list, those
 * already there kept, with their ticks and choices; ghosts asked again by the caller.
 */
export function mergeDetection(r: DetectResult): Candidate[] {
  const s = useDetect.getState();
  const have = new Set(s.candidates.map((c) => c.id));
  const added = r.candidates.filter((c) => !have.has(c.id));
  const ticked = { ...s.ticked };
  for (const c of added) ticked[c.id] = c.deviation?.verdict !== 'check' && !isRiser(c);
  useDetect.setState({ candidates: [...s.candidates, ...added], ticked });
  return added;
}

/** Stops a detection that runs: the desktop's engine cancels its long call (the one in a page cannot be reached meanwhile). */
export function stopDetect(): void {
  if (!engineInBrowser) void engine.call('cancel.long', {}).catch(() => undefined);
}

/** The ghosts of every candidate asked again (after the exterior thickness changed, an accept, a reject). */
export async function refreshPreviews(): Promise<void> {
  const { candidates, exteriorThickness } = useDetect.getState();
  if (candidates.length === 0) { useDetect.setState({ previews: {} }); return; }
  const args: Record<string, unknown> = { candidates: candidates.map((c) => c.id) };
  if (exteriorThickness != null) args.exteriorThickness = exteriorThickness;
  const r = await query<{ items: PreviewItem[] }>('scan.preview', args);
  const previews: Record<string, PreviewItem> = {};
  for (const it of r?.items ?? []) previews[it.id] = it;
  useDetect.setState({ previews });
}

export function setTicked(id: string, on: boolean): void { useDetect.setState((s) => ({ ticked: { ...s.ticked, [id]: on } })); }
export function tickAll(on: boolean, kind?: CandidateKind): void {
  useDetect.setState((s) => {
    const ticked = { ...s.ticked };
    // A riser is never ticked: it is not made from the scan yet.
    for (const c of s.candidates) if (!kind || kindOf(c, s.kindOver) === kind) ticked[c.id] = on && !isAccepted(s, c.id) && !isRiser(c);
    return { ticked };
  });
}

export const isAccepted = (s: Pick<DetectState, 'previews'>, id: string): boolean => !!s.previews[id]?.accepted;

/** Ticks the walls the batch's openings need (those not in the model yet). */
export function tickTheirWalls(): void {
  useDetect.setState((s) => {
    const batch = tickedOf(s.candidates, s.ticked).filter((c) => !isAccepted(s, c.id));
    const ticked = { ...s.ticked };
    for (const c of wallsMissing(batch, s.previews)) if (c.wall && s.candidates.some((w) => w.id === c.wall)) ticked[c.wall] = true;
    return { ticked };
  });
}

/** What an opening is to be made as (a door, a window, a bare opening); its type choice is dropped with a change of kind. */
export function setOpeningKind(id: string, kind: OpeningKind): void {
  useDetect.setState((s) => {
    const types = { ...s.types };
    delete types[id];
    return { kindOver: { ...s.kindOver, [id]: kind }, types };
  });
}

export function setExteriorThickness(m: number | null): void {
  useDetect.setState({ exteriorThickness: m });
  void refreshPreviews();
}

/** Accepts the ticked candidates: one undo step; the list updates and the new elements are selected. */
export async function acceptTicked(): Promise<AcceptResult | null> {
  const s = useDetect.getState();
  const batch = tickedOf(s.candidates, s.ticked).filter((c) => !isAccepted(s, c.id));
  if (batch.length === 0) { notify('Tick the candidates to accept first.'); return null; }
  if (needsExteriorAnswer(batch, s.types, s.exteriorThickness)) { notify('Give the thickness of the walls seen from one side first.'); return null; }
  if (wallsMissing(batch, s.previews).length > 0) { notify('Some openings need their walls, which are not in the model yet: tick the walls too, or accept them first.'); return null; }
  if (needsSystem(batch, s)) { notify('Choose the system the pipes and ducts go in, or the service of a new one.'); return null; }
  useDetect.setState({ accepting: true, error: null });
  try {
    const r = await execute('scan.accept', acceptArgs(batch, s)) as AcceptResult | null;
    if (!r) { useDetect.setState({ error: useSession.getState().error ?? 'The candidates could not be accepted.' }); return null; }
    await afterAccept(r);
    return r;
  } finally {
    useDetect.setState({ accepting: false });
  }
}

/**
 * What an accept made, taken in (the panel's, or the assistant's changeset applied): each new element's deviation where Check
 * against scan keeps its figures, its candidate unticked and its ghost shown as accepted, the new elements selected.
 */
export async function afterAccept(r: AcceptResult | null | undefined): Promise<void> {
  if (!r || !Array.isArray(r.elements)) return;
  const ids = r.elements.map((e) => e.id);
  useScan.setState((st) => {
    const results = { ...st.results };
    for (const e of r.elements) results[e.id] = e.deviation;
    return { results };
  });
  refreshPropertySections();
  const done = new Set(r.elements.map((e) => e.candidate));
  useDetect.setState((st) => { const ticked = { ...st.ticked }; for (const id of done) ticked[id] = false; return { ticked }; });
  await refreshPreviews();
  if (ids.length) useUi.setState({ selected: ids, selection: ids[ids.length - 1] ?? null });
  useDetect.setState({ notes: r.notes ?? [] });
}

/** Candidates dropped from the list (rejected here or by the assistant): their ghosts go too. */
export function dropCandidates(ids: Iterable<string>): void {
  const gone = new Set(ids);
  useDetect.setState((st) => ({
    candidates: st.candidates.filter((c) => !gone.has(c.id)),
    previews: Object.fromEntries(Object.entries(st.previews).filter(([id]) => !gone.has(id))),
    hints: Object.fromEntries(Object.entries(st.hints).filter(([id]) => !gone.has(id))),
    focus: st.focus && gone.has(st.focus) ? null : st.focus,
  }));
}

/** Rejects the ticked candidates: they leave the list; nothing is made. */
export async function rejectTicked(): Promise<void> {
  const s = useDetect.getState();
  const batch = tickedOf(s.candidates, s.ticked).filter((c) => !isAccepted(s, c.id));
  if (batch.length === 0) { notify('Tick the candidates to reject first.'); return; }
  await query('scan.reject', { candidates: batch.map((c) => c.id) });
  dropCandidates(batch.map((c) => c.id));
}

/** A row clicked: highlighted in the plan and in 3D; an accepted candidate's element selected too. */
export function focusCandidate(id: string | null): void {
  useDetect.setState({ focus: id });
  const accepted = id ? useDetect.getState().previews[id]?.accepted : null;
  if (typeof accepted === 'string') select(accepted);
}

/** The ribbon's entry: the panel opened. */
export function openDetect(): void {
  useUi.setState({ dialog: 'scanDetect' });
}

export const resetDetect = () => useDetect.setState({ ...empty() });
