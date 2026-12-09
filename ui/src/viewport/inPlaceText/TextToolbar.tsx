/**
 * The small toolbar over a text being edited on the drawing (forum topic 409, docs/plan-rich-text.md T2–T4): basic formatting of
 * what is selected, nothing more, every button saying what it does (and its key) when the pointer rests on it. The text style is
 * the whole text's; the height and the colour go to what is selected (the whole text when nothing is). Done keeps the words (as
 * Ctrl/⌘+Enter or a click outside does), Cancel drops them (as Esc does).
 */

import { useEffect, useRef, useState } from 'react';
import type { Editor } from '@tiptap/react';
import { Bold, Check, Italic, ListIndentDecrease, ListIndentIncrease, TextAlignCenter, TextAlignEnd, TextAlignStart, List, ListOrdered, Omega, RemoveFormatting, Subscript, Superscript, Underline, X } from 'lucide-react';
import { query } from '../../engine/session';
import { t } from '../../i18n';
import type { StyleEntry } from '../../modules/drafting/textProps';
import { clearFormatting, indent, selectionOrAll, SYMBOLS } from './commands';

/** The usual heights on paper (mm) to pick from; any other is typed. */
const HEIGHTS = [1.8, 2.5, 3.5, 5, 7, 10];

export function TextToolbar({ editor, onDone, onCancel, height, textStyle, onStyle }: {
  editor: Editor; onDone: () => void; onCancel: () => void;
  /** The text's own height on paper (mm): what the height box shows when nothing selected has its own. */
  height: number;
  /** The text's style (its id; null: the default) and its change. */
  textStyle: string | null; onStyle: (id: string | null, height: number | null) => void;
}) {
  const [, tick] = useState(0);
  const [styles, setStyles] = useState<StyleEntry[]>([]);
  const [symbols, setSymbols] = useState(false);
  const [typed, setTyped] = useState<string | null>(null);
  const colour = useRef<HTMLInputElement>(null);
  // The buttons show what the selection has: read again as it moves.
  useEffect(() => {
    const on = () => tick((n) => n + 1);
    editor.on('selectionUpdate', on);
    editor.on('transaction', on);
    return () => { editor.off('selectionUpdate', on); editor.off('transaction', on); };
  }, [editor]);
  useEffect(() => {
    let live = true;
    void query<{ textStyles?: StyleEntry[] }>('standards.get').then((b) => { if (live && b?.textStyles) setStyles(b.textStyles); });
    return () => { live = false; };
  }, []);
  // A press on the toolbar keeps the editor's focus and selection (its fields take theirs).
  const keep = (e: React.MouseEvent) => { if (!(e.target instanceof HTMLInputElement || e.target instanceof HTMLSelectElement)) e.preventDefault(); };
  const btn = (on: boolean, title: string, icon: React.ReactNode, act: () => void, testid?: string) => (
    <button type="button" className={`inplace-text-btn${on ? ' on' : ''}`} title={t(title)} aria-label={t(title)} aria-pressed={on} onClick={act} data-testid={testid}>{icon}</button>
  );
  const own = Number(editor.getAttributes('textHeight').height) || null;
  const shownHeight = typed ?? String(own ?? height);
  const setHeight = (v: string) => {
    const h = Number(v.replace(',', '.'));
    setTyped(null);
    if (!(h > 0 && h <= 500)) return;
    // The text's own height: no mark; any other: the selection's.
    if (Math.abs(h - height) < 1e-9) selectionOrAll(editor).unsetMark('textHeight').run();
    else selectionOrAll(editor).setMark('textHeight', { height: Math.round(h * 1000) / 1000 }).run();
  };
  const align = (editor.getAttributes('paragraph').textAlign as string | null) ?? null;
  const c = () => editor.chain().focus();
  return (
    <div className="inplace-text-bar" role="toolbar" aria-label={t('Text formatting')} onMouseDown={keep} data-testid="inplace-text-bar">
      <select className="inplace-text-style" title={t('Text style: the whole text\'s (Manage → Drafting standards → Text)')} value={textStyle ?? ''}
        onChange={(e) => { const s = styles.find((x) => x.id === e.target.value); onStyle(e.target.value || null, s?.height ?? null); }}>
        <option value="">{t('default')}</option>
        {styles.map((s) => <option key={s.id} value={s.id} data-no-i18n>{s.name}</option>)}
        {textStyle && !styles.some((s) => s.id === textStyle) && <option value={textStyle} data-no-i18n>{textStyle}</option>}
      </select>
      <input className="inplace-text-size" list="inplace-text-heights" value={shownHeight} title={t('Height on paper (mm) of what is selected; the whole text when nothing is')}
        onChange={(e) => setTyped(e.target.value)} onBlur={(e) => { if (typed != null) setHeight(e.target.value); }}
        onKeyDown={(e) => { if (e.key === 'Enter') { e.preventDefault(); setHeight((e.target as HTMLInputElement).value); editor.commands.focus(); } }} data-testid="inplace-text-size" />
      <datalist id="inplace-text-heights">{HEIGHTS.map((h) => <option key={h} value={h} />)}</datalist>
      <button type="button" className="inplace-text-btn inplace-text-colour" title={t('Colour of what is selected; the whole text when nothing is')} onClick={() => colour.current?.click()}>
        <span style={{ background: (editor.getAttributes('textColor').color as string | undefined) ?? 'currentColor' }} />
      </button>
      <input ref={colour} type="color" className="inplace-text-colour-input" tabIndex={-1} aria-hidden
        onChange={(e) => selectionOrAll(editor).setMark('textColor', { color: e.target.value.toLowerCase() }).run()} />
      <span className="inplace-text-sep" />
      {btn(editor.isActive('bold'), 'Bold (Ctrl/⌘+B)', <Bold size={14} />, () => c().toggleBold().run(), 'inplace-text-bold')}
      {btn(editor.isActive('italic'), 'Italic (Ctrl/⌘+I)', <Italic size={14} />, () => c().toggleItalic().run())}
      {btn(editor.isActive('underline'), 'Underline (Ctrl/⌘+U)', <Underline size={14} />, () => c().toggleMark('underline').run())}
      <span className="inplace-text-sep" />
      {btn(!align || align === 'left', 'Align left', <TextAlignStart size={14} />, () => c().updateAttributes('paragraph', { textAlign: null }).run())}
      {btn(align === 'center', 'Align centre', <TextAlignCenter size={14} />, () => c().updateAttributes('paragraph', { textAlign: 'center' }).run())}
      {btn(align === 'right', 'Align right', <TextAlignEnd size={14} />, () => c().updateAttributes('paragraph', { textAlign: 'right' }).run())}
      <span className="inplace-text-sep" />
      {btn(editor.isActive('bulletList'), 'Bulleted list', <List size={14} />, () => c().toggleBulletList().run(), 'inplace-text-bullets')}
      {btn(editor.isActive('orderedList'), 'Numbered list', <ListOrdered size={14} />, () => c().toggleOrderedList().run())}
      {btn(false, 'Decrease indent (Shift+Tab in a list)', <ListIndentDecrease size={14} />, () => indent(editor, -1))}
      {btn(false, 'Increase indent (Tab in a list)', <ListIndentIncrease size={14} />, () => indent(editor, 1))}
      <span className="inplace-text-sep" />
      {btn(editor.isActive('subscript'), 'Subscript (Ctrl/⌘+=)', <Subscript size={14} />, () => c().toggleMark('subscript').run())}
      {btn(editor.isActive('superscript'), 'Superscript (Ctrl/⌘+Shift+=)', <Superscript size={14} />, () => c().toggleMark('superscript').run())}
      <span className="inplace-symbols">
        {btn(symbols, 'Symbols', <Omega size={14} />, () => setSymbols(!symbols), 'inplace-text-symbols')}
        {symbols && (
          <span className="inplace-symbols-grid" role="menu">
            {SYMBOLS.map((s) => (
              <button key={s} type="button" role="menuitem" className="inplace-text-btn" data-no-i18n title={s}
                onClick={() => { c().insertContent(s).run(); setSymbols(false); }}>{s}</button>
            ))}
          </span>
        )}
      </span>
      {btn(false, 'Clear formatting: back to the text style', <RemoveFormatting size={14} />, () => clearFormatting(editor))}
      <span className="inplace-text-sep" />
      {btn(false, 'Done: keep the text (Ctrl/⌘+Enter, or click outside)', <Check size={14} />, onDone, 'inplace-text-done')}
      {btn(false, 'Cancel: drop the changes (Esc)', <X size={14} />, onCancel)}
    </div>
  );
}
