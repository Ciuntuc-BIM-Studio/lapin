import { afterEach, describe, expect, it, vi } from 'vitest';
import {
  addNavigationProvider, claimNavigation, navigationActions, navigationClaimed, resetNavigationProviders, runNavigationAction,
  offerNavigator, setNavigationActions, setViewNavigator, type FlatNavigator, type ViewNavigator,
} from './navProviders';
import { pointIn } from './useViewNavigator';

const view = (): ViewNavigator => ({
  kind: '3d',
  element: {} as HTMLElement,
  view: () => ({ matrix: [], perspective: true, fov: 1, aspect: 1, frustum: [0, 0, 0, 0, 0, 0], extents: [0, 0, 0, 0, 0, 0], target: [0, 0, 0] }),
  setView: () => undefined,
  modelBox: () => null,
  selectionBox: () => null,
  hit: () => null,
  pointer: () => null,
  pivot: () => [0, 0, 0],
});

afterEach(() => resetNavigationProviders());

describe('navigation providers (SDK 1.6)', () => {
  it('attaches to the view shown, now or when it comes, and detaches when it goes', () => {
    const detach = vi.fn();
    const attach = vi.fn(() => detach);
    addNavigationProvider({ id: 'a', attach });
    expect(attach).not.toHaveBeenCalled();
    const v = view();
    setViewNavigator(v);
    expect(attach).toHaveBeenCalledWith(v);
    setViewNavigator(null);
    expect(detach).toHaveBeenCalledTimes(1);
    const late = vi.fn();
    setViewNavigator(view());
    addNavigationProvider({ id: 'b', attach: late });
    expect(late).toHaveBeenCalledTimes(1);
  });

  it('undoes at once what a provider set up when it took itself out while attaching', () => {
    const detach = vi.fn();
    let remove = () => {};
    remove = addNavigationProvider({ id: 'self', attach: () => { remove(); return detach; } });
    setViewNavigator(view());
    expect(detach).toHaveBeenCalledTimes(1);
    setViewNavigator(null);
    expect(detach).toHaveBeenCalledTimes(1);
  });

  it('takes a provider out with its claim, and refuses a second of the same id', () => {
    const detach = vi.fn();
    const remove = addNavigationProvider({ id: 'a', attach: () => detach });
    expect(() => addNavigationProvider({ id: 'a', attach: () => undefined })).toThrow(/already/);
    setViewNavigator(view());
    claimNavigation('a', true);
    expect(navigationClaimed()).toBe(true);
    claimNavigation('nobody', true);
    remove();
    expect(detach).toHaveBeenCalledTimes(1);
    expect(navigationClaimed()).toBe(false);
    remove();
    expect(detach).toHaveBeenCalledTimes(1);
  });

  it('lists and runs the actions the buttons module tells it, and none before', () => {
    expect(navigationActions()).toEqual([]);
    const run = vi.fn();
    setNavigationActions({ list: () => [{ id: 'space.fit', label: 'Fit', group: 'View' }], run });
    expect(navigationActions().map((a) => a.id)).toEqual(['space.fit']);
    runNavigationAction('space.fit');
    runNavigationAction('');
    expect(run).toHaveBeenCalledTimes(1);
  });

  it('follows the active pane: a new offer replaces the old, a stale withdrawal changes nothing', () => {
    const seen: string[] = [];
    addNavigationProvider({ id: 'a', attach: (v) => { seen.push(`+${v.kind}`); return () => seen.push(`-${v.kind}`); } });
    const withdraw3d = offerNavigator(view());
    const flat: FlatNavigator = { kind: '2d', element: {} as HTMLElement, unitsToMeters: 1, view: () => null, setView: () => undefined, bounds: () => null, pointer: () => null };
    const withdraw2d = offerNavigator(flat);
    withdraw3d();
    expect(seen).toEqual(['+3d', '-3d', '+2d']);
    withdraw2d();
    expect(seen).toEqual(['+3d', '-3d', '+2d', '-2d']);
  });

  it('reads the pointer in a 2D frame, y up', () => {
    const v = { cx: 10, cy: 5, scale: 100, w: 400, h: 200 };
    expect(pointIn(v, { left: 0, top: 0 }, 200, 100)).toEqual([10, 5]);
    expect(pointIn(v, { left: 0, top: 0 }, 300, 50)).toEqual([11, 5.5]);
  });

  it('keeps going when a provider throws', () => {
    const ok = vi.fn();
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    addNavigationProvider({ id: 'bad', attach: () => { throw new Error('no'); } });
    addNavigationProvider({ id: 'good', attach: ok });
    setViewNavigator(view());
    expect(ok).toHaveBeenCalledTimes(1);
    warn.mockRestore();
  });
});
