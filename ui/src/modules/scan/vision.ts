/**
 * Vision hints (docs/plan-scan-to-bim.md, Vision, stage S5): pictures of one candidate and its surroundings drawn here from the
 * scanned points round it (the engine's `scan.candidatePoints`: thinned, coloured, never the whole cloud), shown to a local
 * multimodal model through Ollama (the assistant's connection, the model chosen as its vision model), which answers with a label
 * from a closed list, a confidence and a short reason. The label is a HINT: shown beside the candidate, readable by the assistant,
 * and at most a suggestion (untick it, make the opening a window) that the person confirms by a click. Nothing here ticks,
 * unticks, changes a kind or accepts anything by itself; a size the model writes is never read.
 *
 * Off without a vision model: no model chosen, nothing is asked and nothing is sent. Nothing leaves the computer: the points come
 * from the local engine, the pictures are drawn here, and Ollama is reached only on this computer (ollama.ts).
 *
 * The pictures are drawn on the CPU (a perspective camera and a depth buffer, each point a small square), not in a WebGL
 * context: a browser keeps only a few contexts, and opening one more could take the 3D view's. Pure, so it is tested as is.
 */

import type { OllamaTransport } from '../../assistant/ollama';
import { decodeFloat32 } from './scan';
import { kindOf, setOpeningKind, useDetect, type Candidate, type CandidateKind, type OpeningKind } from './detect';

/** What the model may call a candidate: a closed list; anything else is refused. */
export const VISION_LABELS = [
  'door', 'window', 'cupboard', 'radiator', 'fireplace', 'column', 'pilaster', 'stair', 'pipe', 'duct', 'furniture', 'equipment', 'other', 'unknown',
] as const;
export type VisionLabel = (typeof VISION_LABELS)[number];

/** Words a model may write for a label of the list. */
const ALIASES: Record<string, VisionLabel> = {
  wardrobe: 'cupboard', closet: 'cupboard', cabinet: 'cupboard', 'cupboard/wardrobe': 'cupboard', 'built-in cupboard': 'cupboard',
  doorway: 'door', 'french window': 'window', pillar: 'column', post: 'column', staircase: 'stair', stairs: 'stair', steps: 'stair',
  heater: 'radiator', chimney: 'fireplace', hearth: 'fireplace', fixture: 'equipment', appliance: 'equipment', 'air duct': 'duct',
};

/** A label as the interface writes it (a phrase of the interface, translated). */
export const LABEL_TEXT: Record<VisionLabel, string> = {
  door: 'Door', window: 'Window', cupboard: 'Cupboard or wardrobe', radiator: 'Radiator', fireplace: 'Fireplace', column: 'Column',
  pilaster: 'Pilaster', stair: 'Stair', pipe: 'Pipe', duct: 'Duct', furniture: 'Furniture', equipment: 'Equipment', other: 'Other', unknown: 'Unknown',
};

/** The model's hint for one candidate, as kept beside it (never in the model). */
export interface VisionHint {
  label: VisionLabel;
  /** The model's own confidence, 0–1 (its word, not a measure). */
  confidence: number;
  /** Its reason, one short line, shown as it wrote it. */
  reason: string;
  /** The model that looked. */
  model: string;
  /** The pictures it was shown. */
  views: number;
}

/** The candidates one look takes at most (the assistant's scan_look, the panel's button). */
export const MAX_LOOK = 4;
/** The hints kept at most (the oldest go first). */
export const MAX_HINTS = 200;
/** A picture's side, in pixels. */
export const IMAGE_SIZE = 512;
/** The points asked round a candidate, and the margin of its surroundings (m). */
export const LOOK_POINTS = 60_000;
export const LOOK_MARGIN = 0.6;
/** Under this confidence a hint suggests nothing. */
export const SUGGEST_FROM = 0.6;
/** Fewer points than this round a candidate: nothing to look at. */
const MIN_POINTS = 200;

class VisionError extends Error {}

// ─── The points round a candidate ───────────────────────────────────────────

