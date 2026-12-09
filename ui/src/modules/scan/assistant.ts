/**
 * The scan's tools for the model assistant (Scan to BIM, S3 and S4; docs/plan-scan-to-bim.md, The conversation): the engine's
 * `scan.*` queries as tools a local model calls, their results shaped for it (a compact table of candidates with their ids,
 * kinds, measured values, confidence, fit and notes; counts and thickness groups worked out here; never points; within the
 * assistant's budget), and questions it should ask. The list found is the Detect from scan panel's (detect.ts), so the ghosts
 * show in the plan and in 3D while the model talks about them.
 *
 * Nothing here applies anything: the runner has no way to execute a command. `scan_propose_accept` checks the batch (the
 * walls seen from one side need a thickness, an opening needs its wall) and puts a `ProposedAction` in the assistant's
 * changeset; Apply there runs `scan.accept` with the rows the user ticked, as one undo step.
 *
 * Stage S4: columns (grouped by section with the project's nearest column type), beams, stairs and ramps (a summary of each
 * flight), pipes and ducts (grouped by diameter; the system they go in is the user's to say, asked, never guessed). A candidate
 * the user says is something else ("that is a column, not a wall") is rejected and the zone round it detected again for that
 * kind (`scan_reject` with `as`), the new candidates added to the list.
 *
 * Stage S5 (vision hints): with a vision model chosen in the assistant's settings, `scan_look` draws pictures of candidates from
 * the scan and asks that local model what each looks like (vision.ts); the label is a hint with the model's confidence, kept
 * beside the candidate, listed by `scan_candidates` (looks_like), never acted on: the model says it and asks the user. Without a
 * vision model the tool is not offered and nothing changes.
 */

import type { NodeDto } from '../../engine/protocol';
import { storeys, typeLayers, type ModelState } from '../../engine/model';
import type { AssistantToolSet, ToolSchema } from '../../assistant/contract';
import type { ProposedAction } from '../../assistant/changeset';
import { capped, measure, paged, MAX_CHARS, type Cell, type ToolOutcome } from '../../assistant/tools';
import {
  afterAccept, dropCandidates, focusCandidate, isOpening, isRiser, isRun, kindOf, loadDetection, mergeDetection, useDetect,
  type AcceptResult, type Candidate, type CandidateKind, type DetectResult, type OpeningKind, type ZonesDto,
} from './detect';
import type { DeviationDto, ScanOptions } from './scan';
import { SCAN_EXAMPLES, SCAN_PROMPT, SCAN_VISION_PROMPT } from './assistantPrompt';
import { hintVerdict, keepHints, lookAt, MAX_LOOK, type VisionDeps, type VisionHint } from './vision';

/** What the tools read through: the engine's queries (their errors thrown, for the model to read) and the interface's state. */
export interface ScanEnv {
  ask: <T>(name: string, args: Record<string, unknown>) => Promise<T>;
  model: () => ModelState;
  selection: () => string[];
  /** The box round the elements selected, as drawn ([x0, y0, z0, x1, y1, z1]); null when none is. */
  selectionBox: () => number[] | null;
  /** The 3D view's section box, as a box of the world's axes; null when there is none. */
  sectionBox: () => number[] | null;
  /** The ghosts drawn again (scan.preview), after the list or the exterior answer changed. */
  ghosts: () => Promise<void>;
  /** Stop the detection running (Stop in the panel). */
  cancel: () => void;
  /** Stage S5: what looking at candidates needs (the vision model chosen, the pictures, Ollama); null or absent: no vision hints. */
  vision?: () => VisionDeps | null;
}

const KINDS = ['wall', 'slab', 'door', 'window', 'opening', 'column', 'beam', 'stair', 'ramp', 'pipe', 'duct'] as const;
/** What scan_detect looks for when the model does not say: everything but pipes and ducts (their system is a question of its own). */
const DEFAULT_KINDS = ['wall', 'slab', 'door', 'window', 'opening', 'column', 'beam', 'stair'] as const;
/** What a rejected candidate may be detected again as. */
const RECLASSIFY = ['column', 'beam', 'stair', 'pipe', 'duct'] as const;
/** The services a new system may carry (the mep module's). */
const SERVICES = ['coldWater', 'hotWater', 'heating', 'drainage', 'gas', 'fuelOil', 'fireWater', 'supplyAir', 'extractAir'] as const;
const ZONES = ['storey', 'selection', 'section_box', 'crop', 'all'] as const;
/** A page of candidates for the model. */
const PAGE = 30;
const MAX_PAGE = 60;

const r3 = (v: number | null | undefined): number | null => (v == null || !Number.isFinite(v) ? null : Math.round(v * 1000) / 1000);
const r2 = (v: number) => Math.round(v * 100) / 100;
const lc = (s: string) => s.toLowerCase();

class ScanToolError extends Error {}

// ─── The tools as the model sees them ───────────────────────────────────────

const ids = (what: string) => ({ type: 'array', items: { type: 'string' }, description: what });

