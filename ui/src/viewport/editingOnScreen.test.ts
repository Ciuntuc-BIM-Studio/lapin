/**
 * Site modelling on screen (forum topic 230, post 4; decisions 1169–1173): a corner's elevation and an edge's kerb in the edge
 * palette, the outline under the grip being edited, the elevations' readout and typing, a hardscape's kerb switched per edge,
 * and a terrain's own outline filleted (the corner commands name it).
 */

import { describe, expect, it } from 'vitest';
import type { Grip, GripStep, Vec2 } from '../platform/module';
import { curvedOutlineGrips, outlineGrips } from './gripKit';
import { edgeItems, outlineOfGrip, paletteCaption, paletteOfGrip, vertexItems, type PaletteItem } from './edgePalette';
import { altitudeOf, elevationFields, elevationText, modelHeightOf, relativeOf } from './elevationReadout';
import { kerbSwitchArgs } from '../modules/civil/hardscape';

const P = (x: number, y: number): Vec2 => ({ x, y });
const save = (o: { pts: Vec2[] }): GripStep => ({ command: 'x.update', args: { points: o.pts.map((p) => [p.x, p.y]) } });
const ids = (items: PaletteItem[]) => items.map((i) => i.id);

describe('a corner with a height of its own (decisions 1171–1172)', () => {
  const grips = outlineGrips({ pts: [P(0, 0), P(4, 0), P(4, 2), P(0, 2)] }, save).map((g) => ({ ...g, owner: 'h' }));
  const corner: Grip = { ...grips.find((g) => g.key === 'v1')!, elevation: { z: 1.25, set: (z) => ({ command: 'x.cornerZ', args: { index: 1, z } }) } };
  it('offers Elevation after the corner\'s own choices, the step taking the model height typed', () => {
    const items = vertexItems(corner, grips);
    expect(ids(items)).toEqual(['move', 'remove', 'offsetAll', 'elevation']);
    const a = items.find((i) => i.id === 'elevation')!.action;
    expect(a.kind).toBe('level');
    if (a.kind === 'level') {
      expect(a.z).toBe(1.25);
      expect(a.step(2)).toEqual({ command: 'x.cornerZ', args: { index: 1, z: 2 } });
    }
  });
  it('opens the palette on a point that is not dragged but has a height (a terrain\'s survey point in plan)', () => {
    const point: Grip = { key: 'pt7', kind: 'centre', at: P(1, 1), owner: 't', elevation: { z: 0.4, set: () => null } };
    expect(ids(vertexItems(point, [point]))).toEqual(['elevation']);
    expect(paletteOfGrip([point], [point])?.kind).toBe('vertex');
    // Without one, as before: nothing.
    expect(paletteOfGrip([{ ...point, elevation: undefined }], [point])).toBeNull();
  });
  it('writes the corner\'s number and its elevation before the icons, once for a point whose badge is its elevation', () => {
    expect(paletteCaption('3', '+1.25')).toBe('3 · +1.25');
    expect(paletteCaption('+1.25', '+1.25')).toBe('+1.25');
    expect(paletteCaption(undefined, '+1.25')).toBe('+1.25');
    expect(paletteCaption('3', null)).toBe('');
  });
});

describe('an edge with an on or off of its own (decision 1170)', () => {
  const grips = outlineGrips({ pts: [P(0, 0), P(4, 0), P(4, 2), P(0, 2)] }, save);
  const edge = (on: boolean): Grip => ({ ...grips.find((g) => g.key === 'e2')!, edgeSwitch: { label: 'Kerb on this edge', title: 'Kerb', on, toggle: () => ({ command: 'civil.setHardscapeKerb', args: { edge: 2 } }) } });
  it('offers the switch last, pressed while it is on, its one command', () => {
    const items = edgeItems(edge(true), P(2, 2));
    expect(ids(items).at(-1)).toBe('switch');
    const w = items.at(-1)!;
    expect(w.pressed).toBe(true);
    expect(edgeItems(edge(false), P(2, 2)).at(-1)!.pressed).toBe(false);
    expect(w.action.kind === 'run' && w.action.step()).toEqual({ command: 'civil.setHardscapeKerb', args: { edge: 2 } });
  });
  it('switches a hardscape\'s kerb along one edge: one along it alone when there is none, the kerb gone with its last edge', () => {
    expect(kerbSwitchArgs(4, null, 2)).toEqual({ edges: [false, false, true, false] });
    // A kerb all round (no list kept): that edge off.
    expect(kerbSwitchArgs(4, undefined, 1)).toEqual({ edges: [true, false, true, true] });
    expect(kerbSwitchArgs(4, [false, false, true, false], 0)).toEqual({ edges: [true, false, true, false] });
    expect(kerbSwitchArgs(4, [false, false, true, false], 2)).toEqual({ on: false });
  });
});

