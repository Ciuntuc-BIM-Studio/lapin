import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { NodeDto, RelationDto } from '../../engine/protocol';
import type { ModelState } from '../../engine/model';
import { changesetSteps, mergeActions, type ProposedAction, type StandardTable } from '../../assistant/changeset';
import { runTurn, systemPrompt, SYSTEM_PROMPT, type TurnEvent } from '../../assistant/loop';
import { fetchTransport, type OllamaChunk, type OllamaMessage } from '../../assistant/ollama';
import { MAX_CHARS, runTool, toolDefsFor, TOOL_DEFS, type ToolContext } from '../../assistant/tools';
import { candidateRow, questionsFor, rowDetail, runGroups, scanToolSet, sectionGroups, SCAN_TOOL_DEFS, stairSummaries, thicknessGroups, zoneRound, type ScanEnv } from './assistant';
import { SCAN_EXAMPLES, SCAN_PROMPT } from './assistantPrompt';
import { useDetect, type Candidate, type DetectResult } from './detect';

// ─── A project with a storey and two wall types, and a scan's detection ────

const node = (id: string, type: string, name: string, props: Record<string, unknown> = {}, storeyId: string | null = null): NodeDto =>
  ({ id, type, name, parentId: null, px: 0, py: 0, props: props as NodeDto['props'], editable: true, module: 'architecture', storeyId });

function project(): ModelState {
  const nodes: NodeDto[] = [
    node('s0', 'IfcBuildingStorey', 'Ground floor', { elevation: 0 }),
    node('s1', 'IfcBuildingStorey', 'First floor', { elevation: 3 }),
    node('wt250', 'IfcWallType', 'Brick 250'),
    node('ls250', 'IfcMaterialLayerSet', 'Brick 250', { layers: [{ material: 'Brick', thickness: 0.25, core: true }] }),
    node('wt125', 'IfcWallType', 'Partition 125'),
    node('ls125', 'IfcMaterialLayerSet', 'Partition 125', { layers: [{ material: 'Brick', thickness: 0.125, core: true }] }),
    node('dt', 'IfcDoorType', 'Door 900×2100'),
    node('w-old', 'IfcWall', 'Old wall', {}, 's0'),
    node('ct300', 'IfcColumnType', 'Round 300', { section: { kind: 'circle', width: 0.3, depth: 0.3 } }),
    node('ct4025', 'IfcColumnType', 'Column 40×25', { section: { kind: 'rectangle', width: 0.4, depth: 0.25 } }),
    node('sys-cw', 'IfcDistributionSystem', 'Cold water', { service: 'coldWater' }),
  ];
  const relations: RelationDto[] = [
    { id: 'm1', class: 'IfcRelAssociatesMaterial', relating: 'ls250', related: ['wt250'] },
    { id: 'm2', class: 'IfcRelAssociatesMaterial', relating: 'ls125', related: ['wt125'] },
  ];
  return { nodes: new Map(nodes.map((n) => [n.id, n])), relations: new Map(relations.map((r) => [r.id, r])) };
}

const fit = (p95: number) => ({ points: 4000, mean: p95 / 2, p95, verdict: p95 <= 0.02 ? 'ok' as const : 'check' as const });
const wall = (id: string, over: Partial<Candidate> = {}): Candidate =>
  ({ id, kind: 'wall', confidence: 0.91, deviation: fit(0.008), storey: 's0', notes: [], start: [0, 0], end: [4, 0], length: 4.2, thickness: 0.251, single: false, base: 0, height: 2.7, ...over });

/** The ground floor as the engine finds it: 11 walls about 25 cm, 3 about 12 cm, 2 seen from one side, a door, a bare opening, a floor. */
function detection(): DetectResult {
  const candidates: Candidate[] = [
    ...Array.from({ length: 11 }, (_, i) => wall(`w${i}`, { thickness: 0.245 + (i % 3) * 0.004 })),
    ...Array.from({ length: 3 }, (_, i) => wall(`p${i}`, { thickness: 0.121 + i * 0.002, length: 3 })),
    wall('x0', { single: true, thickness: null }), wall('x1', { single: true, thickness: null, deviation: fit(0.034) }),
    { id: 'd0', kind: 'door', confidence: 0.86, deviation: fit(0.01), storey: 's0', notes: [], wall: 'w0', host: null, width: 0.9, height: 2.1, sill: 0, frame: { fromInterior: 0.05, fromAxis: 0.07 } },
    { id: 'o0', kind: 'opening', confidence: 0.7, deviation: fit(0.012), storey: 's0', notes: ['No frame or leaf scanned.'], wall: 'w1', host: null, width: 0.9, height: 2.1, sill: 0, frame: null },
    { id: 'f0', kind: 'slab', confidence: 0.95, deviation: fit(0.006), storey: 's0', notes: [], outline: [[0, 0], [8, 0], [8, 6], [0, 6]], area: 48, top: 0, bottom: null },
  ];
  return { candidates, levels: [{ z: 0, kind: 'floor', area: 48, points: 90000 }, { z: 2.7, kind: 'ceiling', area: 46, points: 80000 }], proposedStoreys: [], mainDirection: 0, planes: 40, points: 612000, notes: [], seconds: 2.4 };
}

