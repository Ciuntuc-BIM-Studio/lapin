import { beforeEach, describe, expect, it, vi } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';

const execute = vi.fn((_c: string, _a?: unknown): Promise<unknown> => Promise.resolve(null));
vi.mock('../engine/session', async (orig) => ({ ...(await orig<typeof import('../engine/session')>()), execute: (c: string, a?: unknown) => execute(c, a) }));
// Drawn apart from a browser (renderToStaticMarkup reads a store's first state): the hook reads the session as it is now.
vi.mock('../app/toolDefaults', async (orig) => {
  const m = await orig<typeof import('../app/toolDefaults')>();
  return { ...m, useToolDefault: (key: string) => m.toolDefault(key) };
});

import type { NodeDto } from '../engine/protocol';
import { useSession } from '../engine/session';
import { follow, onToolDefault, resetToolDefaultsSync, syncToolDefaults, toolDefaultsOf } from '../app/toolDefaults';
import { pressUseForNew, UseForNew, usedForNew } from './UseForNew';

const node = (id: string, type: string, props: Record<string, unknown>): NodeDto => ({ id, type, name: id, props } as unknown as NodeDto);
const project = (id: string, toolDefaults?: Record<string, string>) => new Map([[id, node(id, 'IfcProject', toolDefaults ? { toolDefaults } : {})]]);

beforeEach(() => { execute.mockClear(); resetToolDefaultsSync(); });

describe('★ Use for new (audit 24.12.2026 P13)', () => {
  it('is lit when the choice shown is the project\'s default, or the built-in one with none kept', () => {
    expect(usedForNew('wt-2', 'wt-2')).toBe(true);
    expect(usedForNew('wt-2', 'wt-1')).toBe(false);
    expect(usedForNew(null, 'wt-1')).toBe(false);
    expect(usedForNew(null, 'standard', 'standard')).toBe(true);
    expect(usedForNew(null, null)).toBe(false);
  });

  it('keeps the choice shown with one undo step, and takes it off when pressed lit', () => {
    void pressUseForNew({ field: 'type:IfcWallType', value: 'wt-2' }, null);
    expect(execute).toHaveBeenLastCalledWith('project.setToolDefault', { key: 'type:IfcWallType', value: 'wt-2' });
    void pressUseForNew({ field: 'type:IfcWallType', value: 'wt-2' }, 'wt-2');
    expect(execute).toHaveBeenLastCalledWith('project.setToolDefault', { key: 'type:IfcWallType', value: null });
    // A sheet's paper goes with its orientation, in the same step.
    void pressUseForNew({ field: 'sheetPaper', value: 'A3', with: { sheetOrientation: 'portrait' } }, null);
    expect(execute).toHaveBeenLastCalledWith('project.setToolDefault', { values: { sheetPaper: 'A3', sheetOrientation: 'portrait' } });
    // The built-in choice with nothing kept, or nothing to keep: no command.
    execute.mockClear();
    expect(pressUseForNew({ field: 'wallExterior', value: 'right', builtin: 'right' }, null)).toBeNull();
    expect(pressUseForNew({ field: 'dimStyle', value: null }, null)).toBeNull();
    expect(execute).not.toHaveBeenCalled();
  });

  it('draws the star lit, pressed, when the project keeps the choice shown', () => {
    useSession.setState({ nodes: project('p1', { dimStyle: 'dim-arch' }) });
    const lit = renderToStaticMarkup(<UseForNew field="dimStyle" value="dim-arch" testId="u" />);
    expect(lit).toContain('aria-pressed="true"');
    expect(lit).toContain('Used for new');
    const off = renderToStaticMarkup(<UseForNew field="dimStyle" value="standard" builtin="standard" compact />);
    expect(off).toContain('aria-pressed="false"');
    expect(off).not.toContain('<span>');
    expect(renderToStaticMarkup(<UseForNew field="dimStyle" value={null} />)).toContain('disabled');
  });

  it('reads the project\'s defaults, and a tool\'s state follows them: from the project opened, then while it shows the one before', () => {
    expect(toolDefaultsOf(project('p1', { hatch: 'CROSS', bad: '' }))).toEqual({ hatch: 'CROSS' });
    let pattern = 'LINES45';
    const off = onToolDefault('hatch', follow<string>(() => pattern, (v) => { pattern = v; }, 'LINES45'));
    syncToolDefaults(project('p1', { hatch: 'CROSS' }));
    expect(pattern).toBe('CROSS');
    // The default changes while the tool still shows the one before: it follows.
    syncToolDefaults(project('p1', { hatch: 'BRICK' }));
    expect(pattern).toBe('BRICK');
    // A choice made since stays when the default changes again; taken off, nothing moves it.
    pattern = 'WOOD';
    syncToolDefaults(project('p1', {}));
    expect(pattern).toBe('WOOD');
    // Another project with none: the session's choice stays (as before); one with a default: it starts from it.
    syncToolDefaults(project('p2'));
    expect(pattern).toBe('WOOD');
    syncToolDefaults(project('p3', { hatch: 'STEEL' }));
    expect(pattern).toBe('STEEL');
    off();
  });
});