describe('the outline being edited (decision 1173)', () => {
  // A terrain with its parcel and its own outline: two outlines of one element, grips of both.
  const parcel = curvedOutlineGrips('t', [P(1, 1), P(9, 1), P(9, 7), P(1, 7)], undefined, () => ({ command: 'p', args: {} }), 'civil', undefined, { outline: 'parcel' });
  const boundary = curvedOutlineGrips('t', [P(0, 0), P(10, 0), P(10, 8), P(0, 8)], undefined, () => ({ command: 'b', args: {} }), 'civil', undefined, { outline: 'boundary' });
  const all = [...parcel, ...boundary].map((g) => ({ ...g, owner: 't' }));
  const at = (p: Vec2) => all.find((g) => g.kind === 'vertex' && Math.hypot(g.at.x - p.x, g.at.y - p.y) < 1e-9)!;
  it('is only the one under the grip, every side of it, from a corner or from a side', () => {
    const lines = outlineOfGrip(at(P(10, 8)), all);
    expect(lines).toHaveLength(4);
    expect(lines.flat().every((p) => p.x === 0 || p.x === 10)).toBe(true);
    const side = all.find((g) => g.side && g.side.arc.a.x === 1 && g.side.arc.a.y === 1)!;
    const fromSide = outlineOfGrip(side, all);
    expect(fromSide).toHaveLength(4);
    expect(fromSide.flat().every((p) => p.x === 1 || p.x === 9)).toBe(true);
    // A grip on no side (a move grip): none.
    expect(outlineOfGrip({ key: 'm', kind: 'move', at: P(5, 4), owner: 't' }, all)).toEqual([]);
  });
  it('fillets each outline\'s own corners: the terrain\'s outline named, not its parcel (decision 1169)', () => {
    const c = at(P(0, 0)).corner!;
    expect(c.fillet(2)).toEqual({ command: 'civil.roundCorner', args: { id: 't', index: 0, radius: 2, outline: 'boundary' } });
    expect(at(P(1, 1)).corner!.chamfer(1)).toEqual({ command: 'civil.chamferCorner', args: { id: 't', index: 0, distance: 1, outline: 'parcel' } });
  });
});

describe('elevations read and typed (decision 1172)', () => {
  const d = { zero: 0.3, altitude: 250 };
  it('reads a model height relative to ±0.00, as an altitude, or both', () => {
    expect(relativeOf(1.55, d)).toBeCloseTo(1.25, 9);
    expect(altitudeOf(1.55, d)).toBeCloseTo(251.55, 9);
    expect(elevationText(1.55, 'relative', d)).toBe('+1.25');
    expect(elevationText(0.3, 'relative', d)).toBe('±0.00');
    expect(elevationText(1.55, 'absolute', d)).toBe('+251.55');
    expect(elevationText(1.55, 'both', d)).toBe('+1.25 (+251.55)');
  });
  it('makes the model height of an elevation typed either way, offering the one shown', () => {
    expect(modelHeightOf(1.25, 'relative', d)).toBeCloseTo(1.55, 9);
    expect(modelHeightOf(251.55, 'absolute', d)).toBeCloseTo(1.55, 9);
    const rel = elevationFields(1.55, 'both', d);
    expect(rel[0].value).toBe('+1.25');
    expect(rel[1].value).toBe('relative');
    const abs = elevationFields(-0.2, 'absolute', d);
    expect(abs[0].value).toBe('+249.80');
    expect(abs[1].value).toBe('absolute');
    expect(elevationFields(-0.2, 'relative', d)[0].value).toBe('-0.50');
  });
});

describe('the outline being edited once the edit is taken (forum topic 397)', () => {
  // A slab's outline: a grip kept from before an edit (hovered, or the palette's target) holds its side as it was.
  const save = () => ({ command: 's', args: {} });
  const before = curvedOutlineGrips('s', [P(0, 0), P(10, 0), P(10, 8), P(0, 8)], undefined, save, 'architecture').map((g) => ({ ...g, owner: 's' }));
  // The right side moved out to x = 12.
  const after = curvedOutlineGrips('s', [P(0, 0), P(12, 0), P(12, 8), P(0, 8)], undefined, save, 'architecture').map((g) => ({ ...g, owner: 's' }));
  it('is drawn as the element is now, never the old side beside the new', () => {
    const stale = before.find((g) => g.side && g.side.arc.a.x === 10 && g.side.arc.b.x === 10)!;
    const lines = outlineOfGrip(stale, after);
    expect(lines).toHaveLength(4);
    expect(lines.flat().some((p) => p.x === 10)).toBe(false);
    // A grip whose element no longer has it: nothing.
    expect(outlineOfGrip({ ...stale, key: 'gone' }, after)).toEqual([]);
  });
});