export const SCAN_TOOL_DEFS: readonly ToolSchema[] = [
  {
    type: 'function',
    function: {
      name: 'scan_zones',
      description: 'The point clouds linked (shown or not, indexed or not, their points), the storeys with the points estimated in each, the project\'s scan tolerance, and which zones can be detected now (a selection, a section box, a crop box). Call it before scan_detect when you do not know them.',
      parameters: { type: 'object', properties: {} },
    },
  },
  {
    type: 'function',
    function: {
      name: 'scan_detect',
      description: 'Detect walls, slabs (floors and ceilings), doors, windows, bare openings, columns, beams, stairs and ramps (and, when asked, pipes and ducts) in one zone of the scan. Returns counts, the walls grouped by thickness and the columns by section with the project\'s nearest type, each stair\'s flight, the pipes by diameter, the candidates (id, kind, measured values in m, confidence 0–1, fit verdict ok/check, notes), and the questions to ask the user. Replaces the previous list. Nothing is made.',
      parameters: {
        type: 'object',
        properties: {
          zone: { type: 'string', enum: [...ZONES], description: 'storey: a storey\'s band (give storey); selection: round the elements selected ("only this room": the user selects it); section_box: the 3D section box; crop: the cloud\'s crop box; all: every cloud shown, whole. Default: storey when one is given, else all.' },
          storey: { type: 'string', description: 'Storey name or id (zone storey).' },
          kinds: { type: 'array', items: { type: 'string', enum: [...KINDS] }, description: 'What to look for. Default: all but pipe and duct (ask for those only when the user wants pipes or ducts). "stair" finds ramps too.' },
          manhattan: { type: 'boolean', description: 'Turn walls within 5° of the building\'s two main directions onto them. Default true.' },
        },
      },
    },
  },
  {
    type: 'function',
    function: {
      name: 'scan_candidates',
      description: 'The candidates of the last detection, paged and filtered: id, kind, measured values (m), confidence, fit, notes, and whether accepted already.',
      parameters: {
        type: 'object',
        properties: {
          kind: { type: 'string', enum: [...KINDS] },
          verdict: { type: 'string', enum: ['ok', 'check'], description: 'ok: fits the scan within the tolerance; check: worse.' },
          ids: ids('Only these candidates.'),
          offset: { type: 'integer' },
          limit: { type: 'integer', description: `At most ${MAX_PAGE}.` },
        },
      },
    },
  },
  {
    type: 'function',
    function: {
      name: 'scan_preview',
      description: 'Show the candidates as ghosts in the plan and 3D, one of them highlighted; with exterior_thickness, the walls seen from one side drawn at that thickness. Changes nothing in the model.',
      parameters: {
        type: 'object',
        properties: {
          id: { type: 'string', description: 'The candidate to highlight.' },
          exterior_thickness: { type: 'number', description: 'Metres, for the walls seen from one side (the user\'s answer).' },
        },
      },
    },
  },
  {
    type: 'function',
    function: {
      name: 'scan_reject',
      description: 'Drop candidates the user does not want (furniture taken for a wall). With "as", the user said it is something else ("that is a column, not a wall"): the zone round it is detected again for that kind and what is found there is added to the list. The model is not touched.',
      parameters: {
        type: 'object',
        properties: {
          ids: ids('Candidate ids.'),
          note: { type: 'string', description: 'Why, in the user\'s words ("a column, not a wall").' },
          as: { type: 'string', enum: [...RECLASSIFY], description: 'What the user says it really is: look for that there instead.' },
        },
        required: ['ids'],
      },
    },
  },
  {
    type: 'function',
    function: {
      name: 'scan_propose_accept',
      description: 'Propose candidates as elements: they go to the changeset, where the user ticks and applies them (one undo step). NOT applied. Walls first, then the openings into them (an opening needs its wall in the same proposal, accepted before, or in the model). Walls seen from one side need exterior_thickness (ask the user once) or a type. Pipes and ducts need system (one of the project\'s) or service (a new system is made): ask the user, never guess.',
      parameters: {
        type: 'object',
        properties: {
          ids: ids('Candidate ids.'),
          exterior_thickness: { type: ['number', 'string'], description: 'Thickness of the walls seen from one side, the user\'s answer: metres, or "25 cm", "250 mm".' },
          wall_type: { type: 'string', description: 'Wall type name or id for every wall (default: the project\'s nearest in thickness).' },
          slab_type: { type: 'string', description: 'Floor (slab) type name or id.' },
          door_type: { type: 'string', description: 'Door type name or id.' },
          window_type: { type: 'string', description: 'Window type name or id.' },
          column_type: { type: 'string', description: 'Column type name or id (default: the project\'s nearest in section).' },
          beam_type: { type: 'string', description: 'Beam type name or id.' },
          stair_type: { type: 'string', description: 'Stair type name or id (default: the project\'s straight stair type, else Lapin\'s).' },
          ramp_type: { type: 'string', description: 'Ramp type name or id.' },
          system: { type: 'string', description: 'The system (name or id) the pipes and ducts go in: the user\'s answer.' },
          service: { type: 'string', enum: [...SERVICES], description: 'Without a system: the service of a new system made for the pipes and ducts ("Scanned pipes"): the user\'s answer. Rectangular ducts need supplyAir or extractAir.' },
          create_types: { type: 'boolean', description: 'Make a type at the measured thickness or size where the project has none. Only when the user agreed.' },
          storey: { type: 'string', description: 'Storey name or id for every element (default: the storey each stands on).' },
          overrides: {
            type: 'object',
            description: 'Per candidate id, what the user corrected: {"<id>": {"thickness": 0.30, "type": "Brick 300", "kind": "door" | "window" | "opening", "width", "height", "sill", "base", "top", "system"}} (metres).',
          },
        },
        required: ['ids'],
      },
    },
  },
  {
    type: 'function',
    function: {
      name: 'scan_deviation',
      description: 'How far elements of the model lie from the scan: points near, mean, 95th percentile and largest distance (m), share within the tolerance, coverage, verdict (ok, check, none) and notes.',
      parameters: { type: 'object', properties: { ids: ids('Element ids (at most 500).'), selected_only: { type: 'boolean', description: 'The elements the user has selected.' } } },
    },
  },
];

/** Stage S5: offered only while a vision model is chosen in the assistant's settings. */
export const SCAN_LOOK_DEF: ToolSchema = {
  type: 'function',
  function: {
    name: 'scan_look',
    description: `Look at candidates: pictures are drawn from the scan round each one and a local vision model says what it looks like (door, window, cupboard, radiator, fireplace, column, pilaster, stair, pipe, duct, furniture, equipment, other, unknown) with its confidence and a short reason. At most ${MAX_LOOK} candidates a call; slow (seconds each). A HINT only: it may be wrong, it changes nothing, and sizes never come from it. Say what it suggests and ask the user before rejecting or changing anything.`,
    parameters: { type: 'object', properties: { ids: ids(`Candidate ids, at most ${MAX_LOOK}.`) }, required: ['ids'] },
  },
};

// ─── Shaping for the model ──────────────────────────────────────────────────

const storeyName = (model: ModelState, id: string | null) => (id ? model.nodes.get(id)?.name ?? id : null);

/** One candidate as the model reads it: measured values in metres, a confidence and a fit, no geometry. */
export function candidateRow(c: Candidate, model: ModelState, accepted: boolean | string | null | undefined, kindOver: Record<string, OpeningKind> = {}, hint?: VisionHint): Record<string, Cell | string[]> {
  const kind = kindOf(c, kindOver);
  const row: Record<string, Cell | string[]> = { id: c.id, kind };
  if (c.kind === 'wall') {
    row.length = r3(c.length);
    if (c.thickness == null) row.one_side = true; else row.thickness = r3(c.thickness);
    row.height = r3(c.height);
  } else if (c.kind === 'slab') {
    row.area = r3(c.area);
    if (c.top != null) row.top = r3(c.top);
    if (c.bottom != null) row.bottom = r3(c.bottom);
    if (c.thickness != null) row.thickness = r3(c.thickness);
  } else if (c.kind === 'column') {
    row.shape = c.shape ?? null;
    if (c.shape === 'round') row.diameter = r3(c.diameter ?? c.width); else { row.width = r3(c.width); row.depth = r3(c.depth); }
    row.height = r3(c.height);
  } else if (c.kind === 'beam' || c.kind === 'duct') {
    row.length = r3(c.length); row.width = r3(c.width); row[c.kind === 'beam' ? 'depth' : 'height'] = r3(c.kind === 'beam' ? c.depth : c.height); row.bottom = r3(c.bottom);
  } else if (c.kind === 'pipe') {
    row.diameter = r3(c.diameter); row.length = r3(c.length);
    if (c.slope != null && Math.abs(c.slope) >= 0.005) row.slope = r3(c.slope);
    if (c.vertical) row.riser = true;
  } else if (c.kind === 'stair') {
    row.risers = c.risers ?? null; row.riser_height = r3(c.riserHeight); row.going = r3(c.going); row.width = r3(c.width);
    row.base = r3(c.base); row.top = r3(c.top);
  } else if (c.kind === 'ramp') {
    row.slope = r3(c.slope); row.width = r3(c.width); row.run = r3(c.run); row.base = r3(c.base); row.top = r3(c.top);
  } else {
    row.width = r3(c.width); row.height = r3(c.height); row.sill = r3(c.sill);
    row.wall = c.wall ?? null;
    if (c.host) row.in_model_wall = true;
    row.frame_scanned = !!c.frame;
  }
  row.storey = storeyName(model, c.storey);
  row.confidence = r2(c.confidence);
  if (c.deviation) { row.fit = c.deviation.verdict; row.fit_p95 = r3(c.deviation.p95); }
  if (accepted) row.accepted = true;
  if (c.notes?.length) row.notes = c.notes.slice(0, 2);
  // Stage S5: a vision model's hint, its own confidence beside it; never a measure.
  if (hint) { row.looks_like = hint.label; row.look_confidence = hint.confidence; }
  return row;
}

