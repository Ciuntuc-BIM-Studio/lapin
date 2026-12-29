/**
 * Move, Copy and Rotate with the gizmo in the 3D view (docs/plan-gizmo-universal.md, stage 2): X, Y and Z hold a direction only
 * where no command uses them as a keyword; Rotate's first step says the gizmo is on (3D only); the click path is as it was, and its
 * engine call is the very one the gizmo makes.
 */

import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { Vec2 } from '../platform/module';

const engine = vi.hoisted(() => ({ execute: vi.fn(), undo: vi.fn(), query: vi.fn(), useSession: { getState: () => ({ nodes: new Map() }) } }));
vi.mock('../engine/session', () => engine);

import { cancel, feedPoint, startCommand, useCad, type Step } from './cad/session';
import { useUi } from '../app/store';
import { useMove3d, endMove3d } from './moveIn3d';
import { GIZMO_PROMPT, moveRequest, turnRequest } from './gizmoModel';
import type { Shape } from './cad/shapes';

const P = (x: number, y: number): Vec2 => ({ x, y });
const square: Shape = { type: 'polyline', pts: [P(0, 0), P(1, 0), P(1, 1), P(0, 1)], closed: true };
const KEYWORDS_NEVER = ['X', 'Y', 'Z'];

beforeEach(() => {
  engine.execute.mockReset();
  engine.execute.mockResolvedValue({ ids: ['wall'] });
  cancel(true);
  endMove3d();
  useUi.setState({ selected: ['wall'], selection: 'wall', view: '2d' as never });
  useCad.setState({ host: { viewId: 'v', pickDraft: () => null, pickAny: () => null, shapeOf: () => null, outlinesOf: (id) => (id === 'wall' ? [square] : []) }, history: [] });
});

/** Every keyword the steps of a command offer, from its start through two points and a typed angle. */
async function keywordsOf(command: string): Promise<string[]> {
  const found: string[] = [];
  const seen = () => { const s: Step | null = useCad.getState().step; if (s?.keywords) found.push(...Object.keys(s.keywords)); };
  await startCommand(command);
  seen();
  for (const p of [P(0, 0), P(2, 0), P(3, 1)]) { if (!useCad.getState().step) break; await feedPoint(p); seen(); }
  return found;
}

describe('the keys the gizmo takes (X, Y, Z) are no command\'s keyword', () => {
  for (const view of ['2d', '3d'] as const) {
    for (const command of ['MOVE', 'COPY', 'ROTATE', 'ROTATEREF', 'ROTATECOPY']) {
      it(`${command} in ${view}: none of its steps' keywords is X, Y or Z`, async () => {
        useUi.setState({ view: view as never });
        const words = await keywordsOf(command);
        for (const w of words) expect(KEYWORDS_NEVER, `${command} uses ${w}`).not.toContain(w.toUpperCase());
        // The words Move, Copy and Rotate have stay (C, COPY, R, REFERENCE…): what is listed here is what the keys were checked against.
        if (view === '2d' && command === 'MOVE') expect(words).toEqual(expect.arrayContaining(['C', 'COPY']));
      });
    }
  }
});

describe('Rotate in the 3D view', () => {
  it('says the gizmo\'s rings are on in its first step; in a plan the step is as ever', async () => {
    useUi.setState({ view: '3d' as never });
    await startCommand('ROTATE');
    expect(useCad.getState().step).toMatchObject({ prompt: GIZMO_PROMPT, gizmo: 'rotate', want: 'point' });
    cancel(true);
    await startCommand('ROTATECOPY');
    expect(useCad.getState().step).toMatchObject({ gizmo: 'rotate-copy' });
    cancel(true);
    useUi.setState({ view: '2d' as never });
    await startCommand('ROTATE');
    expect(useCad.getState().step?.prompt).toBe('Base point');
    expect(useCad.getState().step?.gizmo).toBeUndefined();
  });

  it('a base point clicked still goes on to the angle, and its engine call is the gizmo\'s: one element.transform', async () => {
    useUi.setState({ view: '3d' as never });
    await startCommand('ROTATE');
    await feedPoint(P(1, 2));
    expect(useCad.getState().step?.prompt).toContain('Angle');
    await useCad.getState().step!.scalar!(30);
    const viaCommand = engine.execute.mock.calls.find((c) => c[0] === 'element.transform');
    const viaGizmo = turnRequest(['wall'], { x: 1, y: 2, z: 0 }, { x: 0, y: 0, z: 1 }, 30, false)!;
    expect(viaCommand).toEqual([viaGizmo.command, viaGizmo.args]);
  });
});

describe('Move and Copy in the 3D view', () => {
  it('start the 3D move waiting for its base point (the gizmo stands there); Copy is told apart', async () => {
    useUi.setState({ view: '3d' as never });
    await startCommand('MOVE');
    expect(useMove3d.getState()).toMatchObject({ ids: ['wall'], base: null, copy: false });
    endMove3d();
    await startCommand('COPY');
    expect(useMove3d.getState()).toMatchObject({ ids: ['wall'], base: null, copy: true });
  });
  it('make the engine call the gizmo makes: element.transform move or copy, the vertical part as up', () => {
    expect(moveRequest(['wall'], { x: 1, y: 0, z: 0.25 }, false).args).toEqual({ ids: ['wall'], op: 'move', by: [1, 0], up: 0.25 });
    expect(moveRequest(['wall'], { x: 1, y: 0, z: 0 }, true).args).toEqual({ ids: ['wall'], op: 'copy', by: [1, 0] });
  });
});
