/**
 * Icon-only buttons have an accessible name (audit 24.12.2026, P33): a `<button>` whose children are only icons (or a glyph such as ×)
 * carries an `aria-label` (or `aria-labelledby`), usually the same words as its `title`; a `title` alone is not read by every screen
 * reader nor on touch and keyboard. Visible text is a name already. A button with a spread (`{...props}`) is checked where the props are written.
 */
import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import ts from 'typescript';
import { describe, expect, it } from 'vitest';

const ROOT = join(__dirname, '..');

function files(dir: string, out: string[] = []): string[] {
  for (const e of readdirSync(dir, { withFileTypes: true })) {
    const p = join(dir, e.name);
    if (e.isDirectory()) { if (e.name !== 'node_modules') files(p, out); } else if (/\.tsx$/.test(e.name) && !/\.test\./.test(e.name)) out.push(p);
  }
  return out;
}

const hasLetters = (s: string): boolean => /[\p{L}\p{N}]{2,}/u.test(s);
const tagOf = (c: ts.JsxElement | ts.JsxSelfClosingElement): string => (ts.isJsxElement(c) ? c.openingElement.tagName.getText() : c.tagName.getText());

/** 'icon' (draws no words), 'text' (words, or something we cannot tell: counted as a name). */
function kindOf(e: ts.Expression | undefined): 'icon' | 'text' {
  if (!e) return 'icon';
  if (ts.isParenthesizedExpression(e)) return kindOf(e.expression);
  if (ts.isConditionalExpression(e)) return kindOf(e.whenTrue) === 'text' || kindOf(e.whenFalse) === 'text' ? 'text' : 'icon';
  if (ts.isBinaryExpression(e) && e.operatorToken.kind === ts.SyntaxKind.AmpersandAmpersandToken) return kindOf(e.right);
  if (ts.isStringLiteral(e) || ts.isNoSubstitutionTemplateLiteral(e)) return hasLetters(e.text) ? 'text' : 'icon';
  if (ts.isJsxFragment(e)) {
    for (const c of e.children) {
      if (ts.isJsxText(c) && hasLetters(c.getText())) return 'text';
      if (ts.isJsxExpression(c) && kindOf(c.expression) === 'text') return 'text';
      if ((ts.isJsxElement(c) || ts.isJsxSelfClosingElement(c)) && !isIconElement(c)) return 'text';
    }
    return 'icon';
  }
  if (ts.isJsxElement(e) || ts.isJsxSelfClosingElement(e)) return isIconElement(e) ? 'icon' : 'text';
  if (e.kind === ts.SyntaxKind.NullKeyword || e.kind === ts.SyntaxKind.FalseKeyword) return 'icon';
  return 'text';
}

function isIconElement(c: ts.JsxElement | ts.JsxSelfClosingElement): boolean {
  const tn = tagOf(c);
  if (/^[A-Z]/.test(tn) || tn === 'svg' || tn === 'img') {
    return !(ts.isJsxElement(c) && c.children.some((k) => (ts.isJsxText(k) && hasLetters(k.getText())) || ts.isJsxExpression(k)));
  }
  const inner = c.getText();
  return !(/>[^<{]*[A-Za-z]{2,}[^<{]*</.test(inner) || /\{/.test(inner));
}

/** The icon-only buttons of a source with no aria-label: `line` and the start of the element. */
export function unnamedIconButtons(file: string, src: string): { line: number; src: string }[] {
  const sf = ts.createSourceFile(file, src, ts.ScriptTarget.Latest, true, ts.ScriptKind.TSX);
  const found: { line: number; src: string }[] = [];
  const visit = (n: ts.Node): void => {
    const open = ts.isJsxElement(n) ? n.openingElement : ts.isJsxSelfClosingElement(n) ? n : null;
    if (open && open.tagName.getText() === 'button') {
      const attrs = open.attributes.properties;
      const named = attrs.some((a) => ts.isJsxSpreadAttribute(a) || (ts.isJsxAttribute(a) && ['aria-label', 'aria-labelledby'].includes(a.name.getText())));
      if (!named) {
        let text = false;
        let icon = false;
        for (const c of ts.isJsxElement(n) ? n.children : []) {
          if (ts.isJsxText(c)) { const t = c.getText().trim(); if (t) { if (hasLetters(t)) text = true; else icon = true; } }
          else if (ts.isJsxExpression(c)) { if (kindOf(c.expression) === 'text') text = true; else icon = true; }
          else if (ts.isJsxElement(c) || ts.isJsxSelfClosingElement(c)) { if (isIconElement(c)) icon = true; else text = true; }
        }
        if (!text && (icon || !ts.isJsxElement(n))) found.push({ line: sf.getLineAndCharacterOfPosition(n.getStart()).line + 1, src: n.getText().slice(0, 100).replace(/\s+/g, ' ') });
      }
    }
    ts.forEachChild(n, visit);
  };
  visit(sf);
  return found;
}

describe('icon-only buttons', () => {
  it('the check sees an unnamed icon button, and accepts a labelled one and one with text', () => {
    expect(unnamedIconButtons('a.tsx', 'const a = <button title="Close"><X size={12} /></button>;')).toHaveLength(1);
    expect(unnamedIconButtons('a.tsx', 'const a = <button>×</button>;')).toHaveLength(1);
    expect(unnamedIconButtons('a.tsx', 'const a = <button title="Close" aria-label="Close"><X size={12} /></button>;')).toHaveLength(0);
    expect(unnamedIconButtons('a.tsx', 'const a = <button><X size={12} /> Close</button>;')).toHaveLength(0);
    expect(unnamedIconButtons('a.tsx', 'const a = <button>{open ? <Eye /> : <EyeOff />}</button>;')).toHaveLength(1);
  });

  // 30 s, not vitest's 5: it parses every .tsx of the interface, which a loaded CI runner does not always finish in 5.
  it('every icon-only button has an accessible name (aria-label, or visible text)', () => {
    const bad: string[] = [];
    for (const f of files(ROOT)) for (const b of unnamedIconButtons(f, readFileSync(f, 'utf8'))) bad.push(`${f.slice(ROOT.length + 1)}:${b.line} ${b.src}`);
    expect(bad, `icon-only buttons without an aria-label (a title alone is not a name):\n${bad.join('\n')}`).toEqual([]);
  }, 30_000);
});
