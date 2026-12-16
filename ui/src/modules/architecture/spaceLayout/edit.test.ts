import { describe, expect, it } from 'vitest';
import type { LayoutRead, LayoutSegment, LayoutStorey } from './read';
import {
  addStorey, blockSize, brushSquare, cut, drop, gridOf, snapRect, lock, lockedOf, moveCut, paint, posText, rectsOf, runOf, segmentAt,
  setRole, snap, statements, swap, writeStoreys, type Doc,
} from './edit';

/** The space layout editor's gestures (docs/plan-space-layout.md §1.1, stage 2): each one's text, as the engine would read it. */

type Kind = 'room' | 'stair' | 'outdoor';
const AXES = { x: [{ name: 'A', at: 0 }, { name: 'B', at: 4.2 }, { name: 'C', at: 7.8 }], y: [{ name: '1', at: 0 }, { name: '2', at: 3.6 }, { name: '3', at: 7.8 }] };

/** A storey as the engine reads it: its spaces' rectangles and the pieces between cells (low west or south, high east or north). */
function storey(name: string, spaces: [string, Kind, [number, number, number, number][]][]): LayoutStorey {
  const s: LayoutStorey = {
    name, roomArea: 0, outdoorArea: 0,
    spaces: spaces.map(([id, kind, rects]) => ({ id, kind, function: '', name: id, area: 0, rects, outline: [], seed: [0, 0], connected: true })),
    segments: [], runs: [], silhouette: { loops: [], area: 0, tees: [] },
  };
  const g = gridOf(s);
  const O = (i: number, j: number) => g.own[i]?.[j] ?? 'outside';
  const segs: LayoutSegment[] = [];
  const nx = g.xs.length - 1, ny = g.ys.length - 1;
  for (let i = 0; i <= nx; i++) for (let j = 0; j < ny; j++) {
    const [w, e] = [i > 0 ? O(i - 1, j) : 'outside', i < nx ? O(i, j) : 'outside'];
    if (w !== e) segs.push({ a: [g.xs[i] / 1000, g.ys[j] / 1000], b: [g.xs[i] / 1000, g.ys[j + 1] / 1000], low: w, high: e, role: 'partition', override: false });
  }
  for (let j = 0; j <= ny; j++) for (let i = 0; i < nx; i++) {
    const [so, no] = [j > 0 ? O(i, j - 1) : 'outside', j < ny ? O(i, j) : 'outside'];
    if (so !== no) segs.push({ a: [g.xs[i] / 1000, g.ys[j] / 1000], b: [g.xs[i + 1] / 1000, g.ys[j] / 1000], low: so, high: no, role: 'partition', override: false });
  }
  s.segments = segs;
  return s;
}

const HEAD = `x: A=0, B=+4.20, C=+3.60
y: 1=0, 2=+3.60, 3=+4.20

# the programme
living  = room Living 28
kitchen = room Kitchen 12
hall    = room Circulation 6
stair   = stair
`;

/** Ground floor: kitchen south-west, living north-west, hall south-east, stair north-east (one bay each). */
const P = storey('P', [
  ['kitchen', 'room', [[0, 0, 4.2, 3.6]]],
  ['living', 'room', [[0, 3.6, 4.2, 7.8]]],
  ['hall', 'room', [[4.2, 0, 7.8, 3.6]]],
  ['stair', 'stair', [[4.2, 3.6, 7.8, 7.8]]],
]);
const TEXT = `${HEAD}
P: x@B [ y@2 [kitchen, living], y@2 [hall, stair] ]   # the ground floor
P edge kitchen|living: open
`;
const read = (storeys: LayoutStorey[], extra: Partial<LayoutRead> = {}): LayoutRead => ({
  ok: true, errors: [], warnings: [], axes: AXES, storeys, module: 0.1,
  programme: [
    { id: 'living', kind: 'room', function: 'Living', name: 'Living', target: 28, declared: true },
    { id: 'kitchen', kind: 'room', function: 'Kitchen', name: 'Kitchen', target: 12, declared: true },
    { id: 'hall', kind: 'room', function: 'Circulation', name: 'Hall', target: 6, declared: true },
    { id: 'stair', kind: 'stair', function: 'Circulation', name: 'Stair', target: null, declared: true },
  ],
  locked: [], ...extra,
});
const doc = (text = TEXT, storeys = [P], extra: Partial<LayoutRead> = {}): Doc => ({ text, read: read(storeys, extra) });
const blocks = (text: string, s = 'P') => text.split('\n').filter((l) => l.startsWith(`${s} + `));

