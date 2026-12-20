import { describe, expect, it, vi } from 'vitest';
import { presetHint, presetItems, type LayoutPresetDto } from './sheetPresets';

const a: LayoutPresetDto = { name: 'Plans A1', paper: 'A1', orientation: 'landscape', slots: 3 };

describe('sheet layout presets', () => {
  it('says what a preset holds', () => {
    expect(presetHint(a)).toBe('A1 · 3×');
  });

  it('lists save first, then each preset by its own name', () => {
    const save = vi.fn(), apply = vi.fn();
    const items = presetItems([a], save, apply);
    expect(items.map((i) => i.label)).toEqual(['Save layout as preset…', 'Plans A1']);
    expect(items[1].raw).toBe(true);
    items[0].onSelect();
    items[1].onSelect();
    expect(save).toHaveBeenCalledOnce();
    expect(apply).toHaveBeenCalledWith('Plans A1');
  });

  it('disables both when the sheet cannot be edited', () => {
    expect(presetItems([a], () => {}, () => {}, false).every((i) => i.disabled)).toBe(true);
  });
});
