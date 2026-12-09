import { describe, expect, it } from 'vitest';
import {
  acceptArgs, confidencePercent, groupCandidates, kindOf, kindsOf, needsExteriorAnswer, onStorey, oneSided, outlinePath, parseThicknessMm, previewAxis, previewPolyline,
  previewZ, prismTriangles, tickedOf, wallsMissing, needsSystem, isRun, isRiser, mergeDetection, useDetect, type Candidate, type PreviewItem,
} from './detect';

const wall = (id: string, over: Partial<Candidate> = {}): Candidate => ({ id, kind: 'wall', confidence: 0.8, deviation: null, storey: 's1', notes: [], length: 4, thickness: 0.2, single: false, base: 0, height: 2.7, ...over });
const slab = (id: string, over: Partial<Candidate> = {}): Candidate => ({ id, kind: 'slab', confidence: 0.7, deviation: null, storey: 's1', notes: [], area: 20, top: 0, bottom: -0.2, ...over });

describe('the candidates list (Scan to BIM, S1)', () => {
  it('groups walls and slabs, most confident first', () => {
    const g = groupCandidates([wall('a', { confidence: 0.5 }), slab('s'), wall('b', { confidence: 0.9 })]);
    expect(g.walls.map((c) => c.id)).toEqual(['b', 'a']);
    expect(g.slabs.map((c) => c.id)).toEqual(['s']);
  });
  it('takes the ticked ones in the list\'s order', () => {
    const list = [wall('a'), wall('b'), slab('s')];
    expect(tickedOf(list, { s: true, a: true, b: false }).map((c) => c.id)).toEqual(['a', 's']);
  });
  it('shows a candidate on the plan of its storey, or on any plan when it has none', () => {
    expect(onStorey(wall('a'), 's1')).toBe(true);
    expect(onStorey(wall('a'), 's2')).toBe(false);
    expect(onStorey(wall('a', { storey: null }), 's2')).toBe(true);
    expect(onStorey(undefined, 's1')).toBe(false);
  });
  it('writes a confidence as a whole percentage', () => {
    expect(confidencePercent(0.846)).toBe('85 %');
    expect(confidencePercent(2)).toBe('100 %');
  });
});

describe('the exterior-thickness prompt: once a batch', () => {
  const lone = wall('x', { single: true, thickness: null });
  it('lists the walls seen from one side with no thickness and no type of their own', () => {
    expect(oneSided([wall('a'), lone, slab('s')], {}).map((c) => c.id)).toEqual(['x']);
    expect(oneSided([lone], { x: 'T1' })).toEqual([]);
  });
  it('asks until it is answered, never when there is none to ask about', () => {
    expect(needsExteriorAnswer([wall('a'), lone], {}, null)).toBe(true);
    expect(needsExteriorAnswer([wall('a'), lone], {}, 0.3)).toBe(false);
    expect(needsExteriorAnswer([wall('a')], {}, null)).toBe(false);
    expect(needsExteriorAnswer([lone], { x: 'T1' }, null)).toBe(false);
  });
  it('reads a thickness in millimetres within the engine\'s bounds', () => {
    expect(parseThicknessMm('300')).toBe(0.3);
    expect(parseThicknessMm(' 12,5 ')).toBeNull();
    expect(parseThicknessMm('250,5')).toBeCloseTo(0.2505, 6);
    expect(parseThicknessMm('2000')).toBeNull();
    expect(parseThicknessMm('abc')).toBeNull();
  });
});

describe('one batch for scan.accept', () => {
  const s = { types: {} as Record<string, string>, slabType: '', createTypes: true, exteriorThickness: null as number | null };
  it('names the candidates, the consent to make types and nothing else by default', () => {
    expect(acceptArgs([wall('a'), slab('s')], s)).toEqual({ candidates: ['a', 's'], createTypes: true });
  });
  it('carries a type chosen per wall as an override, the slab type, and the one exterior answer', () => {
    const lone = wall('x', { single: true, thickness: null });
    const args = acceptArgs([wall('a'), lone, slab('s')], { ...s, types: { a: 'T9' }, slabType: 'F1', exteriorThickness: 0.35, createTypes: false });
    expect(args).toEqual({ candidates: ['a', 'x', 's'], createTypes: false, overrides: { a: { type: 'T9' } }, slabType: 'F1', exteriorThickness: 0.35 });
  });
  it('leaves the exterior answer out when no wall in the batch needs it', () => {
    expect(acceptArgs([wall('a')], { ...s, exteriorThickness: 0.3 })).not.toHaveProperty('exteriorThickness');
  });
});