/** The project's types of a class with their layers' thickness (m), for matching walls by thickness. */
function typesOf(model: ModelState, cls: string): { id: string; name: string; thickness: number }[] {
  return [...model.nodes.values()].filter((n) => n.type === cls)
    .map((t) => ({ id: t.id, name: t.name, thickness: typeLayers(model, t.id).reduce((s, l) => s + (l.thickness ?? 0), 0) }));
}

export interface ThicknessGroup { thickness: number; walls: number; ids: string[]; type: { id: string; name: string; thickness: number; matches: boolean } | null }

/**
 * The walls with a measured thickness grouped (each group within the tolerance, at least 1 cm, of its thinnest), thickest
 * first, each with its median and the project's wall type nearest it (matching when within the tolerance, at least 5 mm: the
 * engine's own rule at accept).
 */
export function thicknessGroups(walls: readonly Candidate[], model: ModelState, tolerance: number): ThicknessGroup[] {
  const measured = walls.filter((c) => c.kind === 'wall' && c.thickness != null).sort((a, b) => a.thickness! - b.thickness!);
  const span = Math.max(tolerance, 0.01);
  const groups: Candidate[][] = [];
  for (const c of measured) {
    const g = groups.at(-1);
    if (g && c.thickness! - g[0]!.thickness! <= span) g.push(c); else groups.push([c]);
  }
  const types = typesOf(model, 'IfcWallType').filter((t) => t.thickness > 0);
  return groups.map((g) => {
    const t = g[Math.floor((g.length - 1) / 2)]!.thickness!;
    const near = [...types].sort((a, b) => Math.abs(a.thickness - t) - Math.abs(b.thickness - t) || a.id.localeCompare(b.id))[0];
    return {
      thickness: r3(t)!, walls: g.length, ids: g.slice(0, 12).map((c) => c.id),
      type: near ? { id: near.id, name: near.name, thickness: r3(near.thickness)!, matches: Math.abs(near.thickness - t) <= Math.max(tolerance, 0.005) } : null,
    };
  }).sort((a, b) => b.walls - a.walls || b.thickness - a.thickness);
}

const mm = (m: number) => `${Math.round(m * 1000)} mm`;

/** A type's section from its props ({kind, width, depth} or {kind: "circle", diameter}); null without one. */
function sectionOf(t: NodeDto): { round: boolean; w: number; d: number } | null {
  const sec = t.props?.section as { kind?: string; width?: number; depth?: number; diameter?: number } | undefined;
  if (!sec || typeof sec !== 'object') return null;
  const round = sec.kind === 'circle';
  const w = Number(sec.width ?? sec.diameter ?? 0);
  const d = round ? w : Number(sec.depth ?? 0);
  return w > 0 && d > 0 && (round || (sec.kind ?? 'rectangle') === 'rectangle') ? { round, w, d } : null;
}

export interface SectionGroup { shape: 'round' | 'rectangular'; size: string; columns: number; ids: string[]; type: { id: string; name: string; matches: boolean } | null }

/**
 * The columns grouped by section (round by diameter, rectangular by their two sides either way round, each within the tolerance,
 * at least 1 cm), each with the project's column type nearest it (matching within the tolerance, at least 5 mm: the engine's rule).
 */
export function sectionGroups(columns: readonly Candidate[], model: ModelState, tolerance: number): SectionGroup[] {
  const span = Math.max(tolerance, 0.01);
  const types = [...model.nodes.values()].filter((n) => n.type === 'IfcColumnType').map((t) => ({ t, s: sectionOf(t) })).filter((x) => x.s);
  const sizeOf = (c: Candidate): [number, number] => (c.shape === 'round' ? [c.diameter ?? c.width ?? 0, c.diameter ?? c.width ?? 0] : [Math.max(c.width ?? 0, c.depth ?? 0), Math.min(c.width ?? 0, c.depth ?? 0)]);
  const groups: { round: boolean; a: number; b: number; list: Candidate[] }[] = [];
  for (const c of columns.filter((x) => x.kind === 'column')) {
    const round = c.shape === 'round';
    const [a, b] = sizeOf(c);
    const g = groups.find((x) => x.round === round && Math.abs(x.a - a) <= span && Math.abs(x.b - b) <= span);
    if (g) g.list.push(c); else groups.push({ round, a, b, list: [c] });
  }
  return groups.map((g) => {
    const near = types.map(({ t, s }) => {
      if (s!.round !== g.round) return { t, diff: Infinity };
      const diff = g.round ? Math.abs(s!.w - g.a) : Math.max(Math.abs(Math.max(s!.w, s!.d) - g.a), Math.abs(Math.min(s!.w, s!.d) - g.b));
      return { t, diff };
    }).filter((x) => Number.isFinite(x.diff)).sort((x, y) => x.diff - y.diff || x.t.id.localeCompare(y.t.id))[0];
    return {
      shape: g.round ? 'round' as const : 'rectangular' as const,
      size: g.round ? `Ø${Math.round(g.a * 1000)} mm` : `${Math.round(g.a * 1000)} × ${Math.round(g.b * 1000)} mm`,
      columns: g.list.length, ids: g.list.slice(0, 12).map((c) => c.id),
      type: near ? { id: near.t.id, name: near.t.name, matches: near.diff <= Math.max(tolerance, 0.005) } : null,
    };
  }).sort((a, b) => b.columns - a.columns);
}

/** The pipes grouped by diameter (within 1 cm), the ducts by width × height; risers counted apart. */
export function runGroups(list: readonly Candidate[]): { kind: 'pipe' | 'duct'; size: string; count: number; length: number; risers: number; ids: string[] }[] {
  const out: { kind: 'pipe' | 'duct'; key: number[]; size: string; count: number; length: number; risers: number; ids: string[] }[] = [];
  for (const c of list.filter((x) => isRun(x.kind))) {
    const kind = c.kind as 'pipe' | 'duct';
    const key = kind === 'pipe' ? [c.diameter ?? 0] : [c.width ?? 0, c.height ?? 0];
    const g = out.find((x) => x.kind === kind && x.key.every((v, i) => Math.abs(v - key[i]!) <= 0.01));
    const size = kind === 'pipe' ? `Ø${Math.round(key[0]! * 1000)} mm` : `${Math.round(key[0]! * 1000)} × ${Math.round(key[1]! * 1000)} mm`;
    if (g) { g.count++; g.length += c.length ?? 0; g.risers += isRiser(c) ? 1 : 0; if (g.ids.length < 12) g.ids.push(c.id); }
    else out.push({ kind, key, size, count: 1, length: c.length ?? 0, risers: isRiser(c) ? 1 : 0, ids: [c.id] });
  }
  return out.map(({ key: _k, ...g }) => ({ ...g, length: r2(g.length) })).sort((a, b) => b.count - a.count);
}

/** Each stair's flight and each ramp, in a line the model can repeat. */
export function stairSummaries(list: readonly Candidate[]): string[] {
  return list.filter((c) => c.kind === 'stair' || c.kind === 'ramp').map((c) => c.kind === 'stair'
    ? `${c.id}: a straight flight of ${c.risers} risers of ${mm(c.riserHeight ?? 0)}, going ${mm(c.going ?? 0)}, ${r2(c.width ?? 0)} m wide, from ${r2(c.base ?? 0)} to ${r2(c.top ?? 0)} m${c.landingAtTop ? ', a landing at its top' : ''}`
    : `${c.id}: a ramp of ${r2((c.slope ?? 0) * 100)} %, ${r2(c.width ?? 0)} m wide, ${r2(c.run ?? 0)} m long, from ${r2(c.base ?? 0)} to ${r2(c.top ?? 0)} m`);
}

