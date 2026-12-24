import { describe, expect, it } from 'vitest';
import { CLIP_HEADER, clipFrame, ghostOf, isClipText, pasteArgs } from './clipboard';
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
