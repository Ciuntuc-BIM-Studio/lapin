import { describe, expect, it } from 'vitest';
import { areaOf, areaOfCells, giveOps, joinOps, labelLines, layoutLabel, nameOps, nextRoomId, fitLabel, roomLabels, roomsOnStorey, roomsGesture, spanAt, targetMet, unnamedAreas, usageOf, usageOfRoom } from './rooms';
import type { ShellCell, ShellKnife, ShellRoom, ShellSegment, ShellStorey } from './read';

const seg = (id: string, a: [number, number], b: [number, number]): ShellSegment =>
  ({ id, a, b, length: Math.hypot(b[0] - a[0], b[1] - a[1]), facing: null, hole: false, axis: null });
const knife = (id: string, dir: 'x' | 'y', at: number, from: number, to: number, auto = false): ShellKnife => ({
  id, dir, at, kind: auto ? 'axis' : 'free', axis: auto ? id : null, offset: null, value: null, ref: String(at), label: at.toFixed(2), auto, every: false,
  from, to, fromKnife: null, toKnife: null, a: dir === 'x' ? [at, from] : [from, at], b: dir === 'x' ? [at, to] : [to, at],
});
const cell = (id: string, [x1, y1, x2, y2]: [number, number, number, number], space: string | null = null, extra: Partial<ShellCell> = {}): ShellCell =>
  ({ id, area: (x2 - x1) * (y2 - y1), seed: [(x1 + x2) / 2, (y1 + y2) / 2], space, rects: [[x1, y1, x2, y2]], ...extra });

// A 12 × 9 storey cut by the grid's axis 2 at x 6 into a west and an east half, the east half cut again at y 4.5 by a knife.
const AXES = { x: [{ name: '1', at: 0 }, { name: '2', at: 6 }, { name: '3', at: 12 }], y: [{ name: 'A', at: 0 }, { name: 'B', at: 9 }] };
const storey = (cells: ShellCell[]): ShellStorey => ({
  id: 's/P', storeyId: 'P', name: 'Ground floor', elevation: 0, height: 3, cut: 1.2, own: false, from: null, edits: [], orthogonal: true, base: [], rings: [],
  area: 108, segments: [seg('s0', [0, 0], [12, 0]), seg('s1', [12, 0], [12, 9]), seg('s2', [12, 9], [0, 9]), seg('s3', [0, 9], [0, 0])],
  terraces: [], cantilevers: [], problems: [],
  knives: [knife('2', 'x', 6, 0, 9, true), knife('k1', 'y', 4.5, 6, 12)],
  cells,
});
const PROGRAMME: ShellRoom[] = [
  { id: 'living', kind: 'room', function: 'Living', name: 'Living room', target: 50, area: 54, storeys: { P: 54 } },
  { id: 'kitchen', kind: 'room', function: 'Kitchen', name: 'Kitchen', target: null, area: 27, storeys: { P: 27 } },
];
const MIN = 0.5, REACH = 0.3;

