import { describe, expect, it } from 'vitest';
import { builtInEdits, classLabel, takesModify, type QuadPlace } from './quad';
import { sheetEdits } from './quadSheet';
import { SHEET_ROWS, VIEWPORT_ROWS } from './quadSets';
import { effectiveQuadSettings, projectQuadSettings } from './quadStore';
import type { NodeDto } from '../engine/protocol';

const node = (over: Partial<NodeDto> = {}): NodeDto => ({ id: 's1', type: 'LapinSheet', name: 'Plans', parentId: null, px: 0, py: 0, props: { number: 'A-101' }, editable: true, module: 'core', storeyId: null, ...over });
const place: QuadPlace = { kind: 'viewport', sheetId: 's1', viewportId: 'vp1', viewId: 'plan:st1', pinned: false, scale: 100, content: false };

/** The Quad on sheets (in-app report #296, decision 4180) and its sets kept in the project (decision 4181). */
describe('the Quad on a sheet', () => {
  it('offers a placed view its own commands, not Move or Delete, which would act on the sheet', () => {
    const sheet = node();
    const ctx = { node: sheet, selected: [sheet], nodes: new Map<string, NodeDto>(), place };
    expect(takesModify(ctx)).toBe(false);
    expect(builtInEdits(ctx)).toEqual([]);
    const own = sheetEdits(ctx);
    expect(own.map((c) => c.id)).toEqual(VIEWPORT_ROWS.map((r) => r.id));
    expect(own.find((c) => c.id === 'quad.vp.pin')?.label).toBe('Pin to the sheet');
    expect(sheetEdits({ ...ctx, place: { ...place, pinned: true } }).find((c) => c.id === 'quad.vp.pin')?.label).toBe('Unpin');
    expect(own.find((c) => c.id === 'quad.vp.open')?.disabled).toBe(false);
  });
  it('offers the sheet with its title block its own commands, disabled where a read-only sheet cannot change', () => {
    const sheet = node();
    const ctx = { node: sheet, selected: [sheet], nodes: new Map<string, NodeDto>() };
    expect(builtInEdits(ctx)).toEqual([]);
    expect(sheetEdits(ctx).map((c) => c.id)).toEqual(SHEET_ROWS.map((r) => r.id));
    const ro = node({ editable: false });
    expect(sheetEdits({ node: ro, selected: [ro], nodes: new Map() }).find((c) => c.id === 'quad.sheet.annotate')?.disabled).toBe(true);
  });
  it('leaves an annotation on the sheet\'s paper the element\'s commands', () => {
    const text = node({ id: 't1', type: 'IfcAnnotation', props: { predefinedType: 'TEXT', viewId: 'paper:s1' } });
    const ctx = { node: text, selected: [text], nodes: new Map<string, NodeDto>() };
    expect(sheetEdits(ctx)).toEqual([]);
    expect(builtInEdits(ctx).map((c) => c.id)).toContain('quad.move');
    expect(classLabel('IfcAnnotation.TEXT')).toBe('Text');
    expect(classLabel('LapinViewport')).toBe('View on a sheet');
  });
});

describe('the Quad\'s sets in the project', () => {
  const user = { version: 1 as const, classes: { IfcWall: { levels: { 'quad.move': 0 as const } } } };
  it('are each person\'s own while the project keeps none', () => {
    const nodes = new Map<string, NodeDto>([['p', node({ id: 'p', type: 'IfcProject', props: {} })]]);
    expect(projectQuadSettings(nodes)).toBeNull();
    expect(effectiveQuadSettings(projectQuadSettings(nodes), user)).toEqual({ settings: user, where: 'user' });
  });
  it('are the project\'s when it keeps them, even with no class changed', () => {
    const kept = { version: 1, classes: { LapinViewport: { levels: { 'quad.vp.pin': 1 } } } };
    const nodes = new Map<string, NodeDto>([['p', node({ id: 'p', type: 'IfcProject', props: { quadSettings: kept } })]]);
    expect(effectiveQuadSettings(projectQuadSettings(nodes), user)).toEqual({ settings: kept, where: 'project' });
    const empty = new Map<string, NodeDto>([['p', node({ id: 'p', type: 'IfcProject', props: { quadSettings: { version: 1, classes: {} } } })]]);
    expect(effectiveQuadSettings(projectQuadSettings(empty), user).where).toBe('project');
  });
});
