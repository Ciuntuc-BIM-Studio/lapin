/**
 * The halftone of a click's result (forum topic 421, decision 1792): what the engine's preview of the command answers, drawn as
 * it would be over what it is; one request at a time, the answer kept only for the last asked.
 */

import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { Vec2 } from '../../platform/module';

const engine = vi.hoisted(() => ({ previewCommand: vi.fn(), useSession: { getState: vi.fn(() => ({ nodes: new Map() })) } }));
vi.mock('../../engine/session', () => engine);

import { askPreview, bandAbout, previewShapes, registerPreviewOutline, resetPreview, shownPreview, useCommandPreview } from './commandPreview';

const P = (x: number, y: number): Vec2 => ({ x, y });
const node = (id: string, type: string, props: Record<string, unknown>) => ({ id, type, name: '', parentId: null, px: 0, py: 0, props, editable: true, module: null, storeyId: null });

beforeEach(() => { resetPreview(); engine.previewCommand.mockReset(); });

describe('previewShapes', () => {
  it('draws a trimmed line as it would be over what it is, and what would go', () => {
    const nodes = new Map([['l1', node('l1', 'IfcAnnotation', { shape: { type: 'line', a: [0, 0], b: [10, 0] } })], ['l2', node('l2', 'IfcAnnotation', { shape: { type: 'line', a: [4, -2], b: [4, 2] } })]]);
    const s = previewShapes({ changed: [{ id: 'l1', type: 'IfcAnnotation', props: { shape: { type: 'line', a: [0, 0], b: [4, 0] } } }], removed: ['l2'] }, nodes as never)!;
    expect(s.after).toEqual([{ type: 'line', a: P(0, 0), b: P(4, 0) }]);
    expect(s.before).toEqual([{ type: 'line', a: P(0, 0), b: P(10, 0) }, { type: 'line', a: P(4, -2), b: P(4, 2) }]);
    expect(previewShapes({ problem: 'Nothing crosses it there.' }, nodes as never)).toBeNull();
  });

  it('draws a wall by its module\'s outline, a new one made like a wall the command changes', () => {
    registerPreviewOutline('IfcWall', (n, like) => [bandAbout({ a: P(Number((n.props.start as number[])[0]), 0), b: P(Number((n.props.end as number[])[0]), 0), rise: 0 }, (like ?? n).props.half as number, -((like ?? n).props.half as number))]);
    const nodes = new Map([['w1', node('w1', 'IfcWall', { start: [0, 0], end: [5, 0], half: 0.15 })]]);
    const s = previewShapes({ changed: [
      { id: 'w1', type: 'IfcWall', props: { start: [0, 0], end: [4, 0], half: 0.15 } },
      { id: 'new', type: 'IfcWall', props: { start: [4, 0], end: [5, 0] }, created: true },
    ] }, nodes as never)!;
    const band = s.after[0] as { type: 'polyline'; pts: Vec2[]; closed: boolean };
    expect(band.closed).toBe(true);
    expect(band.pts).toEqual([P(0, 0.15), P(4, 0.15), P(4, -0.15), P(0, -0.15)]);
    // The new wall's faces are the first wall's (its own props carry none).
    const made = s.after.find((x) => x.type === 'polyline' && (x as { pts: Vec2[] }).pts[0].x === 4) as { pts: Vec2[] };
    expect(made.pts[0]).toEqual(P(4, 0.15));
    // Its axis too, and the wall as it is under it.
    expect(s.after).toContainEqual({ type: 'line', a: P(0, 0), b: P(4, 0) });
    expect(s.before.length).toBeGreaterThan(0);
  });
});

describe('askPreview', () => {
  it('sends one request at a time and keeps only the answer to the last asked', async () => {
    let answer!: (v: unknown) => void;
    engine.previewCommand.mockImplementation(() => new Promise((r) => { answer = r; }));
    askPreview({ command: 'drafting.trim', args: { id: 'l1', at: [8, 0] } });
    askPreview({ command: 'drafting.trim', args: { id: 'l1', at: [9, 0] } });
    expect(engine.previewCommand).toHaveBeenCalledTimes(1);
    answer({ changed: [{ id: 'l1', type: 'IfcAnnotation', props: { shape: { type: 'line', a: [0, 0], b: [4, 0] } } }] });
    await vi.waitFor(() => expect(engine.previewCommand).toHaveBeenCalledTimes(2));
    // The first answer is not the last asked: not shown.
    expect(shownPreview(useCommandPreview.getState())).toBeNull();
    answer({ changed: [{ id: 'l1', type: 'IfcAnnotation', props: { shape: { type: 'line', a: [0, 0], b: [3, 0] } } }] });
    await vi.waitFor(() => expect(shownPreview(useCommandPreview.getState())?.after).toEqual([{ type: 'line', a: P(0, 0), b: P(3, 0) }]));
    expect(engine.previewCommand).toHaveBeenLastCalledWith('drafting.trim', { id: 'l1', at: [9, 0] });
    // Nothing asked: nothing shown.
    askPreview(null);
    expect(shownPreview(useCommandPreview.getState())).toBeNull();
  });
});