describe('rooms first (decision 3847): a line splits, a click names, a drag joins', () => {
  const st = storey([cell('1.A', [0, 0, 6, 9], 'living'), cell('2.A', [6, 0, 12, 4.5]), cell('2.k1', [6, 4.5, 12, 9])]);

  it('splits a room by a line drawn across it: a knife, T-ed on the lines its ends touch, free on the module or on an axis', () => {
    // From the axis at x 6 to the east façade, at y 2.03: a knife across y at 2.0, starting on the axis (a T).
    const g = roomsGesture(st, [{ x: 6.05, y: 2.03 }, { x: 9, y: 2.03 }, { x: 12.1, y: 2.03 }], AXES, REACH, MIN);
    expect(g).toEqual({ kind: 'split', knife: { dir: 'y', at: 2, from: '2' } });
    // Across the west room from façade to façade, near nothing: free on the module, to the footprint.
    expect(roomsGesture(st, [{ x: 3.02, y: -0.5 }, { x: 3.02, y: 9.5 }], AXES, REACH, MIN)).toEqual({ kind: 'split', knife: { dir: 'x', at: 3 } });
    // Near an axis: it takes the axis.
    expect(roomsGesture(st, [{ x: 6.1, y: 1 }, { x: 6.1, y: 8 }], AXES, REACH, MIN)).toEqual({ kind: 'split', knife: { dir: 'x', axis: '2' } });
    // Inside one area, even from its middle: a split, not a join.
    expect(roomsGesture(st, [{ x: 1, y: 3 }, { x: 5, y: 3 }], AXES, REACH, MIN)?.kind).toBe('split');
  });

  it('names an area by a click: the box opens on the cell clicked, and its edits are one draft step', () => {
    expect(roomsGesture(st, [{ x: 9, y: 2 }, { x: 9.1, y: 2 }], AXES, REACH, MIN)).toEqual({ kind: 'click', cell: '2.A' });
    expect(roomsGesture(st, [{ x: 20, y: 2 }], AXES, REACH, MIN)).toBeNull();
    // An unnamed area: a new room, its id made here so the cells go to it in the same step.
    const area = areaOf(st, '2.A')!;
    expect(area).toEqual({ space: null, cells: ['2.A'], area: 27 });
    expect(nameOps(st, PROGRAMME, area, { use: 'Bedroom', name: 'Bedroom 1', target: 14 })).toEqual([
      { op: 'room', id: 'bedroom', kind: 'room', function: 'Bedroom', name: 'Bedroom 1', target: 14 },
      { op: 'assign', storeyId: 'P', cells: ['2.A'], space: 'bedroom' },
    ]);
    // A second kitchen is numbered, as the engine numbers it; a stair is a stair.
    expect(nameOps(st, PROGRAMME, area, { use: 'Kitchen', name: '', target: null })?.[0]).toEqual({ op: 'room', id: 'kitchen1', kind: 'room', function: 'Kitchen' });
    expect(nameOps(st, PROGRAMME, area, { use: 'stair', name: '', target: null })?.[0]).toEqual({ op: 'room', id: 'stair', kind: 'stair' });
    expect(nameOps(st, PROGRAMME, area, { use: 'outdoor', name: 'Terrace', target: null })?.[0]).toEqual({ op: 'room', id: 'terrace', kind: 'outdoor', function: 'terrace', name: 'Terrace' });
    // A named area: its room changed, only what differs; nothing when nothing differs.
    const living = areaOf(st, '1.A')!;
    expect(living.space).toBe('living');
    expect(nameOps(st, PROGRAMME, living, { use: 'Living', name: 'Living room', target: 50 })).toBeNull();
    expect(nameOps(st, PROGRAMME, living, { use: 'Living', name: 'Salon', target: null })).toEqual([{ op: 'room', id: 'living', name: 'Salon', target: null }]);
    // Given to a room already in the programme from the box's list, or unnamed again.
    expect(giveOps(st, area, 'kitchen')).toEqual([{ op: 'assign', storeyId: 'P', cells: ['2.A'], space: 'kitchen' }]);
    expect(giveOps(st, living, null)).toEqual([{ op: 'assign', storeyId: 'P', cells: ['1.A'], space: null }]);
    expect(giveOps(st, living, 'living')).toBeNull();
  });

  it('keeps the programme\'s words: functions, a stair, an outdoor space', () => {
    expect(usageOf('stair')).toEqual({ kind: 'stair', function: null });
    expect(usageOf('outdoor')).toEqual({ kind: 'outdoor', function: 'terrace' });
    expect(usageOf('Bath')).toEqual({ kind: 'room', function: 'Bath' });
    expect(usageOfRoom(PROGRAMME[0]!)).toBe('Living');
    expect(usageOfRoom({ kind: 'stair', function: null })).toBe('stair');
    expect(nextRoomId([{ id: 'room' }], 'room')).toBe('room1');
    expect(nextRoomId([], 'Bad word!')).toBe('badword');
  });

  it('joins areas by a drag from inside one into another: one room, no wall between', () => {
    // From the west (Living) into the unnamed south-east area, both ends clear of the lines.
    const g = roomsGesture(st, [{ x: 3, y: 2 }, { x: 5, y: 2 }, { x: 7, y: 2 }, { x: 9, y: 2 }], AXES, REACH, MIN);
    expect(g).toEqual({ kind: 'join', cells: ['1.A', '2.A'] });
    expect(joinOps(st, ['1.A', '2.A'])).toEqual({ ops: [{ op: 'assign', storeyId: 'P', cells: ['2.A'], space: 'living' }] });
    // Two unnamed areas joined: the name box opens for both (a room needs a name).
    expect(joinOps(st, ['2.A', '2.k1'])).toEqual({ pick: ['2.A', '2.k1'] });
    expect(areaOfCells(st, ['2.A', '2.k1'])).toEqual({ space: null, cells: ['2.A', '2.k1'], area: 54 });
    expect(areaOfCells(st, ['1.A'])?.space).toBe('living');
    // Two rooms: the second room's every cell on the storey goes to the first.
    const two = storey([cell('1.A', [0, 0, 6, 4.5], 'living'), cell('1.B', [0, 4.5, 6, 9], 'kitchen'), cell('2.A', [6, 0, 12, 4.5], 'kitchen'), cell('2.k1', [6, 4.5, 12, 9])]);
    expect(joinOps(two, ['1.A', '1.B'])).toEqual({ ops: [{ op: 'assign', storeyId: 'P', cells: ['1.B', '2.A'], space: 'living' }] });
    // Within one room: nothing to join.
    expect(joinOps(two, ['1.B', '2.A'])).toBeNull();
    // An end on a line: a line drawn, not a join.
    expect(roomsGesture(st, [{ x: 3, y: 2 }, { x: 6.05, y: 2 }], AXES, REACH, MIN)?.kind).toBe('split');
  });

  it('labels rooms by name, area and target, never by a cell\'s id', () => {
    const two = storey([cell('1.A', [0, 0, 6, 4.5], 'living'), cell('1.B', [0, 4.5, 6, 9], 'living'), cell('2.A', [6, 0, 12, 4.5]), cell('2.k1', [6, 4.5, 12, 9], null, { void: true })]);
    const checks = [{ need: 'living ≈ 50 m²', kind: 'area', ok: true, why: '', level: 'target', spaces: ['living'], storeys: ['Ground floor'] }];
    const labels = roomLabels(two, { programme: PROGRAMME, checks });
    expect(labels.map((l) => l.key)).toEqual(['r:living', 'c:2.A', 'v:2.k1']);
    const words = { unnamed: 'unnamed', doubleHeight: 'double height' };
    const text = labels.map((l) => labelLines(l, words));
    expect(text).toEqual([['Living room', '54.0 m² / 50 m² ✓'], ['unnamed', '27.0 m²'], ['double height', '27.0 m²']]);
    for (const [a, b] of text) expect(`${a} ${b}`).not.toMatch(/\d\.[A-Z]|k\d/);
    expect(labels[0]!.cells).toEqual(['1.A', '1.B']);
    // The checks name a storey by the layout's label (L1, L2…).
    expect(targetMet([{ ...checks[0]!, storeys: ['L1'] }], 'living', ['Ground floor', layoutLabel(0)])).toBe(true);
    expect(targetMet([{ ...checks[0]!, storeys: ['L2'] }], 'living', ['Ground floor', layoutLabel(0)])).toBeNull();
    expect(roomLabels(two, { programme: PROGRAMME, checks: [{ ...checks[0]!, storeys: ['L1'] }] }, 'L1')[0]!.ok).toBe(true);
    expect(targetMet([{ ...checks[0]!, ok: false }], 'living', 'Ground floor')).toBe(false);
    expect(unnamedAreas(two)).toEqual({ count: 1, area: 27 });
  });
});

