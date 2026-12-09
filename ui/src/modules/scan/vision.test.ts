import { beforeEach, describe, expect, it } from 'vitest';
import type { ModelState } from '../../engine/model';
import { fetchTransport, visionCapable } from '../../assistant/ollama';
import { toolDefsFor } from '../../assistant/tools';
import { scanToolSet, SCAN_LOOK_DEF, SCAN_TOOL_DEFS, type ScanEnv } from './assistant';
import { SCAN_PROMPT, SCAN_VISION_PROMPT } from './assistantPrompt';
import { loadDetection, useDetect, type Candidate, type DetectResult } from './detect';
import {
  applySuggestion, hintVerdict, keepHints, lookAt, MAX_HINTS, MAX_LOOK, normalLabel, ollamaVisionChat, parseVisionAnswer, project, rasterize,
  viewsFor, VISION_LABELS, visionPrompt, type CandidatePointsDto, type VisionDeps, type VisionHint,
} from './vision';

// ─── A room's candidates and the points round them ──────────────────────────

const fit = { points: 900, mean: 0.004, p95: 0.01, verdict: 'ok' as const };
const opening = (id: string, kind: 'door' | 'window' | 'opening', over: Partial<Candidate> = {}): Candidate =>
  ({ id, kind, confidence: 0.7, deviation: fit, storey: 's0', notes: [], wall: 'w1', host: null, width: 0.9, height: 1.1, sill: 0, frame: null, ...over });
const detection = (): DetectResult => ({
  candidates: [
    { id: 'w1', kind: 'wall', confidence: 0.9, deviation: fit, storey: 's0', notes: [], start: [0, 0], end: [4, 0], length: 4, thickness: 0.2, single: false, base: 0, height: 2.7 },
    opening('o1', 'opening'), opening('d1', 'door', { height: 2.1, frame: { fromInterior: 0.05, fromAxis: 0.05 } }), opening('o2', 'opening', { sill: 0.9 }),
    opening('o3', 'opening'), opening('o4', 'opening'), opening('o5', 'opening'),
    { id: 'c1', kind: 'column', confidence: 0.8, deviation: fit, storey: 's0', notes: [], shape: 'rectangular', width: 0.4, depth: 0.12, at: [1, 1], base: 0, top: 2.7, height: 2.7 },
  ],
  levels: [], proposedStoreys: [], mainDirection: 0, planes: 6, points: 100000, notes: [], seconds: 1,
});

/** A base64 of bytes, as the engine sends them. */
const b64 = (bytes: Uint8Array) => { let s = ''; for (const b of bytes) s += String.fromCharCode(b); return btoa(s); };

/** A wall face at y = 0 (x 0–2, z 0–2.4), grey, with a red patch (a fireplace's opening) at floor level; the room at y > 0. */
function facePoints(candidate: string): CandidatePointsDto {
  const pos: number[] = [], rgb: number[] = [];
  for (let x = 0; x <= 2; x += 0.02) for (let z = 0; z <= 2.4; z += 0.02) {
    pos.push(x, 0, z);
    const red = x > 0.6 && x < 1.4 && z < 0.9;
    rgb.push(red ? 200 : 128, red ? 40 : 128, red ? 30 : 128);
  }
  const f = new Float32Array(pos);
  return {
    candidate, kind: 'opening', box: [0.6, -0.1, 0, 1.4, 0.1, 0.9], zone: [0, -0.7, -0.6, 2, 0.7, 1.5], margin: 0.6, facing: [0, 1, 0], origin: [0, 0, 0],
    count: f.length / 3, total: f.length / 3, positions: b64(new Uint8Array(f.buffer)), colours: b64(new Uint8Array(rgb)), coloured: true, notes: [],
  };
}

interface Fake extends VisionDeps { asked: string[]; chats: { model: string; system: string; user: string; images: string[] }[] }

function fakeDeps(answer: string | ((id: string) => string), over: Partial<VisionDeps> = {}): Fake {
  const d: Fake = {
    asked: [], chats: [],
    async ask<T>(name: string, args: Record<string, unknown>): Promise<T> {
      d.asked.push(name);
      if (name === 'scan.candidatePoints') return facePoints(String(args.candidate)) as T;
      throw new Error(`No query ${name}`);
    },
    png: (rgba, w, h) => `png:${w}x${h}:${rgba.length}`,
    async chat(model, system, user, images) {
      d.chats.push({ model, system, user, images });
      const m = /"kind_found":"(\w+)"/.exec(user);
      return typeof answer === 'function' ? answer(m?.[1] ?? '') : answer;
    },
    model: 'gemma3:12b',
    capable: async () => true,
    ...over,
  };
  return d;
}

