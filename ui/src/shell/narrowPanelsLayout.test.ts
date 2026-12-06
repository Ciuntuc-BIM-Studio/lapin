/**
 * Narrow panels (the film findings of 06.12.2026): the Parts editor's parameter table wrapped "mm" onto a line of its own, and the
 * Library's cards in the left panel were cramped, a part's 56 px picture drawn over its name.
 */

import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

const css = readFileSync(new URL('../theme.css', import.meta.url), 'utf8');
const src = readFileSync(new URL('./CatalogLibrary.tsx', import.meta.url), 'utf8');
const rule = (selector: string): string => {
  const m = new RegExp(`^${selector.replace(/[.+~*()]/g, '\\$&')} \\{([^}]*)\\}`, 'm').exec(css);
  if (!m) throw new Error(`no rule for ${selector}`);
  return m[1];
};

describe('narrow panels', () => {
  it('never wrap a cell\'s unit, and the part table\'s cells fill their column', () => {
    expect(rule('.cell-unit')).toContain('white-space: nowrap');
    expect(rule('.cell-unit')).toContain('flex: none');
    expect(rule('.part-params-panel .part-params .cell-wrap')).toContain('width: 100% !important');
    expect(rule('.part-params-panel .part-params .cell-wrap .cell')).toMatch(/flex: 1 1 auto; width: 0 !important/);
  });
  it('keep a library card\'s picture in its 44 px column, with room between the cards', () => {
    const column = Number(/grid-template-columns: (\d+)px/.exec(rule('.catalog-lib-row'))?.[1]);
    expect(rule('.catalog-lib-row .part-picture')).toContain(`width: ${column}px`);
    expect(src).toContain(`<PartPicture picture={e.picture} size={${column}} />`);
    expect(Number(/gap: (\d+)px/.exec(rule('.catalog-lib-list'))?.[1])).toBeGreaterThanOrEqual(6);
    expect(rule('.catalog-lib-row .catalog-text')).not.toContain('anywhere');
  });
});
