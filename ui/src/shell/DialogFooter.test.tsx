/**
 * The one dialog footer (audit P1): its two modes, the order of its buttons, and that no other file draws `.dialog-foot`.
 */

import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, relative } from 'node:path';
import { describe, expect, it } from 'vitest';
import { renderToStaticMarkup } from 'react-dom/server';
import { DialogFooter } from './Dialog';

describe('DialogFooter', () => {
  it('live: a single Close, primary (Enter closes), no Cancel', () => {
    const html = renderToStaticMarkup(<DialogFooter mode="live" onClose={() => undefined} />);
    expect(html).toContain('class="dialog-foot"');
    expect(html.match(/<button/g)).toHaveLength(1);
    expect(html).toMatch(/btn primary[^>]*>Close</);
    expect(html).not.toContain('Cancel');
  });
  it('commit: Cancel then the verb-named primary last, after the spacer; extras and the note before the spacer', () => {
    const html = renderToStaticMarkup(
      <DialogFooter mode="commit" onClose={() => undefined} primary={{ label: 'Apply', onClick: () => undefined }} extra={<button type="button">Reset</button>} note="Kept" />,
    );
    const at = (s: string) => html.indexOf(s);
    expect(at('Reset')).toBeGreaterThan(-1);
    expect(at('Reset')).toBeLessThan(at('Kept'));
    expect(at('Kept')).toBeLessThan(at('class="grow"'));
    expect(at('class="grow"')).toBeLessThan(at('>Cancel<'));
    expect(at('>Cancel<')).toBeLessThan(at('>Apply<'));
    expect(html.match(/btn primary/g)).toHaveLength(1);
  });
  it('commit: a disabled primary and a label for Cancel', () => {
    const html = renderToStaticMarkup(<DialogFooter mode="commit" cancel={{ label: 'Close', onClick: () => undefined }} primary={{ label: 'Save', disabled: true, 'data-field': 'x' }} />);
    expect(html).toContain('>Close<');
    expect(html).toMatch(/disabled=""[^>]*data-field="x"|data-field="x"[^>]*disabled=""/);
  });
});

const SRC = join(__dirname, '..');
const TEST = /\.(test|spec)\.(ts|tsx)$/;
function sources(dir: string, out: string[] = []): string[] {
  for (const name of readdirSync(dir)) {
    const p = join(dir, name);
    if (statSync(p).isDirectory()) { if (name !== 'node_modules') sources(p, out); } else if (/\.(ts|tsx)$/.test(name) && !TEST.test(name)) out.push(p);
  }
  return out;
}

describe('no dialog-foot outside the component', () => {
  it('only DialogFooter (shell/Dialog.tsx) renders a dialog-foot', () => {
    const bad: string[] = [];
    for (const f of sources(SRC)) {
      if (relative(SRC, f) === join('shell', 'Dialog.tsx')) continue;
      const text = readFileSync(f, 'utf8');
      // markup: `<footer className="dialog-foot` or a className built with it (a comment or a CSS selector is fine)
      text.split('\n').forEach((line, i) => {
        if (/^\s*(\*|\/\/)/.test(line)) return;
        if (/(?:className|class)\s*=\s*[{"'`][^>]*\bdialog-foot\b/.test(line)) bad.push(`${relative(SRC, f)}:${i + 1}`);
      });
    }
    expect(bad).toEqual([]);
  });
});
