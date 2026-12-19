import { describe, expect, it } from 'vitest';
import { DRAFT_HISTORY, recordDraft, redoDraft, undoDraft, type DraftHistory, bodyFaces, needsSource, sourceMesh, diagonalDrop, facePart, splitFace, diagonalGrip, faceAtRay, faceDrag, knifePlanes, partAt, partEnds, pushOp, roleOp, rolePieceAt, ROLE_MENU, roleMenuCurrent, roleMenuOp, WALL_KINDS, sideParts, splitAt, wholeBoundary, removableTop, remapIds } from './edit';
import type { ShellKnife, ShellRead, ShellRolePiece, ShellSegment, ShellStorey } from './read';

const seg = (id: string, a: [number, number], b: [number, number], facing: ShellSegment['facing']): ShellSegment =>
  ({ id, a, b, length: Math.hypot(b[0] - a[0], b[1] - a[1]), facing, hole: false, axis: null });
const SIDES = [seg('l0s0', [0, 0], [12, 0], 'S'), seg('l0s1', [12, 0], [12, 9], 'E'), seg('l0s2', [12, 9], [0, 9], 'N'), seg('l0s3', [0, 9], [0, 0], 'W')];
const piece = (a: [number, number], b: [number, number], low: string, high: string, role: string, override = false): ShellRolePiece => ({ a, b, low, high, role, override });
const ROLES = [
  piece([6, 0], [6, 4.5], 'u1_a', 'u1_b', 'partition'),
  piece([6, 4.5], [6, 9], 'u1_c', 'u1_d', 'partition'),
  piece([6, 9], [6, 12], 'u1_c', 'u1_d', 'glazed', true),
  piece([0, 0], [6, 0], 'outside', 'u1_a', 'shell'),
];
const knife = (k: Partial<ShellKnife>): ShellKnife => ({
  id: 'k', dir: 'x', at: 0, kind: 'free', axis: null, offset: null, value: null, ref: '', label: '', auto: false, every: false, from: 0, to: 9,
  fromKnife: null, toKnife: null, a: [0, 0], b: [0, 9], ...k,
});
const storey = (extra: Partial<ShellStorey> = {}): ShellStorey => ({
  id: 's/P', storeyId: 'P', name: 'P', elevation: 0, height: 3, cut: 1.2, own: false, from: null, edits: [], orthogonal: true, base: [], rings: [],
  area: 108, segments: SIDES, terraces: [], cantilevers: [], problems: [], roles: ROLES, ...extra,
});
const AXES = { x: [{ name: 'A', at: 0 }, { name: 'B', at: 4.2 }], y: [{ name: '1', at: 0 }] };

describe('the segment brush in the shell (decision 3749)', () => {
  it('finds the piece under the pointer and paints it, or with Shift the whole boundary between its spaces', () => {
    const s = storey();
    const p = rolePieceAt(s, { x: 6.1, y: 2 }, 0.3)!;
    expect(p.low).toBe('u1_a');
    expect(rolePieceAt(s, { x: 3, y: 4 }, 0.3)).toBeNull();
    expect(roleOp(s, p, 'glazed', false)).toEqual({ op: { op: 'edge', storeyId: 'P', dir: 'x', at: 6, from: 0, to: 4.5, role: 'glazed' } });
    // A piece across y: at its y, from and to along x.
    expect(roleOp(s, ROLES[3]!, 'structural', false)).toEqual({ op: { op: 'edge', storeyId: 'P', dir: 'y', at: 0, from: 0, to: 6, role: 'structural' } });
    // Shift: the spaces' whole boundary; two pieces lie between u1_c and u1_d.
    expect(roleOp(s, ROLES[1]!, 'open', true)).toEqual({ op: { op: 'edge', storeyId: 'P', a: 'u1_c', b: 'u1_d', role: 'open' } });
    expect(wholeBoundary(s, ROLES[1]!)).toHaveLength(2);
    // From code: only a piece with a role of its own; the same role again changes nothing.
    expect(roleOp(s, ROLES[2]!, 'default', false)).toEqual({ op: { op: 'edge', storeyId: 'P', dir: 'x', at: 6, from: 9, to: 12, role: null } });
    expect('error' in roleOp(s, p, 'default', false)).toBe(true);
    expect('error' in roleOp(s, p, 'partition', false)).toBe(true);
    expect('error' in roleOp(s, piece([0, 0], [1, 0], 'outside', 'outside', 'none'), 'open', true)).toBe(true);
  });
});