describe('positions and the text', () => {
  it('writes axes by name, metres otherwise, a number named as an axis with .0, a negative one as a difference', () => {
    expect(posText(AXES, 'x', 4200)).toBe('B');
    expect(posText(AXES, 'x', 2500)).toBe('2.5');
    expect(posText(AXES, 'y', 2000)).toBe('2.0');
    expect(posText(AXES, 'y', -1200)).toBe('0-1.2');
  });

  it('snaps to an axis within reach, else to the module', () => {
    expect(snap(AXES, 'x', 4050, 100, 300)).toEqual({ at: 4200, axis: 'B' });
    expect(snap(AXES, 'x', 2449, 100, 300)).toEqual({ at: 2400, axis: null });
  });

  it('reads the statements as the engine does: a tree over several lines, comments left out', () => {
    const st = statements('x: A=0\n# note\nP: x@A [a,\n  b]\nP + c: A..B, 1..2\nP edge a|b: open\nlock: stair');
    expect(st.map((s) => [s.kind, s.from, s.to])).toEqual([['axis', 0, 0], ['tree', 2, 3], ['block', 4, 4], ['edge', 5, 5], ['lock', 6, 6]]);
  });

  it('rewrites a storey as blocks where its tree was, keeping comments, the programme and its edges', () => {
    const t = writeStoreys(TEXT, AXES, new Map([['P', gridOf(P)]]), () => ['kitchen', 'living', 'hall', 'stair']);
    expect(t).toBe(`${HEAD}
P + kitchen: A..B, 1..2
P + living: A..B, 2..3
P + hall: B..C, 1..2
P + stair: B..C, 2..3
P edge kitchen|living: open
`);
  });

  it('merges a space\'s cells into few rectangles', () => {
    const L = storey('P', [['living', 'room', [[0, 0, 4.2, 3.6], [0, 3.6, 7.8, 7.8]]]]);
    expect(rectsOf(gridOf(L), 'living')).toEqual([{ x1: 0, y1: 0, x2: 4200, y2: 7800 }, { x1: 4200, y1: 3600, x2: 7800, y2: 7800 }]);
  });
});

