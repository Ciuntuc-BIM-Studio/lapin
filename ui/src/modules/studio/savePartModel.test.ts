/** Save as part and Explode part (stage U7): what the menu offers, the requests built, and the commands' behaviour. */

import { beforeEach, describe, expect, it, vi } from 'vitest';

const calls: { command: string; args: Record<string, unknown> }[] = [];
let answer: unknown = null;
vi.mock('../../engine/session', async (orig) => ({
  ...(await orig<typeof import('../../engine/session')>()),
  execute: (command: string, args: Record<string, unknown> = {}) => { calls.push({ command, args }); return Promise.resolve(answer); },
  query: () => Promise.resolve(null),
}));

import { useUi } from '../../app/store';
import { useSession } from '../../engine/session';
import type { NodeDto } from '../../engine/protocol';
import { explodePlacedParts } from '../../viewport/cad/vocabulary';
import { findCommand, useCad } from '../../viewport/cad/session';
import { savePartItems } from '../../shell/selectionMenu';
import { explodeMeansPart, explodeOffered, explodedSelection, extras, partFromSelectionArgs, savableIds, savePartInfoArgs, savePartOffered } from './savePartModel';
import './savePart';
import { useSavePart } from './savePart';

const node = (id: string, type: string, props: Record<string, unknown> = {}, extra: Partial<NodeDto> = {}): NodeDto =>
  ({ id, type, name: id, parentId: 's', px: 0, py: 0, props, editable: true, module: null, storeyId: 's', ...extra } as NodeDto);
const nodes = new Map<string, NodeDto>([
  node('box', 'IfcBuildingElementProxy', { operation: 'extrude' }),
  node('wall', 'IfcWall'),
  node('part', 'IfcBuildingElementProxy', { operation: 'part' }),
  node('part2', 'IfcBuildingElementProxy', { operation: 'part' }),
  node('draft', 'IfcAnnotation', { viewId: 'v', predefinedType: 'DRAFT', shape: { type: 'polyline', closed: true } }, { storeyId: null }),
  node('open', 'IfcAnnotation', { viewId: 'v', predefinedType: 'DRAFT', shape: { type: 'polyline', closed: false } }, { storeyId: null }),
  node('dim', 'IfcAnnotation', { viewId: 'v', predefinedType: 'DIMENSION' }, { storeyId: null }),
  node('ro', 'IfcWall', {}, { editable: false }),
].map((n) => [n.id, n]));

describe('what the right-click offers', () => {
  it('offers Save as part for solids, closed drafts and elements, never for placed parts alone', () => {
    expect(savePartOffered(['box'], nodes)).toBe(true);
    expect(savePartOffered(['wall'], nodes)).toBe(true);
    expect(savePartOffered(['draft'], nodes)).toBe(true);
    expect(savePartOffered(['part'], nodes)).toBe(false);
    expect(savePartOffered(['part', 'part2'], nodes)).toBe(false);
    expect(savePartOffered(['part', 'box'], nodes)).toBe(true);
    expect(savePartOffered(['open', 'dim', 'ro'], nodes)).toBe(false);
    expect(savableIds(['box', 'part', 'open', 'wall'], nodes)).toEqual(['box', 'wall']);
  });
  it('offers Explode part when a placed part is selected, and EXPLODE means it only when nothing else is', () => {
    expect(explodeOffered(['part'], nodes)).toBe(true);
    expect(explodeOffered(['box', 'part2'], nodes)).toBe(true);
    expect(explodeOffered(['box'], nodes)).toBe(false);
    expect(explodeMeansPart(['part', 'part2'], nodes)).toBe(true);
    expect(explodeMeansPart(['part', 'box'], nodes)).toBe(false);
    expect(explodeMeansPart([], nodes)).toBe(false);
  });
  it('lists the two entries of the menu by what is selected, when the tools are there', () => {
    useSession.setState({ nodes, relations: new Map() });
    const labels = (ids: string[]) => { useUi.setState({ selected: ids }); return savePartItems().map((i) => i.label); };
    expect(labels(['box'])).toEqual(['Save as part…']);
    expect(labels(['part'])).toEqual(['Explode part']);
    expect(labels(['box', 'part'])).toEqual(['Save as part…', 'Explode part']);
    expect(labels(['open'])).toEqual([]);
  });
});