describe('wall roles from context: the boundary menu (decision 3846)', () => {
  it('offers Wall, Open, Glass and Railing; Wall is the role from code; shell, structural and partition under Advanced', () => {
    expect(ROLE_MENU.map((m) => [m.id, m.brush])).toEqual([['wall', 'default'], ['open', 'open'], ['glass', 'glazed'], ['railing', 'railing']]);
    expect(ROLE_MENU.map((m) => m.label)).toEqual(['Wall', 'Open (no wall)', 'Glass', 'Railing']);
    expect([...WALL_KINDS]).toEqual(['shell', 'structural', 'partition']);
  });
  it('marks the piece\'s current choice: a wall worked out, or its own role', () => {
    expect(roleMenuCurrent(ROLES[0]!)).toEqual({ item: 'wall', kind: 'partition', own: false });
    expect(roleMenuCurrent(ROLES[2]!)).toEqual({ item: 'glass', kind: null, own: true });
    expect(roleMenuCurrent(ROLES[3]!)).toEqual({ item: 'wall', kind: 'shell', own: false });
    expect(roleMenuCurrent(piece([0, 0], [1, 0], 'a', 'b', 'structural', true))).toEqual({ item: 'wall', kind: 'structural', own: true });
    expect(roleMenuCurrent(piece([0, 0], [1, 0], 'a', 'b', 'railing', true))).toEqual({ item: 'railing', kind: null, own: true });
  });
  it('makes today\'s role op: a piece, or with Shift the whole boundary between the two rooms', () => {
    const s = storey();
    expect(roleMenuOp(s, ROLES[0]!, 'glass', false)).toEqual({ op: { op: 'edge', storeyId: 'P', dir: 'x', at: 6, from: 0, to: 4.5, role: 'glazed' } });
    expect(roleMenuOp(s, ROLES[0]!, 'open', true)).toEqual({ op: { op: 'edge', storeyId: 'P', a: 'u1_a', b: 'u1_b', role: 'open' } });
    expect(roleMenuOp(s, ROLES[0]!, 'railing', false)).toEqual({ op: { op: 'edge', storeyId: 'P', dir: 'x', at: 6, from: 0, to: 4.5, role: 'railing' } });
    // Wall on a piece with a role of its own: back to the role from code.
    expect(roleMenuOp(s, ROLES[2]!, 'wall', false)).toEqual({ op: { op: 'edge', storeyId: 'P', dir: 'x', at: 6, from: 9, to: 12, role: null } });
    // Wall on the whole boundary: every piece between the two rooms back to the role from code.
    expect(roleMenuOp(s, ROLES[1]!, 'wall', true)).toEqual({ op: { op: 'edge', storeyId: 'P', a: 'u1_c', b: 'u1_d', role: null } });
    // Wall on a wall worked out already: nothing to do (no error to show).
    expect(roleMenuOp(s, ROLES[0]!, 'wall', false)).toBeNull();
    // The same choice again: nothing to do either.
    expect(roleMenuOp(s, ROLES[2]!, 'glass', false)).toBeNull();
    // Advanced: an explicit wall kind.
    expect(roleMenuOp(s, ROLES[0]!, 'structural', false)).toEqual({ op: { op: 'edge', storeyId: 'P', dir: 'x', at: 6, from: 0, to: 4.5, role: 'structural' } });
    // A line with no room on either side: said.
    expect(roleMenuOp(s, piece([0, 0], [1, 0], 'outside', 'outside', 'none'), 'open', true)).toEqual({ error: 'That line has no space on either side.' });
  });
});

