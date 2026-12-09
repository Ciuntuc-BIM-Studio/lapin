/**
 * The in-place text editor's schema (TipTap over ProseMirror; forum topic 409, docs/plan-rich-text.md T2–T4): paragraphs with
 * their alignment and indent, bulleted and numbered lists (Tab / Shift+Tab a level in or out), and marks for bold, italic,
 * underline, overline, strikethrough, sub- and superscript, colour and height; history (Ctrl/⌘+Z undoes typing while editing;
 * the whole edit is one undo step of the project's once kept). Enter starts a new paragraph, a line of the text.
 *
 * Pasted from Word or a web page (the plan's recommendation): bold, italic, underline and lists are kept, the rest is dropped
 * (colours, sizes, fonts, headings as paragraphs); the editor's own marks are read back only from what it wrote itself.
 */

import { Extension, Mark, mergeAttributes } from '@tiptap/core';
import StarterKit from '@tiptap/starter-kit';
import type { ParseRule } from '@tiptap/pm/model';

/** One indent or list step: two of the text's heights (cap heights, 0.718 em each). */
export const INDENT_EM = 2 * 0.718;

/** A mark of the editor's own: written with `data-lapin`, read back only from that (`also`: what a paste may carry too). */
function ownMark(name: string, tag: string, style: string | null, also: ParseRule[] = []) {
  return Mark.create({
    name,
    parseHTML: () => [{ tag: `${tag}[data-lapin="${name}"]` }, ...also],
    renderHTML: ({ HTMLAttributes }) => [tag, mergeAttributes(HTMLAttributes, { 'data-lapin': name, ...(style ? { style } : {}) }), 0],
  });
}

const Underline = ownMark('underline', 'u', null, [{ tag: 'u' }, { style: 'text-decoration', getAttrs: (v) => (typeof v === 'string' && v.includes('underline') ? null : false) }]).extend({
  addKeyboardShortcuts() { return { 'Mod-u': () => this.editor.commands.toggleMark('underline'), 'Mod-U': () => this.editor.commands.toggleMark('underline') }; },
});
const Overline = ownMark('overline', 'span', 'text-decoration: overline');
const Strike = ownMark('strike', 's', null);
const Subscript = ownMark('subscript', 'sub', null).extend({
  excludes: 'superscript',
  addKeyboardShortcuts() { return { 'Mod-=': () => this.editor.commands.toggleMark('subscript') }; },
});
const Superscript = ownMark('superscript', 'sup', null).extend({
  excludes: 'subscript',
  addKeyboardShortcuts() { return { 'Mod-Shift-=': () => this.editor.commands.toggleMark('superscript'), 'Mod-+': () => this.editor.commands.toggleMark('superscript') }; },
});

const TextColor = Mark.create({
  name: 'textColor',
  addAttributes: () => ({ color: { default: null, parseHTML: (el) => el.getAttribute('data-lapin-color'), renderHTML: (a) => (a.color ? { 'data-lapin-color': a.color, style: `color: ${a.color}` } : {}) } }),
  parseHTML: () => [{ tag: 'span[data-lapin-color]' }],
  renderHTML: ({ HTMLAttributes }) => ['span', HTMLAttributes, 0],
});

/** A run's height on paper (mm), shown as a share of the text's own. */
function textHeight(base: number) {
  return Mark.create({
    name: 'textHeight',
    addAttributes: () => ({
      height: {
        default: null,
        parseHTML: (el) => { const v = Number(el.getAttribute('data-lapin-height')); return Number.isFinite(v) && v > 0 ? v : null; },
        renderHTML: (a) => (a.height ? { 'data-lapin-height': String(a.height), style: `font-size: ${(Number(a.height) / (base || 1)).toFixed(4)}em` } : {}),
      },
    }),
    parseHTML: () => [{ tag: 'span[data-lapin-height]' }],
    renderHTML: ({ HTMLAttributes }) => ['span', HTMLAttributes, 0],
  });
}

/** A paragraph's alignment and indent (its own: a pasted paragraph's are not kept). */
const ParagraphLayout = Extension.create({
  name: 'paragraphLayout',
  addGlobalAttributes() {
    return [{
      types: ['paragraph'],
      attributes: {
        textAlign: {
          default: null,
          parseHTML: (el) => el.getAttribute('data-lapin-align'),
          renderHTML: (a) => (a.textAlign ? { 'data-lapin-align': a.textAlign, style: `text-align: ${a.textAlign}` } : {}),
        },
        indent: {
          default: 0,
          parseHTML: (el) => Number(el.getAttribute('data-lapin-indent')) || 0,
          renderHTML: (a) => (a.indent ? { 'data-lapin-indent': String(a.indent), style: `padding-left: ${(Number(a.indent) * INDENT_EM).toFixed(3)}em` } : {}),
        },
      },
    }];
  },
});

/** The editor's extensions; `base`: the text's own height (paper mm), what a run's height is shown against. */
export function editorExtensions(base = 2.5) {
  return [
    StarterKit.configure({ heading: false, blockquote: false, code: false, codeBlock: false, horizontalRule: false, hardBreak: false, strike: false }),
    Underline, Overline, Strike, Subscript, Superscript, TextColor, textHeight(base), ParagraphLayout,
  ];
}
