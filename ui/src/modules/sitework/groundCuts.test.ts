import { describe, expect, it } from 'vitest';
import type { RenderItem } from '../../engine/protocol';
import { setLooks, useLooks } from '../../platform/looks';
import { backfillLooks, backfillParts, signature } from './groundCuts';

const item = (nodeId: string, keys: string[] = []): RenderItem => ({
  nodeId, type: 'x', storeyId: null, editable: true, color: '#000', positions: new Float32Array(), normals: new Float32Array(), indices: new Int32Array(),
  edges: new Float32Array(), plan: [], snaps: [], diagnostics: [],
  parts: keys.map((key) => ({ name: key, color: '#000', positions: new Float32Array(), normals: new Float32Array(), indices: new Int32Array(), edges: new Float32Array(), key })),
});

describe('the ground over an excavation (decision 5287)', () => {
  const render = new Map([['t', item('t', ['ground', 'backfill:e1', 'backfill:e2'])], ['e1', item('e1')], ['e2', item('e2')]]);
  const parts = backfillParts(render);

  it('finds the terrain parts standing for excavations', () => {
    expect(parts).toEqual([['t', 'backfill:e1', 'e1'], ['t', 'backfill:e2', 'e2']]);
  });

  it('hides the earth of each excavation the 3D draws, and keeps it where another look hides the excavation', () => {
    expect(backfillLooks(parts, render, {})).toEqual({ t: { parts: { 'backfill:e1': { hidden: true }, 'backfill:e2': { hidden: true } } } });
    // The phase hides e1 (a view on the final phase), the 4D hides e2 (a day after its backfill): the ground whole.
    const looks = backfillLooks(parts, render, { phases: { e1: { hidden: true } }, planning: { e2: { hidden: true } } });
    expect(looks).toEqual({});
    // Its own looks do not count.
    expect(backfillLooks(parts, render, { groundCuts: { e1: { hidden: true } } })['t'].parts).toHaveProperty('backfill:e1');
    // An excavation not drawn at all: the ground whole over it.
    expect(backfillLooks(parts, new Map([['t', render.get('t')!]]), {})).toEqual({});
  });

  it('says its looks as a signature that does not change with their order', () => {
    const a = backfillLooks(parts, render, {});
    expect(signature(a)).toBe('t:backfill:e1,backfill:e2');
    expect(signature({})).toBe('');
  });

  it('keeps two sources\' part looks of one element', () => {
    setLooks('planning', { t: { parts: { 'layer:0': { hidden: true } } } });
    setLooks('groundCuts', { t: { parts: { 'backfill:e1': { hidden: true } } } });
    expect(useLooks.getState().looks.t.parts).toEqual({ 'layer:0': { hidden: true }, 'backfill:e1': { hidden: true } });
    setLooks('planning', {});
    setLooks('groundCuts', {});
  });
});
