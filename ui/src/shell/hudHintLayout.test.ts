/** The tool's prompt banner never stands under the view's toolbar (forum topic 152: GR's banner hidden by the underlay, scale and structure chips). Since the overlay docks (audit P25) by construction, not by pixels. */

import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

const css = readFileSync(new URL('../theme.css', import.meta.url), 'utf8');
const rule = (selector: string): string => {
  const m = new RegExp(`^${selector.replace(/[.+~]/g, '\\$&')} \\{([^}]*)\\}`, 'm').exec(css);
  if (!m) throw new Error(`no rule for ${selector}`);
  return m[1];
};

describe('the prompt banner and the view toolbar', () => {
  it('stand in docks of their own: the toolbar on the first row, the banners under it', () => {
    const top = rule('.odock-top');
    expect(top).toContain('grid-template-areas: "tl tb tb" "tl tc tr"');
    expect(rule('.odock-tb')).toContain('grid-area: tb');
    expect(rule('.odock-tc')).toContain('grid-area: tc');
  });
  it('stays inside a narrow pane and lets clicks through to what is under it', () => {
    const hint = rule('.hud-hint');
    expect(hint).toContain('max-width: calc(100% - 24px)');
    expect(hint).toContain('pointer-events: none');
    expect(hint).not.toMatch(/(^|[;\s])(position|top|left|transform)\s*:/);
  });
  it('the scope bar, the crumbs and the banner stack in one dock, in that order, with no offsets of their own', () => {
    for (const c of ['.scope-bar', '.drill-crumbs']) expect(rule(c)).not.toMatch(/(^|[;\s])(position|top|left|transform)\s*:/);
    expect(css).not.toMatch(/\.scope-bar [+~] \.hud-hint|\.hud-hint ~ \.drill-crumbs/);
  });
});
