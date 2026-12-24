import { describe, expect, it } from 'vitest';
import { CLIP_HEADER, clipDrawing, clipFactor, clipFrame, destinationName, ghostOf, isClipText, pasteArgs, pasteHint, placingFrame } from './clipboard';
import type { NodeDto } from '../engine/protocol';

/** The clip on the system clipboard (forum topic 435, docs/plan-copy-between-projects.md): recognised by its header, its frame read for the ghost. */
describe('the clipboard\'s clip', () => {
  const text = `${CLIP_HEADER},"version":1,"base":[2,3,0],"extent":[2,3,8,7],"entities":[]}`;

  it('is recognised by its header, any other text is not', () => {
    expect(isClipText(text)).toBe(true);
    expect(isClipText(`  ${text}`)).toBe(true);
    expect(isClipText('Living room')).toBe(false);
    expect(isClipText('{"format":"lapin-type-pack"}')).toBe(false);
    expect(isClipText(null)).toBe(false);
  });

  it('carries its base point and extent, its ghost the extent\'s box when no outline was kept', () => {
    const f = clipFrame(text);
    expect(f.base).toEqual({ x: 2, y: 3 });
    expect(f.extent).toEqual([2, 3, 8, 7]);
    expect(ghostOf({ extent: f.extent, ghost: [] })).toEqual([{ type: 'polyline', pts: [{ x: 2, y: 3 }, { x: 8, y: 3 }, { x: 8, y: 7 }, { x: 2, y: 7 }], closed: true }]);
    const own = [{ type: 'line' as const, a: { x: 0, y: 0 }, b: { x: 1, y: 0 } }];
    expect(ghostOf({ extent: f.extent, ghost: own })).toBe(own);
    expect(clipFrame('not json')).toEqual({ base: { x: 0, y: 0 }, extent: null });
  });
});

/** The paste's arguments (forum topic 619): no storey on a drafting view, and only ids that still exist. */
describe('pasteArgs', () => {
  const nodes = new Map<string, NodeDto>([['st1', { id: 'st1' } as NodeDto], ['dv1', { id: 'dv1' } as NodeDto]]);
  const ui = { storeyId: 'st1', view: 'plan' as const, planViewId: null, drawingViewId: null, view3dId: null, sheetId: null, scheduleId: null };

  it('sends the storey and the level plan on a plan', () => {
    expect(pasteArgs(ui, nodes, 'T', null)).toEqual({ text: 'T', storeyId: 'st1', viewId: 'plan:st1' });
  });
  it('sends no storey on a drafting view', () => {
    expect(pasteArgs({ ...ui, view: 'drawing', drawingViewId: 'dv1' }, nodes, 'T', null)).toEqual({ text: 'T', viewId: 'dv1' });
  });
  it('drops ids whose node is gone', () => {
    expect(pasteArgs({ ...ui, view: 'drawing', drawingViewId: 'dead', storeyId: 'dead' }, nodes, 'T', null)).toEqual({ text: 'T' });
    expect(pasteArgs({ ...ui, storeyId: 'dead' }, nodes, 'T', { x: 1, y: 2 })).toEqual({ text: 'T', at: [1, 2] });
  });
});

/** Forum topic 619: model elements copied in a plan carry its drawing of them; a drafting view takes them as that drawing. */
describe('a clip\'s drawing', () => {
  const drawing = {
    base: [0, -0.3], extent: [0, -0.3, 4, 0.3],
    items: [
      { t: 'polyline', layer: 'CUT', pts: [[0, 0.15], [0, -0.275], [4, -0.275], [4, 0.15]], closed: true },
      { t: 'line', layer: 'SEEN', a: [0, 0.3], b: [4, 0.3] },
      { t: 'arc', layer: 'SEEN', c: [2, 0], r: 0.1, start: 0, end: 1.5 },
      { t: 'hatch', layer: 'HATCH', pattern: 'CONCRETE', loops: [[[0, -0.15], [4, -0.15], [4, 0.15], [0, 0.15]]] },
      { t: 'text', layer: 'TEXT', at: [1, 1], text: 'F1', height: 2.5 },
    ],
  };
  const text = `${CLIP_HEADER},"version":1,"base":[0,-0.3,0],"extent":[0,-0.3,4,0.3],"entities":[],"drawing":${JSON.stringify(drawing)}}`;

  it('is read with its base and its lines as the ghost (hatches and texts show none)', () => {
    const d = clipDrawing(text)!;
    expect(d.base).toEqual({ x: 0, y: -0.3 });
    expect(d.ghost.map((s) => s.type)).toEqual(['polyline', 'line', 'arc']);
    expect(clipDrawing(`${CLIP_HEADER},"entities":[]}`)).toBeNull();
  });

  it('is what the placing step shows onto a drafting view, the clip\'s outline anywhere else', () => {
    const onto = placingFrame(text, null, true);
    expect(onto.asDrawing).toBe(true);
    expect(onto.ghost).toHaveLength(3);
    const plan = placingFrame(text, null, false);
    expect(plan.asDrawing).toBe(false);
    expect(plan.ghost).toEqual(ghostOf({ extent: [0, -0.3, 4, 0.3], ghost: [] }));
    // A clip with no drawing: its outline onto a drafting view too.
    expect(placingFrame(`${CLIP_HEADER},"base":[2,3,0],"extent":[2,3,8,7],"entities":[]}`, null, true).asDrawing).toBe(false);
  });

  it('is named in the hint, with the destination', () => {
    expect(pasteHint('Foundation details', true)).toContain('“Foundation details” · model elements come in as drawing');
    expect(pasteHint('Ground floor', false)).not.toContain('drawing');
  });
});