/** The questions a detection leaves for the user, worked out here so the model asks them rather than guessing. */
export function questionsFor(list: readonly Candidate[], groups: readonly ThicknessGroup[], proposed: readonly number[], exterior: number | null, columns: readonly SectionGroup[] = []): string[] {
  const q: string[] = [];
  const oneSide = list.filter((c) => c.kind === 'wall' && c.single && c.thickness == null);
  if (oneSide.length && exterior == null) q.push(`${oneSide.length} wall(s) were seen from one side only (one_side): ask the user their thickness once, and pass it as exterior_thickness.`);
  if (oneSide.length && exterior != null) q.push(`The walls seen from one side take ${mm(exterior)}, the user's answer: reuse it, do not ask again.`);
  for (const g of groups) {
    if (g.type?.matches) q.push(`${g.walls} wall(s) about ${mm(g.thickness)} thick match the type ${g.type.name}: ask the user to confirm it.`);
    else if (g.type) q.push(`${g.walls} wall(s) about ${mm(g.thickness)} thick: no wall type of the project is that thick (the nearest is ${g.type.name}, ${mm(g.type.thickness)}). Ask whether to use it, another type, or make a new type (create_types).`);
    else q.push(`${g.walls} wall(s) about ${mm(g.thickness)} thick: the project has no wall type with layers. Ask whether to make new types (create_types).`);
  }
  for (const g of columns) {
    if (g.type?.matches) q.push(`${g.columns} ${g.shape} column(s) ${g.size} match the type ${g.type.name}: ask the user to confirm it.`);
    else q.push(`${g.columns} ${g.shape} column(s) ${g.size}: no column type of the project is that size${g.type ? ` (the nearest is ${g.type.name})` : ''}. Ask whether to use ${g.type ? 'it, ' : ''}another type, or make a new type (create_types).`);
  }
  const runs = list.filter((c) => isRun(c.kind));
  if (runs.length) q.push(`${runs.length} pipe(s) or duct(s): ask the user which system they belong to (one of the project's, or a new one of which service: cold water, hot water, heating, drainage, gas, supply or extract air). Never guess the service.`);
  const risers = list.filter((c) => isRiser(c));
  if (risers.length) q.push(`${risers.length} vertical pipe(s) (risers) are listed but cannot be made from the scan yet: say so; the user draws them by hand.`);
  const stairs = list.filter((c) => c.kind === 'stair');
  if (stairs.length) q.push(`${stairs.length} stair flight(s) found: state each one's risers, riser height and going (stairs), and ask whether to make it with the project's stair type.`);
  const bare = list.filter((c) => c.kind === 'opening');
  if (bare.length) q.push(`${bare.length} opening(s) have no frame or leaf in the scan: ask whether each is a door, a window or a bare opening (overrides kind), naming its size.`);
  const check = list.filter((c) => c.deviation?.verdict === 'check');
  if (check.length) q.push(`${check.length} candidate(s) fit the scan worse than the tolerance (fit check): say so, and leave them out unless the user wants them.`);
  if (proposed.length) q.push(`Floors were found at z = ${proposed.map((z) => r3(z)).join(', ')} m, where the project has no storey: tell the user (storeys are not made here).`);
  return q;
}

/** A table of every candidate for the chat (the user reads and exports it; the model gets a page). */
function candidateTable(list: readonly Candidate[], model: ModelState, title: string) {
  const columns = ['id', 'kind', 'length / width', 'thickness / depth', 'height', 'sill', 'storey', 'confidence', 'fit', 'P95'];
  const size = (c: Candidate) => (c.kind === 'wall' || c.kind === 'beam' || c.kind === 'duct' || c.kind === 'pipe' ? c.length : c.kind === 'slab' ? c.area : c.kind === 'column' && c.shape === 'round' ? c.diameter : c.width);
  const across = (c: Candidate) => (c.kind === 'column' || c.kind === 'beam' ? c.depth : c.kind === 'pipe' ? c.diameter : c.kind === 'duct' ? c.width : c.thickness);
  const rows: Cell[][] = list.map((c) => [
    c.id, c.kind, r3(size(c) ?? null), r3(across(c) ?? null),
    r3(c.height ?? null), isOpening(c.kind) ? r3(c.sill) : null, storeyName(model, c.storey), r2(c.confidence),
    c.deviation?.verdict ?? null, r3(c.deviation?.p95),
  ]);
  return { title, columns, rows };
}

const countKinds = (list: readonly Candidate[]) => Object.fromEntries(KINDS.map((k) => [`${k}s`, list.filter((c) => c.kind === k).length]).filter(([, n]) => n));

// ─── The runner ─────────────────────────────────────────────────────────────

function resolveStorey(model: ModelState, q: unknown): NodeDto {
  const all = storeys(model);
  const s = lc(String(q ?? '').trim());
  const hit = all.find((n) => n.id === q) ?? all.find((n) => lc(n.name) === s) ?? (s ? all.find((n) => lc(n.name).includes(s)) : undefined);
  if (!hit) throw new ScanToolError(`No storey „${String(q ?? '')}”. Storeys: ${all.map((n) => n.name).join(', ') || 'none'}.`);
  return hit;
}

/** A type of the class by id or name (exact, else a part of it), else an error naming those there are. */
function resolveType(model: ModelState, cls: string, q: unknown, what: string): string {
  const all = [...model.nodes.values()].filter((n) => n.type === cls);
  const s = lc(String(q ?? '').trim());
  const hit = all.find((n) => n.id === q) ?? all.find((n) => lc(n.name) === s) ?? (s ? all.find((n) => lc(n.name).includes(s)) : undefined);
  if (!hit) throw new ScanToolError(`No ${what} type „${String(q)}”. ${what[0]!.toUpperCase()}${what.slice(1)} types: ${all.map((n) => n.name).join(', ') || 'none'}.`);
  return hit.id;
}

/**
 * A length as the model writes it ("25 cm", 0.25, "250 mm"), in metres; null when absent; an error when not a length. A bare
 * number over `mmOver` is taken as millimetres (a thickness of "250": no wall is 250 m thick); levels (base, top) never are.
 */
function length(v: unknown, what: string, mmOver = Infinity): number | null {
  if (v == null || v === '') return null;
  let m = measure(v);
  if (m === null) throw new ScanToolError(`${what} is not a length: give metres (0.25) or "25 cm".`);
  if ((typeof v === 'number' || /^\s*-?\d+(?:[.,]\d+)?\s*$/.test(String(v))) && m > mmOver) m = m / 1000;
  return m;
}

/** How far a bare number may go before it is read as millimetres, per override. */
const MM_OVER: Record<string, number> = { thickness: 5, width: 20, height: 20 };

const TYPE_CLASS: Record<string, [string, string]> = {
  wall: ['IfcWallType', 'wall'], slab: ['IfcSlabType', 'floor'], door: ['IfcDoorType', 'door'], window: ['IfcWindowType', 'window'],
  column: ['IfcColumnType', 'column'], beam: ['IfcBeamType', 'beam'], stair: ['IfcStairType', 'stair'], ramp: ['IfcRampType', 'ramp'],
};