beforeEach(() => { loadDetection(detection()); });

// ─── Framing and drawing ────────────────────────────────────────────────────

describe('pictures of a candidate', () => {
  const box = [0.6, -0.1, 0, 1.4, 0.1, 0.9];

  it('faces an opening straight on from the room, and sees its whole box from both cameras', () => {
    const views = viewsFor(box, [0, 1, 0], 'opening');
    expect(views.map((v) => v.name)).toEqual(['front', 'oblique']);
    const front = views[0]!;
    expect(front.eye[1]).toBeGreaterThan(0.5); // in the room
    expect(front.eye[0]).toBeCloseTo(1, 6);
    expect(front.eye[2]).toBeCloseTo(0.45, 6);
    for (const v of views) {
      for (const x of [box[0]!, box[3]!]) for (const y of [box[1]!, box[4]!]) for (const z of [box[2]!, box[5]!]) {
        const p = project(v, [x, y, z], 512, 512)!;
        expect(p).not.toBeNull();
        expect(p.x).toBeGreaterThanOrEqual(0); expect(p.x).toBeLessThanOrEqual(512);
        expect(p.y).toBeGreaterThanOrEqual(0); expect(p.y).toBeLessThanOrEqual(512);
      }
    }
  });

  it('looks at a column from two sides at an angle, at a slab from above', () => {
    const col = viewsFor([0.8, 0.94, 0, 1.2, 1.06, 2.7], null, 'column');
    expect(col).toHaveLength(2);
    expect(col.every((v) => v.name === 'oblique' && v.eye[2] > 1.35)).toBe(true);
    expect(viewsFor([0, 0, -0.2, 8, 6, 0], null, 'slab').map((v) => v.name)).toEqual(['above']);
  });

  it('projects the target to the middle and drops what is behind the camera', () => {
    const v = viewsFor(box, [0, 1, 0], 'opening')[0]!;
    const mid = project(v, v.target, 512, 512)!;
    expect(mid.x).toBeCloseTo(256, 6);
    expect(mid.y).toBeCloseTo(256, 6);
    expect(project(v, [1, 20, 0.45], 512, 512)).toBeNull();
  });

  it('draws the points in their colours, the nearest in front, the candidate outlined in magenta', () => {
    const dto = facePoints('o1');
    const pos = new Float32Array(Uint8Array.from(atob(dto.positions), (c) => c.charCodeAt(0)).buffer);
    const rgb = Uint8Array.from(atob(dto.colours), (c) => c.charCodeAt(0));
    const v = viewsFor(dto.box, dto.facing, 'opening')[0]!;
    const px = rasterize(pos, rgb, dto.origin, v, true, dto.box, 128);
    expect(px.length).toBe(128 * 128 * 4);
    const at = (x: number, y: number) => [px[4 * (y * 128 + x)], px[4 * (y * 128 + x) + 1], px[4 * (y * 128 + x) + 2]];
    // The middle of the picture is the red patch (shaded a little by depth).
    const [r, g] = at(64, 70);
    expect(r).toBeGreaterThan(140); expect(g).toBeLessThan(60);
    // Some pixels carry the outline's magenta.
    let magenta = 0;
    for (let i = 0; i < 128 * 128; i++) if (px[4 * i] === 230 && px[4 * i + 1] === 0 && px[4 * i + 2] === 160) magenta++;
    expect(magenta).toBeGreaterThan(50);
    // A grey point nearer the camera hides a red one behind it.
    const two = new Float32Array([1, 0, 0.45, 1, 0.3, 0.45]);
    const cols = new Uint8Array([250, 0, 0, 90, 90, 90]);
    const one = rasterize(two, cols, [0, 0, 0], v, true, null, 64);
    expect(one[4 * (32 * 64 + 32)]).toBeLessThan(100);
    // A cloud without colours is grey.
    const grey = rasterize(pos, rgb, dto.origin, v, false, null, 64);
    expect(grey[4 * (32 * 64 + 32)]).toBe(grey[4 * (32 * 64 + 32) + 1]);
  });
});

// ─── The prompt and the answer ──────────────────────────────────────────────