describe('polish: labels fit their area, a join ends near a line', () => {
  it('fits a label: shrink, wrap the area line, drop the target, turn it, else leave it out', () => {
    const area = '6.8 m²', target = '/ 9 m² ✗';
    // Roomy: unchanged at the full size.
    expect(fitLabel('Living room', '54.0 m²', '/ 48 m² ✓', 240, 120)).toEqual({ lines: ['Living room', '54.0 m² / 48 m² ✓'], font: 11, rotate: false });
    // Narrower: the same two lines, smaller.
    const small = fitLabel('Hall', area, target, 90, 60)!;
    expect(small.lines).toEqual(['Hall', `${area} ${target}`]);
    expect(small.font).toBeLessThan(11);
    // Too narrow even at the smallest size: the area line wraps onto two.
    const wrapped = fitLabel('Hall', area, target, 62, 70)!;
    expect(wrapped.lines).toEqual(['Hall', area, target]);
    // Wrapped does not fit either: the target goes.
    const short = fitLabel('Hall', area, target, 62, 30)!;
    expect(short.lines).toEqual(['Hall', area]);
    // A tall narrow strip: the label turns to read along it.
    const rot = fitLabel('Hall', area, target, 28, 160)!;
    expect(rot.rotate).toBe(true);
    // Nothing fits: no label, never one spilling out.
    expect(fitLabel('Hall', area, target, 14, 14)).toBeNull();
  });

  it('measures the free span of an area through a point, over its rects or its rings', () => {
    expect(spanAt({ rects: [[0, 0, 1.5, 9]] }, { x: 0.75, y: 4 })).toEqual({ w: 1.5, h: 9 });
    expect(spanAt({ rects: [[0, 0, 4, 2], [4, 0, 6, 2]] }, { x: 1, y: 1 })).toEqual({ w: 6, h: 2 });
    const ring: [number, number][] = [[0, 0], [4, 0], [4, 2], [2, 2], [2, 6], [0, 6]];
    expect(spanAt({ rects: [], rings: [ring] }, { x: 1, y: 4 })).toEqual({ w: 2, h: 6 });
  });

  it('joins when the drag ends well inside another area even within reach of a line; else it draws a line', () => {
    const st = storey([cell('1.A', [0, 0, 6, 9], 'living'), cell('2.A', [6, 0, 12, 4.5]), cell('2.k1', [6, 4.5, 12, 9])]);
    // Ends 0.2 m inside the east area: 0.2 is within reach (0.3) of axis 2, yet beyond the margin 0.1: a join.
    expect(roomsGesture(st, [{ x: 3, y: 2 }, { x: 6.2, y: 2 }], AXES, REACH, MIN)).toEqual({ kind: 'join', cells: ['1.A', '2.A'] });
    // Within the margin of the edge: a line.
    expect(roomsGesture(st, [{ x: 3, y: 2 }, { x: 6.05, y: 2 }], AXES, REACH, MIN)?.kind).toBe('split');
    // Starting on a line: a line, whatever the end.
    expect(roomsGesture(st, [{ x: 5.9, y: 2 }, { x: 9, y: 2 }], AXES, REACH, MIN)?.kind).toBe('split');
    // Starting outside the footprint: a line.
    expect(roomsGesture(st, [{ x: -2, y: 2 }, { x: 9, y: 2 }], AXES, REACH, MIN)?.kind).toBe('split');
  });
});

