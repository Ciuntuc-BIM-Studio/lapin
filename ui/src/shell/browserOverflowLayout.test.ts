/**
 * Found by driving the app at 1440 × 900 (02.01.2027, docs/audit-2027-01-02-ui.md): the project browser's "+" menus (Schedules, Site) were
 * as wide as their longest choice, so the panel scrolled sideways (in a right-to-left language it scrolled on its own and slid the rows
 * under the rail); the tab row pushed its Organize button half out of the panel; the key plan's five buttons ran out of its card.
 */

import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

const css = readFileSync(new URL('../theme.css', import.meta.url), 'utf8');
const rule = (selector: string): string => {
  const m = new RegExp(`^${selector.replace(/[.+~*()]/g, '\\$&')} \\{([^}]*)\\}`, 'm').exec(css);
  if (!m) throw new Error(`no rule for ${selector}`);
  return m[1];
};

describe('the project browser and the key plan keep to their panels', () => {
  it('sizes a row\'s + menu to its +, not to its longest choice', () => {
    expect(rule('.tree-label .mini-select')).toMatch(/flex: none; width: \d/);
  });
  it('lets the tabs scroll instead of pushing the Organize button out, and pads its head by the inline side (right to left)', () => {
    expect(rule('.panel-head.browser-head .browser-tabs')).toContain('min-width: 0');
    expect(rule('.panel-head.browser-head .browser-tabs')).toContain('overflow-x: auto');
    expect(rule('.panel-head.browser-head')).toContain('padding-inline: 10px 34px');
  });
  it('wraps the key plan\'s buttons onto a second row in its 180 px card', () => {
    expect(rule('.hud-map-tools')).toContain('flex-wrap: wrap');
  });
  it('scrolls a parcel\'s setbacks inside Properties\' value column instead of cutting them at the panel\'s edge', () => {
    expect(rule('.setbacks')).toMatch(/max-width: 100%; overflow-x: auto/);
  });
  it('lets a dialog\'s foot and the shortcuts\' toolbar wrap in a long language (German ran them out of the window)', () => {
    expect(rule('.dialog-foot')).toContain('flex-wrap: wrap');
    expect(rule('.dialog-foot > .muted.small')).toMatch(/flex: 1 1 16em/);
    expect(rule('.shortcuts-bar')).toContain('flex-wrap: wrap');
  });
});
