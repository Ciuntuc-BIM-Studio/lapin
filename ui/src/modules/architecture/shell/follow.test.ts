import { describe, expect, it } from 'vitest';
import { asks, followAnswers, followFields, followMessage, type ShellMove } from './follow';

const mv = (m: Partial<ShellMove>): ShellMove => ({ wall: 'w', storeyId: 'P', kind: 'free', by: 0.5, knife: 'k1', ...m });

describe('the question about walls moved by hand', () => {
  it('asks once per axis, Move the axis or Keep the wall, and sends the answers back by axis', () => {
    const r = { conflict: [], axes: [mv({ kind: 'axis', axis: 'B', knife: 'ax.B', wall: 'w1' }), mv({ kind: 'axis', axis: 'B', knife: 'ax.B', wall: 'w2' }), mv({ kind: 'axis', axis: '2', knife: 'ax.2', by: -0.3 })], follows: [] };
    expect(asks(r)).toBe(true);
    const f = followFields(r);
    expect(f.map((x) => x.key)).toEqual(['axis:B', 'axis:2']);
    expect(f[0].choices!.map((c) => c.value)).toEqual(['move', 'keep']);
    expect(f[0].value).toBe('move');
    expect(followAnswers({ 'axis:B': 'move', 'axis:2': 'keep' })).toEqual({ axes: { B: 'move', 2: 'keep' }, conflict: 'replace' });
  });

  it('asks about knives off the module and what else was changed by hand, only when there is something', () => {
    expect(asks({ follows: [mv({})] })).toBe(false);
    const f = followFields({ offModule: true, conflict: [{ id: 'x', class: 'IfcWall', name: 'Wall 3' }] });
    expect(f.map((x) => x.key)).toEqual(['exact', 'answer']);
    expect(followAnswers({ exact: 'exact', answer: 'keep' })).toEqual({ axes: {}, exact: true, conflict: 'keep' });
    expect(followAnswers({ exact: 'round' }).exact).toBe(false);
  });

  it('lists the walls that follow by themselves, a knife or side once however many of its walls moved', () => {
    const msg = followMessage({
      conflict: [{ id: 'x', class: 'IfcWall', name: 'Wall 3' }],
      follows: [mv({ wall: 'a' }), mv({ wall: 'b' }), mv({ kind: 'side', knife: null, side: 'l0s0', facing: 'S', by: 1 })],
    }, (id) => (id === 'P' ? 'Ground floor' : id));
    const lines = msg.split('\n');
    expect(lines[0]).toContain('Wall 3');
    expect(lines[1]).toContain('k1');
    expect(lines[1].match(/k1/g)).toHaveLength(1);
    expect(lines[1]).toContain('the south side');
    expect(lines[1]).toContain('Ground floor');
  });
});
