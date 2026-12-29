import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { useSession } from '../../engine/session';
import { deviceTypeRole, typesForDevice } from './devices';

const n = (id: string, type: string, props: Record<string, unknown>): NodeDto => ({ id, type, name: id, props } as unknown as NodeDto);

describe("a placed device's type picker", () => {
  it('lists the device types of its role alone, a node type by its role, a device kind by its kind\'s', () => {
    useSession.setState({ info: { catalogs: { 'mep.deviceKinds': [{ key: 'socket', label: 'Socket', role: 'socket', mounting: 'wall', spec: {} }] } } as never });
    const types = [n('t1', 'LapinDeviceType', { spec: { kind: 'socket' } }), n('t2', 'LapinDeviceType', { spec: { kind: 'node', role: 'socket' } }), n('t3', 'LapinDeviceType', { spec: { kind: 'node', role: 'light' } })];
    expect(deviceTypeRole(types[0])).toBe('socket');
    expect(deviceTypeRole(types[2])).toBe('light');
    const socket = n('d', 'IfcOutlet', { role: 'socket' });
    const nodes = new Map([...types, socket].map((x) => [x.id, x]));
    expect(typesForDevice(nodes, socket).map((t) => t.id)).toEqual(['t1', 't2']);
    expect(typesForDevice(nodes, n('x', 'IfcOutlet', {}))).toEqual([]);
  });
});
