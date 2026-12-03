import { describe, expect, it } from 'vitest';
import { tempArgs, tempOn, useViewTemporary, withAdded } from './viewTemporary';
import { addedIds, useTemporary } from './temporary';
import { useSession } from '../engine/session';
import type { NodeDto } from '../engine/protocol';

describe('a view\'s temporary hide and isolate (forum topic 73)', () => {
  it('asks the drawing with only what is on', () => {
    expect(tempArgs({ hidden: [], isolated: null, reveal: false })).toEqual({});
    expect(tempArgs({ hidden: ['a'], isolated: null, reveal: false })).toEqual({ temp: { hide: ['a'] } });
    expect(tempArgs({ hidden: [], isolated: ['b'], reveal: true })).toEqual({ temp: { isolate: ['b'] }, reveal: true });
  });

  it('is on while it hides, isolates or reveals anything', () => {
    expect(tempOn({ hidden: [], isolated: null, reveal: false })).toBe(false);
    expect(tempOn({ hidden: [], isolated: [], reveal: false })).toBe(true);
    expect(tempOn({ hidden: [], isolated: null, reveal: true })).toBe(true);
  });
});

describe('what is drawn while isolating stays shown (issue #179)', () => {
  const node = (id: string) => ({ id, type: 'IfcWall', name: id, props: {} }) as unknown as NodeDto;
  const nodes = (...ids: string[]) => new Map(ids.map((id) => [id, node(id)]));

  it('finds the ids an edit made, none when a project opens', () => {
    expect(addedIds(nodes('a', 'b'), nodes('a', 'b', 'c'))).toEqual(['c']);
    expect(addedIds(nodes('a', 'b'), nodes('a'))).toEqual([]);
    expect(addedIds(new Map(), nodes('a'))).toEqual([]);
  });

  it('adds them to every view that isolates, leaving the others as they are', () => {
    const byView = { p: { hidden: [], isolated: ['a'], reveal: false }, s: { hidden: ['b'], isolated: null, reveal: false } };
    const next = withAdded(byView, ['c']);
    expect(next.p.isolated).toEqual(['a', 'c']);
    expect(next.s).toBe(byView.s);
    const none = { s: byView.s };
    expect(withAdded(none, ['c'])).toBe(none);
  });

  it('takes a new element into the 3D view\'s and the plans\' isolated sets as it comes', () => {
    useSession.setState({ nodes: nodes('a', 'b') });
    useTemporary.setState({ hidden: new Set(), isolated: new Set(['a']) });
    useViewTemporary.setState({ byView: { p: { hidden: [], isolated: ['a'], reveal: false } } });
    useSession.setState({ nodes: nodes('a', 'b', 'line') });
    expect([...useTemporary.getState().isolated!]).toEqual(['a', 'line']);
    expect(useViewTemporary.getState().byView.p.isolated).toEqual(['a', 'line']);
    useTemporary.setState({ hidden: new Set(), isolated: null });
    useViewTemporary.setState({ byView: {} });
  });
});
