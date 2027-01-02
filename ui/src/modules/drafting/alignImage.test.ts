import { afterEach, describe, expect, it, vi } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { useUi } from '../../app/store';
import { useSession } from '../../engine/session';
import { findCommand, type Step } from '../../viewport/cad/session';
import { ALIGN_IMAGE_COMMAND, alignedShape, alignment, alignSteps, type Alignment } from './alignImage';

const near = (p: { x: number; y: number }, x: number, y: number) => { expect(p.x).toBeCloseTo(x, 9); expect(p.y).toBeCloseTo(y, 9); };
const ok = (a: ReturnType<typeof alignment>): Alignment => { if ('refused' in a) throw new Error(a.refused); return a; };

describe('Align image (forum topic 676): the transform of two pairs of points', () => {
  it('a move alone when the two pairs lie alike', () => {
    const a = ok(alignment({ x: 0, y: 0 }, { x: 5, y: 2 }, { x: 4, y: 0 }, { x: 9, y: 2 }));
    expect(a.scale).toBeCloseTo(1, 12);
    expect(a.angle).toBeCloseTo(0, 12);
    near(a.apply({ x: 1, y: 1 }), 6, 3);
  });

  it('moves, turns and scales alike both ways so both points land on their places', () => {
    const s1 = { x: 1, y: 1 }, s2 = { x: 3, y: 1 }, t1 = { x: 10, y: 5 }, t2 = { x: 10, y: 11 };
    const a = ok(alignment(s1, t1, s2, t2));
    expect(a.scale).toBeCloseTo(3, 12);
    expect(a.angle).toBeCloseTo(90, 12);
    near(a.apply(s1), 10, 5);
    near(a.apply(s2), 10, 11);
    // A point off the line between them keeps its place in the picture: (1, 2) is 1 up from s1, so 3 to the left of t1.
    near(a.apply({ x: 1, y: 2 }), 7, 5);
    // A turn the other way round is negative, the short way.
    expect(ok(alignment({ x: 0, y: 0 }, { x: 0, y: 0 }, { x: 1, y: 0 }, { x: 0, y: -2 })).angle).toBeCloseTo(-90, 12);
    expect(ok(alignment({ x: 0, y: 0 }, { x: 0, y: 0 }, { x: 1, y: 0 }, { x: -1, y: 0 })).angle).toBeCloseTo(180, 12);
  });

  it('refuses two equal points on the image, or two equal places', () => {
    expect(alignment({ x: 1, y: 1 }, { x: 0, y: 0 }, { x: 1, y: 1 }, { x: 5, y: 0 })).toEqual({ refused: expect.stringContaining('points on the image') });
    expect(alignment({ x: 0, y: 0 }, { x: 3, y: 3 }, { x: 4, y: 0 }, { x: 3, y: 3 })).toEqual({ refused: expect.stringContaining('places they go to') });
  });

  it('carries the preview\'s shapes: lines, circles scaled, arcs turned, ellipses turned and scaled', () => {
    const a = ok(alignment({ x: 0, y: 0 }, { x: 0, y: 0 }, { x: 1, y: 0 }, { x: 0, y: 2 }));
    const l = alignedShape({ type: 'line', a: { x: 1, y: 0 }, b: { x: 1, y: 1 } }, a);
    if (l.type !== 'line') throw new Error();
    near(l.a, 0, 2); near(l.b, -2, 2);
    expect(alignedShape({ type: 'circle', c: { x: 1, y: 0 }, r: 1 }, a)).toMatchObject({ r: 2 });
    const arc = alignedShape({ type: 'arc', c: { x: 0, y: 0 }, r: 1, start: 0, end: Math.PI / 2 }, a);
    expect(arc).toMatchObject({ r: 2, start: Math.PI / 2, end: Math.PI });
    const e = alignedShape({ type: 'ellipse', c: { x: 0, y: 0 }, m: { x: 1, y: 0 }, ratio: 0.5, start: 0, end: 0 }, a);
    if (e.type !== 'ellipse') throw new Error();
    near(e.m, 0, 2);
    expect(e.ratio).toBe(0.5);
  });
});

describe('Align image: the steps', () => {
  afterEach(() => useUi.setState({ selected: [], selection: null, tool: null }));

  it('first point, its place, second point, its place: one drafting.alignImage; equal points asked again', async () => {
    const run = vi.fn(async () => ({}));
    let step = alignSteps('img', run) as Step;
    expect(step.prompt).toBe('First point on the image');
    step = (await step.point!({ x: 0, y: 0 })) as Step;
    expect(step.prompt).toBe('Where the first point goes');
    step = (await step.point!({ x: 10, y: 5 })) as Step;
    expect(step.prompt).toBe('Second point on the image');
    // The first point again: refused, the same question.
    step = (await step.point!({ x: 0, y: 0 })) as Step;
    expect(step.prompt).toBe('Second point on the image');
    step = (await step.point!({ x: 4, y: 0 })) as Step;
    expect(step.prompt).toBe('Where the second point goes');
    // Its preview: the line from the first place to the cursor.
    expect(step.preview!({ x: 10, y: 13 })[0]).toEqual({ type: 'line', a: { x: 10, y: 5 }, b: { x: 10, y: 13 } });
    // The first place again: refused, nothing sent.
    step = (await step.point!({ x: 10, y: 5 })) as Step;
    expect(step.prompt).toBe('Where the second point goes');
    expect(run).not.toHaveBeenCalled();
    expect(await step.point!({ x: 10, y: 13 })).toBeNull();
    expect(run).toHaveBeenCalledTimes(1);
    expect(run).toHaveBeenCalledWith({ id: 'img', from: [[0, 0], [4, 0]], to: [[10, 5], [10, 13]] });
  });

  it('ALIGNIMAGE takes the selected image; with nothing of the kind selected, it says so and ends', async () => {
    const cmd = findCommand(ALIGN_IMAGE_COMMAND);
    expect(cmd?.label).toBe('Align image');
    const nodes = new Map<string, NodeDto>([['img', { id: 'img', type: 'LapinViewImage', name: 'img', props: {}, editable: true } as unknown as NodeDto]]);
    useSession.setState({ nodes });
    useUi.setState({ selected: [] });
    expect(await cmd!.start()).toBeNull();
    useUi.setState({ selected: ['img'] });
    expect(((await cmd!.start()) as Step).prompt).toBe('First point on the image');
  });
});