describe('the question and the answer', () => {
  it('tells the model the measured values, the closed list and the answer\'s form, and asks no size', () => {
    const c = useDetect.getState().candidates.find((x) => x.id === 'o2')!;
    const { system, user } = visionPrompt(c, viewsFor([0, 0, 0, 1, 0.2, 1], [0, 1, 0], 'opening'));
    for (const l of VISION_LABELS) expect(system).toContain(l);
    expect(system).toMatch(/JSON only/);
    expect(system).toMatch(/Do not give sizes/);
    expect(user).toContain('"width_m":0.9');
    expect(user).toContain('"sill_above_floor_m":0.9');
    expect(user).toMatch(/straight on, from the room/);
  });

  it('reads a JSON answer, fenced, after thinking or within prose', () => {
    expect(parseVisionAnswer('{"label":"fireplace","confidence":0.72,"reason":"A dark recess at floor level with a hearth."}'))
      .toEqual({ ok: true, label: 'fireplace', confidence: 0.72, reason: 'A dark recess at floor level with a hearth.' });
    expect(parseVisionAnswer('```json\n{"label": "Door", "confidence": "85%", "reason": "a frame {and} leaf"}\n```')).toMatchObject({ ok: true, label: 'door', confidence: 0.85, reason: 'a frame {and} leaf' });
    expect(parseVisionAnswer('<think>{"label":"pipe"}</think>Sure! Here: {"label":"Wardrobe","confidence":0.6,"reason":"doors"} ok')).toMatchObject({ ok: true, label: 'cupboard' });
    expect(parseVisionAnswer('{"label":"a radiator.","confidence":64,"reason":"fins"}')).toMatchObject({ ok: true, label: 'radiator', confidence: 0.64 });
  });

  it('refuses garbage and labels outside the list, and never reads a number but the confidence', () => {
    expect(parseVisionAnswer('')).toMatchObject({ ok: false });
    expect(parseVisionAnswer('I think it is a door.')).toMatchObject({ ok: false });
    expect(parseVisionAnswer('{label: door}')).toMatchObject({ ok: false });
    expect(parseVisionAnswer('{"label":"sofa","confidence":0.9,"reason":"cushions"}')).toMatchObject({ ok: false, error: expect.stringContaining('sofa') });
    expect(parseVisionAnswer('{"label":"door; DROP","confidence":0.9}')).toMatchObject({ ok: false });
    expect(parseVisionAnswer('{"label":["door"],"confidence":0.9}')).toMatchObject({ ok: false });
    // A confidence out of range is 0; sizes and other fields are dropped unread; the reason is one short line.
    const r = parseVisionAnswer(`{"label":"window","confidence":250,"width":2.4,"type":"Window 2400","reason":"${'glass '.repeat(60)}\\nsecond line"}`);
    expect(r).toMatchObject({ ok: true, label: 'window', confidence: 0 });
    if (r.ok) { expect(Object.keys(r).sort()).toEqual(['confidence', 'label', 'ok', 'reason']); expect(r.reason.length).toBeLessThanOrEqual(160); expect(r.reason).not.toContain('\n'); }
    expect(parseVisionAnswer('{"label":"door","confidence":-0.4,"reason":""}')).toMatchObject({ ok: true, confidence: 0 });
    expect(normalLabel('Pillars')).toBe('column');
    expect(normalLabel('bookshelf')).toBeNull();
  });
});

// ─── Hints: suggestions only, never applied alone ───────────────────────────