/** On a sheet (decision 620): a paste goes onto its paper (`paper:<sheet>`), scaled between the paper and a view as the engine scales it. */
describe('pasting on a sheet', () => {
  const nodes = new Map<string, NodeDto>([['st1', { id: 'st1', name: 'Ground floor' } as NodeDto], ['sh1', { id: 'sh1', name: 'A101 Plans' } as NodeDto]]);
  const ui = { storeyId: 'st1', view: 'plan' as const, planViewId: null, drawingViewId: null, view3dId: null, sheetId: null, scheduleId: null };

  it('sends the paper of the sheet open, not the sheet, with no storey', () => {
    expect(pasteArgs({ ...ui, view: 'drawing', drawingViewId: 'paper:sh1' }, nodes, 'T', { x: 0.1, y: 0.2 })).toEqual({ text: 'T', viewId: 'paper:sh1', at: [0.1, 0.2] });
    expect(pasteArgs({ ...ui, view: 'sheet', sheetId: 'sh1' }, nodes, 'T', null)).toEqual({ text: 'T', viewId: 'paper:sh1' });
    // A sheet deleted since: no view goes.
    expect(pasteArgs({ ...ui, view: 'drawing', drawingViewId: 'paper:gone' }, nodes, 'T', null)).toEqual({ text: 'T' });
  });

  it('names the sheet as the destination', () => {
    expect(destinationName('paper:sh1', 'st1', nodes)).toBe('A101 Plans');
  });

  const fromView = `${CLIP_HEADER},"base":[1,1,0],"extent":[1,1,2,1],"entities":[{"ref":"a","class":"IfcAnnotation","name":"L","attrs":{},"view":{"kind":"drafting","scale":50}}]}`;
  const fromPaper = `${CLIP_HEADER},"base":[0.05,0.05,0],"extent":[0.05,0.05,0.15,0.05],"entities":[{"ref":"a","class":"IfcAnnotation","name":"L","attrs":{},"view":{"kind":"paper","scale":1}}]}`;

  it('scales drafting from a view at 1:50 onto paper by 1/50, from paper onto a view by its scale, and keeps it between papers or views', () => {
    expect(clipFactor(fromView, { paper: true, scale: null }, false)).toBeCloseTo(0.02, 12);
    expect(clipFactor(fromPaper, { paper: false, scale: 20 }, false)).toBe(20);
    expect(clipFactor(fromPaper, { paper: true, scale: null }, false)).toBe(1);
    expect(clipFactor(fromView, { paper: false, scale: 20 }, false)).toBe(1);
  });

  it('shows the ghost at the size it will have: a 1 m line from 1:50 is 20 mm on paper', () => {
    const own = { text: fromView, base: { x: 1, y: 1 }, extent: [1, 1, 2, 1] as [number, number, number, number], ghost: [{ type: 'line' as const, a: { x: 1, y: 1 }, b: { x: 2, y: 1 } }] };
    const f = placingFrame(fromView, own, true, { paper: true, scale: null });
    expect(f.asDrawing).toBe(false);
    const g = f.ghost[0] as { a: { x: number }; b: { x: number } };
    expect(g.b.x - g.a.x).toBeCloseTo(0.02, 12);
    expect(g.a.x).toBe(1);
  });

  it('scales a model drawing onto paper by its view\'s scale', () => {
    const d = `${CLIP_HEADER},"entities":[],"drawing":{"view":{"scale":50},"base":[0,0],"items":[{"t":"line","layer":"CUT","a":[0,0],"b":[4,0]}]}}`;
    const f = placingFrame(d, null, true, { paper: true, scale: null });
    expect(f.asDrawing).toBe(true);
    expect((f.ghost[0] as { b: { x: number } }).b.x).toBeCloseTo(0.08, 12);
  });
});
