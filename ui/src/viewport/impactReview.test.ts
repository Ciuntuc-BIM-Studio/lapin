import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../engine/protocol';
import { IMPACT_COLOURS, REVIEW_FROM, holdForReview, impactBoxes, impactClass, impactLooks, impactSummary, isLevelMove, shouldReview, useImpactReview, type Impact, type ImpactElement } from './impactReview';

const el = (id: string, change: ImpactElement['change'], extra: Partial<ImpactElement> = {}): ImpactElement => ({ id, type: 'IfcWall', change, ...extra });
const box = (z: number): [[number, number, number], [number, number, number]] => [[0, 0, 0], [5, 0.2, z]];

describe('a level move reviewed in 3D (forum topic 404)', () => {
  it('draws what goes or breaks red, what grows or is made green, what changes otherwise amber, and what only moves as it is', () => {
    expect(impactClass(el('a', 'removed'))).toBe('removed');
    expect(impactClass(el('b', 'same', { problem: 'Its top is at or below its base' }))).toBe('removed');
    expect(impactClass(el('c', 'extended', { problem: 'x' }))).toBe('removed');
    expect(impactClass(el('d', 'extended'))).toBe('grown');
    expect(impactClass(el('e', 'added'))).toBe('grown');
    expect(impactClass(el('f', 'shortened'))).toBe('changed');
    expect(impactClass(el('g', 'changed'))).toBe('changed');
    expect(impactClass(el('h', 'moved'))).toBe('moved');
  });

  it('holds a change for review by the preference: never off, always when it touches anything, auto for a loss or many reshaped', () => {
    const few: Impact = { elements: [el('a', 'extended'), el('b', 'moved')] };
    const many: Impact = { elements: Array.from({ length: REVIEW_FROM }, (_, i) => el(`w${i}`, i % 2 ? 'extended' : 'shortened')) };
    const broken: Impact = { elements: [el('a', 'same', { problem: 'p' })] };
    const moving: Impact = { elements: Array.from({ length: 50 }, (_, i) => el(`m${i}`, 'moved')) };
    expect(shouldReview('off', broken)).toBe(false);
    expect(shouldReview('always', few)).toBe(true);
    expect(shouldReview('always', { elements: [] })).toBe(false);
    expect(shouldReview('auto', few)).toBe(false);
    expect(shouldReview('auto', many)).toBe(true);
    expect(shouldReview('auto', broken)).toBe(true);
    // Elements that only go with their level are what a level move is: not a reason to stop.
    expect(shouldReview('auto', moving)).toBe(false);
    expect(shouldReview('auto', null)).toBe(false);
  });

  it('tints the affected, leaves what moves as it is, and fades the rest', () => {
    const impact: Impact = { elements: [el('a', 'extended'), el('b', 'removed'), el('c', 'shortened'), el('d', 'moved')] };
    const looks = impactLooks(impact, ['a', 'b', 'c', 'd', 'e'], 0.18);
    expect(looks.a).toEqual({ color: IMPACT_COLOURS.grown });
    expect(looks.b).toEqual({ color: IMPACT_COLOURS.removed });
    expect(looks.c).toEqual({ color: IMPACT_COLOURS.changed });
    expect(looks.d).toBeUndefined();
    expect(looks.e).toEqual({ opacity: 0.18 });
    expect(impactSummary(impact)).toEqual({ removed: 1, grown: 1, changed: 1, moved: 1 });
  });

  it('draws the boxes where reshaped elements would stand, not those that only move or are gone', () => {
    const impact: Impact = { elements: [el('a', 'extended', { after: box(3.4) }), el('b', 'moved', { after: box(3) }), el('c', 'removed', { before: box(3) })] };
    expect(impactBoxes(impact)).toEqual([{ box: box(3.4), colour: IMPACT_COLOURS.grown }]);
  });

  it('knows a level move: levels typed, or a storey moved in a section or an elevation', () => {
    const nodes = new Map<string, NodeDto>([['s', { id: 's', type: 'IfcBuildingStorey', name: 'First', props: {} } as unknown as NodeDto], ['w', { id: 'w', type: 'IfcWall', name: 'W', props: {} } as unknown as NodeDto]]);
    expect(isLevelMove('storey.update', { id: 's', elevation: 3.4 }, nodes)).toBe(true);
    expect(isLevelMove('storey.update', { id: 's', top: 6 }, nodes)).toBe(true);
    expect(isLevelMove('storey.update', { id: 's', name: 'Attic' }, nodes)).toBe(false);
    expect(isLevelMove('element.transform', { ids: ['s'], op: 'move', up: 0.3 }, nodes)).toBe(true);
    expect(isLevelMove('element.transform', { ids: ['w'], op: 'move', by: [1, 0] }, nodes)).toBe(false);
    expect(isLevelMove('element.transform', { ids: ['s'], op: 'copy' }, nodes)).toBe(false);
  });

  it('gives the answer back once, and a new review cancels the one open', async () => {
    const impact: Impact = { elements: [el('a', 'extended')] };
    const first = holdForReview('storey.update', { id: 's' }, impact);
    const second = holdForReview('storey.update', { id: 's', elevation: 1 }, impact);
    await expect(first).resolves.toBe(false);
    expect(useImpactReview.getState().review?.args).toEqual({ id: 's', elevation: 1 });
    useImpactReview.getState().review!.answer(true);
    await expect(second).resolves.toBe(true);
    expect(useImpactReview.getState().review).toBeNull();
  });
});