describe('the preview to ghosts', () => {
  const rect: [number, number][] = [[0, 0], [4, 0], [4, 0.2], [0, 0.2]];
  const w: PreviewItem = { id: 'a', kind: 'wall', accepted: null, start: [0, 0.1], end: [4, 0.1], thickness: 0.2, base: 0, height: 2.7, outline: rect };
  it('gives a wall\'s outline, dropping a repeated closing point, and its axis', () => {
    expect(previewPolyline(w)).toHaveLength(4);
    expect(previewPolyline({ ...w, outline: [...rect, rect[0]!] })).toHaveLength(4);
    expect(previewAxis(w)).toEqual([{ x: 0, y: 0.1 }, { x: 4, y: 0.1 }]);
  });
  it('falls back to the axis when there is no outline, and has none for a slab', () => {
    expect(previewPolyline({ ...w, outline: [] })).toEqual([{ x: 0, y: 0.1 }, { x: 4, y: 0.1 }]);
    expect(previewAxis({ ...w, kind: 'slab' })).toBeNull();
  });
  it('makes an SVG path through the plan\'s transform, closed, only from three points', () => {
    expect(outlinePath(w, (p) => ({ x: p.x * 10, y: p.y * 10 }))).toBe('M0.0 0.0L40.0 0.0L40.0 2.0L0.0 2.0Z');
    expect(outlinePath({ ...w, outline: [] }, (p) => p)).toBe('');
  });
  it('gives the z range of a wall and of a slab with its top, its bottom or both', () => {
    expect(previewZ(w)).toEqual([0, 2.7]);
    const s: PreviewItem = { id: 's', kind: 'slab', accepted: null, outline: rect, top: 0, bottom: -0.2 };
    expect(previewZ(s)).toEqual([-0.2, 0]);
    expect(previewZ({ ...s, bottom: null })).toEqual([-0.2, 0]);
    expect(previewZ({ ...s, top: null, bottom: 3 })).toEqual([3, 3.2]);
    expect(previewZ({ ...s, top: null, bottom: null })).toBeNull();
  });
  it('builds a prism: two triangles a side, a fan above and below', () => {
    const t = prismTriangles(previewPolyline(w), 0, 2.7);
    // 4 sides × 2 triangles + 2 fans × 2 triangles = 12 triangles, 36 vertices, 108 numbers.
    expect(t).toHaveLength(108);
    expect(Math.max(...t.filter((_, i) => i % 3 === 2))).toBe(2.7);
    expect(prismTriangles(previewPolyline(w), 1, 1)).toEqual([]);
  });
});

const door = (id: string, over: Partial<Candidate> = {}): Candidate => ({ id, kind: 'door', confidence: 0.9, deviation: null, storey: 's1', notes: [], wall: 'w1', host: null, width: 0.9, height: 2.1, sill: 0, ...over });
const win = (id: string, over: Partial<Candidate> = {}): Candidate => ({ id, kind: 'window', confidence: 0.8, deviation: null, storey: 's1', notes: [], wall: 'w2', host: null, width: 1.2, height: 1.5, sill: 0.9, ...over });

describe('doors, windows and openings (Scan to BIM, S2)', () => {
  it('asks for the kinds ticked', () => {
    expect(kindsOf({ walls: true, slabs: false, doors: true, windows: false, openings: true })).toEqual(['wall', 'door', 'opening']);
    expect(kindsOf({ walls: false, slabs: false, doors: false, windows: false, openings: false })).toEqual([]);
  });
  it('groups openings by the kind they are to be made as, the person\'s over the engine\'s', () => {
    const list = [wall('w1'), door('d1'), win('n1'), door('d2', { confidence: 0.95 }), { ...door('o1'), kind: 'opening' as const }];
    const g = groupCandidates(list, { n1: 'opening' });
    expect(g.doors.map((c) => c.id)).toEqual(['d2', 'd1']);
    expect(g.windows).toEqual([]);
    expect(g.openings.map((c) => c.id)).toEqual(['o1', 'n1']);
    expect(g.walls.map((c) => c.id)).toEqual(['w1']);
    expect(kindOf(wall('w1'), { w1: 'door' })).toBe('wall');
  });
  it('finds the openings whose walls are not in the batch, not accepted and not in the model', () => {
    const d = door('d1');
    expect(wallsMissing([d], {}).map((c) => c.id)).toEqual(['d1']);
    expect(wallsMissing([d, wall('w1')], {})).toEqual([]);
    expect(wallsMissing([d], { w1: { accepted: 'WALL-1' } })).toEqual([]);
    expect(wallsMissing([door('d2', { host: 'WALL-9' })], {})).toEqual([]);
    expect(wallsMissing([wall('w5')], {})).toEqual([]);
  });
  it('sends a kind changed and a door or window type as overrides; never a type for a bare opening', () => {
    const s = { types: { d1: 'DT', n1: 'WT' } as Record<string, string>, kindOver: { n1: 'opening' as const }, slabType: '', createTypes: true, exteriorThickness: null };
    expect(acceptArgs([door('d1'), win('n1'), win('n2')], s)).toEqual({
      candidates: ['d1', 'n1', 'n2'], createTypes: true, overrides: { d1: { type: 'DT' }, n1: { kind: 'opening' } },
    });
  });
  it('gives an opening\'s box from its bottom to its head', () => {
    const p: PreviewItem = { id: 'd1', kind: 'door', accepted: null, base: 0.9, height: 1.5, outline: [[0, 0], [1.2, 0], [1.2, 0.2], [0, 0.2]] };
    expect(previewZ(p)).toEqual([0.9, 2.4]);
    expect(previewAxis(p)).toBeNull();
    expect(prismTriangles(previewPolyline(p), 0.9, 2.4)).toHaveLength(108);
  });
});