describe('part of a side pushed (decision 3751)', () => {
  it('splits a side on the module or an axis, finds the part under the pointer and pushes only it', () => {
    const south = SIDES[0]!;
    expect(splitAt(south, { x: 4.13, y: 0 }, AXES)).toBe(4.2); // onto axis B
    expect(splitAt(south, { x: 7.04, y: 0 }, AXES)).toBe(7);
    expect(splitAt(south, { x: 0.04, y: 0 }, AXES)).toBeNull(); // at an end
    expect(sideParts(south, [7, 4.2])).toEqual([[0, 4.2], [4.2, 7], [7, 12]]);
    expect(partAt(south, [4.2, 7], { x: 5, y: 0.1 })).toEqual([4.2, 7]);
    expect(partEnds(south, [4.2, 7])).toEqual([[4.2, 0], [7, 0]]);
    expect(partEnds(SIDES[1]!, [2, 3])).toEqual([[12, 2], [12, 3]]);
    const s = storey();
    expect(pushOp(s, south, -2, false, [4.2, 7])).toEqual({ op: 'push', storeyId: 'P', segment: 'l0s0', by: -2, above: false, from: 4.2, to: 7 });
    // The whole side: an ordinary push.
    expect(pushOp(s, south, 1, true, [0, 12])).toEqual({ op: 'push', storeyId: 'P', segment: 'l0s0', by: 1, above: true });
    expect(pushOp(s, south, 1, true, null)).toEqual({ op: 'push', storeyId: 'P', segment: 'l0s0', by: 1, above: true });
  });
});

describe('a diagonal knife dragged (decision 3751)', () => {
  const d = knife({ id: 'k3', dir: 'd', a: [0, 0], b: [6, 6], pa: [1, 1], pb: [5, 5] });
  const x = knife({ id: 'k1', dir: 'x', at: 8, a: [8, 0], b: [8, 9] });
  const s = storey({ knives: [d, x] });
  it('takes an end or the body', () => {
    expect(diagonalGrip(d, { x: 1.1, y: 1 }, 0.3)).toBe('a');
    expect(diagonalGrip(d, { x: 5, y: 4.9 }, 0.3)).toBe('b');
    expect(diagonalGrip(d, { x: 3, y: 3.1 }, 0.3)).toBe('body');
    expect(diagonalGrip(d, { x: 3, y: 5 }, 0.3)).toBeNull();
  });
  it('moves an end on the module, onto another knife as a T, or the body by a step on the module', () => {
    expect(diagonalDrop(d, 'b', { x: 5, y: 5 }, { x: 6.33, y: 4.96 }, s, 0.3)!.op).toEqual({ op: 'setKnife', id: 'k3', a: [1, 1], b: [6.3, 5], to: null });
    // Dropped near the knife at x 8: onto its line, stopping there.
    expect(diagonalDrop(d, 'b', { x: 5, y: 5 }, { x: 7.85, y: 6.04 }, s, 0.3)!.op).toEqual({ op: 'setKnife', id: 'k3', a: [1, 1], b: [8, 6], to: 'k1' });
    expect(diagonalDrop(d, 'a', { x: 1, y: 1 }, { x: 0.52, y: 2.01 }, s, 0.3)!.op).toEqual({ op: 'setKnife', id: 'k3', a: [0.5, 2], b: [5, 5], from: null });
    expect(diagonalDrop(d, 'body', { x: 3, y: 3 }, { x: 4.04, y: 2.49 }, s, 0.3)!.op).toEqual({ op: 'setKnife', id: 'k3', a: [2, 0.5], b: [6, 4.5] });
    expect(diagonalDrop(d, 'body', { x: 3, y: 3 }, { x: 3.02, y: 3.01 }, s, 0.3)).toBeNull();
    // Both ends on one point: refused.
    expect(diagonalDrop(d, 'b', { x: 5, y: 5 }, { x: 1.02, y: 1.01 }, s, 0.3)).toBeNull();
  });
});