describe('the requests', () => {
  it('sends the name, class, origin and keep only as given', () => {
    expect(partFromSelectionArgs({ ids: ['a', 'b'], name: ' Bracket ', ifcClass: 'IfcMember', keep: false, origin: null }))
      .toEqual({ ids: ['a', 'b'], name: 'Bracket', ifcClass: 'IfcMember' });
    expect(partFromSelectionArgs({ ids: ['a'], name: '', ifcClass: '', keep: true, origin: [1.23456789, 2] }))
      .toEqual({ ids: ['a'], name: 'Part', origin: [1.234568, 2], keep: true });
    expect(savePartInfoArgs({ ids: ['a'], name: 'X', ifcClass: '', origin: [0, 1] })).toEqual({ ids: ['a'], name: 'X', origin: [0, 1] });
  });
  it('reads the results', () => {
    expect(extras({})).toEqual({ fixed: [], notes: [] });
    expect(extras({ fixed: ['Mesh'], notes: ['n'] })).toEqual({ fixed: ['Mesh'], notes: ['n'] });
    expect(explodedSelection({ ids: ['s1'], members: ['m1', 'm2'] })).toEqual(['s1', 'm1', 'm2']);
    expect(explodedSelection({})).toEqual([]);
  });
});

describe('the commands', () => {
  beforeEach(() => {
    calls.length = 0; answer = null;
    useSession.setState({ nodes, relations: new Map() });
    useCad.setState({ history: [], step: null });
    useSavePart.setState({ request: null });
    useUi.setState({ dialog: null, selected: [], selection: null });
  });
  it('SAVEPART with nothing selected says what to select', () => {
    expect(findCommand('Block')?.start()).toBeNull();
    expect(useCad.getState().history.join(' ')).toContain('Select the solids');
    expect(useUi.getState().dialog).toBeNull();
  });
  it('SAVEPART asks the origin: Enter takes the lowest corner, a click the point, then the dialog opens', async () => {
    useUi.setState({ selected: ['box', 'wall'], selection: 'wall' });
    const step = findCommand('SAVEPART')!.start() as { want: string; prompt: string; point: (p: { x: number; y: number }) => unknown; enter: () => unknown };
    expect(step.want).toBe('point');
    expect(step.prompt).toContain('lowest corner');
    step.enter();
    expect(useSavePart.getState().request).toEqual({ ids: ['box', 'wall'], origin: null });
    expect(useUi.getState().dialog).toBe('savePart');
    const again = findCommand('SAVEPART')!.start() as typeof step;
    again.point({ x: 1.5, y: 2 });
    expect(useSavePart.getState().request).toEqual({ ids: ['box', 'wall'], origin: [1.5, 2] });
  });
  it('EXPLODEPART explodes the placed parts of the selection in one command', async () => {
    answer = { ids: ['s1', 's2'], members: ['m1'] };
    useUi.setState({ selected: ['box', 'part'], selection: 'part' });
    findCommand('EXPLODEPART')!.start();
    await vi.waitFor(() => expect(useUi.getState().selected).toEqual(['s1', 's2', 'm1']));
    expect(calls).toEqual([{ command: 'studio.explodePart', args: { ids: ['part'] } }]);
  });
  it('EXPLODEPART with no placed part says so and sends nothing', () => {
    useUi.setState({ selected: ['box'], selection: 'box' });
    findCommand('EXPLODEPART')!.start();
    expect(calls).toEqual([]);
    expect(useCad.getState().history.join(' ')).toContain('Select the placed parts');
  });
  it('EXPLODE takes only placed parts to Explode part; with anything else it is left to the drafts', async () => {
    answer = { ids: ['s1'], members: [] };
    expect(explodePlacedParts.run?.(['part', 'part2'])).toBe(true);
    await vi.waitFor(() => expect(calls.length).toBe(1));
    expect(calls[0]).toEqual({ command: 'studio.explodePart', args: { ids: ['part', 'part2'] } });
    expect(explodePlacedParts.run?.(['part', 'draft'])).toBe(false);
    expect(explodePlacedParts.run?.(['draft'])).toBe(false);
    expect(calls.length).toBe(1);
  });
});
