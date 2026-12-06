import { describe, expect, it } from 'vitest';
import type { Grip } from '../platform/module';
import { insidePolygon, stretchPlan, stretchSteps } from './stretch';

const win = [{ x: 4, y: -1 }, { x: 10, y: -1 }, { x: 10, y: 10 }, { x: 4, y: 10 }];
const within = (p: { x: number; y: number }) => insidePolygon(win, p);
const by = { x: 1, y: 0 };
const end = (key: string, x: number, y: number, cmd = 'wall'): Grip => ({ key, kind: 'end', at: { x, y }, step: (to) => ({ command: cmd, args: { key, to: [to.x, to.y] } }) });

describe('stretchPlan (GitHub #130, decision 1370)', () => {
  it("moves a wall's end inside the window, the wall wholly inside whole, and leaves what it misses", () => {
    const plan = stretchPlan([
      { id: 'a', grips: [end('start', 0, 0), end('end', 5, 0)], whollyInside: false },
      { id: 'b', grips: [end('start', 5, 0), end('end', 5, 4)], whollyInside: true },
      { id: 'c', grips: [end('start', 0, 0), end('end', 0, 4)], whollyInside: false },
    ], within, by);
    expect(plan.move).toEqual(['b']);
    expect(plan.steps).toEqual([{ command: 'wall', args: { key: 'end', to: [6, 0] } }]);
    expect(stretchSteps(plan, by).at(-1)).toEqual({ command: 'element.transform', args: { ids: ['b'], op: 'move', by: [1, 0] } });
  });

  it("moves an outline's corners inside together, by one command, and every corner inside moves it whole", () => {
    const set = { set: 'outline', move: (keys: string[], d: { x: number }) => ({ command: 'slab', args: { keys, dx: d.x } }) };
    const corner = (i: number, x: number, y: number): Grip => ({ key: `v${i}`, kind: 'vertex', at: { x, y }, stretch: set });
    const slab = [corner(0, 0, 0), corner(1, 6, 0), corner(2, 6, 3), corner(3, 0, 3), { key: 'e0', kind: 'edgeMid', at: { x: 3, y: 0 } } as Grip];
    expect(stretchPlan([{ id: 's', grips: slab, whollyInside: false }], within, by).steps).toEqual([{ command: 'slab', args: { keys: ['v1', 'v2'], dx: 1 } }]);
    expect(stretchPlan([{ id: 's', grips: slab, whollyInside: false }], () => true, by).move).toEqual(['s']);
  });

  it('leaves out a grip that will not stretch, moves a circle by its centre, and skips two lone grips of one element', () => {
    const circle: Grip[] = [{ key: 'c', kind: 'centre', at: { x: 5, y: 5 }, step: () => null }, { key: 'q0', kind: 'end', at: { x: 3, y: 5 }, stretch: false, step: () => null }];
    const plan = stretchPlan([
      { id: 'o', grips: circle, whollyInside: false },
      { id: 'p', grips: [end('p0', 5, 0, 'pl'), end('p1', 6, 0, 'pl'), end('p2', 0, 0, 'pl')], whollyInside: false },
    ], within, by);
    expect(plan.move).toEqual(['o']);
    expect(plan.skipped).toEqual(['p']);
  });
});
