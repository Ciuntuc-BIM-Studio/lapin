import { describe, expect, it } from 'vitest';
import type { NodeDto } from '../engine/protocol';
import { DEFAULT_SETS, groupItems, itemOf, KINDS, SHEETABLE, type BrowserItem } from './browserSets';
import { segmentOfKind } from './browserSegments';
import { foldsFor } from './browserFind';
import { draftingViewArgs, draftingViews } from './draftingViews';
import { referableViews } from '../modules/core/callouts';
import { PUBLISHABLE } from '../modules/core/publish/publish';

const node = (id: string, type: string, name: string, props: Record<string, unknown> = {}): NodeDto =>
  ({ id, type, name, parentId: null, px: 0, py: 0, props, editable: true }) as unknown as NodeDto;

const detail = node('d1', 'LapinView', 'Eaves detail', { kind: 'drafting', scale: 20, discipline: 'Architecture' });
const reference = node('r1', 'LapinView', 'Survey', { kind: 'drafting', reference: true, scale: 100 });
const plan = node('p1', 'LapinView', 'Ground floor', { kind: 'plan', storeyId: 's' });
const nodes = new Map([detail, reference, plan].map((n) => [n.id, n]));

describe('drafting views in the project browser (forum topic 548, decision PLACEHOLDER-DRAFTVIEW)', () => {
  it('read a drafting view as an item of its own kind, and a reference as no item (it stays under References)', () => {
    expect(itemOf(detail)).toMatchObject({ kind: 'drafting', scale: 20, discipline: 'Architecture', storeyId: null });
    expect(itemOf(reference)).toBeNull();
    expect(draftingViews(nodes).map((n) => n.id)).toEqual(['d1']);
  });

  it('group it in its discipline\'s set, under its own fold, among the Views, placeable on a sheet and printable', () => {
    const items = [...nodes.values()].map(itemOf).filter((i): i is BrowserItem => i !== null);
    const groups = groupItems(DEFAULT_SETS, items);
    const arch = groups.find((g) => g.set?.id === 'architecture')!;
    expect(arch.items.map((i) => i.id)).toContain('d1');
    expect(foldsFor(groups, [], 'd1')).toEqual(['set:architecture', 'architecture:drafting']);
    expect(segmentOfKind('drafting')).toBe('views');
    expect(SHEETABLE.has('drafting')).toBe(true);
    expect(KINDS).toContain('drafting');
    expect(PUBLISHABLE).toContain('drafting');
  });

  it('make one with view.create {kind: drafting}, its discipline and scale only when given', () => {
    expect(draftingViewArgs()).toEqual({ kind: 'drafting' });
    expect(draftingViewArgs('Structure', 10)).toEqual({ kind: 'drafting', discipline: 'Structure', scale: 10 });
    expect(draftingViewArgs(null, 0)).toEqual({ kind: 'drafting' });
  });

  it('offer it to a callout\'s Refer to, but not a reference', () => {
    const ids = referableViews(nodes, 'p1').map((v) => v.id);
    expect(ids).toContain('d1');
    expect(ids).not.toContain('r1');
    expect(ids).not.toContain('p1');
  });
});