describe('a hint', () => {
  const cand = (id: string) => useDetect.getState().candidates.find((c) => c.id === id)!;
  const h = (label: VisionHint['label'], confidence = 0.8) => ({ label, confidence });

  it('suggests unticking an opening that looks like a fireplace, a cupboard or furniture; another kind for a door or a window', () => {
    expect(hintVerdict(cand('o1'), {}, h('fireplace', 0.7))).toEqual({ agrees: false, suggestion: { action: 'untick' } });
    expect(hintVerdict(cand('o1'), {}, h('cupboard'))).toEqual({ agrees: false, suggestion: { action: 'untick' } });
    expect(hintVerdict(cand('d1'), {}, h('window'))).toEqual({ agrees: false, suggestion: { action: 'kind', kind: 'window' } });
    expect(hintVerdict(cand('o1'), {}, h('door'))).toEqual({ agrees: false, suggestion: { action: 'kind', kind: 'door' } });
    expect(hintVerdict(cand('d1'), {}, h('door'))).toEqual({ agrees: true, suggestion: null });
    // The kind the person chose counts: an opening made a door agrees with "door".
    expect(hintVerdict(cand('o1'), { o1: 'door' }, h('door'))).toEqual({ agrees: true, suggestion: null });
    expect(hintVerdict(cand('c1'), {}, h('pilaster'))).toEqual({ agrees: false, suggestion: { action: 'untick' } });
    expect(hintVerdict(cand('c1'), {}, h('column'))).toEqual({ agrees: true, suggestion: null });
  });

  it('suggests nothing when unsure, unknown or other', () => {
    expect(hintVerdict(cand('o1'), {}, h('fireplace', 0.5)).suggestion).toBeNull();
    expect(hintVerdict(cand('o1'), {}, h('unknown', 0.99)).suggestion).toBeNull();
    expect(hintVerdict(cand('o1'), {}, h('other', 0.99)).suggestion).toBeNull();
  });

  it('is kept beside the candidate without touching a tick or a kind; only a confirmed click applies a suggestion', () => {
    const before = { ticked: { ...useDetect.getState().ticked }, kindOver: { ...useDetect.getState().kindOver } };
    keepHints({ o1: { label: 'fireplace', confidence: 0.9, reason: 'hearth', model: 'm', views: 2 } });
    expect(useDetect.getState().hints.o1?.label).toBe('fireplace');
    expect(useDetect.getState().ticked).toEqual(before.ticked);
    expect(useDetect.getState().kindOver).toEqual(before.kindOver);
    expect(applySuggestion('o1', { action: 'untick' }, false)).toBe(false);
    expect(useDetect.getState().ticked.o1).toBe(true);
    expect(applySuggestion('o1', { action: 'untick' }, true)).toBe(true);
    expect(useDetect.getState().ticked.o1).toBe(false);
    expect(applySuggestion('d1', { action: 'kind', kind: 'window' }, true)).toBe(true);
    expect(useDetect.getState().kindOver.d1).toBe('window');
    expect(applySuggestion('gone', { action: 'untick' }, true)).toBe(false);
  });

  it('keeps at most MAX_HINTS, the newest; a new detection clears them', () => {
    const many: Record<string, VisionHint> = {};
    for (let i = 0; i < MAX_HINTS + 30; i++) many[`x${i}`] = { label: 'unknown', confidence: 0, reason: '', model: 'm', views: 1 };
    keepHints(many);
    const ids = Object.keys(useDetect.getState().hints);
    expect(ids).toHaveLength(MAX_HINTS);
    expect(ids).toContain(`x${MAX_HINTS + 29}`);
    expect(ids).not.toContain('x0');
    loadDetection(detection());
    expect(useDetect.getState().hints).toEqual({});
  });
});

// ─── Looking ────────────────────────────────────────────────────────────────

describe('looking', () => {
  const list = () => useDetect.getState().candidates.filter((c) => c.kind !== 'wall');

  it('asks nothing and sends nothing without a vision model, or with one that does not see', async () => {
    const none = fakeDeps('{}', { model: null });
    await expect(lookAt(none, list())).rejects.toThrow(/No vision model/);
    expect(none.asked).toEqual([]); expect(none.chats).toEqual([]);
    const blind = fakeDeps('{}', { capable: async () => false });
    await expect(lookAt(blind, list())).rejects.toThrow(/does not say it can see/);
    expect(blind.asked).toEqual([]); expect(blind.chats).toEqual([]);
    const unknown = fakeDeps('{}', { capable: async () => null });
    await expect(lookAt(unknown, list())).rejects.toThrow();
    expect(unknown.chats).toEqual([]);
  });

  it('looks at MAX_LOOK candidates at most, two pictures each, and returns hints and errors without storing anything', async () => {
    const d = fakeDeps((kind) => (kind === 'door' ? 'no idea' : '{"label":"fireplace","confidence":0.7,"reason":"a hearth"}'));
    const r = await lookAt(d, list());
    expect(d.chats).toHaveLength(MAX_LOOK);
    expect(d.chats.every((c) => c.images.length === 2 && c.images[0]!.startsWith('png:512x512') && c.model === 'gemma3:12b')).toBe(true);
    expect(Object.keys(r.hints).sort()).toEqual(['o1', 'o2', 'o3']);
    expect(r.errors.d1).toMatch(/JSON/);
    expect(useDetect.getState().hints).toEqual({});
  });

  it('talks to Ollama\'s chat once, not streamed, with the pictures, the answer\'s shape and temperature 0', async () => {
    const calls: { url: string; body: Record<string, unknown> }[] = [];
    const t = fetchTransport(async (url, init) => {
      const body = JSON.parse(String(init?.body ?? '{}'));
      calls.push({ url: String(url), body });
      if (String(url).endsWith('/api/show')) return new Response(JSON.stringify({ capabilities: ['completion', 'vision'] }));
      return new Response(JSON.stringify({ message: { role: 'assistant', content: '{"label":"window","confidence":0.9,"reason":"glass"}' }, done: true }));
    });
    expect(await visionCapable(t, 'http://127.0.0.1:11434', 'gemma3:12b')).toBe(true);
    const text = await ollamaVisionChat(t, 'http://127.0.0.1:11434')('gemma3:12b', 'sys', 'which?', ['AAAA', 'BBBB']);
    expect(parseVisionAnswer(text)).toMatchObject({ ok: true, label: 'window' });
    const chat = calls.find((c) => c.url.endsWith('/api/chat'))!;
    expect(chat.url.startsWith('http://127.0.0.1:11434')).toBe(true);
    expect(chat.body.stream).toBe(false);
    expect((chat.body.options as { temperature: number }).temperature).toBe(0);
    expect((chat.body.format as { properties: { label: { enum: string[] } } }).properties.label.enum).toEqual([...VISION_LABELS]);
    const msgs = chat.body.messages as { role: string; images?: string[] }[];
    expect(msgs[1]!.images).toEqual(['AAAA', 'BBBB']);
    const blind = fetchTransport(async () => new Response(JSON.stringify({ capabilities: ['completion', 'tools'] })));
    expect(await visionCapable(blind, 'http://127.0.0.1:11434', 'qwen3-coder:30b')).toBe(false);
  });
});

