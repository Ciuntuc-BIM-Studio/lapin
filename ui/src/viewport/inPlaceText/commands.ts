/** What the in-place text editor's toolbar does (forum topic 409), apart from its look. */

import type { Editor } from '@tiptap/react';
import { MAX_LEVEL } from './richText';

/** The symbols offered (each one the PDF, the DXF and the screen print alike). */
export const SYMBOLS = ['°', '±', 'Ø', '²', '³', '×', '÷', 'µ', '½', '¼', '¾', '€', '§', '©', '®', '·', '•', '–', '—', 'Δ', 'Ω', 'Σ', 'α', 'β', 'γ', 'λ', 'π', 'φ'];


/** What is selected, or the whole text when nothing is (a height or a colour with the cursor in the words). */
export function selectionOrAll(editor: Editor) {
  const c = editor.chain().focus();
  return editor.state.selection.empty ? c.selectAll() : c;
}

/** A paragraph a step in or out: a list item by its list's level, a paragraph by its indent. */
export function indent(editor: Editor, by: 1 | -1): void {
  if (editor.isActive('listItem')) { void (by > 0 ? editor.chain().focus().sinkListItem('listItem').run() : editor.chain().focus().liftListItem('listItem').run()); return; }
  const now = Number(editor.getAttributes('paragraph').indent) || 0;
  editor.chain().focus().updateAttributes('paragraph', { indent: Math.max(0, Math.min(MAX_LEVEL, now + by)) }).run();
}

/** The selection back to the text's style: no marks, no alignment or indent of its own, no list. */
export function clearFormatting(editor: Editor): void {
  editor.chain().focus().unsetAllMarks().clearNodes().updateAttributes('paragraph', { textAlign: null, indent: 0 }).run();
}