/** The rows' words, phrases of the interface. */
const KIND_LABEL: Record<CandidateKind, string> = {
  wall: 'Wall', slab: 'Slab', door: 'Door', window: 'Window', opening: 'Opening', column: 'Column', beam: 'Beam', stair: 'Stair', ramp: 'Ramp', pipe: 'Pipe', duct: 'Duct',
};

const fmt = (v: number | null | undefined, d = 2) => (v == null ? '—' : v.toFixed(d));
/** A candidate's figures for the changeset's row: numbers and units only. */
export function rowDetail(c: Candidate, thickness: number | null): string {
  if (c.kind === 'wall') return `${fmt(c.length)} m × ${thickness != null ? mm(thickness) : '—'} × ${fmt(c.height)} m`;
  if (c.kind === 'slab') return `${fmt(c.area, 1)} m²${c.thickness != null ? ` × ${mm(c.thickness)}` : ''}`;
  if (c.kind === 'column') return c.shape === 'round' ? `Ø${mm(c.diameter ?? c.width ?? 0)} × ${fmt(c.height)} m` : `${mm(c.width ?? 0)} × ${mm(c.depth ?? 0)} × ${fmt(c.height)} m`;
  if (c.kind === 'beam') return `${fmt(c.length)} m × ${mm(c.width ?? 0)} × ${mm(c.depth ?? 0)}`;
  if (c.kind === 'duct') return `${fmt(c.length)} m × ${mm(c.width ?? 0)} × ${mm(c.height ?? 0)}`;
  if (c.kind === 'pipe') return `Ø${mm(c.diameter ?? 0)} × ${fmt(c.length)} m`;
  if (c.kind === 'stair') return `${c.risers} × ${mm(c.riserHeight ?? 0)} / ${mm(c.going ?? 0)} × ${fmt(c.width)} m`;
  if (c.kind === 'ramp') return `${fmt(c.run)} m × ${fmt(c.width)} m, ${fmt((c.slope ?? 0) * 100, 1)} %`;
  return `${fmt(c.width)} × ${fmt(c.height)} m${c.kind === 'window' || (c.sill ?? 0) > 0.05 ? ` ↑ ${fmt(c.sill)} m` : ''}`;
}

/** A kind as a model or a user writes it: plural, a floor or ceiling as a slab, a pillar as a column. */
function normalKind(k: string): string {
  const w = lc(k).trim().replace(/s$/, '');
  return w === 'floor' || w === 'ceiling' ? 'slab' : w === 'pillar' || w === 'post' ? 'column' : w === 'staircase' || w === 'step' ? 'stair' : w;
}

/** The box round a candidate (30 cm spare), [x0, y0, z0, x1, y1, z1]; null without its place. */
export function zoneRound(c: Candidate): number[] | null {
  const xs: number[] = [], ys: number[] = [], zs: number[] = [];
  const add = (p: number[] | undefined) => { if (p && p.length >= 2) { xs.push(p[0]!); ys.push(p[1]!); if (p.length >= 3) zs.push(p[2]!); } };
  add(c.start); add(c.end); add(c.at); (c.outline ?? []).forEach(add);
  for (const z of [c.base, c.top, c.bottom]) if (z != null) zs.push(z);
  if (c.base != null && c.height != null) zs.push(c.base + c.height);
  if (!xs.length || !zs.length) return null;
  const spare = 0.3 + (c.thickness ?? 0) / 2;
  return [Math.min(...xs) - spare, Math.min(...ys) - spare, Math.min(...zs) - 0.3, Math.max(...xs) + spare, Math.max(...ys) + spare, Math.max(...zs) + 0.3];
}

let proposals = 0;

