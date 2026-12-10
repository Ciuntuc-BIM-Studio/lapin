import { beforeEach, describe, expect, it, vi } from 'vitest';

// A browser that remembered a plan's look and its true north before decision 2591, and records what is written to it.
const stored = vi.hoisted(() => {
  const m = new Map<string, string>([
    ['lapin.underlay.style', JSON.stringify({ v1: { color: '#00ff00', opacity: 0.5 } })],
    ['lapin.trueNorth', JSON.stringify({ v1: true })],
  ]);
  (globalThis as { localStorage?: unknown }).localStorage = {
    getItem: (k: string) => m.get(k) ?? null, setItem: (k: string, v: string) => { m.set(k, v); }, removeItem: (k: string) => { m.delete(k); },
  };
  return m;
});

const execute = vi.fn((_c: string, _a?: unknown): Promise<unknown> => Promise.resolve({ id: 'v1' }));
vi.mock('../engine/session', async (orig) => ({ ...(await orig<typeof import('../engine/session')>()), execute: (c: string, a?: unknown) => execute(c, a) }));

import { DEFAULT_UNDERLAY_STYLE, normalizeUnderlayStyle, setViewUnderlayStyle, tintMatrix, useUnderlayStyle, viewUnderlayStyle } from './underlay';
import { setTrueNorth, useTrueNorth, viewTrueNorth } from '../app/location';

beforeEach(() => execute.mockClear());

describe('underlay style', () => {
  it('keeps the old grey look by default', () => {
    expect(normalizeUnderlayStyle(undefined)).toEqual(DEFAULT_UNDERLAY_STYLE);
    expect(viewUnderlayStyle(undefined, undefined)).toEqual(DEFAULT_UNDERLAY_STYLE);
  });
  it('refuses a bad colour and clamps the opacity', () => {
    expect(normalizeUnderlayStyle({ color: 'red', opacity: 7 })).toEqual({ color: null, opacity: 1 });
    expect(normalizeUnderlayStyle({ color: '#FF0000', opacity: 0 })).toEqual({ color: '#ff0000', opacity: 0.05 });
  });
  it('reads the view\'s look first, else what the browser remembered before (decision 2591)', () => {
    const legacy = { color: '#00ff00', opacity: 0.5 };
    expect(viewUnderlayStyle({ opacity: 0.75 }, legacy)).toEqual({ color: null, opacity: 0.75 });
    expect(viewUnderlayStyle({ color: '#3366CC', opacity: 0.4 }, legacy)).toEqual({ color: '#3366cc', opacity: 0.4 });
    expect(viewUnderlayStyle(undefined, legacy)).toEqual(legacy);
    // What the browser remembered is read as each plan's fallback.
    expect(viewUnderlayStyle(undefined, useUnderlayStyle.getState().of.v1)).toEqual(legacy);
    expect(viewUnderlayStyle(undefined, useUnderlayStyle.getState().of.v2)).toEqual(DEFAULT_UNDERLAY_STYLE);
  });
  it('writes the whole look through the view\'s command, never to the browser', async () => {
    const id = await setViewUnderlayStyle('v1', { color: '#00ff00', opacity: 0.5 }, { opacity: 0.8 });
    expect(id).toBe('v1');
    expect(execute).toHaveBeenCalledWith('view.setUnderlayStyle', { id: 'v1', color: '#00ff00', opacity: 0.8 });
    // A level's default plan: the reference level this browser chose for it goes along.
    await setViewUnderlayStyle('plan:st', DEFAULT_UNDERLAY_STYLE, { color: '#FF0000' }, 'below');
    expect(execute).toHaveBeenLastCalledWith('view.setUnderlayStyle', { id: 'plan:st', color: '#ff0000', opacity: 0.32, underlay: 'below' });
    expect(stored.get('lapin.underlay.style')).toBe(JSON.stringify({ v1: { color: '#00ff00', opacity: 0.5 } }));
  });
  it('tints every pixel in the colour, alpha kept', () => {
    expect(tintMatrix('#ff8000')).toBe('0 0 0 0 1.0000 0 0 0 0 0.5020 0 0 0 0 0.0000 0 0 0 1 0');
  });
});

describe('true north up', () => {
  it('is the view\'s when it says, else the browser\'s old choice, else off', () => {
    expect(viewTrueNorth(true, undefined)).toBe(true);
    expect(viewTrueNorth(false, true)).toBe(false);
    expect(viewTrueNorth(undefined, true)).toBe(true);
    expect(viewTrueNorth(undefined, undefined)).toBe(false);
    expect(viewTrueNorth(undefined, useTrueNorth.getState().on.v1)).toBe(true);
    expect(viewTrueNorth(undefined, useTrueNorth.getState().on.v2)).toBe(false);
  });
  it('is kept with the view through its command', async () => {
    await setTrueNorth('plan:st', true, 'below');
    expect(execute).toHaveBeenCalledWith('view.setTrueNorth', { id: 'plan:st', on: true, underlay: 'below' });
    await setTrueNorth('v1', false, null);
    expect(execute).toHaveBeenLastCalledWith('view.setTrueNorth', { id: 'v1', on: false });
    expect(stored.get('lapin.trueNorth')).toBe(JSON.stringify({ v1: true }));
  });
});
