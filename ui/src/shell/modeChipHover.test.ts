/** A mode chip's plain button (the section box's Fit, Cut at plan, Align) keeps its pill when hovered (filming, decision 1148). */

import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

const css = readFileSync(new URL('../theme.css', import.meta.url), 'utf8');
const rule = (selector: string): string | null => {
  const m = new RegExp(`^${selector.replace(/[.()[\]:]/g, '\\$&')} \\{([^}]*)\\}`, 'm').exec(css);
  return m ? m[1] : null;
};

describe('a mode chip button hovered', () => {
  it('the global hover of a plain button still applies, and the chip outranks it with its own colours', () => {
    // button:not([class]):hover:not(:disabled) is (0,3,1): `.mode-chip button` (0,1,1) loses to it, so the chip needs a rule of its own.
    expect(rule('button:not([class]):hover:not(:disabled)')).toContain('background: var(--raised)');
    const own = rule('.mode-chip button:not([class]):hover:not(:disabled)');
    expect(own).not.toBeNull();
    expect(own).toContain('background: var(--accent)');
    expect(own).toContain('color: var(--accent-ink)');
  });
});