describe('the rooms listed on a storey (Add storey above, decision 3885)', () => {
  // Two storeys after Add storey above: each room on its own storey, the stair on both, a bedroom just added with no area yet.
  const ROOMS: ShellRoom[] = [
    { id: 'hall', kind: 'room', function: 'Hall', name: 'Hall', target: null, area: 18, storeys: { P: 18 } },
    { id: 'stair', kind: 'stair', function: null, name: 'Stair', target: null, area: 10, storeys: { P: 5, E1: 5 } },
    { id: 'hall_2', kind: 'room', function: 'Hall', name: 'Hall', target: null, area: 18, storeys: { E1: 18 } },
    { id: 'bedroom', kind: 'room', function: 'Bedroom', name: 'Bedroom', target: 12, area: 0, storeys: {} },
    { id: 'bath', kind: 'room', function: 'Bath', name: 'Bath', target: null, area: 0, storeys: { P: 0 } },
  ];
  it('lists the rooms with cells on the storey, and those with no cells anywhere, each name once', () => {
    expect(roomsOnStorey(ROOMS, 'P').map((p) => p.id)).toEqual(['hall', 'stair', 'bedroom', 'bath']);
    expect(roomsOnStorey(ROOMS, 'E1').map((p) => p.id)).toEqual(['stair', 'hall_2', 'bedroom', 'bath']);
  });
  it('keeps the stairs too when asked (the name box: a stair goes on up)', () => {
    const only = ROOMS.filter((p) => p.id !== 'stair').concat({ ...ROOMS[1]!, storeys: { P: 5 } });
    expect(roomsOnStorey(only, 'E1').map((p) => p.id)).toEqual(['hall_2', 'bedroom', 'bath']);
    expect(roomsOnStorey(only, 'E1', { stairs: true }).map((p) => p.id)).toEqual(['hall_2', 'bedroom', 'bath', 'stair']);
  });
  it('leaves the programme as it is', () => {
    const copy = structuredClone(ROOMS);
    roomsOnStorey(ROOMS, 'E1');
    expect(ROOMS).toEqual(copy);
  });
});