describe('the gestures', () => {
  it('Cut: a line across the living room snaps to the module and makes the smaller side a new room', () => {
    const r = cut(doc(), 0, { x: 0.5, y: 5.04 }, { x: 3.9, y: 5.12 });
    expect(r.error).toBeUndefined();
    expect(blocks(r.text!)).toEqual(['P + kitchen: A..B, 1..2', 'P + living: A..B, 5.1..3', 'P + hall: B..C, 1..2', 'P + stair: B..C, 2..3', 'P + room1: A..B, 2..5.1']);
    expect(r.text).toContain('stair   = stair\nroom1 = room\n');
  });

  it('Cut: near an axis the line takes the axis; a locked room is not cut; a line along a side cuts nothing', () => {
    const big = storey('P', [['living', 'room', [[0, 0, 7.8, 3.6]]]]);
    const r = cut(doc(TEXT, [big]), 0, { x: 4.1, y: 0.4 }, { x: 4.05, y: 3.2 });
    expect(blocks(r.text!)).toEqual(['P + living: A..B, 1..2', 'P + room1: B..C, 1..2']);
    expect(cut(doc(TEXT, [P], { locked: ['living'] }), 0, { x: 0.5, y: 5 }, { x: 3.9, y: 5 }).error).toMatch(/is locked/);
    expect(cut(doc(), 0, { x: 0.5, y: 3.62 }, { x: 3.9, y: 3.62 }).error).toMatch(/cross the room/);
  });

  it('Move a cut: the kitchen–living line moved up 0.90 m: the kitchen grows, the living room shrinks, the edge stays theirs', () => {
    const seg = segmentAt(P, { x: 2, y: 3.62 }, 0.2)!.seg;
    expect([seg.low, seg.high]).toEqual(['kitchen', 'living']);
    expect(runOf(P, seg)).toEqual({ dir: 'y', at: 3600, from: 0, to: 4200, low: 'kitchen', high: 'living' });
    const r = moveCut(doc(), 0, seg, 4.48);
    expect(blocks(r.text!)).toEqual(['P + kitchen: A..B, 1..4.5', 'P + living: A..B, 4.5..3', 'P + hall: B..C, 1..2', 'P + stair: B..C, 2..3']);
    expect(r.text).toContain('P edge kitchen|living: open');
  });

  it('Move a cut: stops where the other side ends (topology kept) and refuses a locked side', () => {
    const seg = segmentAt(P, { x: 2, y: 3.6 }, 0.2)!.seg;
    expect(moveCut(doc(), 0, seg, 9).error).toMatch(/would be gone/);
    expect(moveCut(doc(TEXT, [P], { locked: ['kitchen'] }), 0, seg, 4.5).error).toMatch(/is locked/);
    // An outline line moved out: the room grows into empty cells.
    const west = segmentAt(P, { x: 0, y: 1 }, 0.2)!.seg;
    expect([west.low, west.high]).toEqual(['outside', 'kitchen']);
    expect(blocks(moveCut(doc(), 0, west, -1.2).text!)[0]).toBe('P + kitchen: 0-1.2..B, 1..2');
  });

  it('Move a cut: an edge line on the old line moves with it', () => {
    const text = `${TEXT}P edge y=2 A..B: glazed\n`;
    const seg = segmentAt(P, { x: 2, y: 3.6 }, 0.2)!.seg;
    expect(moveCut(doc(text), 0, seg, 4.5).text).toContain('P edge y=4.5 A..B: glazed');
  });

  it('Drop: a block sized to its target area on the free cells only, a new space added to the programme', () => {
    expect(blockSize(12, 100)).toEqual({ w: 3500, h: 3400 });
    const r = drop(doc(), 0, 'terrace', { x: 9.5, y: 2 });
    expect(r.error).toBeUndefined();
    // 12 m²: 3.50 × 3.40 round the point, on the module (C..11.3, 0.3..3.7), its south and north sides snapped onto axes 1 and 2 close by.
    expect(blocks(r.text!).at(-1)).toBe('P + terrace: C..11.3, 1..2');
    expect(blocks(drop(doc(), 0, 'terrace', { x: 9.5, y: 2 }, { reach: 50 }).text!).at(-1)).toBe('P + terrace: C..11.3, 0.3..3.7');
    expect(r.text).toContain('terrace = room');
    expect(drop(doc(), 0, 'wc', { x: 2, y: 2 }).error).toMatch(/No free cells/);
  });

  it('Drop: a block\'s sides snap to the axes and lines close by, never past each other', () => {
    const g = { xs: [0, 4200, 7800], ys: [0, 3600, 7800], own: [] };
    const axes = { x: [{ name: 'A', at: 0 }], y: [{ name: '3', at: 9 }] };
    // A stair dropped by the top of the outline: 0.1 m past axis 3 and 0.3 m inside axis A, pulled onto them.
    expect(snapRect({ x1: 300, y1: 7200, x2: 2700, y2: 9100 }, g, axes, 300)).toEqual({ x1: 0, y1: 7200, x2: 2700, y2: 9000 });
    // Nothing within reach: as it was; a side that would pass the other: as it was.
    expect(snapRect({ x1: 1000, y1: 1000, x2: 2000, y2: 2000 }, g, axes, 300)).toEqual({ x1: 1000, y1: 1000, x2: 2000, y2: 2000 });
    expect(snapRect({ x1: 7700, y1: 1000, x2: 7900, y2: 2000 }, g, axes, 300)).toEqual({ x1: 7700, y1: 1000, x2: 7900, y2: 2000 });
  });

  it('Paint: squares brushed into a room make an L; a locked room\'s cells are left alone; erasing empties', () => {
    const sq = [brushSquare({ x: 4.3, y: 0.1 }, 0.6, 100), brushSquare({ x: 4.9, y: 0.1 }, 0.6, 100)];
    expect(sq[0]).toEqual({ x1: 4200, y1: 0, x2: 4800, y2: 600 });
    const r = paint(doc(), 0, 'kitchen', sq);
    expect(blocks(r.text!)).toEqual(['P + kitchen: A..5.4, 1..0.6', 'P + kitchen: A..B, 0.6..2', 'P + living: A..B, 2..3', 'P + hall: 5.4..C, 1..2', 'P + hall: B..5.4, 0.6..2', 'P + stair: B..C, 2..3']);
    expect(paint(doc(TEXT, [P], { locked: ['hall'] }), 0, 'kitchen', sq).error).toBe('Nothing changed.');
    expect(blocks(paint(doc(), 0, null, [{ x1: 0, y1: 0, x2: 600, y2: 600 }]).text!)[0]).toBe('P + kitchen: 0.6..B, 1..2');
  });

  it('Swap: two rooms of similar size exchange places; very different ones are refused', () => {
    const r = swap(doc(), 0, 'kitchen', 'hall');
    expect(blocks(r.text!)).toEqual(['P + kitchen: B..C, 1..2', 'P + living: A..B, 2..3', 'P + hall: A..B, 1..2', 'P + stair: B..C, 2..3']);
    const small = storey('P', [['kitchen', 'room', [[0, 0, 1, 1]]], ['hall', 'room', [[1, 0, 4, 3]]]]);
    expect(swap(doc(TEXT, [small]), 0, 'kitchen', 'hall').error).toMatch(/too different/);
  });

  it('Lock: the word locked on the space\'s programme line (as Adjust reads it), kept by later gestures', () => {
    const r = lock(doc(), 'stair', true);
    expect(lockedOf(r.text!)).toEqual(['stair']);
    expect(r.text).toContain('stair   = stair locked\n');
    const both = lock(doc(r.text!), 'hall', true).text!;
    expect(both).toContain('hall    = room Circulation 6 locked\n');
    expect(lockedOf(lock(doc(both), 'stair', false).text!)).toEqual(['hall']);
    expect(lock(doc(both), 'stair', false).text).toContain('stair   = stair\n');
    expect(swap(doc(both, [P], { locked: ['stair', 'hall'] }), 0, 'kitchen', 'hall').error).toMatch(/is locked/);
    // A name in quotes keeps its word; a space with no programme line gets one.
    expect(lockedOf('a = room "Locked room"')).toEqual([]);
    expect(lock(doc(), 'wc', true).text).toContain('wc = room locked');
  });

  it('The segment brush: a piece by its line, a whole boundary by its spaces, back to the default', () => {
    const seg = segmentAt(P, { x: 4.2, y: 1 }, 0.2)!.seg;
    const one = setRole(doc(), 0, seg, 'glazed');
    expect(one.text).toContain('P edge x=B 1..2: glazed');
    const again = setRole(doc(one.text!), 0, seg, 'open');
    expect(again.text!.match(/P edge x=B/g)).toHaveLength(1);
    expect(setRole(doc(again.text!), 0, seg, null).text).not.toContain('x=B');
    expect(setRole(doc(), 0, seg, 'open', true).text).toContain('P edge kitchen|hall: open');
  });
});