/** `scan.candidatePoints` as the engine sends it. */
export interface CandidatePointsDto {
  candidate: string; kind: CandidateKind;
  box: number[]; zone: number[]; margin: number; facing: number[] | null; origin: number[];
  count: number; total: number; positions: string; colours: string; coloured: boolean; notes: string[];
}

/** A base64 string of bytes. */
export function decodeBytes(b64: string): Uint8Array {
  const bin = atob(b64.replace(/\s+/g, ''));
  const out = new Uint8Array(bin.length);
  for (let i = 0; i < bin.length; i++) out[i] = bin.charCodeAt(i);
  return out;
}

// ─── Framing ────────────────────────────────────────────────────────────────

type V3 = [number, number, number];

/** A camera for one picture: where it stands, what it looks at, its vertical field of view (°). */
export interface View { name: 'front' | 'oblique' | 'above'; eye: V3; target: V3; up: V3; fov: number }

const FOV = 50;
const add = (a: V3, b: V3, k = 1): V3 => [a[0] + b[0] * k, a[1] + b[1] * k, a[2] + b[2] * k];
const sub = (a: V3, b: V3): V3 => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];
const dot = (a: V3, b: V3) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
const cross = (a: V3, b: V3): V3 => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const norm = (a: V3): V3 => { const l = Math.hypot(a[0], a[1], a[2]) || 1; return [a[0] / l, a[1] / l, a[2] / l]; };

/**
 * The pictures of a candidate: a wall or an opening straight on from the room (its face filling the picture with some of the wall
 * round it) and at an angle; anything else at an angle from two sides; a slab from above at a slant. Each camera far enough for
 * the candidate's box and `context` metres round it to fit its field of view.
 */
