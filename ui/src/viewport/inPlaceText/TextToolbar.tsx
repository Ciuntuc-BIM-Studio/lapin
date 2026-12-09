/**
 * The small toolbar over a text being edited on the drawing (forum topic 409): every button says what it does when the pointer
 * rests on it. Done keeps the words (as Ctrl/⌘+Enter or a click outside does), Cancel drops them (as Esc does).
 */

import type { Editor } from '@tiptap/react';
import { Check, X } from 'lucide-react';
import { t } from '../../i18n';

export function TextToolbar({ onDone, onCancel }: { editor: Editor; onDone: () => void; onCancel: () => void }) {
  // A press on the toolbar keeps the editor's focus and selection.
  const keep = (e: React.MouseEvent) => e.preventDefault();
  return (
    <div className="inplace-text-bar" role="toolbar" aria-label={t('Text formatting')} onMouseDown={keep}>
      <button type="button" className="inplace-text-btn" title={t('Done: keep the text (Ctrl/⌘+Enter, or click outside)')} onClick={onDone} data-testid="inplace-text-done"><Check size={14} /></button>
      <button type="button" className="inplace-text-btn" title={t('Cancel: drop the changes (Esc)')} onClick={onCancel}><X size={14} /></button>
    </div>
  );
}
