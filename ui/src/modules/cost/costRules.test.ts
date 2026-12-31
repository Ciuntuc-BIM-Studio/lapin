import { beforeEach, describe, expect, it, vi } from 'vitest';

const sent: [string, unknown][] = [];
const answer: { v: Record<string, unknown> | null } = { v: null };
vi.mock('../../engine/session', async (orig) => ({ ...(await orig<typeof import('../../engine/session')>()), execute: async (c: string, a: unknown) => { sent.push([c, a]); return null; } }));
vi.mock('../../shell/AskBox', async (orig) => ({ ...(await orig<typeof import('../../shell/AskBox')>()), ask: async () => answer.v }));

import { ruleRows } from './MapArticlesDialog';
import { editPriceList } from './PriceListsDialog';

describe('the article rules in Map articles (cost.rules, cost.removeRule)', () => {
  it("lists the materials' rules by name, then the categories'", () => {
    const rows = ruleRows([
      { id: 'r3', category: 'Insulation', article: { code: 'TF-01', basis: 'area' } },
      { id: 'r1', material: 'm2', article: { code: 'CZ-12' } },
      { id: 'r2', material: 'm1', article: { code: 'CA-04', basis: 'volume' } },
    ], (id) => ({ m1: 'Brick', m2: 'Concrete' } as Record<string, string>)[id]);
    expect(rows.map((r) => [r.id, r.of, r.byCategory, r.code, r.basis])).toEqual([
      ['r2', 'Brick', false, 'CA-04', 'volume'], ['r1', 'Concrete', false, 'CZ-12', 'auto'], ['r3', 'Insulation', true, 'TF-01', 'area'],
    ]);
  });
});

describe('a price list renamed (cost.updatePriceList)', () => {
  beforeEach(() => { sent.length = 0; });
  const list = { id: 'p1', name: 'Supplier 2026', currency: 'RON' };
  it('sends only what changed, in one command', async () => {
    answer.v = { name: ' Supplier 2027 ', currency: 'RON' };
    await editPriceList(list);
    answer.v = { name: 'Supplier 2026', currency: 'EUR' };
    await editPriceList(list);
    expect(sent).toEqual([['cost.updatePriceList', { id: 'p1', name: 'Supplier 2027' }], ['cost.updatePriceList', { id: 'p1', currency: 'EUR' }]]);
  });
  it('sends nothing when cancelled or unchanged', async () => {
    answer.v = null;
    await editPriceList(list);
    answer.v = { name: 'Supplier 2026', currency: 'RON' };
    await editPriceList(list);
    expect(sent).toEqual([]);
  });
});