interface FakeEnv extends ScanEnv { asked: { name: string; args: Record<string, unknown> }[]; ghostsDrawn: number }

/** A room with a round column, a rectangular one, a beam, a stair, a pipe and a riser (stage S4). */
const col = (id: string, over: Partial<Candidate>): Candidate =>
  ({ id, kind: 'column', confidence: 0.9, deviation: fit(0.006), storey: 's0', notes: [], at: [2, 2], base: 0, top: 3, height: 3, ...over });
function members(): DetectResult {
  const candidates: Candidate[] = [
    col('c1', { shape: 'round', diameter: 0.302, width: 0.302, depth: 0.302 }),
    col('c2', { shape: 'round', diameter: 0.298, width: 0.298, depth: 0.298, at: [6, 2] }),
    col('c3', { shape: 'rectangular', width: 0.252, depth: 0.403, rotation: 90, at: [5, 2] }),
    { id: 'b1', kind: 'beam', confidence: 0.85, deviation: fit(0.008), storey: 's0', notes: [], start: [0, 4], end: [8, 4], length: 8, width: 0.25, depth: 0.4, bottom: 2.6, top: 3 },
    { id: 'st1', kind: 'stair', confidence: 0.91, deviation: fit(0.005), storey: 's0', notes: [], at: [1, 5.5], direction: 0, width: 1.0, risers: 10, riserHeight: 0.175, going: 0.27, run: 2.43, base: 0, top: 1.75, height: 1.75, landingAtTop: true },
    { id: 'p1', kind: 'pipe', confidence: 0.78, deviation: fit(0.006), storey: 's0', notes: [], start: [1, 0.15, 0.5], end: [6, 0.15, 0.5], length: 5, diameter: 0.11, slope: 0, vertical: false },
    { id: 'p2', kind: 'pipe', confidence: 0.7, deviation: fit(0.006), storey: 's0', notes: [], start: [7, 0.2, 0], end: [7, 0.2, 2.9], length: 2.9, diameter: 0.11, vertical: true },
  ];
  return { candidates, levels: [], proposedStoreys: [], mainDirection: 0, planes: 15, points: 380000, notes: [], seconds: 2.6 };
}

function fakeEnv(result: DetectResult = detection(), extra: Partial<ScanEnv> = {}): FakeEnv {
  const model = project();
  const env: FakeEnv = {
    asked: [], ghostsDrawn: 0,
    async ask<T>(name: string, args: Record<string, unknown>): Promise<T> {
      env.asked.push({ name, args });
      if (name === 'scan.options') return { tolerance: 0.02 } as T;
      if (name === 'scan.zones') return { links: [{ id: 'L1', name: 'house.e57', state: 'ready', visible: true, points: 12_000_000, box: [0, 0, 0, 8, 6, 6] }], storeys: [{ id: 's0', name: 'Ground floor', elevation: 0, top: 3, points: 7_000_000 }] } as T;
      if (name === 'scan.detect') return structuredClone(result) as T;
      if (name === 'scan.reject') return { rejected: (args.candidates as string[]).length } as T;
      if (name === 'scan.deviation') return { tolerance: 0.02, radius: 0.1, links: ['L1'], seconds: 0.4, elements: (args.ids as string[]).map((id) => ({ id, name: id, points: 900, mean: 0.004, median: 0.003, p95: 0.011, max: 0.03, within: 0.97, coverage: 0.81, area: 10, verdict: 'ok', notes: [] })) } as T;
      throw new Error(`No query ${name}`);
    },
    model: () => model,
    selection: () => ['w-old'],
    selectionBox: () => [0, 0, 0, 4, 4, 3],
    sectionBox: () => null,
    ghosts: async () => { env.ghostsDrawn++; },
    cancel: () => undefined,
    ...extra,
  };
  return env;
}

const TABLE: StandardTable = { own: 'Lapin_Parameters', reserved: [], sets: [] };
const contextFor = (env: ScanEnv): ToolContext => ({
  model: env.model(), selection: env.selection(), standard: async () => TABLE, quantities: async () => ({}), scheduleCsv: async () => null,
  toolSets: [scanToolSet(env)],
});