export function scanToolSet(env: ScanEnv): AssistantToolSet {
  const rejectedNotes: { id: string; note: string }[] = [];

  async function tolerance(): Promise<number> {
    try { return (await env.ask<ScanOptions>('scan.options', {}))?.tolerance ?? 0.02; } catch { return 0.02; }
  }

  async function zones(): Promise<ToolOutcome> {
    const z = await env.ask<ZonesDto>('scan.zones', {});
    const tol = await tolerance();
    const clouds = (z?.links ?? []).map((l) => ({ id: l.id, name: l.name, state: l.state, shown: l.visible, points: l.points ?? null, cropped: !!l.crop }));
    const result = {
      clouds,
      storeys: (z?.storeys ?? []).map((s) => ({ id: s.id, name: s.name, elevation: r3(s.elevation), points: s.points })),
      tolerance: tol,
      zones_available: {
        storey: (z?.storeys ?? []).length > 0,
        selection: env.selectionBox() != null ? `${env.selection().length} element(s) selected` : false,
        section_box: env.sectionBox() != null,
        crop: clouds.some((c) => c.shown && c.cropped),
        all: clouds.some((c) => c.shown),
      },
      candidates_held: useDetect.getState().candidates.length,
      units: 'lengths m',
      ...(clouds.length === 0 ? { note: 'No point cloud is linked: link one (Manage → Links) first.' } : {}),
    };
    return { content: capped(result, 'clouds').text, summary: `Read the scan's zones · ${clouds.length} cloud(s)` };
  }

  async function detect(a: Record<string, unknown>, signal?: AbortSignal): Promise<ToolOutcome> {
    const model = env.model();
    const kinds = (Array.isArray(a.kinds) && a.kinds.length ? a.kinds.map(String) : [...DEFAULT_KINDS]).map(normalKind);
    const bad = kinds.filter((k) => !(KINDS as readonly string[]).includes(k));
    if (bad.length) throw new ScanToolError(`„${bad.join(', ')}” cannot be detected: kinds are ${KINDS.join(', ')}.`);
    const zone = typeof a.zone === 'string' && a.zone ? lc(a.zone) : a.storey ? 'storey' : 'all';
    const args: Record<string, unknown> = { kinds: [...new Set(kinds)], manhattan: a.manhattan !== false };
    let where: string;
    if (zone === 'storey') {
      const s = resolveStorey(model, a.storey);
      args.storey = s.id; where = `storey ${s.name}`;
    } else if (zone === 'selection') {
      const box = env.selectionBox();
      if (!box) throw new ScanToolError('Nothing selected is drawn: ask the user to select the room (or the elements) to detect round, then call again.');
      args.box = box; where = 'the selection';
    } else if (zone === 'section_box' || zone === 'section') {
      const box = env.sectionBox();
      if (!box) throw new ScanToolError('There is no section box: ask the user to draw one in 3D (View → Section box), or choose another zone.');
      args.box = box; where = 'the section box';
    } else if (zone === 'crop') {
      const z = await env.ask<ZonesDto>('scan.zones', {});
      const l = z?.links.find((x) => x.visible && x.state === 'ready' && x.crop && x.box?.length === 6);
      if (!l?.box) throw new ScanToolError('No point cloud shown is cropped: ask the user to crop one, or choose another zone.');
      args.box = l.box; where = 'the crop box';
    } else if (zone === 'all') where = 'every cloud shown';
    else throw new ScanToolError(`„${zone}” is not a zone: ${ZONES.join(', ')}.`);
    const stop = () => env.cancel();
    signal?.addEventListener('abort', stop);
    let r: DetectResult;
    try { r = await env.ask<DetectResult>('scan.detect', args); } finally { signal?.removeEventListener('abort', stop); }
    if (signal?.aborted) throw new ScanToolError('Stopped by the user.');
    loadDetection(r);
    await env.ghosts().catch(() => undefined);
    const tol = await tolerance();
    const list = r.candidates;
    const groups = thicknessGroups(list, model, tol);
    const columns = sectionGroups(list, model, tol);
    const runs = runGroups(list);
    const stairs = stairSummaries(list);
    const page = list.slice(0, PAGE).map((c) => candidateRow(c, model, null));
    const head = {
      zone: where, points: r.points, planes: r.planes, seconds: r.seconds,
      found: countKinds(list),
      wall_thickness_groups: groups,
      ...(columns.length ? { column_sections: columns } : {}),
      ...(stairs.length ? { stairs } : {}),
      ...(runs.length ? { pipes_and_ducts: runs } : {}),
      walls_one_side: list.filter((c) => c.kind === 'wall' && c.thickness == null).map((c) => c.id).slice(0, 30),
      fit_check: list.filter((c) => c.deviation?.verdict === 'check').length,
      levels: (r.levels ?? []).map((l) => ({ z: r3(l.z), kind: l.kind })).slice(0, 12),
      ...(r.notes?.length ? { notes: r.notes.slice(0, 6) } : {}),
      questions: questionsFor(list, groups, r.proposedStoreys ?? [], null, columns),
      tolerance: tol,
      units: 'lengths m, areas m², confidence 0–1',
    };
    const { text } = paged(head, page, 0, list.length);
    return {
      content: text,
      summary: `Detected ${list.length} candidate(s) in ${where}`,
      table: candidateTable(list, model, 'Scan candidates'),
    };
  }

  async function candidates(a: Record<string, unknown>): Promise<ToolOutcome> {
    const s = useDetect.getState();
    if (!s.candidates.length) throw new ScanToolError('No candidates: call scan_detect first.');
    const model = env.model();
    const want = Array.isArray(a.ids) ? new Set(a.ids.map(String)) : null;
    const list = s.candidates.filter((c) => (!a.kind || kindOf(c, s.kindOver) === a.kind) && (!a.verdict || c.deviation?.verdict === a.verdict) && (!want || want.has(c.id)));
    const offset = Math.max(0, Math.floor(Number(a.offset) || 0));
    const limit = Math.min(MAX_PAGE, Math.max(1, Math.floor(Number(a.limit) || PAGE)));
    const rows = list.slice(offset, offset + limit).map((c) => candidateRow(c, model, s.previews[c.id]?.accepted, s.kindOver, s.hints[c.id]));
    const head: Record<string, unknown> = { units: 'lengths m, areas m²' };
    if (rows.some((r) => r.looks_like)) head.looks_like = 'a vision model\'s hint (look_confidence is its own word): never act on it alone; ask the user.';
    const { text, shown } = paged(head, rows, offset, list.length);
    return { content: text, summary: `Listed ${shown} of ${list.length} scan candidate(s)` };
  }

  async function preview(a: Record<string, unknown>): Promise<ToolOutcome> {
    const s = useDetect.getState();
    if (!s.candidates.length) throw new ScanToolError('No candidates: call scan_detect first.');
    const t = length(a.exterior_thickness, 'exterior_thickness', 5);
    if (t != null && !(t >= 0.03 && t <= 1.5)) throw new ScanToolError('exterior_thickness is between 0.03 and 1.5 m.');
    if (t != null) useDetect.setState({ exteriorThickness: t });
    if (typeof a.id === 'string') {
      if (!s.candidates.some((c) => c.id === a.id)) throw new ScanToolError(`${a.id} is not a candidate: scan_candidates lists them.`);
      focusCandidate(a.id);
    }
    await env.ghosts();
    return {
      content: JSON.stringify({ shown: s.candidates.length, highlighted: typeof a.id === 'string' ? a.id : null, exterior_thickness: useDetect.getState().exteriorThickness }),
      summary: `Showed ${s.candidates.length} candidate(s) as ghosts`,
    };
  }

  async function reject(a: Record<string, unknown>): Promise<ToolOutcome> {
    // The boxes round the candidates before they leave the list (for detecting there again).
    const boxes0 = new Map(useDetect.getState().candidates.map((c) => [c.id, zoneRound(c)] as const));
    const wanted = (Array.isArray(a.ids) ? a.ids : typeof a.ids === 'string' ? [a.ids] : []).map(String);
    if (!wanted.length) throw new ScanToolError('Which candidates (ids)?');
    const held = new Set(useDetect.getState().candidates.map((c) => c.id));
    const unknown = wanted.filter((id) => !held.has(id));
    const known = wanted.filter((id) => held.has(id));
    if (known.length) await env.ask('scan.reject', { candidates: known });
    dropCandidates(known);
    const note = typeof a.note === 'string' ? a.note.trim() : '';
    if (note) for (const id of known) rejectedNotes.push({ id, note });
    const as = a.as == null || a.as === '' ? null : normalKind(String(a.as));
    if (as != null && !(RECLASSIFY as readonly string[]).includes(as)) throw new ScanToolError(`„${String(a.as)}” is not something to look for again: ${RECLASSIFY.join(', ')}.`);
    // "That is a column, not a wall": the zone round what was rejected detected again for that kind, its finds added to the list.
    let found: Candidate[] = [];
    if (as && known.length) {
      const boxes = known.map((id) => boxes0.get(id)).filter((b): b is number[] => !!b);
      if (boxes.length) {
        const box = [Math.min(...boxes.map((b) => b[0]!)), Math.min(...boxes.map((b) => b[1]!)), Math.min(...boxes.map((b) => b[2]!)),
          Math.max(...boxes.map((b) => b[3]!)), Math.max(...boxes.map((b) => b[4]!)), Math.max(...boxes.map((b) => b[5]!))];
        const r = await env.ask<DetectResult>('scan.detect', { box, kinds: as === 'duct' ? ['duct'] : [as] });
        found = mergeDetection(r);
        await env.ghosts().catch(() => undefined);
      }
    }
    const model = env.model();
    return {
      content: JSON.stringify({
        rejected: known.length, ...(unknown.length ? { not_candidates: unknown } : {}), ...(note ? { note } : {}),
        ...(as ? {
          looked_again_as: as,
          found: found.map((c) => candidateRow(c, model, null)),
          ...(found.length === 0 ? { hint: `No ${as} was found there in the scan: say so; the user can draw it by hand.` } : { hint: 'Added to the list: propose them with scan_propose_accept when the user agrees.' }),
        } : {}),
      }).slice(0, MAX_CHARS),
      summary: as ? `Rejected ${known.length} candidate(s), found ${found.length} ${as}(s) there` : `Rejected ${known.length} candidate(s)`,
      error: known.length === 0,
    };
  }

  async function proposeAccept(a: Record<string, unknown>): Promise<ToolOutcome> {
    const s = useDetect.getState();
    const model = env.model();
    const wanted = [...new Set((Array.isArray(a.ids) ? a.ids : []).map(String))];
    if (!wanted.length) throw new ScanToolError('Which candidates (ids)? scan_candidates lists them.');
    const byId = new Map(s.candidates.map((c) => [c.id, c]));
    const missing = wanted.filter((id) => !byId.has(id));
    const already = wanted.filter((id) => byId.has(id) && s.previews[id]?.accepted);
    const batch = wanted.filter((id) => byId.has(id) && !s.previews[id]?.accepted).map((id) => byId.get(id)!);
    if (!batch.length) throw new ScanToolError(missing.length ? `Not candidates: ${missing.join(', ')}. Detect again, or list them with scan_candidates.` : 'They are accepted already.');

    // The types: by name or id, of the right class.
    const args: Record<string, unknown> = {};
    for (const [key, kind] of [['wall_type', 'wall'], ['slab_type', 'slab'], ['door_type', 'door'], ['window_type', 'window'],
      ['column_type', 'column'], ['beam_type', 'beam'], ['stair_type', 'stair'], ['ramp_type', 'ramp']] as const) {
      if (a[key] == null || a[key] === '') continue;
      const [cls, what] = TYPE_CLASS[kind]!;
      args[`${kind}Type`] = resolveType(model, cls, a[key], what);
    }
    if (a.storey != null && a.storey !== '') args.storey = resolveStorey(model, a.storey).id;
    if (a.create_types === true) args.createTypes = true;

    // The overrides: lengths read as the model writes them, a type by name, a kind for an opening only.
    const overrides: Record<string, Record<string, unknown>> = {};
    const raw = a.overrides && typeof a.overrides === 'object' && !Array.isArray(a.overrides) ? a.overrides as Record<string, Record<string, unknown>> : {};
    for (const [id, o] of Object.entries(raw)) {
      const c = byId.get(id);
      if (!c || !o || typeof o !== 'object') continue;
      const out: Record<string, unknown> = {};
      for (const k of ['thickness', 'width', 'height', 'sill', 'base', 'top'] as const) { const v = length(o[k], `${id}'s ${k}`, MM_OVER[k]); if (v != null) out[k] = v; }
      if (o.kind != null) {
        if (!isOpening(c.kind)) throw new ScanToolError(`${id} is a ${c.kind}: only a door, window or opening can change its kind. For anything else, scan_reject it with "as" (column, beam, stair, pipe, duct) to look for that there.`);
        const k = lc(String(o.kind)).replace(/^bare( opening)?$/, 'opening');
        if (!['door', 'window', 'opening'].includes(k)) throw new ScanToolError(`${id}: kind is door, window or opening.`);
        out.kind = k;
      }
      const kindNow = (out.kind as CandidateKind | undefined) ?? c.kind;
      if (o.type != null && o.type !== '' && TYPE_CLASS[kindNow]) out.type = resolveType(model, TYPE_CLASS[kindNow]![0], o.type, TYPE_CLASS[kindNow]![1]);
      if (o.system != null && o.system !== '' && isRun(c.kind)) out.system = resolveType(model, 'IfcDistributionSystem', o.system, 'system');
      if (Object.keys(out).length) overrides[id] = out;
    }

    // Walls seen from one side: one thickness a batch, the user's answer given now or earlier in this detection.
    let exterior = length(a.exterior_thickness, 'exterior_thickness', 5);
    if (exterior != null && !(exterior >= 0.03 && exterior <= 1.5)) throw new ScanToolError('exterior_thickness is between 0.03 and 1.5 m.');
    const singles = batch.filter((c) => c.kind === 'wall' && c.single && c.thickness == null && overrides[c.id]?.thickness == null && overrides[c.id]?.type == null);
    let reused = false;
    if (singles.length && exterior == null && s.exteriorThickness != null) { exterior = s.exteriorThickness; reused = true; }
    // A wall type and the exterior answer together: the type for the walls measured, the answer for those seen from one side
    // (the engine would give the batch's type to every wall).
    if (args.wallType && exterior != null && singles.length) {
      for (const c of batch) if (c.kind === 'wall' && !singles.includes(c) && !overrides[c.id]?.type) overrides[c.id] = { ...overrides[c.id], type: args.wallType };
      delete args.wallType;
    }
    const oneSide = args.wallType ? [] : singles;
    if (oneSide.length && exterior == null) {
      return {
        content: JSON.stringify({
          proposed: 0,
          ask_user: `${oneSide.length} wall(s) were seen from one side only (${oneSide.map((c) => c.id).slice(0, 10).join(', ')}): ask the user their thickness once, then propose again with exterior_thickness.`,
        }),
        summary: 'Asked for the thickness of the walls seen from one side',
        error: true,
      };
    }
    if (exterior != null && oneSide.length) { args.exteriorThickness = exterior; useDetect.setState({ exteriorThickness: exterior }); }

    // Pipes and ducts: the system is the user's answer (one of the project's, or a new one of a service); risers are not made yet.
    const risers = batch.filter((c) => isRiser(c));
    if (risers.length) throw new ScanToolError(`${risers.map((c) => c.id).join(', ')}: vertical pipes (risers) are not made from the scan yet: leave them out and tell the user to draw them by hand.`);
    const runs = batch.filter((c) => isRun(c.kind) && !overrides[c.id]?.system);
    if (a.system != null && a.system !== '') args.system = resolveType(model, 'IfcDistributionSystem', a.system, 'system');
    else if (a.service != null && a.service !== '') {
      const service = String(a.service);
      if (!(SERVICES as readonly string[]).includes(service)) throw new ScanToolError(`„${service}” is not a service: ${SERVICES.join(', ')}.`);
      args.service = service;
    }
    if (runs.length && args.system == null && args.service == null) {
      return {
        content: JSON.stringify({
          proposed: 0,
          ask_user: `${runs.length} pipe(s) or duct(s): ask the user which system they go in (${[...model.nodes.values()].filter((n) => n.type === 'IfcDistributionSystem').map((n) => n.name).slice(0, 10).join(', ') || 'the project has none'}), or the service of a new system. Never guess; then propose again with system or service.`,
        }),
        summary: 'Asked which system the pipes and ducts go in',
        error: true,
      };
    }
    const service = args.system ? String(model.nodes.get(String(args.system))?.props?.service ?? '') : String(args.service ?? '');
    if (batch.some((c) => c.kind === 'duct') && service && !['supplyAir', 'extractAir'].includes(service)) throw new ScanToolError('A rectangular duct goes in an air system (supply or extract air): ask the user which.');

    // An opening needs its wall: in this batch, accepted before, or the model's.
    const inBatch = new Set(batch.map((c) => c.id));
    const orphans = batch.filter((c) => isOpening(c.kind) && !c.host && c.wall && !inBatch.has(c.wall) && !s.previews[c.wall]?.accepted);
    if (orphans.length) {
      const walls = [...new Set(orphans.map((c) => c.wall!))];
      throw new ScanToolError(`${orphans.length} opening(s) need their wall, which is not in the model: add the walls ${walls.join(', ')} to the ids (or propose them first).`);
    }

    // Walls first, then slabs, then the openings, as the engine makes them.
    const order: Record<string, number> = { wall: 0, slab: 1, column: 2, beam: 2, stair: 2, ramp: 2, pipe: 3, duct: 3, door: 4, window: 4, opening: 4 };
    const rows = [...batch].sort((x, y) => order[x.kind]! - order[y.kind]!);
    const common = { ...args };
    const action: ProposedAction = {
      key: `scan-accept-${++proposals}`,
      title: 'Elements from the scan',
      rows: rows.map((c) => {
        const kind = ((overrides[c.id]?.kind as CandidateKind | undefined) ?? c.kind);
        const t = c.kind === 'wall' ? ((overrides[c.id]?.thickness as number | undefined) ?? c.thickness ?? (oneSide.includes(c) ? exterior : null)) : null;
        return { key: c.id, label: KIND_LABEL[kind], detail: rowDetail(c, t), accepted: true };
      }),
      step: (ticked) => {
        if (!ticked.length) return null;
        const keep = new Set(ticked);
        const ov = Object.fromEntries(Object.entries(overrides).filter(([id]) => keep.has(id)));
        const out: Record<string, unknown> = { ...common, candidates: rows.map((c) => c.id).filter((id) => keep.has(id)) };
        if (Object.keys(ov).length) out.overrides = ov;
        // The exterior answer only while a wall seen from one side is still ticked.
        if (!oneSide.some((c) => keep.has(c.id))) delete out.exteriorThickness;
        return { command: 'scan.accept', args: out };
      },
      applied: (result) => afterAccept(result as AcceptResult),
      focus: (id) => focusCandidate(id),
    };
    if (exterior != null) await env.ghosts().catch(() => undefined);

    const notes: string[] = [];
    if (reused) notes.push(`The walls seen from one side take ${mm(exterior!)}, the user's earlier answer.`);
    if (!args.createTypes && !args.wallType) {
      for (const g of thicknessGroups(rows, model, await tolerance())) {
        const ownType = g.ids.every((id) => overrides[id]?.type);
        if (!ownType && g.type && !g.type.matches) notes.push(`No wall type is ${mm(g.thickness)} thick: ${g.type.name} (${mm(g.type.thickness)}) will be used unless the user chooses another or agrees to new types.`);
      }
    }
    if (already.length) notes.push(`Accepted already, left out: ${already.join(', ')}.`);
    if (missing.length) notes.push(`Not candidates, left out: ${missing.join(', ')}.`);
    const counts = countKinds(rows);
    const result = {
      proposed: rows.length, ...counts,
      ...(exterior != null && oneSide.length ? { exterior_thickness: exterior } : {}),
      ...(args.createTypes ? { create_types: true } : {}),
      ...(notes.length ? { notes } : {}),
      note: 'Shown to the user in Proposed changes, to tick and apply as one undo step. Nothing is made until the user applies it; do not say it is done.',
    };
    return {
      content: JSON.stringify(result).slice(0, MAX_CHARS),
      summary: `Proposed ${rows.length} element(s) from the scan`,
      actions: [action],
    };
  }

  async function deviation(a: Record<string, unknown>): Promise<ToolOutcome> {
    const model = env.model();
    const asked = a.selected_only === true ? env.selection() : (Array.isArray(a.ids) ? a.ids.map(String) : []);
    const els = asked.filter((id) => !id.includes('#') && model.nodes.has(id)).slice(0, 500);
    if (!els.length) throw new ScanToolError(a.selected_only === true ? 'Nothing is selected.' : 'Which elements (ids)? list_elements gives them.');
    const r = await env.ask<DeviationDto>('scan.deviation', { ids: els });
    const rows = (r?.elements ?? []).map((e) => ({
      id: e.id, name: e.name, points: e.points, mean: r3(e.mean), p95: r3(e.p95), max: r3(e.max),
      within: e.within == null ? null : r2(e.within), coverage: e.coverage == null ? null : r2(e.coverage), verdict: e.verdict,
      ...(e.notes?.length ? { notes: e.notes.slice(0, 2) } : {}),
    }));
    const { text } = capped({ tolerance: r?.tolerance ?? null, elements: rows, units: 'lengths m; within and coverage 0–1' }, 'elements');
    return {
      content: text,
      summary: `Measured ${rows.length} element(s) against the scan`,
      table: { title: 'Scan deviation', columns: ['id', 'name', 'points', 'mean', 'P95', 'max', 'within', 'coverage', 'verdict'], rows: rows.map((x) => [x.id, x.name, x.points, x.mean, x.p95, x.max, x.within, x.coverage, x.verdict]) },
    };
  }

  /** Stage S5: pictures of candidates shown to the vision model; the hints kept beside them, nothing else changed. */
  async function look(a: Record<string, unknown>, signal?: AbortSignal): Promise<ToolOutcome> {
    const deps = env.vision?.() ?? null;
    if (!deps?.model) throw new ScanToolError('No vision model is chosen in the assistant\'s settings: there are no vision hints. Say so; the user can choose one (Vision model).');
    const s = useDetect.getState();
    if (!s.candidates.length) throw new ScanToolError('No candidates: call scan_detect first.');
    const wanted = [...new Set((Array.isArray(a.ids) ? a.ids : typeof a.ids === 'string' ? [a.ids] : []).map(String))];
    if (!wanted.length) throw new ScanToolError('Which candidates (ids)? scan_candidates lists them.');
    const byId = new Map(s.candidates.map((c) => [c.id, c]));
    const missing = wanted.filter((id) => !byId.has(id));
    const list = wanted.filter((id) => byId.has(id)).map((id) => byId.get(id)!);
    if (!list.length) throw new ScanToolError(`Not candidates: ${missing.join(', ')}.`);
    const left = list.slice(MAX_LOOK).map((c) => c.id);
    useDetect.setState({ looking: list.slice(0, MAX_LOOK).map((c) => c.id) });
    let r;
    try { r = await lookAt(deps, list, signal); } finally { useDetect.setState({ looking: [] }); }
    keepHints(r.hints);
    const kindOver = useDetect.getState().kindOver;
    const rows = list.slice(0, MAX_LOOK).map((c) => {
      const h = r.hints[c.id];
      if (!h) return { id: c.id, kind: kindOf(c, kindOver), error: r.errors[c.id] ?? 'No answer.' };
      const v = hintVerdict(c, kindOver, h);
      return {
        id: c.id, kind: kindOf(c, kindOver), looks_like: h.label, confidence: h.confidence, reason: h.reason, agrees: v.agrees,
        ...(v.suggestion ? { might_suggest: v.suggestion.action === 'untick' ? 'leave it out (scan_reject, after the user agrees)' : `make it a ${v.suggestion.kind} (overrides kind, after the user agrees)` } : {}),
      };
    });
    const looked = Object.keys(r.hints).length;
    return {
      content: JSON.stringify({
        looked: rows, model: deps.model,
        ...(left.length ? { not_looked: left, note_cap: `At most ${MAX_LOOK} a call: ask again for the rest.` } : {}),
        ...(missing.length ? { not_candidates: missing } : {}),
        hint: 'These are hints from a vision model looking at pictures drawn from the scan: they may be wrong and change nothing. Never act on them alone: say what the pictures suggest and ask the user ("the hole at floor level looks like a fireplace, not a door: reject it?"). Sizes come from the scan\'s measures, never from the hint.',
      }).slice(0, MAX_CHARS),
      summary: `Looked at ${looked} of ${Math.min(list.length, MAX_LOOK)} candidate(s) with ${deps.model}`,
      error: looked === 0,
    };
  }

  /** Whether the vision model is chosen: scan_look and its rules are offered only then. */
  const seeing = () => !!env.vision?.()?.model;

  return {
    id: 'scan',
    get defs() { return seeing() ? [...SCAN_TOOL_DEFS, SCAN_LOOK_DEF] : SCAN_TOOL_DEFS; },
    get 'prompt'() { return seeing() ? `${SCAN_PROMPT}\n${SCAN_VISION_PROMPT}` : SCAN_PROMPT; },
    examples: SCAN_EXAMPLES,
    async run(name, args, signal) {
      switch (name) {
        case 'scan_look': return look(args, signal);
        case 'scan_zones': return zones();
        case 'scan_detect': return detect(args, signal);
        case 'scan_candidates': return candidates(args);
        case 'scan_preview': return preview(args);
        case 'scan_reject': return reject(args);
        case 'scan_propose_accept': return proposeAccept(args);
        case 'scan_deviation': return deviation(args);
        default: throw new ScanToolError(`No tool „${name}”.`);
      }
    },
  };
}
