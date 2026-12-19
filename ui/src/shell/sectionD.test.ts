import { describe, expect, it } from 'vitest';
import { applySavedOrder, reorderIds } from './browserOrder';
import { CommandHistory, parsePromptInput } from './commandPrompt';
import { addReportAttachments, MAX_REPORT_ATTACHMENTS, removeReportAttachment } from './reportAttachments';
import { supportsWebBrotli } from '../engine/bosBrotli';

describe('Section D UI (Browser DnD, Unified Prompt, Multi-Attachment Reports, BOS Brotli)', () => {
  it('reorders Project Browser items by drag-and-drop and preserves new/deleted items', () => {
    const ids = ['v1', 'v2', 'v3', 'v4'];
    expect(reorderIds(ids, 'v4', 'v2', 'before')).toEqual(['v1', 'v4', 'v2', 'v3']);
    expect(reorderIds(ids, 'v1', 'v3', 'after')).toEqual(['v2', 'v3', 'v1', 'v4']);

    const items = [{ id: 'v1' }, { id: 'v2' }, { id: 'v3' }, { id: 'v5' }];
    const ordered = applySavedOrder(items, ['v3', 'v1', 'deleted-id']);
    expect(ordered.map((x) => x.id)).toEqual(['v3', 'v1', 'v2', 'v5']);
  });

  it('parses absolute, relative, polar, distance, and keyword prompt inputs and navigates history', () => {
    expect(parsePromptInput('10, 20')).toEqual({ kind: 'absolute', x: 10, y: 20 });
    expect(parsePromptInput('@5,-3,2')).toEqual({ kind: 'relative', dx: 5, dy: -3, dz: 2 });
    expect(parsePromptInput('@4.5<45')).toEqual({ kind: 'polar', distance: 4.5, angleDeg: 45 });
    expect(parsePromptInput('3.25')).toEqual({ kind: 'distance', value: 3.25 });
    expect(parsePromptInput('TRIM')).toEqual({ kind: 'keyword', token: 'TRIM' });

    const h = new CommandHistory(5);
    h.record('WALL');
    h.record('DOOR');
    expect(h.prev()).toBe('DOOR');
    expect(h.prev()).toBe('WALL');
    expect(h.next()).toBe('DOOR');
    expect(h.next()).toBe('');
  });

  it('manages multiple report attachments with deduplication and count/size limits', () => {
    const { items, rejected } = addReportAttachments([], [
      { name: 'shot1.png', mime: 'image/png', size: 1024, dataBase64: 'AAA=' },
      { name: 'shot2.png', mime: 'image/png', size: 2048, dataBase64: 'BBB=' },
      { name: 'shot1.png', mime: 'image/png', size: 1024, dataBase64: 'AAA=' }, // duplicate
    ]);
    expect(items).toHaveLength(2);
    expect(rejected).toHaveLength(1);

    const afterRemove = removeReportAttachment(items, items[0].id);
    expect(afterRemove).toHaveLength(1);
    expect(afterRemove[0].name).toBe('shot2.png');

    const overflow = Array.from({ length: MAX_REPORT_ATTACHMENTS + 2 }, (_, i) => ({
      name: `f${i}.png`, mime: 'image/png', size: 100, dataBase64: 'AA==',
    }));
    const capped = addReportAttachments([], overflow);
    expect(capped.items).toHaveLength(MAX_REPORT_ATTACHMENTS);
    expect(capped.rejected).toHaveLength(2);
  });

  it('probes browser native Brotli DecompressionStream availability without throwing', () => {
    expect(typeof supportsWebBrotli()).toBe('boolean');
  });
});