describe('columns, beams, stairs, pipes and ducts (Scan to BIM, S4)', () => {
  const member = (id: string, kind: Candidate['kind'], over: Partial<Candidate> = {}): Candidate =>
    ({ id, kind, confidence: 0.8, deviation: null, storey: 's1', notes: [], ...over });

  it('groups them, stairs with ramps and pipes with ducts, and asks for them by the ticks', () => {
    const g = groupCandidates([member('c', 'column'), member('b', 'beam'), member('r', 'ramp'), member('s', 'stair', { confidence: 0.9 }), member('d', 'duct'), member('p', 'pipe')]);
    expect(g.columns.map((c) => c.id)).toEqual(['c']);
    expect(g.beams.map((c) => c.id)).toEqual(['b']);
    expect(g.stairs.map((c) => c.id)).toEqual(['s', 'r']);
    expect(g.pipes.map((c) => c.id).sort()).toEqual(['d', 'p']);
    const ticks = { walls: false, slabs: false, doors: false, windows: false, openings: false };
    expect(kindsOf({ ...ticks, columns: true, beams: true, stairs: true, pipes: false })).toEqual(['column', 'beam', 'stair']);
    expect(kindsOf({ ...ticks, pipes: true })).toEqual(['pipe', 'duct']);
  });

  it('never accepts pipes or ducts without the system the person chose (or a service for a new one)', () => {
    const batch = [member('c', 'column'), member('p', 'pipe')];
    expect(needsSystem(batch, { system: '', service: '' })).toBe(true);
    expect(needsSystem([member('c', 'column')], { system: '', service: '' })).toBe(false);
    expect(needsSystem(batch, { system: 'sys1', service: '' })).toBe(false);
    const base = { types: { c: 'ct1', p: 'nope' }, slabType: '', createTypes: true, exteriorThickness: null };
    expect(acceptArgs(batch, { ...base, system: 'sys1', service: 'coldWater' })).toEqual({ candidates: ['c', 'p'], createTypes: true, overrides: { c: { type: 'ct1' } }, system: 'sys1' });
    expect(acceptArgs(batch, { ...base, system: '', service: 'drainage' })).toMatchObject({ service: 'drainage' });
    expect(acceptArgs([member('c', 'column')], { ...base, system: 'sys1', service: '' })).not.toHaveProperty('system');
    expect(isRun('duct')).toBe(true);
    expect(isRiser(member('v', 'pipe', { vertical: true }))).toBe(true);
    expect(isRiser(member('h', 'pipe', { vertical: false }))).toBe(false);
  });

  it('draws a member between its base and its top', () => {
    const p: PreviewItem = { id: 'b', kind: 'beam', accepted: null, base: 2.6, height: 0.4, outline: [[0, 3.875], [8, 3.875], [8, 4.125], [0, 4.125]] };
    expect(previewZ(p)).toEqual([2.6, 3]);
    expect(previewAxis(p)).toBeNull();
  });

  it('adds a detection round one candidate to the list, keeping the others and their ticks; a riser unticked', () => {
    useDetect.setState({ candidates: [wall('w1')], ticked: { w1: false } });
    const added = mergeDetection({ candidates: [wall('w1'), member('c9', 'column'), member('v', 'pipe', { vertical: true })], levels: [], mainDirection: null, planes: 0, points: 0, notes: [], seconds: 0 });
    expect(added.map((c) => c.id)).toEqual(['c9', 'v']);
    expect(useDetect.getState().candidates.map((c) => c.id)).toEqual(['w1', 'c9', 'v']);
    expect(useDetect.getState().ticked).toEqual({ w1: false, c9: true, v: false });
  });
});