describe('the body in 3D (decision 3750)', () => {
  const read = {
    axes: AXES,
    storeys: [storey(), storey({ storeyId: 'E', name: 'E', elevation: 3, height: 3, knives: [knife({ id: 'k1', at: 6, a: [6, 0], b: [6, 9] })] })],
  } as unknown as ShellRead;
  it('gives each storey band its faces and the knives their planes', () => {
    const faces = bodyFaces(read);
    expect(faces).toHaveLength(8);
    expect(faces[5]).toMatchObject({ storey: 1, z0: 3, z1: 6 });
    expect(knifePlanes(read)).toEqual([{ id: 'k1', a: [6, 0], b: [6, 9], z0: 3, z1: 6, storey: 1 }]);
  });
  it('finds the face a ray meets first, on its storey band', () => {
    const faces = bodyFaces(read);
    // From the south, looking north at 4.5 m high: the upper storey's south face.
    const hit = faceAtRay(faces, { x: 5, y: -20, z: 4.5 }, { x: 0, y: 1, z: 0 })!;
    expect(hit.face.seg.id).toBe('l0s0');
    expect(hit.face.storey).toBe(1);
    expect(hit.point).toEqual({ x: 5, y: 0, z: 4.5 });
    // Past the body's end: nothing.
    expect(faceAtRay(faces, { x: 20, y: -20, z: 1 }, { x: 0, y: 1, z: 0 })).toBeNull();
    expect(faceAtRay(faces, { x: 5, y: -20, z: 7 }, { x: 0, y: 1, z: 0 })).toBeNull();
  });
  it('drags a face along its normal where the pointer\'s ray meets its vertical plane, snapped as in plan', () => {
    const face = bodyFaces(read)[4]!; // the upper south face
    // A ray from above the south, crossing the face's normal line 2 m out: pulled out 2 m.
    const r = faceDrag(face, { x: 5, y: 0, z: 4.5 }, { x: 5, y: -12, z: 14 }, { x: 0, y: 10, z: -9.5 }, AXES)!;
    expect(r.by).toBeCloseTo(2, 6);
    expect(r.at).toBeCloseTo(-2, 6);
    // A ray along the normal's line: no answer.
    expect(faceDrag(face, { x: 5, y: 0, z: 4.5 }, { x: 5, y: -9, z: 4.5 }, { x: 0, y: 1, z: 0 }, AXES)).toBeNull();
  });
});

describe('the roles brush on a cut storey (decision 3773)', () => {
  it('paints a piece of a leaning line by its two points, and the whole boundary as on a grid storey', () => {
    const lean = piece([12, 2.25], [10.5, 6.75], 'liv', 'outside', 'shell');
    const s = storey({ orthogonal: false, roles: [{ ...lean, dir: 'd' }] });
    expect(rolePieceAt(s, { x: 11.3, y: 4.5 }, 0.3)).not.toBeNull();
    expect(roleOp(s, s.roles![0]!, 'glazed', false)).toEqual({ op: { op: 'edge', storeyId: 'P', p: [12, 2.25], q: [10.5, 6.75], role: 'glazed' } });
    expect(roleOp(s, s.roles![0]!, 'glazed', true)).toEqual({ op: { op: 'edge', storeyId: 'P', a: 'liv', b: 'outside', role: 'glazed' } });
  });
});

describe('a face split in 3D (decision 3774)', () => {
  it('splits a face where Alt-click hit it, on an axis within reach, and drags only the part under the pointer', () => {
    const face = { storey: 0, seg: SIDES[0]!, z0: 0, z1: 3 };
    const axes = { x: [{ name: 'B', at: 4.2 }], y: [] };
    const once = splitFace(face, 'P', {}, { x: 4.1, y: 0 }, axes)!;
    expect(once['P:l0s0']).toEqual([4.2]);
    const twice = splitFace(face, 'P', once, { x: 8.04, y: 0 }, axes)!;
    expect(twice['P:l0s0']).toEqual([4.2, 8]);
    expect(splitFace(face, 'P', twice, { x: 0.04, y: 0 }, axes)).toBeNull();
    expect(facePart(face, 'P', twice, { x: 6, y: 0 })).toEqual([4.2, 8]);
    expect(facePart(face, 'P', {}, { x: 6, y: 0 })).toBeNull();
    expect(pushOp(storey(), face.seg, 1.5, false, facePart(face, 'P', twice, { x: 6, y: 0 }))).toEqual({ op: 'push', storeyId: 'P', segment: 'l0s0', by: 1.5, above: false, from: 4.2, to: 8 });
  });
});