export function viewsFor(box: readonly number[], facing: readonly number[] | null, kind: CandidateKind, context = 0.4): View[] {
  const [x0, y0, z0, x1, y1, z1] = box as [number, number, number, number, number, number];
  const target: V3 = [(x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2];
  const size: V3 = [x1 - x0 + 2 * context, y1 - y0 + 2 * context, z1 - z0 + 2 * context];
  const half = Math.tan((FOV / 2) * Math.PI / 180);
  const up: V3 = [0, 0, 1];
  // The sphere round the box: a camera at radius / sin(fov / 2) sees it whole from any side.
  const radius = Math.hypot(size[0], size[1], size[2]) / 2;
  const far = radius / Math.sin((FOV / 2) * Math.PI / 180);
  const from = (az: number, el: number, d: number): V3 => add(target, [Math.cos(el) * Math.cos(az), Math.cos(el) * Math.sin(az), Math.sin(el)], d);
  if (facing && facing.length >= 2 && Math.hypot(facing[0]!, facing[1]!) > 1e-9) {
    const f = norm([facing[0]!, facing[1]!, 0]);
    // Straight on: the width along the wall and the height fit (the depth through it does not matter).
    const along = Math.abs(f[1]) * size[0] + Math.abs(f[0]) * size[1];
    const d = Math.max(along, size[2]) / 2 / half + Math.min(size[0], size[1]) / 2;
    const az = Math.atan2(f[1], f[0]);
    return [
      { name: 'front', eye: add(target, f, d), target, up, fov: FOV },
      { name: 'oblique', eye: from(az + 0.6, 0.35, far), target, up, fov: FOV },
    ];
  }
  if (kind === 'slab') return [{ name: 'above', eye: from(-Math.PI * 0.75, 0.9, far), target, up, fov: FOV }];
  return [
    { name: 'oblique', eye: from(-Math.PI * 0.75, 0.45, far), target, up, fov: FOV },
    { name: 'oblique', eye: from(-Math.PI * 0.25, 0.3, far), target, up, fov: FOV },
  ];
}

// ─── Drawing ────────────────────────────────────────────────────────────────

/** Where a world point falls in a picture of `w` × `h`: its pixel and its depth; null behind the camera. */
export function project(view: View, p: V3, w: number, h: number): { x: number; y: number; depth: number } | null {
  const fwd = norm(sub(view.target, view.eye));
  const right = norm(cross(fwd, view.up));
  const up = cross(right, fwd);
  const v = sub(p, view.eye);
  const depth = dot(v, fwd);
  if (depth <= 0.05) return null;
  const f = 1 / Math.tan((view.fov / 2) * Math.PI / 180);
  const sx = (dot(v, right) / depth) * f, sy = (dot(v, up) / depth) * f;
  // The vertical field of view spans h; the horizontal is h's scale too (square pixels).
  return { x: w / 2 + sx * h / 2, y: h / 2 - sy * h / 2, depth };
}

const BACKGROUND: V3 = [236, 236, 232];
const OUTLINE: V3 = [230, 0, 160];

/**
 * A picture of the points (x y z relative to `origin`, r g b each) seen by `view`: each point a square of a few pixels, the
 * nearest kept (a depth buffer), its colour as scanned (grey shaded by depth when the cloud has none), farther points a little
 * darker so the shapes read; the candidate's box outlined in magenta. RGBA, `size` × `size`.
 */
export function rasterize(pos: Float32Array, rgb: Uint8Array, origin: readonly number[], view: View, coloured: boolean, box: readonly number[] | null, size = IMAGE_SIZE): Uint8ClampedArray {
  const w = size, h = size;
  const px = new Uint8ClampedArray(w * h * 4);
  for (let i = 0; i < w * h; i++) { px[4 * i] = BACKGROUND[0]; px[4 * i + 1] = BACKGROUND[1]; px[4 * i + 2] = BACKGROUND[2]; px[4 * i + 3] = 255; }
  const depthBuf = new Float32Array(w * h).fill(Infinity);
  const n = Math.floor(pos.length / 3);
  if (n > 0) {
    const fwd = norm(sub(view.target, view.eye));
    const right = norm(cross(fwd, view.up));
    const up = cross(right, fwd);
    const f = 1 / Math.tan((view.fov / 2) * Math.PI / 180);
    const e = sub(view.eye, [origin[0] ?? 0, origin[1] ?? 0, origin[2] ?? 0]);
    // The points' spacing, from the box they fill: how large a square each one needs to close the surface.
    const lo: V3 = [Infinity, Infinity, Infinity];
    const hi: V3 = [-Infinity, -Infinity, -Infinity];
    for (let i = 0; i < n; i++) for (let k = 0; k < 3; k++) { const v = pos[3 * i + k]!; if (v < lo[k]!) lo[k] = v; if (v > hi[k]!) hi[k] = v; }
    const ext = sub(hi, lo);
    const area = 2 * (ext[0] * ext[1] + ext[1] * ext[2] + ext[0] * ext[2]) || 1;
    const spacing = Math.sqrt(area / n);
    const depths = new Float32Array(n);
    let dMin = Infinity, dMax = -Infinity;
    for (let i = 0; i < n; i++) {
      const v: V3 = [pos[3 * i]! - e[0], pos[3 * i + 1]! - e[1], pos[3 * i + 2]! - e[2]];
      const d = dot(v, fwd);
      depths[i] = d;
      if (d > 0.05) { if (d < dMin) dMin = d; if (d > dMax) dMax = d; }
    }
    const span = Math.max(1e-6, dMax - dMin);
    for (let i = 0; i < n; i++) {
      const d = depths[i]!;
      if (!(d > 0.05)) continue;
      const v: V3 = [pos[3 * i]! - e[0], pos[3 * i + 1]! - e[1], pos[3 * i + 2]! - e[2]];
      const cx = w / 2 + (dot(v, right) / d) * f * h / 2;
      const cy = h / 2 - (dot(v, up) / d) * f * h / 2;
      const r = Math.max(1, Math.min(5, Math.round((spacing * f * h / 2) / d * 1.2)));
      const shade = 1 - 0.35 * (d - dMin) / span;
      let cr: number, cg: number, cb: number;
      if (coloured) { cr = rgb[3 * i] ?? 160; cg = rgb[3 * i + 1] ?? 160; cb = rgb[3 * i + 2] ?? 160; } else { cr = cg = cb = 150; }
      cr *= shade; cg *= shade; cb *= shade;
      const xa = Math.max(0, Math.floor(cx - r / 2)), xb = Math.min(w - 1, Math.floor(cx + r / 2));
      const ya = Math.max(0, Math.floor(cy - r / 2)), yb = Math.min(h - 1, Math.floor(cy + r / 2));
      for (let y = ya; y <= yb; y++) for (let x = xa; x <= xb; x++) {
        const k = y * w + x;
        if (d >= depthBuf[k]!) continue;
        depthBuf[k] = d;
        px[4 * k] = cr; px[4 * k + 1] = cg; px[4 * k + 2] = cb;
      }
    }
  }
  if (box && box.length === 6) {
    const [x0, y0, z0, x1, y1, z1] = box as [number, number, number, number, number, number];
    const c: V3[] = [[x0, y0, z0], [x1, y0, z0], [x1, y1, z0], [x0, y1, z0], [x0, y0, z1], [x1, y0, z1], [x1, y1, z1], [x0, y1, z1]];
    const edges = [[0, 1], [1, 2], [2, 3], [3, 0], [4, 5], [5, 6], [6, 7], [7, 4], [0, 4], [1, 5], [2, 6], [3, 7]];
    for (const [a, b] of edges) {
      const pa = project(view, c[a!]!, w, h), pb = project(view, c[b!]!, w, h);
      if (!pa || !pb) continue;
      const steps = Math.ceil(Math.max(Math.abs(pb.x - pa.x), Math.abs(pb.y - pa.y), 1));
      for (let s = 0; s <= steps; s++) {
        const x = Math.round(pa.x + (pb.x - pa.x) * s / steps), y = Math.round(pa.y + (pb.y - pa.y) * s / steps);
        if (x < 0 || y < 0 || x >= w || y >= h) continue;
        const k = y * w + x;
        px[4 * k] = OUTLINE[0]; px[4 * k + 1] = OUTLINE[1]; px[4 * k + 2] = OUTLINE[2];
      }
    }
  }
  return px;
}

// ─── Asking the model ───────────────────────────────────────────────────────

/** The answer's shape, given to Ollama as its `format` (structured output); the answer is checked all the same. */
export const ANSWER_SCHEMA = {
  type: 'object',
  properties: {
    label: { type: 'string', enum: [...VISION_LABELS] },
    confidence: { type: 'number' },
    reason: { type: 'string' },
  },
  required: ['label', 'confidence', 'reason'],
} as const;

const r2 = (v: number | null | undefined) => (v == null || !Number.isFinite(v) ? null : Math.round(v * 100) / 100);

/** The candidate's measured values the model is told (the engine's, in metres), never asked of it. */
export function measuredFacts(c: Candidate): Record<string, number | string | boolean | null> {
  const o: Record<string, number | string | boolean | null> = { kind_found: c.kind };
  if (c.kind === 'door' || c.kind === 'window' || c.kind === 'opening') {
    o.width_m = r2(c.width); o.height_m = r2(c.height); o.sill_above_floor_m = r2(c.sill);
    o.frame_or_leaf_scanned = !!c.frame || (c.leafCover ?? 0) > 0.3;
  } else if (c.kind === 'wall') { o.length_m = r2(c.length); o.height_m = r2(c.height); o.thickness_m = r2(c.thickness ?? null); }
  else if (c.kind === 'column') { o.shape = c.shape ?? null; o.width_m = r2(c.diameter ?? c.width); o.height_m = r2(c.height); }
  else if (c.kind === 'pipe') { o.diameter_m = r2(c.diameter); o.length_m = r2(c.length); o.vertical = !!c.vertical; }
  else if (c.kind === 'stair') { o.risers = c.risers ?? null; o.riser_height_m = r2(c.riserHeight); o.width_m = r2(c.width); }
  else if (c.kind === 'slab') { o.area_m2 = r2(c.area); }
  else { o.length_m = r2(c.length ?? c.run); o.width_m = r2(c.width); }
  return o;
}

const VIEW_WORDS: Record<View['name'], string> = {
  front: 'straight on, from the room', oblique: 'at an angle, with its surroundings', above: 'from above, at a slant',
};

/** What the vision model is told: the pictures, what was measured, the closed list, the answer's form. */
export function visionPrompt(c: Candidate, views: readonly View[]): { system: string; user: string } {
  const system = `You look at pictures rendered from a 3D laser scan (a point cloud: coloured dots; a pale background where nothing was scanned) of one object found in a building. The object is outlined by a magenta box. Say what it most likely is, choosing ONE label from this list only: ${VISION_LABELS.join(', ')}. "cupboard" covers cupboards and wardrobes; "unknown" when the pictures do not show enough. Answer with JSON only, no other text: {"label": one of the list, "confidence": a number from 0 to 1, "reason": one short sentence about what you see}. Do not give sizes: they are measured already.`;
  const user = `${views.length} picture(s): ${views.map((v, i) => `${i + 1}. ${VIEW_WORDS[v.name]}`).join('; ')}. What the scan measured: ${JSON.stringify(measuredFacts(c))}. Which label?`;
  return { system, user };
}

/** A label as a model writes it ("Wardrobe", "a door."), in the list or null. */
export function normalLabel(raw: unknown): VisionLabel | null {
  if (typeof raw !== 'string') return null;
  const s = raw.toLowerCase().trim().replace(/^(a|an|the)\s+/, '').replace(/[.!"'`]+$/g, '').trim();
  if ((VISION_LABELS as readonly string[]).includes(s)) return s as VisionLabel;
  if (ALIASES[s]) return ALIASES[s]!;
  const single = s.replace(/s$/, '');
  if ((VISION_LABELS as readonly string[]).includes(single)) return single as VisionLabel;
  return ALIASES[single] ?? null;
}

/**
 * The model's answer checked: the first JSON object in it (code fences and thinking left out), its label one of the list (a few
 * plain synonyms taken, anything else refused), its confidence 0–1 (a percentage read as such, anything else 0), its reason one
 * short line. Any other field (a size, a type) is dropped unread.
 */
export function parseVisionAnswer(text: string): { ok: true; label: VisionLabel; confidence: number; reason: string } | { ok: false; error: string } {
  if (typeof text !== 'string' || !text.trim()) return { ok: false, error: 'The model gave no answer.' };
  const clean = text.replace(/<think>[\s\S]*?<\/think>/gi, '').replace(/```(?:json)?/gi, '');
  let obj: Record<string, unknown> | null = null;
  for (let i = clean.indexOf('{'); i >= 0 && !obj; i = clean.indexOf('{', i + 1)) {
    let depth = 0, inStr = false, esc = false;
    for (let j = i; j < clean.length; j++) {
      const ch = clean[j];
      if (inStr) { if (esc) esc = false; else if (ch === '\\') esc = true; else if (ch === '"') inStr = false; continue; }
      if (ch === '"') inStr = true;
      else if (ch === '{') depth++;
      else if (ch === '}' && --depth === 0) {
        try { const v = JSON.parse(clean.slice(i, j + 1)); if (v && typeof v === 'object' && !Array.isArray(v)) obj = v as Record<string, unknown>; } catch { /* not JSON: the next brace */ }
        break;
      }
    }
  }
  if (!obj) return { ok: false, error: 'The model did not answer in JSON.' };
  const label = normalLabel(obj.label);
  if (!label) return { ok: false, error: `„${String(obj.label ?? '')}” is not one of the labels.` };
  let conf = typeof obj.confidence === 'number' ? obj.confidence : typeof obj.confidence === 'string' ? Number(obj.confidence.replace('%', '').trim()) : NaN;
  if (Number.isFinite(conf) && conf > 1 && conf <= 100) conf /= 100;
  const confidence = Number.isFinite(conf) && conf >= 0 && conf <= 1 ? Math.round(conf * 100) / 100 : 0;
  const reason = typeof obj.reason === 'string' ? obj.reason.replace(/\s+/g, ' ').trim().slice(0, 160) : '';
  return { ok: true, label, confidence, reason };
}

// ─── What a hint may suggest (never does) ───────────────────────────────────

/** What a hint suggests the person do: untick the candidate, or make an opening another kind. Never done here. */
export type Suggestion = { action: 'untick' } | { action: 'kind'; kind: OpeningKind };

/** Labels that are no opening through a wall: a recess or a thing standing in front of it. */
const NOT_AN_OPENING: readonly VisionLabel[] = ['cupboard', 'radiator', 'fireplace', 'furniture', 'equipment', 'pipe', 'duct', 'column', 'pilaster', 'stair'];
/** Labels that are no structural element of the kind found. */
const NOT_STRUCTURE: readonly VisionLabel[] = ['cupboard', 'radiator', 'fireplace', 'furniture', 'equipment'];

/**
 * Whether a hint agrees with what the candidate is to be made as, and what it suggests when it does not and is sure enough
 * (`SUGGEST_FROM`): an opening it calls a door or a window made that kind; anything it calls furniture, a cupboard, a fireplace
 * or another thing than the kind found unticked. Unknown and other suggest nothing.
 */
export function hintVerdict(c: Candidate, kindOver: Record<string, OpeningKind>, hint: Pick<VisionHint, 'label' | 'confidence'>): { agrees: boolean; suggestion: Suggestion | null } {
  const kind = kindOf(c, kindOver);
  const label = hint.label;
  if (label === 'unknown' || label === 'other') return { agrees: false, suggestion: null };
  const sure = hint.confidence >= SUGGEST_FROM;
  if (kind === 'door' || kind === 'window' || kind === 'opening') {
    if (label === kind) return { agrees: true, suggestion: null };
    if (label === 'door' || label === 'window') return { agrees: false, suggestion: sure ? { action: 'kind', kind: label } : null };
    return { agrees: false, suggestion: sure && NOT_AN_OPENING.includes(label) ? { action: 'untick' } : null };
  }
  const same: Partial<Record<CandidateKind, readonly VisionLabel[]>> = {
    column: ['column'], stair: ['stair'], ramp: ['stair'], pipe: ['pipe'], duct: ['duct', 'pipe'], beam: [], wall: [], slab: [],
  };
  if (same[kind]?.includes(label)) return { agrees: true, suggestion: null };
  const wrong = kind === 'column' ? [...NOT_STRUCTURE, 'pilaster', 'pipe'] as VisionLabel[]
    : kind === 'pipe' || kind === 'duct' ? [...NOT_STRUCTURE, 'column'] as VisionLabel[]
    : kind === 'wall' ? ['cupboard', 'furniture', 'equipment'] as VisionLabel[]
    : NOT_STRUCTURE;
  return { agrees: false, suggestion: sure && wrong.includes(label) ? { action: 'untick' } : null };
}

/** The hint as the chip beside the candidate shows it: "fireplace 0.70". */
export const hintFigure = (h: Pick<VisionHint, 'confidence'>) => h.confidence.toFixed(2);

// ─── Looking ────────────────────────────────────────────────────────────────

/** What a look needs: the engine's queries, a PNG encoder, the chat with the vision model, the model chosen. */
export interface VisionDeps {
  ask: <T>(name: string, args: Record<string, unknown>) => Promise<T>;
  /** RGBA pixels as a PNG, base64 (no `data:` prefix). */
  png: (rgba: Uint8ClampedArray, w: number, h: number) => Promise<string> | string;
  /** One question with pictures to the model: its answer's text. */
  chat: (model: string, system: string, user: string, images: string[], signal?: AbortSignal) => Promise<string>;
  /** The vision model chosen, else null (vision hints off). */
  model: string | null;
  /** Whether the model says it sees pictures (Ollama's capabilities); null when unknown. */
  capable: (model: string) => Promise<boolean | null>;
}

/** The chat with a vision model over the assistant's Ollama connection: one call, not streamed, temperature 0, the answer's shape given. */
export function ollamaVisionChat(t: OllamaTransport, url: string): VisionDeps['chat'] {
  return async (model, system, user, images) => {
    const r = await t.json(url, '/api/chat', {
      model, stream: false, format: ANSWER_SCHEMA, options: { temperature: 0 },
      messages: [{ role: 'system', content: system }, { role: 'user', content: user, images }],
    }) as { message?: { content?: string } };
    return r?.message?.content ?? '';
  };
}

/** Why a look cannot start, said to the person (or the assistant): no model, or one that does not see. */
export async function visionReady(deps: Pick<VisionDeps, 'model' | 'capable'>): Promise<string | null> {
  if (!deps.model) return 'No vision model is chosen: choose one in the assistant\'s settings (Vision model). Vision hints are off without one.';
  const can = await deps.capable(deps.model);
  if (can !== true) return `${deps.model} does not say it can see pictures: choose a vision model (one Ollama lists with the vision capability) in the assistant's settings.`;
  return null;
}

export interface LookResult { hints: Record<string, VisionHint>; errors: Record<string, string>; pictures: Record<string, string[]> }

/**
 * Looks at candidates (at most `MAX_LOOK`): for each, its points asked of the engine, its pictures drawn, the model asked, the
 * answer checked. Returns the hints and the errors; stores nothing and changes nothing (`keepHints` stores them beside the list).
 * Refuses before anything is asked or sent when no vision model is chosen or the model does not see.
 */
export async function lookAt(deps: VisionDeps, candidates: readonly Candidate[], signal?: AbortSignal): Promise<LookResult> {
  const why = await visionReady(deps);
  if (why) throw new VisionError(why);
  const model = deps.model!;
  const out: LookResult = { hints: {}, errors: {}, pictures: {} };
  for (const c of candidates.slice(0, MAX_LOOK)) {
    if (signal?.aborted) break;
    try {
      const pts = await deps.ask<CandidatePointsDto>('scan.candidatePoints', { candidate: c.id, margin: LOOK_MARGIN, max: LOOK_POINTS });
      if (!pts || pts.count < MIN_POINTS) { out.errors[c.id] = 'Too few scanned points round it to make a picture.'; continue; }
      const pos = decodeFloat32(pts.positions);
      const rgb = decodeBytes(pts.colours);
      const views = viewsFor(pts.box, pts.facing, c.kind);
      const images: string[] = [];
      for (const v of views) images.push(await deps.png(rasterize(pos, rgb, pts.origin, v, pts.coloured, pts.box), IMAGE_SIZE, IMAGE_SIZE));
      out.pictures[c.id] = images;
      const { system, user } = visionPrompt(c, views);
      const answer = parseVisionAnswer(await deps.chat(model, system, user, images, signal));
      if (!answer.ok) { out.errors[c.id] = answer.error; continue; }
      out.hints[c.id] = { label: answer.label, confidence: answer.confidence, reason: answer.reason, model, views: views.length };
    } catch (e) {
      if (signal?.aborted) break;
      out.errors[c.id] = e instanceof Error ? e.message : String(e);
    }
  }
  return out;
}

/** Hints kept beside the list (the panel's chips, the assistant's rows), at most `MAX_HINTS`, the newest kept. Ticks and kinds untouched. */
export function keepHints(hints: Record<string, VisionHint>): void {
  useDetect.setState((s) => {
    const all = { ...s.hints, ...hints };
    const ids = Object.keys(all);
    for (const id of ids.slice(0, Math.max(0, ids.length - MAX_HINTS))) delete all[id];
    return { hints: all };
  });
}

/**
 * The person's click on a hint's suggestion: the only way one takes effect. `confirmed` must be true (a click, never the model);
 * an untick unticks, a kind sets the opening's kind as the kind select would. Returns whether anything changed.
 */
export function applySuggestion(id: string, s: Suggestion, confirmed: boolean): boolean {
  if (confirmed !== true) return false;
  const st = useDetect.getState();
  if (!st.candidates.some((c) => c.id === id)) return false;
  if (s.action === 'untick') { useDetect.setState({ ticked: { ...st.ticked, [id]: false } }); return true; }
  setOpeningKind(id, s.kind);
  return true;
}

export { VisionError };
