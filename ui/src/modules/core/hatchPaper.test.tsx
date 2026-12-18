/** GitHub issue #242: a hatch's preview drawn on paper in the paper's colours, so its lines show in dark mode (they were the theme's light ink on white). */

import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { HatchSvg } from './HatchPatternsDialog';
import { HatchSwatch } from './HatchSwatch';

describe('a hatch drawn on paper', () => {
  it('takes the paper scope, whose ink is dark in every theme', () => {
    expect(renderToStaticMarkup(<HatchSvg segs={[0, 0, 10, 10]} />)).toContain('class="hatch-paper"');
    expect(renderToStaticMarkup(<HatchSwatch hatch={null} />)).toContain('class="hatch-swatch"');
    const css = readFileSync(resolve(__dirname, '../../theme.css'), 'utf8');
    // The rule that gives previews the paper's light background and dark ink names both.
    const rule = css.slice(0, css.indexOf('--paper: #fdfbf7'));
    const selector = rule.slice(rule.lastIndexOf('}') + 1);
    expect(selector).toContain('.hatch-paper');
    expect(selector).toContain('.hatch-swatch');
    expect(rule.slice(rule.lastIndexOf('{'))).toContain('--ink: #1e2a3a');
  });
});
