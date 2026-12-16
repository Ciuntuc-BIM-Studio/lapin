/** Forum topics 154 and 538: the override menu's entries that take several points. */

import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { Vec2 } from '../../platform/module';

const engine = vi.hoisted(() => ({ execute: vi.fn(), undo: vi.fn(), useSession: { getState: vi.fn(() => ({ nodes: new Map(), error: null })), setState: vi.fn() } }));
vi.mock('../../engine/session', () => engine);

import { cancel, startCommand, submit, useCad } from './session';
import { armCompound, COMPOUND_CODES, compoundMiddle, compoundPrompt, holdCompound, stepCompound, takeCompound } from './snapCompound';
import { openSnapOverrideMenu } from './snapOverride';
import { useContextMenu } from '../../shell/ContextMenu';
import { useUi } from '../../app/store';

const P = (x: number, y: number): Vec2 => ({ x, y });

beforeEach(() => {
  engine.execute.mockReset();
  cancel(true);
  useCad.setState({ host: { viewId: 'v', pickDraft: () => null, pickAny: () => null, shapeOf: () => null }, history: [], osnap: true, snapOverride: null, snapCompound: null });
  useUi.setState({ tool: null });
  useContextMenu.setState({ at: null, items: [] });
});

describe('Mid between 2 points', () => {
  it('takes two clicks and gives their middle in place of the second', () => {
    const a = stepCompound({ kind: 'mid2', pts: [] }, P(2, 4));
    expect(a.consumed).toBe(true);
    const b = stepCompound(a.next!, P(6, 10));
    expect(b.consumed).toBe(false);
    expect(b.point).toEqual(P(4, 7));
    expect(b.next).toBeNull();
  });
  it('shows the middle while the second point is aimed', () => {
    expect(compoundMiddle({ kind: 'mid2', pts: [P(0, 0)] }, P(4, 2))).toEqual(P(2, 1));
    expect(compoundMiddle({ kind: 'mid2', pts: [] }, P(4, 2))).toBeNull();
  });
});

describe('point filters', () => {
  it('.X takes X from the first point and Y from the second', () => {
    const a = stepCompound({ kind: 'filterX', pts: [] }, P(3, 9));
    expect(stepCompound(a.next!, P(7, 5)).point).toEqual(P(3, 5));
  });
  it('.Y takes Y from the first point and X from the second', () => {
    const a = stepCompound({ kind: 'filterY', pts: [] }, P(3, 9));
    expect(stepCompound(a.next!, P(7, 5)).point).toEqual(P(7, 9));
  });
  it('holds the cursor on the first point\'s line while the second is aimed, with a guide', () => {
    const held = holdCompound({ kind: 'filterX', pts: [P(3, 9)] }, P(7, 5))!;
    expect(held.point).toEqual(P(3, 5));
    expect(held.guides[0]).toMatchObject({ from: P(3, 9), to: P(3, 5), kind: 'v' });
    expect(holdCompound({ kind: 'filterX', pts: [] }, P(7, 5))).toBeNull();
    expect(holdCompound({ kind: 'mid2', pts: [P(0, 0)] }, P(7, 5))!.moved).toBe(false);
  });
});

describe('temporary track point and From', () => {
  it('a track point is taken, never placed', () => {
    const r = stepCompound({ kind: 'track', pts: [] }, P(1, 2));
    expect(r).toMatchObject({ consumed: true, track: P(1, 2), next: null });
  });
  it('From takes its base with one click', () => {
    expect(stepCompound({ kind: 'from', pts: [] }, P(1, 2))).toMatchObject({ consumed: true, base: P(1, 2), next: null });
  });
  it('prompts say what is asked next', () => {
    expect(compoundPrompt({ kind: 'mid2', pts: [] })).toBe('pick the first point');
    expect(compoundPrompt({ kind: 'mid2', pts: [P(0, 0)] })).toBe('pick the second point');
  });
});

describe('in the store', () => {
  it('passes a click on when nothing is armed', () => {
    expect(takeCompound(P(1, 1))).toEqual({ consumed: false, point: P(1, 1) });
  });
  it('walks Mid between 2 points through a running tool and clears itself', () => {
    useUi.setState({ tool: 'x' });
    armCompound('mid2');
    expect(takeCompound(P(0, 0)).consumed).toBe(true);
    expect(useCad.getState().snapCompound?.pts).toEqual([P(0, 0)]);
    const r = takeCompound(P(4, 8));
    expect(r).toEqual({ consumed: false, point: P(2, 4), track: undefined });
    expect(useCad.getState().snapCompound).toBeNull();
  });
  it('is forgotten when no point is asked any more', () => {
    armCompound('mid2');
    expect(takeCompound(P(5, 5))).toEqual({ consumed: false, point: P(5, 5) });
    expect(useCad.getState().snapCompound).toBeNull();
  });
  it('From sets the base for typed offsets when a command asks', async () => {
    await startCommand('LINE');
    armCompound('from');
    expect(takeCompound(P(3, 4)).consumed).toBe(true);
    expect(useCad.getState().lastPoint).toEqual(P(3, 4));
  });
  it('is armed by its codes at the command line, and cancelled by cancel()', async () => {
    await startCommand('LINE');
    for (const [code, kind] of Object.entries(COMPOUND_CODES)) {
      await submit(code);
      expect(useCad.getState().snapCompound?.kind).toBe(kind);
    }
    cancel();
    expect(useCad.getState().snapCompound).toBeNull();
  });
  it('an override arms nothing beside a compound', () => {
    useCad.setState({ snapOverride: 'midpoint' });
    armCompound('track');
    expect(useCad.getState().snapOverride).toBeNull();
  });
});

describe('the menu', () => {
  it('lists the compound entries after the snap kinds', () => {
    openSnapOverrideMenu(10, 10);
    const labels = useContextMenu.getState().items.map((i) => i.label);
    for (const l of ['Temporary track point', 'From (offset from a point)', 'Mid between 2 points', 'Point filter .X', 'Point filter .Y']) expect(labels).toContain(l);
    useContextMenu.getState().items.find((i) => i.label === 'Mid between 2 points')!.onSelect();
    expect(useCad.getState().snapCompound?.kind).toBe('mid2');
  });
});
