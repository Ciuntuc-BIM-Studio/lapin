import { describe, expect, it } from 'vitest';
import { tabsCompact } from './compactTabs';

describe('the browser tab row (audit P3)', () => {
  it('keeps the words while the tabs fit', () => {
    expect(tabsCompact(200, 200)).toBe(false);
    expect(tabsCompact(200, 230)).toBe(false);
  });
  it('is icons only once the words need more than the row has', () => {
    expect(tabsCompact(231, 200)).toBe(true); // German: "Projekt IFC Bibliothek Gruppen" in 200 px
  });
  it('waits for a measured row', () => { expect(tabsCompact(200, 0)).toBe(false); });
});
