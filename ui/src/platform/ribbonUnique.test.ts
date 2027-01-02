/** The ribbon draws a group by its label as a React key: two groups of one label on a tab (Site's two Earthworks, found 02.01.2027) warn and may drop one. */
import { describe, expect, it } from 'vitest';

describe('the product\'s ribbon', () => {
  it('has no two groups of one label in a tab, and no tool twice in a group', async () => {
    const { ribbonTabs } = await import('./modules');
    for (const tab of ribbonTabs()) {
      const labels = tab.groups.map((g) => g.label);
      expect(labels.filter((l, i) => labels.indexOf(l) !== i), `tab ${tab.id}`).toEqual([]);
      for (const g of tab.groups) {
        const ids = [...g.tools, ...(g.small ?? [])].map((t) => t.id);
        expect(ids.filter((l, i) => ids.indexOf(l) !== i), `group ${tab.id}/${g.label}`).toEqual([]);
      }
    }
  }, 60_000);
});