describe('the source solid, before it is cut (decision 3785)', () => {
  it('is asked for only in edit mode, when the read names another body', () => {
    expect(needsSource(true, 'a1', null)).toBe(true);
    expect(needsSource(true, 'a1', 'a1')).toBe(false);
    expect(needsSource(true, 'b2', 'a1')).toBe(true);
    expect(needsSource(false, 'b2', 'a1')).toBe(false);
    expect(needsSource(true, null, 'a1')).toBe(false);
  });
  it('merges its bodies into one indexed mesh, the second body indexed after the first', () => {
    const tri = (z: number) => ({ positions: [0, 0, z, 1, 0, z, 0, 1, z], indices: [0, 1, 2], edges: [0, 0, z, 1, 0, z], volume: 0 });
    const m = sourceMesh({ ok: true, key: 'k', volume: 0, bodies: [tri(0), tri(3)] });
    expect(m.positions).toHaveLength(18);
    expect(m.indices).toEqual([0, 1, 2, 3, 4, 5]);
    expect(m.edges).toEqual([0, 0, 0, 1, 0, 0, 0, 0, 3, 1, 0, 3]);
    expect(sourceMesh(null)).toEqual({ positions: [], indices: [], edges: [] });
  });
});

describe('the draft\'s own history in edit mode (decision 3844)', () => {
  it('steps back and forward through the drafts; a new gesture drops what was undone', () => {
    let h: DraftHistory<number> = { back: [], forward: [] };
    expect(undoDraft(h, 0)).toBeNull();
    h = recordDraft(h, 0);
    h = recordDraft(h, 1);
    const u = undoDraft(h, 2)!;
    expect(u.spec).toBe(1);
    const u2 = undoDraft(u.history, 1)!;
    expect(u2.spec).toBe(0);
    const r = redoDraft(u2.history, 0)!;
    expect(r.spec).toBe(1);
    expect(recordDraft(r.history, 1).forward).toEqual([]);
  });

  it('keeps at most a hundred drafts', () => {
    let h: DraftHistory<number> = { back: [], forward: [] };
    for (let i = 0; i < 150; i++) h = recordDraft(h, i);
    expect(h.back.length).toBe(DRAFT_HISTORY);
    expect(h.back[0]).toBe(50);
  });
});

describe('add storey above (decision 3885)', () => {
  const storey = (storeyId: string) => ({ storeyId }) as unknown as ShellStorey;
  const read = (...ids: string[]) => ({ storeys: ids.map(storey) }) as unknown as ShellRead;
  const made = (id: string) => ({ id, name: id, elevation: 3, height: 3 });

  it('lets the top storey go only when this session made it', () => {
    expect(removableTop(read('g', 'l1'), [made('l1')])?.id).toBe('l1');
    expect(removableTop(read('g', 'l1'), [])).toBeNull();
    expect(removableTop(read('g', 'l1', 'l2'), [made('l1')])).toBeNull();
    expect(removableTop(null, [made('l1')])).toBeNull();
  });

  it('renames storey ids through a spec, as keys and as values', () => {
    const spec = { knives: [{ id: 'k3', storeys: ['old'] }], assign: { old: { 'A.1': 'hall_2' } }, edges: [{ storeyId: 'old', a: 'x' }] };
    expect(remapIds(spec, { old: 'new' })).toEqual({ knives: [{ id: 'k3', storeys: ['new'] }], assign: { new: { 'A.1': 'hall_2' } }, edges: [{ storeyId: 'new', a: 'x' }] });
    expect(remapIds(spec, {})).toBe(spec);
  });
});
