import { renderToStaticMarkup } from 'react-dom/server';
import { describe, expect, it } from 'vitest';
import { SupportGlyph } from './SupportGlyphs';
import { SupportOption } from './SupportOption';

/** The support symbols and the tool bar: a placed support draws solid with its kind, a derived one dashed, and both carry the click target. */
describe('support glyphs', () => {
  it('draws fixed, pinned, roller and custom shapes, placed solid and derived dashed', () => {
    const placed = renderToStaticMarkup(<SupportGlyph kind="fixed" x={10} y={20} placed label="S1" onSelect={() => {}} />);
    expect(placed).toContain('data-support-kind="fixed"');
    expect(placed).toContain('data-placed="true"');
    expect(placed).toContain('data-overlay-hit="true"');
    expect(placed).not.toContain('stroke-dasharray');
    expect(placed).toContain('S1');
    const derived = renderToStaticMarkup(<SupportGlyph kind="roller" x={10} y={20} placed={false} label="PF 1" />);
    expect(derived).toContain('data-support-kind="roller"');
    expect(derived).toContain('data-placed="false"');
    expect(derived).toContain('stroke-dasharray="3 2"');
    expect(derived).not.toContain('data-overlay-hit');
    expect(renderToStaticMarkup(<SupportGlyph kind="pinned" x={0} y={0} placed />)).toContain('data-support-kind="pinned"');
    expect(renderToStaticMarkup(<SupportGlyph kind="custom" x={0} y={0} placed />)).toContain('data-support-kind="custom"');
  });

  it('the Support tool bar offers the four presets and the Supports visibility toggle', () => {
    const html = renderToStaticMarkup(<SupportOption />);
    for (const label of ['Fixed', 'Pinned', 'Roller (Z)', 'Custom']) expect(html).toContain(label);
    expect(html).toContain('data-testid="support-preset"');
    expect(html).toContain('data-testid="support-show"');
  });
});
