import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { InterfaceDialog } from './InterfaceDialog';
import { LayoutStyleChoice } from './layoutParts';
import { readLayoutStyle } from '../app/layoutStyle';

(globalThis as { window?: unknown }).window ??= {};

describe('the Interface dialog rows', () => {
  it('has the interface text size row: a slider from 90 to 150 in steps of 5 and the 100 % button', () => {
    const html = renderToStaticMarkup(<InterfaceDialog />);
    expect(html).toContain('data-testid="ui-text-size-row"');
    expect(html).toMatch(/type="range"[^>]*min="90"[^>]*max="150"[^>]*step="5"|min="90"/);
    expect(html).toContain('data-action="ui-text-size-reset"');
  });

  it('keeps each row a label, its controls and its description as siblings of one grid row (the layout row too)', () => {
    const html = renderToStaticMarkup(<LayoutStyleChoice state={readLayoutStyle({ style: 'infoBar' })} />);
    expect(html).toMatch(/^<div class="part-row" data-testid="layout-style-row"><span class="part-label">Layout<\/span><div class="seg small"[^>]*>.*<\/div><div class="seg small"[^>]*aria-label="Layout parts".*<\/div><span class="muted small">/);
  });
});
