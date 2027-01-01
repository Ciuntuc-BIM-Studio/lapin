import { describe, expect, it } from 'vitest';
import { partWindowFromUrl } from '../../../engine/partDocument';
import { partWindowLabel, partWindowSearch } from './partWindow';

describe('the Parts editor window (docs/plan-parts-editor-window.md §4.1)', () => {
  it('opens on the search its document and placed part make, read back as they were', () => {
    const info = { document: 'part:12', instanceId: 'A b', typeId: 'T', storeyId: 'S' };
    expect(partWindowFromUrl(partWindowSearch(info))).toEqual(info);
  });
  it('has one window label per document', () => {
    expect(partWindowLabel('part:12')).toBe('part-12');
  });
});
