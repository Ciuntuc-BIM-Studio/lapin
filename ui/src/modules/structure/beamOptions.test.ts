import { beforeEach, describe, expect, it } from 'vitest';
const store = new Map<string, string>();
(globalThis as { localStorage?: unknown }).localStorage = { getItem: (k: string) => store.get(k) ?? null, setItem: (k: string, v: string) => void store.set(k, v), removeItem: (k: string) => void store.delete(k), clear: () => store.clear() };
import { beamArgs, columnArgs, columnLeanArgs, columnTopArgs, formatSlope, parseLean, parseSlope, parseToward, setBeamSlope, setBeamTopOffset, setBeamTopOffsetEnd, setColumnBaseOffset, setColumnTopOffset, setColumnTopLevel, setColumnHeight, useColumnTop, setColumnLean, setColumnLeanToward, slopeOfBeam, useBeamPrefs, useBeamSlope, useColumnLean, useColumnPrefs, setColumnTopClick, useColumnTopClick } from './beamOptions';
import { leanFromTop, leanGhost } from './columnAnchor';

describe('The Beam tool\'s top offset (report #185)', () => {
  beforeEach(() => { store.clear(); useBeamPrefs.setState({ topOffset: 0 }); });
  it('sends nothing at 0 (a beam as before) and the offset when one is set, as the Properties panel keeps it', () => {
    expect(beamArgs()).toEqual({});
    setBeamTopOffset(-0.3);
    expect(beamArgs()).toEqual({ topOffset: -0.3 });
  });
  it('is remembered on this computer and never a number that is not finite', () => {
    setBeamTopOffset(0.15);
    expect(JSON.parse(localStorage.getItem('lapin.beam.topOffset') ?? 'null')).toBe(0.15);
    setBeamTopOffset(Number.NaN);
    expect(useBeamPrefs.getState().topOffset).toBe(0);
  });
});

describe('The Column tool\'s base offset (report #185)', () => {
  beforeEach(() => { store.clear(); useColumnPrefs.setState({ baseOffset: 0 }); });
  it('sends nothing at 0 (a column as before) and the offset when one is set, as the Properties panel keeps it', () => {
    expect(columnArgs()).toEqual({});
    setColumnBaseOffset(-0.15);
    expect(columnArgs()).toEqual({ baseOffset: -0.15 });
    setColumnBaseOffset(0);
    expect(columnArgs()).toEqual({});
  });
  it('is remembered on this computer apart from the beam\'s, and never a number that is not finite', () => {
    setColumnBaseOffset(0.05);
    expect(JSON.parse(localStorage.getItem('lapin.column.baseOffset') ?? 'null')).toBe(0.05);
    expect(localStorage.getItem('lapin.beam.topOffset')).toBeNull();
    setColumnBaseOffset(Number.POSITIVE_INFINITY);
    expect(useColumnPrefs.getState().baseOffset).toBe(0);
  });
});

describe('The Column tool\'s top offset (in-app report #391)', () => {
  beforeEach(() => { store.clear(); useColumnPrefs.setState({ baseOffset: 0 }); useColumnTop.setState({ topOffset: null, top: 'type', height: null }); });
  it('sends nothing when blank (the column keeps its height), and the offset when set, 0 included', () => {
    expect(columnArgs()).toEqual({});
    setColumnTopOffset(0);
    expect(columnArgs()).toEqual({ topOffset: 0 });
    setColumnBaseOffset(-0.5);
    setColumnTopOffset(-0.2);
    expect(columnArgs()).toEqual({ baseOffset: -0.5, topOffset: -0.2 });
    setColumnTopOffset(null);
    expect(columnArgs()).toEqual({ baseOffset: -0.5 });
  });
  it('is remembered on this computer, blank forgotten, and never a number that is not finite', () => {
    setColumnTopOffset(0.3);
    expect(JSON.parse(localStorage.getItem('lapin.column.topOffset') ?? 'null')).toBe(0.3);
    setColumnTopOffset(Number.NaN);
    expect(useColumnTop.getState().topOffset).toBeNull();
    expect(localStorage.getItem('lapin.column.topOffset')).toBeNull();
  });
});

