import { describe, expect, it } from 'vitest';
import { readRibbonOpen } from './ribbonOpen';

describe('the ribbon that opens from its tab', () => {
  it('starts unpinned, as icons', () => {
    expect(readRibbonOpen(null)).toEqual({ opened: 'icons', pinned: false });
    expect(readRibbonOpen('x')).toEqual({ opened: 'icons', pinned: false });
  });
  it('reads what was kept, and ignores the rest', () => {
    expect(readRibbonOpen({ opened: 'large', pinned: true })).toEqual({ opened: 'large', pinned: true });
    expect(readRibbonOpen({ opened: 'huge', pinned: 'yes' })).toEqual({ opened: 'icons', pinned: false });
  });
});
