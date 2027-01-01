import { describe, expect, it } from 'vitest';
import { partWindowFromUrl } from './partDocument';

describe('the Parts editor window\'s URL (docs/plan-parts-editor-window.md §4.1)', () => {
  it('names a part document and what the editor opens on', () => {
    expect(partWindowFromUrl('?document=part%3A3&instance=i1&type=t1&storey=s1')).toEqual({ document: 'part:3', instanceId: 'i1', typeId: 't1', storeyId: 's1' });
  });
  it('is null for the project\'s windows and for anything that is not a part document', () => {
    expect(partWindowFromUrl('')).toBeNull();
    expect(partWindowFromUrl('?pane=%7B%7D')).toBeNull();
    expect(partWindowFromUrl('?document=project')).toBeNull();
    expect(partWindowFromUrl('?document=part:x')).toBeNull();
  });
});
