/**
 * The in-place text editor's schema (TipTap over ProseMirror): paragraphs of words, and history (Ctrl/⌘+Z undoes typing while
 * editing; the whole edit is one undo step of the project's once kept). Enter starts a new paragraph, a line of the text.
 */

import StarterKit from '@tiptap/starter-kit';

export function editorExtensions() {
  return [
    StarterKit.configure({
      heading: false, blockquote: false, code: false, codeBlock: false, horizontalRule: false, hardBreak: false,
      bold: false, italic: false, strike: false, bulletList: false, orderedList: false, listItem: false,
    }),
  ];
}
