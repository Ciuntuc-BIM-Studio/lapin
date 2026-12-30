import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

// The overlay dock's `.odock-slot > * { max-width: 100% }` once gave the sketch bar the board panel's 360 px back, so the bar's
// Finish sketch button sat under the Symbol panel (guide scene "symbols"). The dock names the bar's own width after it.
describe('the sketch bar in the overlay dock', () => {
  const css = readFileSync(new URL('../theme.css', import.meta.url), 'utf8');
  it('keeps clear of the board panel on its right', () => {
    const all = css.indexOf('.odock-slot > * {');
    const bar = css.indexOf('.odock-slot > .sketch-bar { max-width: calc(100% - 360px); }');
    expect(all).toBeGreaterThan(0);
    expect(bar).toBeGreaterThan(all);
  });
});
