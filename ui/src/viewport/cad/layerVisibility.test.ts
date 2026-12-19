/** LAYERVIS (in-app idea #326): the layer under the cursor is lit, a click sets the whole layer. */

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { Vec2 } from '../../platform/module';

const engine = vi.hoisted(() => ({ execute: vi.fn(), undo: vi.fn(), useSession: { getState: vi.fn(() => ({ nodes: new Map(), error: null })), setState: vi.fn() } }));
vi.mock('../../engine/session', () => engine);

import { cancel, feedPoint, startCommand, submit, useCad } from './session';
import { draftsOnLayer, layerOf, layerPatch, useLayerVis } from './layerVisibility';

const P = (x: number, y: number): Vec2 => ({ x, y });
const draft = (viewId: string, layer?: string) => ({ props: { predefinedType: 'DRAFT', viewId, ...(layer ? { layer } : {}) } });
const nodes = new Map<string, { props: Record<string, unknown> }>([
  ['a', draft('v', 'Trees')], ['b', draft('v', 'Trees')], ['c', draft('v', 'Walls')], ['d', draft('other', 'Trees')], ['e', draft('v')],
  ['w', { props: { predefinedType: 'WALL', viewId: 'v', layer: 'Trees' } }],
]);
const shape = (id: string) => ({ type: 'line', a: P(id.charCodeAt(0), 0), b: P(id.charCodeAt(0), 1) }) as never;
let under: string | null = null;

beforeEach(() => {
  engine.execute.mockReset();
  engine.execute.mockImplementation(() => Promise.resolve({}));
  engine.useSession.getState.mockImplementation(() => ({ nodes, error: null }) as never);
  cancel(true);
  under = null;
  useLayerVis.setState({ mode: 'invisible' });
  useCad.setState({ host: { viewId: 'v', pickDraft: () => (under ? { id: under, shape: shape(under) } : null), pickAny: () => null, shapeOf: shape }, history: [] });
});
afterEach(() => { engine.useSession.getState.mockImplementation(() => ({ nodes: new Map(), error: null })); });

describe('the layer of a drafted object', () => {
  it('is its layer, or 0 when it says none', () => {
    expect(layerOf({ layer: 'Trees' })).toBe('Trees');
    expect(layerOf({})).toBe('0');
    expect(layerOf({ layer: '' })).toBe('0');
  });
  it('lists the drafted shapes of one view on one layer, nothing of other views or other kinds', () => {
    expect(draftsOnLayer(nodes, 'v', 'Trees').sort()).toEqual(['a', 'b']);
    expect(draftsOnLayer(nodes, 'v', '0')).toEqual(['e']);
  });
  it('each mode sets the layer\'s flags', () => {
    expect(layerPatch('invisible')).toEqual({ visible: false });
    expect(layerPatch('greyed')).toEqual({ visible: true, locked: true, greyed: true });
    expect(layerPatch('locked')).toEqual({ visible: true, locked: true, greyed: false });
    expect(layerPatch('visible')).toEqual({ visible: true, locked: false, greyed: false });
  });
});

describe('LAYERVIS', () => {
  it('lights every shape of the layer under the cursor, with its name and count', async () => {
    await startCommand('LAYERVIS');
    under = 'a';
    const lit = useCad.getState().step!.highlight!(P(1, 1));
    expect(lit?.shapes).toHaveLength(2);
    expect(lit?.label).toBe('Trees · 2');
    under = null;
    expect(useCad.getState().step!.highlight!(P(9, 9))).toBeNull();
  });

  it('a click hides the whole layer and the tool stays on for the next one', async () => {
    await startCommand('LV');
    under = 'a'; await feedPoint(P(1, 1));
    expect(engine.execute).toHaveBeenCalledWith('drafting.setLayer', { name: 'Trees', visible: false });
    expect(useCad.getState().command).not.toBeNull();
    under = 'c'; await feedPoint(P(2, 2));
    expect(engine.execute).toHaveBeenLastCalledWith('drafting.setLayer', { name: 'Walls', visible: false });
  });

  it('G, L and V change what a click does; the mode is remembered', async () => {
    await startCommand('LAYERVIS');
    await submit('G');
    under = 'a'; await feedPoint(P(1, 1));
    expect(engine.execute).toHaveBeenLastCalledWith('drafting.setLayer', { name: 'Trees', visible: true, locked: true, greyed: true });
    await submit('L');
    under = 'a'; await feedPoint(P(1, 1));
    expect(engine.execute).toHaveBeenLastCalledWith('drafting.setLayer', { name: 'Trees', visible: true, locked: true, greyed: false });
    await submit('V');
    under = 'a'; await feedPoint(P(1, 1));
    expect(engine.execute).toHaveBeenLastCalledWith('drafting.setLayer', { name: 'Trees', visible: true, locked: false, greyed: false });
    expect(useLayerVis.getState().mode).toBe('visible');
  });

  it('Enter ends it', async () => {
    await startCommand('LAYERVIS');
    await submit('');
    expect(useCad.getState().command).toBeNull();
  });
});
