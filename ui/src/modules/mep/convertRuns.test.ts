import { describe, expect, it } from 'vitest';
import { sectionText, type ConvertItem } from './ConvertRunsDialog';

const item = (more: Partial<ConvertItem>): ConvertItem => ({
  id: 'a', name: 'SA main', class: 'IfcDuctSegment', kind: 'segment', tag: null, chain: 1, status: 'convert', review: [], notes: [], ...more,
});

/** Convert to MEP runs (in-app idea #301): a segment's section as the dialog lists it. */
describe('the section a converted segment is listed with', () => {
  it('is a diameter for a round one and width × height for a rectangular one, in millimetres', () => {
    expect(sectionText(item({ shape: 'round', diameter: 0.2 }))).toBe('Ø200');
    expect(sectionText(item({ shape: 'rectangular', width: 0.4, height: 0.2 }))).toBe('400×200');
  });

  it('is empty for one the engine could not read', () => {
    expect(sectionText(item({ status: 'review', review: ['tapered: its ends are of two sizes (a transition)'] }))).toBe('');
  });
});
