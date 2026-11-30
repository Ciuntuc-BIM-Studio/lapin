/**
 * The door and window styles dialog has a fixed size (forum topic 325, the user's decision of 30.11.2026): picking a type, a
 * family or a longer text (German, Finnish) never resizes it; its list, its form and its preview scroll in their own panes.
 * The rule is the dialog's own (`.dialog.fixed`); `.dialog` itself is left as it was.
 */

import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';

const css = readFileSync(new URL('../../theme.css', import.meta.url), 'utf8');
const tsx = readFileSync(new URL('./JoineryStylesDialog.tsx', import.meta.url), 'utf8');
const rule = (selector: string): string => {
  const m = new RegExp(`^${selector.replace(/[.+~()>:\[\]]/g, '\\$&')} \\{([^}]*)\\}`, 'm').exec(css);
  if (!m) throw new Error(`no rule for ${selector}`);
  return m[1];
};

describe('the door and window styles dialog\'s size', () => {
  it('is fixed in both directions, within the window', () => {
    const fixed = rule('.dialog.fixed');
    expect(fixed).toContain('width: min(960px, calc(100vw - 32px))');
    expect(fixed).toContain('height: min(680px, calc(100vh - 64px))');
    expect(fixed).not.toContain('fit-content');
    expect(tsx).toContain('className="dialog wide fixed joinery-styles"');
  });

  it('scrolls its list, its form and its preview each in its own pane, never the dialog', () => {
    expect(rule('.dialog.fixed > .dialog-body')).toContain('overflow: hidden');
    expect(rule('.dialog.fixed > .dialog-body')).toContain('min-height: 0');
    for (const pane of ['.dialog.fixed .style-list', '.dialog.fixed .joinery-form', '.dialog.fixed .joinery-preview']) {
      expect(rule(pane)).toContain('overflow-y: auto');
      expect(rule(pane)).toContain('min-height: 0');
      expect(rule(pane)).toContain('overflow-x: hidden');
    }
    // Columns that do not follow what they hold: the list's and the preview's fixed, the form's shrinking to what is left.
    expect(rule('.dialog.fixed > .dialog-body.split')).toContain('grid-template-columns: 240px minmax(0, 1fr)');
    expect(rule('.dialog.fixed .joinery-edit')).toContain('grid-template-columns: minmax(0, 1fr) 272px');
  });

  it('cuts or wraps long names and texts rather than widening', () => {
    expect(rule('.dialog.fixed .style-list .style-name')).toContain('text-overflow: ellipsis');
    expect(rule('.dialog.fixed .joinery-form select')).toContain('max-width: 100%');
    expect(rule('.dialog.fixed .joinery-form :is(p, b)')).toContain('overflow-wrap: anywhere');
  });

  it('leaves every other dialog as it was', () => {
    expect(rule('.dialog')).toContain('width: fit-content');
    expect(rule('.dialog.wide')).toBe(' min-width: min(860px, calc(100vw - 32px)); ');
  });
});