// ─── The assistant's scan_look ──────────────────────────────────────────────

describe('scan_look', () => {
  const model: ModelState = { nodes: new Map(), relations: new Map() };
  const env = (vision: VisionDeps | null): ScanEnv => ({
    ask: async <T,>() => ({ tolerance: 0.02 }) as T, model: () => model, selection: () => [], selectionBox: () => null, sectionBox: () => null,
    ghosts: async () => undefined, cancel: () => undefined, vision: () => vision,
  });

  it('is offered, with its rules, only while a vision model is chosen', () => {
    const off = scanToolSet(env(null));
    expect(off.defs).toBe(SCAN_TOOL_DEFS);
    expect(off.prompt).toBe(SCAN_PROMPT);
    expect(toolDefsFor({ toolSets: [off] }).some((d) => d.function.name === 'scan_look')).toBe(false);
    const noModel = scanToolSet(env(fakeDeps('{}', { model: null })));
    expect(noModel.defs.some((d) => d.function.name === 'scan_look')).toBe(false);
    const on = scanToolSet(env(fakeDeps('{}')));
    expect(on.defs).toContain(SCAN_LOOK_DEF);
    expect(on.prompt).toContain(SCAN_VISION_PROMPT);
    expect(SCAN_VISION_PROMPT).toMatch(/Never reject, re-kind, accept or leave out anything on a hint alone/);
  });

  it('gives the model the hints with what they might suggest, changes no tick or kind, and lists them in scan_candidates', async () => {
    const d = fakeDeps('{"label":"fireplace","confidence":0.7,"reason":"a dark recess with a hearth"}');
    const set = scanToolSet(env(d));
    const before = { ticked: { ...useDetect.getState().ticked }, kindOver: { ...useDetect.getState().kindOver } };
    const out = await set.run('scan_look', { ids: ['o1', 'd1', 'o2', 'o3', 'o4', 'o5', 'nope'] });
    const r = JSON.parse(out.content);
    expect(r.looked).toHaveLength(MAX_LOOK);
    expect(r.looked[0]).toMatchObject({ id: 'o1', looks_like: 'fireplace', confidence: 0.7, agrees: false, might_suggest: expect.stringMatching(/after the user agrees/) });
    expect(r.not_looked).toEqual(['o4', 'o5']);
    expect(r.not_candidates).toEqual(['nope']);
    expect(r.hint).toMatch(/Never act on them alone/);
    expect(out.actions).toBeUndefined();
    expect(useDetect.getState().ticked).toEqual(before.ticked);
    expect(useDetect.getState().kindOver).toEqual(before.kindOver);
    expect(useDetect.getState().hints.o1?.label).toBe('fireplace');
    const rows = JSON.parse((await set.run('scan_candidates', { ids: ['o1', 'w1'] })).content);
    expect(rows.looks_like).toMatch(/never act on it alone/);
    expect(rows.rows.find((x: { id: string }) => x.id === 'o1')).toMatchObject({ looks_like: 'fireplace', look_confidence: 0.7 });
    expect(rows.rows.find((x: { id: string }) => x.id === 'w1').looks_like).toBeUndefined();
  });

  it('says there is no vision model rather than looking', async () => {
    const set = scanToolSet(env(null));
    await expect(set.run('scan_look', { ids: ['o1'] })).rejects.toThrow(/No vision model/);
  });
});