describe('floors', () => {
  const E = storey('E', [['bed', 'room', [[0, 0, 4.2, 7.8]]], ['bath', 'room', [[4.2, 0, 7.8, 3.6]]], ['stair', 'stair', [[4.2, 3.6, 7.8, 7.8]]]]);
  const TWO = `${TEXT}\nE: x@B [bed, y@2 [bath, stair]]\n`;

  it('the stair moved on one floor is moved on all', () => {
    const r = drop(doc(TWO, [P, E]), 1, 'stair', { x: 9.9, y: 2.1 });
    expect(r.error).toBeUndefined();
    const [p, e] = [blocks(r.text!, 'P'), blocks(r.text!, 'E')];
    const stairP = p.find((l) => l.includes('stair'))!, stairE = e.find((l) => l.includes('stair'))!;
    expect(stairP.replace('P', '')).toBe(stairE.replace('E', ''));
    expect(stairE).toMatch(/^E \+ stair: 8\.6\.\./);
  });

  it('a new storey takes the stair where it is and the rest of the top floor as one room', () => {
    const r = addStorey(doc(), 'E');
    expect(blocks(r.text!, 'E')).toEqual(['E + stair: B..C, 2..3', 'E + room1: A..C, 1..2', 'E + room1: A..B, 2..3']);
    expect(r.text).toContain('room1 = room');
  });
});
