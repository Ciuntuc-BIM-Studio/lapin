import { describe, expect, it } from 'vitest';
import { available, portNear, type NetworkPort, type NetworkSystem } from './network';

const port = (key: string, x: number, taken: boolean, many = false, pair: string | null = null): NetworkPort =>
  ({ key, service: 'electrical', flow: key === 'out' ? 'out' : 'in', at: [x, 0, 0.3], taken, many, pair, runs: taken ? ['r'] : [] });

const net = (nodes: NetworkSystem['nodes']): NetworkSystem =>
  ({ id: 's', name: 'S', service: 'electrical', defaults: {} as NetworkSystem['defaults'], nodes, runs: [] });

/** Where a run's end goes on a node (forum chat #67, decision 2321). */
describe('portNear', () => {
  it('takes a taken port that takes several runs, never a taken one that takes one', () => {
    expect(available(port('in', 0, true, true))).toBe(true);
    expect(available(port('in', 0, true, false))).toBe(false);
    const outlet = { id: 'o', name: 'Outlet', role: 'outlet', storeyId: null, ports: [port('in', 1, true, true)] };
    const basin = { id: 'b', name: 'Basin', role: 'basin', storeyId: null, ports: [port('cold', 3, true)] };
    expect(portNear(net([outlet, basin]), { x: 1.1, y: 0 }, 0.3)).toEqual({ nodeId: 'o', port: 'in' });
    expect(portNear(net([outlet, basin]), { x: 3, y: 0 }, 0.3)).toBeNull();
  });

  it('leaves the port to the engine when two of one node are about as near', () => {
    const sw = { id: 'w', name: 'Switch', role: 'switch', storeyId: null, ports: [port('in', -0.02, true, true), port('out', 0.02, false, true)] };
    expect(portNear(net([sw]), { x: 0.001, y: 0 }, 0.3)).toEqual({ nodeId: 'w' });
    expect(portNear(net([sw]), { x: 0.5, y: 0 }, 0.3)).toBeNull();
  });

  it('counts a pair once', () => {
    const rad = { id: 'r', name: 'Radiator', role: 'radiator', storeyId: null, ports: [port('supply', 0, false, false, 'return'), port('return', 0.05, false, false, 'supply')] };
    expect(portNear(net([rad]), { x: 0.05, y: 0 }, 0.3)).toEqual({ nodeId: 'r', port: 'supply' });
  });
});

describe('freeKey', () => {
  it('names a new port p1, p2… after those the node has', async () => {
    const { freeKey } = await import('./PortsEditor');
    const p = (key: string) => ({ key, service: 'electrical', flow: 'both' as const, at: [0, 0, 0] as [number, number, number], dir: [0, 0, 1] as [number, number, number] });
    expect(freeKey([])).toBe('p1');
    expect(freeKey([p('p1'), p('in'), p('p3')])).toBe('p2');
  });
});
