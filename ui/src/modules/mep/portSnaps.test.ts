import { describe, expect, it } from 'vitest';
import type { NetworkPort, NetworkSystem } from './network';
import { portEndAt, portsOf, portWithin } from './portSnaps';
import { aimedAt, nearestOnScreen, priorityAt } from '../../viewport/cad/priority';
import { portsToName } from './PortNames3D';

const port = (key: string, at: [number, number, number], o: Partial<NetworkPort> = {}): NetworkPort =>
  ({ key, service: 'electrical', flow: 'both', at, taken: false, many: true, pair: null, runs: [], ...o });
const sys = (nodes: NetworkSystem['nodes'], service = 'electrical'): NetworkSystem =>
  ({ id: `s-${service}`, name: 'S', service, defaults: {} as NetworkSystem['defaults'], nodes, runs: [] });

// A flush box in a wall with its top and bottom ports one above the other, and a light on another storey.
const box = { id: 'b', name: '503 1', role: 'frame', storeyId: 'g', ports: [port('top', [1, 0, 0.37]), port('bottom', [1, 0, 0.3])] };
const light = { id: 'l', name: 'Light 1', role: 'light', storeyId: 'f', ports: [port('in', [4, 2, 5.4])] };
const basin = { id: 'w', name: 'Basin', role: 'basin', storeyId: 'g', ports: [port('cold', [2, 0, 0.5], { service: 'coldWater', many: false, taken: true }), port('hot', [2.05, 0, 0.5], { service: 'hotWater', many: false })] };

/** Ports first while a run is drawn (forum topic 451, item 2). */
describe('port snaps', () => {
  const all = portsOf([sys([box, light]), sys([basin], 'coldWater')]);

  it('lists every port once with its node, key, service, storey and whether it takes one more run', () => {
    expect(all.map((p) => `${p.nodeId}:${p.port}`)).toEqual(['b:top', 'b:bottom', 'l:in', 'w:cold', 'w:hot']);
    expect(all[0]).toMatchObject({ label: '503 1 · top', storeyId: 'g', service: 'electrical', open: true, at: { x: 1, y: 0, z: 0.37 } });
    expect(all.find((p) => p.port === 'cold')?.open).toBe(false);
  });

  it('counts a pair once', () => {
    const rad = { id: 'r', name: 'Radiator', role: 'radiator', storeyId: null, ports: [port('supply', [0, 0, 0], { pair: 'return' }), port('return', [0.05, 0, 0], { pair: 'supply' })] };
    expect(portsOf([sys([rad], 'heating')]).map((p) => p.port)).toEqual(['supply']);
  });

  it('puts an end snapped to a port on it; of two one above the other, the one at the click\'s height', () => {
    expect(portEndAt(all, { x: 4, y: 2 })).toEqual({ nodeId: 'l', port: 'in' });
    expect(portEndAt(all, { x: 1, y: 0 }, 0.3)).toEqual({ nodeId: 'b', port: 'bottom' });
    expect(portEndAt(all, { x: 1, y: 0 }, 0.37)).toEqual({ nodeId: 'b', port: 'top' });
    // In a plan the height is not known: the box, its port left to the engine.
    expect(portEndAt(all, { x: 1, y: 0 })).toEqual({ nodeId: 'b' });
    // Off a port, or on one that takes no more runs: nothing.
    expect(portEndAt(all, { x: 1.01, y: 0 })).toBeNull();
    expect(portEndAt(all, { x: 2, y: 0 })).toBeNull();
  });

  it('takes a dragged run end onto the port within reach', () => {
    expect(portWithin(all, { x: 3.9, y: 2.05 }, 0.15)?.port).toBe('in');
    expect(portWithin(all, { x: 3.7, y: 2 }, 0.15)).toBeNull();
  });

  it('wins in a plan within reach on the screen, of the plan\'s storey and of none', () => {
    // 50 px a metre: 0.2 m is 10 px, within the 14 px reach; 0.4 m is not.
    expect(priorityAt(all, { x: 1.2, y: 0 }, 'g', 50)?.nodeId).toBe('b');
    expect(priorityAt(all, { x: 1.4, y: 0 }, 'g', 50)).toBeNull();
    // The light is on another storey: this plan does not offer it.
    expect(priorityAt(all, { x: 4, y: 2 }, 'g', 50)).toBeNull();
    expect(priorityAt(all, { x: 4, y: 2 }, 'f', 50)?.nodeId).toBe('l');
    const a = aimedAt(all[0], { x: 1.2, y: 0 });
    expect(a).toMatchObject({ point: { x: 1, y: 0 }, named: '503 1 · top', exact: true, guides: [] });
    expect(a.mode).toBeUndefined();
  });

  it('wins in 3D by its place on the screen, whatever stands in front', () => {
    // A camera looking down: x, z on the screen, 100 px a metre.
    const project = (p: { x: number; y: number; z: number }) => ({ x: p.x * 100, y: 500 - p.z * 100 });
    expect(nearestOnScreen(all, { x: 102, y: 463 }, project, 14)?.port).toBe('top');
    expect(nearestOnScreen(all, { x: 102, y: 470 }, project, 14)?.port).toBe('bottom');
    expect(nearestOnScreen(all, { x: 140, y: 470 }, project, 14)).toBeNull();
  });

  it('names the ports on the screen, the nearest to the camera first, at most as many as asked', () => {
    const project = (p: { x: number; y: number; z: number }) => (p.z > 5 ? null : { x: p.x * 100, y: 500 - p.z * 100 });
    const named = portsToName(all, project, { x: 2, y: -5, z: 0.5 }, { w: 800, h: 600 }, 2);
    expect(named.map((n) => n.p.port)).toEqual(['cold', 'hot']);
    expect(portsToName(all, project, { x: 0, y: -5, z: 0 }, { w: 800, h: 600 }).map((n) => n.p.port)).not.toContain('in');
  });
});

describe('device types deleted (forum topic 451, item 3)', () => {
  it('counts the devices of a type and reads the role a type is of', async () => {
    const { typeUses, roleOfType } = await import('./DeviceTypesDialog');
    expect(typeUses([{ class: 'IfcRelDefinesByType', relating: 't', related: ['a', 'b'] }, { class: 'IfcRelAggregates', relating: 't', related: ['c'] }], 't')).toBe(2);
    expect(roleOfType({ id: 't', type: 'LapinDeviceType', name: 'T', props: { spec: { kind: 'node', role: 'frame' } } } as never)).toBe('frame');
  });
});