describe('The Column tool\'s top level (in-app report #391, decision 4980)', () => {
  beforeEach(() => { store.clear(); useColumnPrefs.setState({ baseOffset: 0 }); useColumnTop.setState({ topOffset: null, top: 'type', height: null }); });
  it('sends a storey chosen with its offset, the storey above, or unconnected with its height', () => {
    setColumnTopLevel('s2');
    setColumnTopOffset(-0.3);
    expect(columnArgs()).toEqual({ top: 's2', topOffset: -0.3 });
    setColumnTopOffset(null);
    setColumnTopLevel('above');
    expect(columnArgs()).toEqual({ top: 'above' });
    setColumnTopLevel('unconnected');
    expect(columnArgs()).toEqual({ top: null });
    setColumnHeight(2.6);
    expect(columnArgs()).toEqual({ top: null, height: 2.6 });
    setColumnHeight(-1);
    expect(useColumnTop.getState().height).toBeNull();
    setColumnTopLevel('');
    expect(useColumnTop.getState().top).toBe('type');
    expect(columnArgs()).toEqual({});
  });
});

describe('The Beam tool\'s End top and Slope (sloped beams, decision 3783)', () => {
  beforeEach(() => { store.clear(); useBeamPrefs.setState({ topOffset: 0 }); useBeamSlope.setState({ topOffsetEnd: null, slope: null }); });
  const a = { x: 0, y: 0 }, b = { x: 6, y: 0 };
  it('sends no end for a level beam, and none for a curved one (no points)', () => {
    expect(beamArgs(a, b)).toEqual({});
    setBeamTopOffsetEnd(1.5);
    expect(beamArgs()).toEqual({});
  });
  it('sends the End top as the end\'s top offset, nothing when it equals the start\'s', () => {
    setBeamTopOffset(-0.2);
    setBeamTopOffsetEnd(1.3);
    expect(beamArgs(a, b)).toEqual({ topOffset: -0.2, topOffsetEnd: 1.3 });
    setBeamTopOffsetEnd(-0.2);
    expect(beamArgs(a, b)).toEqual({ topOffset: -0.2 });
  });
  it('works the end out from a slope for each beam\'s run: 25 % over 6 m rises 1,5 m', () => {
    setBeamSlope(0.25);
    expect(beamArgs(a, b)).toEqual({ topOffsetEnd: 1.5 });
    expect(beamArgs(a, { x: 0, y: 4 })).toEqual({ topOffsetEnd: 1 });
    // One or the other: an End top clears the slope, a slope the End top; both kept on this computer.
    setBeamTopOffsetEnd(0.6);
    expect(useBeamSlope.getState().slope).toBeNull();
    expect(JSON.parse(localStorage.getItem('lapin.beam.topOffsetEnd') ?? 'null')).toBe(0.6);
    setBeamSlope(-0.1);
    expect(useBeamSlope.getState().topOffsetEnd).toBeNull();
    expect(localStorage.getItem('lapin.beam.topOffsetEnd')).toBeNull();
    expect(beamArgs(a, b)).toEqual({ topOffsetEnd: -0.6 });
  });
  it('reads a slope in per cent or degrees, and as it shows it', () => {
    expect(parseSlope('25%')).toBe(0.25);
    expect(parseSlope('25')).toBe(0.25);
    expect(parseSlope('12,5 %')).toBe(0.125);
    expect(parseSlope('14.036243°')).toBeCloseTo(0.25, 6);
    expect(parseSlope('90°')).toBeNull();
    expect(parseSlope('steep')).toBeNull();
    expect(formatSlope(0.25)).toBe('25 % · 14.04°');
    expect(parseSlope(formatSlope(0.25))).toBe(0.25);
  });
  it('works a beam\'s slope out from its two top offsets and its run in plan', () => {
    expect(slopeOfBeam({ start: [0, 0], end: [6, 0], topOffset: 0, topOffsetEnd: 1.5 })).toBe(0.25);
    expect(slopeOfBeam({ start: [0, 0], end: [3, 4], topOffset: -0.2, topOffsetEnd: -1.2 })).toBeCloseTo(-0.2, 12);
    expect(slopeOfBeam({ start: [0, 0], end: [6, 0], topOffset: 0 })).toBe(0);
  });
});

