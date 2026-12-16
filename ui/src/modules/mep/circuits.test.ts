import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../../engine/protocol';
import { modules } from '../../platform/modules';
import { CIRCUIT_CLASS, boardText, circuitChoices, circuitLabel, circuitsOf, nextCircuitName, runCircuitIds } from './circuits';

const n = (id: string, type: string, name: string, props: Record<string, unknown> = {}): NodeDto =>
  ({ id, type, name, parentId: null, px: 0, py: 0, props: props as NodeDto['props'], editable: true, module: 'mep', storeyId: null });

/** Two electrical systems (Kitchen, Living), three circuits, a board and a run carrying one of them and a deleted one. */
function model() {
  const nodes = new Map<string, NodeDto>();
  for (const x of [
    n('k', 'IfcDistributionSystem', 'Kitchen', { service: 'electrical' }),
    n('l', 'IfcDistributionSystem', 'Living', { service: 'electrical' }),
    n('c10', CIRCUIT_CLASS, 'C10', { systemId: 'k' }),
    n('c2', CIRCUIT_CLASS, 'C2', { systemId: 'k' }),
    n('c1', CIRCUIT_CLASS, 'C1', { systemId: 'l' }),
    n('cu', 'IfcElectricDistributionBoard', 'CU', { role: 'panel', systemId: 'k' }),
    n('r', 'IfcCableSegment', 'Run 1', { systemId: 'k', points: [[0, 0], [1, 0]], circuits: ['c2', 'gone', 'c2'] }),
  ]) nodes.set(x.id, x);
  return nodes;
}

describe('circuit records in the interface (decisions 3679–3683)', () => {
  it('lists the project\'s circuits in natural order and a run\'s live ones once', () => {
    const nodes = model();
    expect(circuitsOf(nodes).map((c) => c.name)).toEqual(['C1', 'C2', 'C10']);
    expect(runCircuitIds(nodes.get('r')!, nodes)).toEqual(['c2']);
  });

  it('offers a run the circuits it does not carry, its own system\'s first, naming another system\'s', () => {
    const nodes = model();
    const run = nodes.get('r')!;
    expect(circuitChoices(run, nodes).map((c) => c.id)).toEqual(['c10', 'c1']);
    expect(circuitLabel(nodes.get('c1')!, nodes, 'k')).toBe('C1 · Living');
    expect(circuitLabel(nodes.get('c10')!, nodes, 'k')).toBe('C10');
  });

  it('names the next circuit as the engine does and a circuit\'s board by its own or its runs\'', () => {
    const nodes = model();
    expect(nextCircuitName(nodes)).toBe('C3');
    expect(boardText('cu', null, nodes)).toBe('CU');
    expect(boardText(null, 'cu', nodes)).toBe('CU (by its runs)');
    expect(boardText(null, null, nodes)).toBe('none');
  });

  it('shows a circuit record in Properties and opens Circuits… from the MEP tab', () => {
    const mep = modules.find((m) => m.id === 'mep')!;
    expect(mep.propertySections?.some((s) => s.classes?.includes(CIRCUIT_CLASS))).toBe(true);
    expect(mep.dialogs?.mepCircuits).toBeTypeOf('function');
    const tools = mep.tabs?.flatMap((t) => t.groups.flatMap((g) => [...g.tools, ...(g.small ?? [])])) ?? [];
    expect(tools.some((t) => t.id === 'mep.circuits')).toBe(true);
  });
});