const json = (s: string) => JSON.parse(s) as Record<string, unknown>;

beforeEach(() => useDetect.setState({ candidates: [], previews: {}, ticked: {}, kindOver: {}, types: {}, exteriorThickness: null, focus: null }));

describe('the scan\'s tools in the assistant (Scan to BIM, S3)', () => {
  it('are described to the model beside the assistant\'s own, each with its schema', () => {
    const names = SCAN_TOOL_DEFS.map((t) => t.function.name);
    expect(names).toEqual(['scan_zones', 'scan_detect', 'scan_candidates', 'scan_preview', 'scan_reject', 'scan_propose_accept', 'scan_deviation']);
    for (const t of SCAN_TOOL_DEFS) {
      expect(t.function.parameters.type).toBe('object');
      expect(t.function.description.length).toBeGreaterThan(40);
    }
    // Nothing that applies, executes or deletes: accepting is only proposed.
    expect(names.some((n) => /^scan_accept$|apply|execute|delete|command/.test(n))).toBe(false);
    expect(SCAN_TOOL_DEFS.find((t) => t.function.name === 'scan_propose_accept')!.function.description).toMatch(/NOT applied/);
    const ctx = contextFor(fakeEnv());
    expect(toolDefsFor(ctx).map((t) => t.function.name)).toEqual([...TOOL_DEFS.map((t) => t.function.name), ...names]);
    // Without the module's tools (no point cloud linked), the assistant's eight only.
    expect(toolDefsFor({})).toHaveLength(TOOL_DEFS.length);
  });

  it('turn a detection into counts, thickness groups with the project\'s types, a page of candidates and the questions to ask', async () => {
    const env = fakeEnv();
    const r = await runTool(contextFor(env), 'scan_detect', { zone: 'storey', storey: 'ground' });
    expect(r.error).toBeUndefined();
    expect(env.asked.find((a) => a.name === 'scan.detect')!.args).toEqual({ kinds: ['wall', 'slab', 'door', 'window', 'opening', 'column', 'beam', 'stair'], manhattan: true, storey: 's0' });
    const out = json(r.content);
    expect(out.found).toEqual({ walls: 16, slabs: 1, doors: 1, openings: 1 });
    const groups = out.wall_thickness_groups as { thickness: number; walls: number; type: { name: string; matches: boolean } }[];
    expect(groups.map((g) => [g.walls, g.thickness, g.type.name, g.type.matches])).toEqual([[11, 0.249, 'Brick 250', true], [3, 0.123, 'Partition 125', true]]);
    expect(out.walls_one_side).toEqual(['x0', 'x1']);
    expect(out.fit_check).toBe(1);
    const questions = (out.questions as string[]).join('\n');
    expect(questions).toMatch(/2 wall\(s\) were seen from one side only.*exterior_thickness/);
    expect(questions).toMatch(/11 wall\(s\) about 249 mm thick match the type Brick 250/);
    expect(questions).toMatch(/1 opening\(s\) have no frame or leaf.*door, a window or a bare opening/);
    expect(questions).toMatch(/fit the scan worse than the tolerance/);
    // The rows: measured values and a fit, never points or outlines.
    const rows = out.rows as Record<string, unknown>[];
    expect(rows.find((x) => x.id === 'x0')).toMatchObject({ kind: 'wall', one_side: true, length: 4.2, storey: 'Ground floor', confidence: 0.91, fit: 'ok' });
    expect(rows.find((x) => x.id === 'o0')).toMatchObject({ kind: 'opening', width: 0.9, height: 2.1, wall: 'w1', frame_scanned: false, notes: ['No frame or leaf scanned.'] });
    expect(r.content).not.toMatch(/outline|positions|start|"end"/);
    // The list is the panel's, so its ghosts are drawn.
    expect(useDetect.getState().candidates).toHaveLength(19);
    expect(env.ghostsDrawn).toBe(1);
    expect(r.table?.rows).toHaveLength(19);
  });

  it('keep a large detection within the model\'s budget, paged, the whole list in the chat\'s table', async () => {
    const big = detection();
    big.candidates = Array.from({ length: 400 }, (_, i) => wall(`w${i}`, { notes: ['A face continues past the zone\'s edge; its length is what was scanned.'] }));
    const ctx = contextFor(fakeEnv(big));
    const r = await runTool(ctx, 'scan_detect', {});
    expect(r.content.length).toBeLessThanOrEqual(MAX_CHARS);
    const out = json(r.content);
    expect(out.total).toBe(400);
    expect((out.rows as unknown[]).length).toBeGreaterThan(0);
    expect(out.next_offset).toBe((out.rows as unknown[]).length);
    expect(r.table?.rows).toHaveLength(400);
    const page = await runTool(ctx, 'scan_candidates', { offset: 390, limit: 60 });
    expect(page.content.length).toBeLessThanOrEqual(MAX_CHARS);
    expect((json(page.content).rows as unknown[]).length).toBe(10);
    const checks = json((await runTool(ctx, 'scan_candidates', { verdict: 'check' })).content);
    expect(checks.total).toBe(0);
  });

  it('take a zone in words: a room selected, the section box, a storey by name; and name the kinds there are', async () => {
    const env = fakeEnv();
    const ctx = contextFor(env);
    await runTool(ctx, 'scan_detect', { zone: 'selection', kinds: ['walls', 'doors'] });
    expect(env.asked.find((a) => a.name === 'scan.detect')!.args).toEqual({ kinds: ['wall', 'door'], manhattan: true, box: [0, 0, 0, 4, 4, 3] });
    const none = await runTool(ctx, 'scan_detect', { zone: 'section_box' });
    expect(none.error).toBe(true);
    expect(json(none.content).error).toMatch(/no section box/);
    const chimney = await runTool(ctx, 'scan_detect', { kinds: ['chimney'] });
    expect(json(chimney.content).error).toMatch(/kinds are wall, slab, door, window, opening, column, beam, stair, ramp, pipe, duct/);
    await runTool(ctx, 'scan_detect', { kinds: ['Pillars', 'stairs', 'pipes'] });
    expect(env.asked.filter((a) => a.name === 'scan.detect').at(-1)!.args.kinds).toEqual(['column', 'stair', 'pipe']);
    const storey = await runTool(ctx, 'scan_detect', { storey: 'Attic' });
    expect(json(storey.content).error).toMatch(/Storeys: Ground floor, First floor/);
    const zones = json((await runTool(ctx, 'scan_zones', {})).content);
    expect(zones).toMatchObject({ tolerance: 0.02, zones_available: { storey: true, selection: '1 element(s) selected', section_box: false, all: true } });
  });

  it('never accept by themselves: a proposal goes to the changeset, and only the user\'s Apply runs scan.accept', async () => {
    const env = fakeEnv();
    const ctx = contextFor(env);
    await runTool(ctx, 'scan_detect', { storey: 's0' });
    const walls = useDetect.getState().candidates.filter((c) => c.kind === 'wall').map((c) => c.id);
    // The walls seen from one side need their thickness: the tool says to ask, and proposes nothing.
    const first = await runTool(ctx, 'scan_propose_accept', { ids: walls });
    expect(first.error).toBe(true);
    expect(first.actions).toBeUndefined();
    expect(json(first.content).ask_user).toMatch(/2 wall\(s\) were seen from one side only/);
    // An opening without its wall is refused, naming the wall.
    const orphan = await runTool(ctx, 'scan_propose_accept', { ids: ['o0'] });
    expect(json(orphan.content).error).toMatch(/add the walls w1/);
    // The user's answers: 30 cm for those, Brick 250, "that one is a door".
    const r = await runTool(ctx, 'scan_propose_accept', { ids: [...walls, 'o0', 'd0', 'f0'], exterior_thickness: '30 cm', wall_type: 'brick 250', overrides: { o0: { kind: 'door' }, p0: { thickness: 120 } } });
    expect(r.error).toBeUndefined();
    const out = json(r.content);
    expect(out).toMatchObject({ proposed: 19, walls: 16, exterior_thickness: 0.3 });
    expect(out.note).toMatch(/Nothing is made until the user applies it/);
    const action = r.actions![0]!;
    expect(action.title).toBe('Elements from the scan');
    expect(action.rows.map((x) => x.key).slice(0, 2)).toEqual(['w0', 'w1']);
    expect(action.rows.at(-1)!.label).toBe('Door');
    expect(action.rows.find((x) => x.key === 'x0')!.detail).toBe('4.20 m × 300 mm × 2.70 m');
    // No command ran: the tools only asked the engine's queries.
    expect(env.asked.map((a) => a.name).filter((n) => !['scan.options', 'scan.zones', 'scan.detect'].includes(n))).toEqual([]);
    // Apply: the ticked rows as one scan.accept, the user's corrections with them.
    const ticked = action.rows.map((x) => x.key).filter((k) => k !== 'w5');
    const step = action.step(ticked)!;
    expect(step.command).toBe('scan.accept');
    // Brick 250 for the walls measured, the 30 cm answer for those seen from one side (a batch's type would take them all).
    expect(step.args).toMatchObject({ exteriorThickness: 0.3, overrides: { w0: { type: 'wt250' }, o0: { kind: 'door' }, p0: { thickness: 0.12, type: 'wt250' } } });
    expect(step.args.wallType).toBeUndefined();
    expect((step.args.overrides as Record<string, unknown>).x0).toBeUndefined();
    expect(step.args.candidates).not.toContain('w5');
    expect(step.args.createTypes).toBeUndefined();
    // The exterior answer only goes while a wall seen from one side is ticked.
    expect(action.step(['w0'])!.args.exteriorThickness).toBeUndefined();
    expect(action.step([])).toBeNull();
    // The answer is kept for the rest of this detection: proposed again without it, it is reused, not asked.
    const again = await runTool(ctx, 'scan_propose_accept', { ids: ['x0'] });
    expect(json(again.content)).toMatchObject({ exterior_thickness: 0.3, notes: [expect.stringMatching(/the user's earlier answer/)] });
  });

  it('reject what the user names, with the note; "a column, not a wall" looks for a column there and adds it', async () => {
    let round = 0;
    const env = fakeEnv(detection(), {});
    const plainAsk = env.ask.bind(env);
    env.ask = async <T,>(name: string, args: Record<string, unknown>): Promise<T> => {
      if (name === 'scan.detect' && (args.kinds as string[]).length === 1 && (args.kinds as string[])[0] === 'column') {
        env.asked.push({ name, args });
        round++;
        return { ...members(), candidates: [col('c9', { shape: 'rectangular', width: 0.3, depth: 0.12, at: [1.5, 0] })] } as T;
      }
      return plainAsk<T>(name, args);
    };
    const ctx = contextFor(env);
    await runTool(ctx, 'scan_detect', {});
    const plain = await runTool(ctx, 'scan_reject', { ids: ['p1', 'nope'], note: 'a shelf' });
    expect(json(plain.content)).toMatchObject({ rejected: 1, not_candidates: ['nope'], note: 'a shelf' });
    expect(json(plain.content).hint).toBeUndefined();
    expect(env.asked.at(-1)).toEqual({ name: 'scan.reject', args: { candidates: ['p1'] } });
    const r = await runTool(ctx, 'scan_reject', { ids: ['p2'], note: 'that is a column, not a wall', as: 'column' });
    const out = json(r.content);
    expect(out).toMatchObject({ rejected: 1, looked_again_as: 'column', found: [{ id: 'c9', kind: 'column', shape: 'rectangular' }] });
    expect(round).toBe(1);
    // Looked for round the wall rejected: its axis 0–4 m along x at y 0, 125 mm thick, 0–2.7 m high, 30 cm spare.
    const box = env.asked.find((a) => a.name === 'scan.detect' && (a.args.kinds as string[])[0] === 'column')!.args.box as number[];
    expect(box.map((v) => Math.round(v * 1000) / 1000)).toEqual([-0.362, -0.362, -0.3, 4.363, 0.363, 3]);
    // The wall gone, the column added to the list (the rest kept), its ghost asked for.
    const ids = useDetect.getState().candidates.map((c) => c.id);
    expect(ids).not.toContain('p2');
    expect(ids).toContain('c9');
    expect(ids).toContain('w0');
    // A wall's kind is not changed by an override: the tool points to scan_reject with "as".
    const bad = await runTool(ctx, 'scan_propose_accept', { ids: ['w0'], overrides: { w0: { kind: 'column' } } });
    expect(json(bad.content).error).toMatch(/scan_reject it with "as"/);
  });

  it('shape columns by section with the project\'s types, the stair\'s flight and the pipes by diameter; ask the pipes\' system', async () => {
    const env = fakeEnv(members());
    const ctx = contextFor(env);
    const r = await runTool(ctx, 'scan_detect', { kinds: ['column', 'beam', 'stair', 'pipe'] });
    const out = json(r.content);
    expect(out.found).toEqual({ columns: 3, beams: 1, stairs: 1, pipes: 2 });
    expect(out.column_sections).toEqual([
      { shape: 'round', size: 'Ø302 mm', columns: 2, ids: ['c1', 'c2'], type: { id: 'ct300', name: 'Round 300', matches: true } },
      { shape: 'rectangular', size: '403 × 252 mm', columns: 1, ids: ['c3'], type: { id: 'ct4025', name: 'Column 40×25', matches: true } },
    ]);
    expect(out.stairs).toEqual(['st1: a straight flight of 10 risers of 175 mm, going 270 mm, 1 m wide, from 0 to 1.75 m, a landing at its top']);
    expect(out.pipes_and_ducts).toEqual([{ kind: 'pipe', size: 'Ø110 mm', count: 2, length: 7.9, risers: 1, ids: ['p1', 'p2'] }]);
    const q = (out.questions as string[]).join('\n');
    expect(q).toMatch(/2 round column\(s\) Ø302 mm match the type Round 300/);
    expect(q).toMatch(/which system they belong to.*Never guess the service/);
    expect(q).toMatch(/1 vertical pipe\(s\) \(risers\)/);
    expect(q).toMatch(/1 stair flight\(s\)/);
    const rows = out.rows as Record<string, unknown>[];
    expect(rows.find((x) => x.id === 'c3')).toMatchObject({ kind: 'column', shape: 'rectangular', width: 0.252, depth: 0.403, height: 3 });
    expect(rows.find((x) => x.id === 'st1')).toMatchObject({ kind: 'stair', risers: 10, riser_height: 0.175, going: 0.27, width: 1 });
    expect(rows.find((x) => x.id === 'p2')).toMatchObject({ kind: 'pipe', diameter: 0.11, riser: true });
    // A riser is listed, never ticked; the others fitting the scan are.
    expect(useDetect.getState().ticked).toMatchObject({ p1: true, p2: false, c1: true, st1: true });

    // The pipes' system is asked, never guessed; a riser is refused by name.
    const riser = await runTool(ctx, 'scan_propose_accept', { ids: ['p2'], service: 'coldWater' });
    expect(json(riser.content).error).toMatch(/p2: vertical pipes \(risers\) are not made/);
    const ask = await runTool(ctx, 'scan_propose_accept', { ids: ['c1', 'p1'] });
    expect(ask.error).toBe(true);
    expect(ask.actions).toBeUndefined();
    expect(json(ask.content).ask_user).toMatch(/ask the user which system they go in \(Cold water\).*Never guess/);
    const bad = await runTool(ctx, 'scan_propose_accept', { ids: ['p1'], service: 'water' });
    expect(json(bad.content).error).toMatch(/is not a service/);
    // The user's answers: the cold-water system, the round type, a new type for the rectangular one (they agreed).
    const ok = await runTool(ctx, 'scan_propose_accept', { ids: ['p1', 'c1', 'c3', 'b1', 'st1'], system: 'cold water', column_type: 'round 300', create_types: true });
    expect(ok.error).toBeUndefined();
    const action = ok.actions![0]!;
    expect(action.rows.map((x) => [x.key, x.label, x.detail])).toEqual([
      ['c1', 'Column', 'Ø302 mm × 3.00 m'], ['c3', 'Column', '252 mm × 403 mm × 3.00 m'], ['b1', 'Beam', '8.00 m × 250 mm × 400 mm'],
      ['st1', 'Stair', '10 × 175 mm / 270 mm × 1.00 m'], ['p1', 'Pipe', 'Ø110 mm × 5.00 m'],
    ]);
    const step = action.step(action.rows.map((x) => x.key))!;
    expect(step).toEqual({ command: 'scan.accept', args: { columnType: 'ct300', system: 'sys-cw', createTypes: true, candidates: ['c1', 'c3', 'b1', 'st1', 'p1'] } });
    // A new system of a service, the user's answer instead.
    const svc = await runTool(ctx, 'scan_propose_accept', { ids: ['p1'], service: 'drainage' });
    expect(svc.actions![0]!.step(['p1'])!.args).toMatchObject({ service: 'drainage', candidates: ['p1'] });
    expect(env.asked.some((a) => a.name === 'scan.accept')).toBe(false);
  });

  it('group sections, runs and stairs as pure functions; the box round a candidate', () => {
    const m = project();
    expect(sectionGroups([col('a', { shape: 'rectangular', width: 0.5, depth: 0.5 })], m, 0.02)[0]!.type).toMatchObject({ name: 'Column 40×25', matches: false });
    expect(questionsFor([], [], [], null, sectionGroups([col('a', { shape: 'rectangular', width: 0.5, depth: 0.5 })], m, 0.02)).join('\n')).toMatch(/no column type of the project is that size \(the nearest is Column 40×25\).*create_types/);
    expect(runGroups([{ id: 'd', kind: 'duct', confidence: 0.8, deviation: null, storey: null, notes: [], width: 0.4, height: 0.2, length: 3 }])).toEqual([{ kind: 'duct', size: '400 × 200 mm', count: 1, length: 3, risers: 0, ids: ['d'] }]);
    expect(stairSummaries([{ id: 'r', kind: 'ramp', confidence: 0.8, deviation: null, storey: null, notes: [], slope: 0.0833, width: 1.2, run: 3.6, base: 0, top: 0.3 }])).toEqual(['r: a ramp of 8.33 %, 1.2 m wide, 3.6 m long, from 0 to 0.3 m']);
    expect(zoneRound({ ...col('a', {}), at: [2, 2] })).toEqual([1.7, 1.7, -0.3, 2.3, 2.3, 3.3]);
    expect(rowDetail({ ...col('r', {}), kind: 'ramp', run: 3.6, width: 1.2, slope: 0.083 }, null)).toBe('3.60 m × 1.20 m, 8.3 %');
  });

  it('measure elements of the model against the scan, compactly', async () => {
    const ctx = contextFor(fakeEnv());
    const r = await runTool(ctx, 'scan_deviation', { selected_only: true });
    expect(json(r.content)).toMatchObject({ tolerance: 0.02, elements: [{ id: 'w-old', p95: 0.011, within: 0.97, coverage: 0.81, verdict: 'ok' }] });
  });

  it('shape a candidate and its row, group thicknesses and ask once about the exterior walls', () => {
    const m = project();
    expect(candidateRow(wall('a', { thickness: 0.2504 }), m, 'e1')).toMatchObject({ thickness: 0.25, accepted: true });
    expect(rowDetail({ ...wall('d'), kind: 'window', width: 1.2, height: 1.4, sill: 0.9 }, null)).toBe('1.20 × 1.40 m ↑ 0.90 m');
    const g = thicknessGroups([wall('a', { thickness: 0.3 })], m, 0.02);
    expect(g[0]!.type).toMatchObject({ name: 'Brick 250', matches: false });
    const qs = questionsFor([wall('a', { thickness: 0.3 }), wall('b', { single: true, thickness: null })], g, [3.05], 0.25);
    expect(qs.join('\n')).toMatch(/take 250 mm, the user's answer: reuse it/);
    expect(qs.join('\n')).toMatch(/no wall type of the project is that thick.*create_types/);
    expect(qs.join('\n')).toMatch(/Floors were found at z = 3.05 m/);
  });
});

describe('the system prompt', () => {
  it('adds the scan\'s rules when its tools are there, the language last', () => {
    const p = systemPrompt('Romanian', [SCAN_PROMPT]);
    expect(p.startsWith(SYSTEM_PROMPT)).toBe(true);
    expect(p).toContain('scan_propose_accept only fills the changeset');
    expect(p).toMatch(/ask it once, then reuse the answer \(exterior_thickness\)/);
    expect(p).toMatch(/Ask before making new types \(create_types: true\)/);
    expect(p).toMatch(/scan_reject it with that note and as: "column"/);
    expect(p).toMatch(/Never guess the service from a diameter/);
    expect(p).not.toMatch(/not detected yet/);
    expect(p.split('\n').at(-1)).toBe('The interface is in Romanian; when the user\'s language is unclear, use Romanian.');
    expect(systemPrompt('English')).not.toContain('scan_');
    expect(SCAN_EXAMPLES.length).toBeGreaterThan(0);
  });
});

describe('the changeset with proposed elements', () => {
  const action = (key: string, rows: string[]): ProposedAction => ({
    key, title: 'Elements from the scan', rows: rows.map((r) => ({ key: r, label: 'Wall', detail: '', accepted: true })),
    step: (t) => (t.length ? { command: 'scan.accept', args: { candidates: t } } : null),
  });

  it('a candidate proposed again leaves the earlier proposal; an empty one goes', () => {
    const merged = mergeActions([action('a', ['w0', 'w1']), action('b', ['w2'])], [action('c', ['w1', 'w2'])]);
    expect(merged.map((a) => [a.key, a.rows.map((r) => r.key)])).toEqual([['a', ['w0']], ['c', ['w1', 'w2']]]);
  });

  it('applies the values and the ticked elements as the steps of one edit', () => {
    const a = action('a', ['w0', 'w1']);
    a.rows[1]!.accepted = false;
    const row = { key: 'k', id: 'w-old', element: 'Old wall', ifcClass: 'IfcWall', pset: 'Pset_WallCommon', name: 'FireRating', kind: 'text' as const, old: null, value: 'EI60', accepted: true };
    const { steps, owners } = changesetSteps([row], [a, action('b', [])]);
    expect(steps).toEqual([
      { command: 'element.setParam', args: { ids: ['w-old'], name: 'FireRating', value: 'EI60', pset: 'Pset_WallCommon' } },
      { command: 'scan.accept', args: { candidates: ['w0'] } },
    ]);
    expect(owners).toEqual([null, a]);
  });
});

// ─── A whole conversation against a fake Ollama scripting the tool calls ────

function streamOf(chunks: OllamaChunk[]): Response {
  return new Response(chunks.map((c) => JSON.stringify(c)).join('\n') + '\n', { status: 200 });
}

describe('a conversation: detect, a table and questions, the answers, a proposal in the changeset', () => {
  it('runs as the plan says, and the model applies nothing', async () => {
    const env = fakeEnv();
    const ctx = contextFor(env);
    const sent: { messages: OllamaMessage[]; tools: { function: { name: string } }[] }[] = [];
    // The model's side, scripted: it calls the tools and words its questions from their results (as a model would).
    const script: ((last: OllamaMessage) => OllamaChunk[])[] = [
      () => [{ message: { role: 'assistant', content: '', tool_calls: [{ function: { name: 'scan_detect', arguments: { zone: 'storey', storey: 'Ground floor' } } }] } }, { done: true }],
      (last) => {
        const r = JSON.parse(last.content) as { found: { walls: number }; wall_thickness_groups: { walls: number; thickness: number; type: { name: string } }[] };
        const [g1, g2] = r.wall_thickness_groups;
        return [{ message: { role: 'assistant', content: `I found ${r.found.walls} walls on the ground floor: ${g1!.walls} about ${g1!.thickness * 100} cm, ${g2!.walls} about ${Math.round(g2!.thickness * 1000) / 10} cm. Use ${g1!.type.name} and ${g2!.type.name}? Two exterior walls were seen from one side only: how thick are they? The 0.90 × 2.10 m opening has no frame: a door or a bare opening?` } }, { done: true }];
      },
      () => [{ message: { role: 'assistant', content: '', tool_calls: [{ function: { name: 'scan_propose_accept', arguments: { ids: useDetect.getState().candidates.map((c) => c.id), exterior_thickness: 0.3, overrides: { o0: { kind: 'opening' } } } } }] } }, { done: true }],
      () => [{ message: { role: 'assistant', content: 'The 19 elements wait in Proposed changes below: tick them and apply.' } }, { done: true }],
    ];
    const fakeFetch = vi.fn(async (_url: string | URL | Request, init?: RequestInit) => {
      const body = JSON.parse(String(init?.body)) as { messages: OllamaMessage[]; tools: { function: { name: string } }[] };
      sent.push(body);
      return streamOf(script[sent.length - 1]!(body.messages.at(-1)!));
    });
    const transport = fetchTransport(fakeFetch as unknown as typeof fetch);
    const system: OllamaMessage = { role: 'system', content: systemPrompt('English', [SCAN_PROMPT]) };
    const events: TurnEvent[] = [];
    const ask = async (history: OllamaMessage[], q: string) => {
      const asked: OllamaMessage = { role: 'user', content: q };
      const added = await runTurn({ transport, url: 'http://127.0.0.1:11434', model: 'qwen3-coder:30b', messages: [...history, asked], ctx, onEvent: (e) => events.push(e) });
      return [...history, asked, ...added];
    };
    let history = await ask([system], 'Detect the walls of the ground floor from the scan.');
    // The scan's tools were offered beside the assistant's, and its rules were in the prompt.
    expect(sent[0]!.tools.map((t) => t.function.name)).toContain('scan_propose_accept');
    expect(sent[0]!.messages[0]!.content).toContain('Scan to BIM.');
    const said = history.at(-1)!.content;
    expect(said).toMatch(/^I found 16 walls on the ground floor: 11 about 24.9 cm, 3 about 12.3 cm\. Use Brick 250 and Partition 125\?/);
    // The table of candidates went to the chat, for the user.
    const detectEvent = events.find((e): e is Extract<TurnEvent, { type: 'tool' }> => e.type === 'tool' && e.name === 'scan_detect')!;
    expect(detectEvent.outcome.table?.rows).toHaveLength(19);

    history = await ask(history, 'Yes. The exterior walls are 30 cm; the opening is a bare opening.');
    const proposal = events.filter((e): e is Extract<TurnEvent, { type: 'tool' }> => e.type === 'tool').at(-1)!;
    expect(proposal.name).toBe('scan_propose_accept');
    expect(proposal.outcome.actions?.[0]?.rows).toHaveLength(19);
    expect(history.at(-1)!.content).toMatch(/wait in Proposed changes/);
    // Four rounds, the model never offered a way to apply: no tool ran a command.
    expect(fakeFetch).toHaveBeenCalledTimes(4);
    expect(env.asked.some((a) => a.name === 'scan.accept')).toBe(false);
    const { steps } = changesetSteps([], proposal.outcome.actions!);
    expect(steps).toEqual([{ command: 'scan.accept', args: expect.objectContaining({ exteriorThickness: 0.3, overrides: { o0: { kind: 'opening' } } }) }]);
  });
});