describe('The Column tool\'s lean (docs/plan-slanted-members.md S3)', () => {
  beforeEach(() => { store.clear(); useColumnLean.setState({ lean: null, toward: 0 }); });
  it('sends nothing for a plumb column and its lean with its direction once one is set, kept on this computer', () => {
    expect(columnLeanArgs()).toEqual({});
    setColumnLean(10);
    setColumnLeanToward(90);
    expect(columnLeanArgs()).toEqual({ lean: 10, leanToward: 90 });
    expect(JSON.parse(localStorage.getItem('lapin.column.lean') ?? 'null')).toBe(10);
    setColumnLean(null);
    expect(columnLeanArgs()).toEqual({});
  });
  it('reads a lean of 0 to 60 degrees and any direction, kept from -180 to 180', () => {
    expect(parseLean('10')).toBe(10);
    expect(parseLean('7,5°')).toBe(7.5);
    expect(parseLean('')).toBeNull();
    expect(parseLean('0')).toBeNull();
    expect(parseLean('61')).toBeUndefined();
    expect(parseLean('-5')).toBeUndefined();
    expect(parseToward('90°')).toBe(90);
    expect(parseToward('270')).toBe(-90);
    expect(parseToward('north')).toBeUndefined();
  });
});

describe('The Column tool\'s tilted ghost and Top by click (docs/plan-slanted-members.md S3, done in S4)', () => {
  const box = { x0: -0.2, x1: 0.2, y0: -0.2, y1: 0.2 };
  it('draws a plumb column as its box alone, and a leaning one as its base and top cuts with the lean arrow', () => {
    expect(leanGhost({ x: 1, y: 2 }, box, null, 0, 3)).toHaveLength(1);
    const lines = leanGhost({ x: 0, y: 0 }, box, 10, 90, 3);
    expect(lines).toHaveLength(4);
    const run = 3 * Math.tan((10 * Math.PI) / 180);
    // The top's cut moved 0.529 m north, each cut 0.4 / cos 10° long along the lean and 0.4 across it.
    const top = lines[1];
    const ys = top.map((p) => p.y), xs = top.map((p) => p.x);
    expect((Math.max(...ys) + Math.min(...ys)) / 2).toBeCloseTo(run, 9);
    expect(Math.max(...ys) - Math.min(...ys)).toBeCloseTo(0.4 / Math.cos((10 * Math.PI) / 180), 9);
    expect(Math.max(...xs) - Math.min(...xs)).toBeCloseTo(0.4, 9);
    expect(lines[2][1].y).toBeCloseTo(run, 9);
  });
  it('turns a top clicked into the lean the engine works out, and asks addColumn for the top point with the anchor kept', () => {
    const l = leanFromTop({ x: 0, y: 0 }, { x: 0, y: 3 * Math.tan((10 * Math.PI) / 180) }, 3);
    expect(l.lean).toBeCloseTo(10, 9);
    expect(l.toward).toBeCloseTo(90, 9);
    expect(columnTopArgs({ x: 1, y: 1 }, { x: 1, y: 1 }, { x: 1.2, y: 1.2 })).toEqual({});
    const t = columnTopArgs({ x: 1, y: 1 }, { x: 1.5, y: 1 }, { x: 1.2, y: 1.2 }) as { topX: number; topY: number };
    expect(t.topX).toBeCloseTo(1.7, 12);
    expect(t.topY).toBeCloseTo(1.2, 12);
    setColumnTopClick(true);
    expect(useColumnTopClick.getState().on).toBe(true);
    expect(JSON.parse(localStorage.getItem('lapin.column.topByClick') ?? 'false')).toBe(true);
    setColumnTopClick(false);
  });
});
