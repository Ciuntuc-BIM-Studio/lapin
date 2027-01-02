/**
 * The Corner window tool (forum topic 677): a kind of the one Opening tool with its own letters; a click puts the engine's
 * architecture.addCornerWindow at the point with the legs and post of Tool Properties; a leg's grip on its far jamb sets that
 * leg from the outer corner.
 */
import { beforeEach, describe, expect, it } from 'vitest';
import type { NodeDto, RelationDto } from '../../engine/protocol';
import { useSession } from '../../engine/session';
import { useUi } from '../../app/store';
import { cornerLegGrips, cornerOf, cornerWindowPart, primaryOf, useCornerWindowTool } from './CornerWindow';

const node = (id: string, type: string, props: NodeDto['props'] = {}): NodeDto => ({ id, type, name: id, parentId: 's', px: 0, py: 0, props, editable: true, module: null, storeyId: 's' });
const rel = (id: string, cls: string, relating: string, related: string[]): [string, RelationDto] => [id, { id, class: cls, relating, related }];

beforeEach(() => {
  useUi.setState({ tool: null, selected: [], selection: null, dialog: null, windowTypeId: null });
  useCornerWindowTool.setState({ legA: 1.2, legB: 0.9, post: 0 });
});

describe('the Corner window tool', () => {
  it('is a kind of the Opening tool, started by its own letters', async () => {
    const { findTool, activate } = await import('../../platform/modules');
    const { openingKind } = await import('./openingTool');
    const t = findTool('architecture.cornerWindow');
    expect(t?.shortcut).toBe('WK');
    activate(t!);
    expect(useUi.getState().tool).toBe('architecture.opening');
    expect(openingKind()).toBe('cornerWindow');
    expect(findTool('architecture.opening')?.gesture?.kind).toBe('point');
  }, 120_000);

  it('a click asks the engine for a corner window there, with the legs and post of Tool Properties', async () => {
    useSession.setState({ nodes: new Map([node('wt', 'IfcWindowType', { spec: { width: 1.2 } })].map((n) => [n.id, n])), relations: new Map() });
    useCornerWindowTool.setState({ legA: 1.5, legB: 1.0, post: 0.1 });
    const calls: [string, Record<string, unknown>][] = [];
    const ctx = { execute: async (c: string, a: Record<string, unknown>) => { calls.push([c, a]); return { id: 'w1' }; } } as never;
    await cornerWindowPart.complete!({ points: [{ x: 0.1, y: 0.4 }] } as never, ctx);
    expect(calls).toEqual([['architecture.addCornerWindow', { x: 0.1, y: 0.4, legA: 1.5, legB: 1.0, post: 0.1, typeId: 'wt' }]]);
  });

  it('a leg has one grip, on its far jamb, that sets its leg from the outer corner', () => {
    // Wall A along +x from (0, 0); the outer corner 0.15 before its start; leg A's window 1.085 wide, its middle at 0.5075.
    const nodes = new Map([
      node('wa', 'IfcWall', { start: [0, 0], end: [5, 0] }),
      node('oa', 'IfcOpeningElement', { along: 0.5075, sill: 0.9, cornerAt: -0.15 }),
      node('la', 'IfcWindow', { width: 1.085, corner: { leg: 'A', other: 'lb', legA: 1.2, legB: 0.9, post: 0 } }),
      node('lb', 'IfcWindow', { width: 0.715, corner: { leg: 'B', other: 'la' } }),
    ].map((n) => [n.id, n]));
    useSession.setState({ nodes, relations: new Map([rel('v', 'IfcRelVoidsElement', 'wa', ['oa']), rel('f', 'IfcRelFillsElement', 'oa', ['la'])]) });
    expect(cornerOf(nodes.get('la'))?.leg).toBe('A');
    expect(primaryOf(nodes.get('lb')!)?.id).toBe('la');
    const grips = cornerLegGrips(nodes.get('la')!);
    expect(grips).toHaveLength(1);
    expect(grips[0].at.x).toBeCloseTo(1.05, 6);
    expect(grips[0].step!({ x: 1.35, y: 0.1 })).toEqual({ command: 'architecture.updateCornerWindow', args: { id: 'la', legA: expect.closeTo(1.5, 6) } });
    // Dragged past the corner: nothing.
    expect(grips[0].step!({ x: -0.1, y: 0 })).toBeNull();
  });
});
