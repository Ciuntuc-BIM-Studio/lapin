/**
 * No `window.prompt`, `window.confirm` or `window.alert` in the interface (decision 1820): in the macOS desktop app
 * (WKWebView) `prompt` shows nothing and answers null, and Tauri's dialog plugin makes `confirm` answer a Promise, read as a
 * yes whatever was clicked. Questions go through shell/prompts.ts (Lapin's own box); the desktop's dialogs through
 * `@tauri-apps/plugin-dialog`, awaited. Tests are left out (they may stub the globals).
 */

import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, relative } from 'node:path';
import { describe, expect, it } from 'vitest';

const SRC = join(__dirname, '..');
const TEST = /\.(test|spec)\.(ts|tsx)$/;
// The browser's own boxes: `window.prompt(`, `globalThis.confirm(`, or a bare `alert(` / `confirm(` / `prompt(` not reached
// through an object (`dialog.confirm(`, `ctx.confirm(`, `d.confirm(` are Lapin's or the desktop's, and are fine).
const NATIVE = /(?:\b(?:window|globalThis|self)\s*\.\s*(?:prompt|confirm|alert)\b)|(?:(?<![\w.$])(?:prompt|confirm|alert)\s*\()/;

function sources(dir: string, out: string[] = []): string[] {
  for (const name of readdirSync(dir)) {
    const p = join(dir, name);
    if (statSync(p).isDirectory()) { if (name !== 'node_modules') sources(p, out); }
    else if (/\.(ts|tsx)$/.test(name) && !TEST.test(name) && !name.endsWith('.d.ts')) out.push(p);
  }
  return out;
}

/** A line's code: comments dropped (a doc comment may name window.prompt to say why it is not used). */
const code = (line: string) => line.replace(/\/\/.*$/, '').replace(/\/\*.*?\*\//g, '').replace(/^\s*\*.*$/, '');

describe('no native browser dialogs in ui/src', () => {
  it('finds none of window.prompt, window.confirm, window.alert', () => {
    const found: string[] = [];
    for (const f of sources(SRC)) {
      readFileSync(f, 'utf8').split('\n').forEach((line, i) => {
        if (NATIVE.test(code(line))) found.push(`${relative(SRC, f)}:${i + 1}: ${line.trim()}`);
      });
    }
    expect(found).toEqual([]);
  });

  it('the pattern catches what it should and leaves the rest', () => {
    for (const bad of ['window.prompt("x")', 'if (!window.confirm(q)) return;', 'alert("hi")', 'confirm(q)', 'globalThis.alert(1)', 'const ask = window.confirm;'])
      expect(NATIVE.test(code(bad)), bad).toBe(true);
    for (const ok of ['await dialog.confirm(q)', 'await ctx.confirm(q)', 'd.confirm(t, v)', 'await confirmAction(q)', 'await promptText(t)', 'askPrompt(x)', '// window.prompt shows nothing'])
      expect(NATIVE.test(code(ok)), ok).toBe(false);
  });
});
