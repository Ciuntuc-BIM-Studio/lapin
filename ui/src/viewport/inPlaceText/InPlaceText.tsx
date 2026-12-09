/**
 * The in-place text editor (forum topic 409, docs/plan-rich-text.md T1): drawn by the view that shows the text, over it, at
 * its size (a text too small on the screen to type into is shown larger, its box with it), level as AutoCAD edits a turned
 * text. Its words are the editor's; the engine draws the text again once it is kept, so what prints is the engine's.
 *
 * - Esc drops what was typed; Ctrl/⌘+Enter or a click outside keeps it (that click does nothing else); Enter starts a new line.
 * - The box's sides have handles: dragged, the box's width changes and the lines wrap in it (a text without a width takes one).
 */

import { useEffect, useMemo, useRef, useState } from 'react';
import { EditorContent, useEditor, type Editor } from '@tiptap/react';
import type { MarkDto } from '../../platform/module';
import { drawingFontFamily } from '../drawingText';
import { boxOfEdit, editorGeometry, editorTop, sideMoved } from './geometry';
import { t } from '../../i18n';
import { claimEdit, finishEdit, setEditorKeys, useInPlaceText, type InPlaceResult, type TextBoxData, type TextEdit } from './store';
import { docOfParas, parasOfText, resultOfDoc, type PmNode } from './richText';
import { editorExtensions } from './extensions';
import { TextToolbar } from './TextToolbar';

import type { ToScreen } from './geometry';

let hosts = 0;

/** The editor, in the view that can draw it: the first whose marks hold the text's box (or, for a new text, whose view it is). */
export function InPlaceText({ toScreen, pxPerMetre, marks, viewIds }: { toScreen: ToScreen; pxPerMetre: number; marks?: MarkDto[]; viewIds: (string | null | undefined)[] }) {
  const edit = useInPlaceText((s) => s.edit);
  const me = useMemo(() => ++hosts, []);
  const box = edit?.id ? (marks?.find((m) => m.id === edit.id)?.data?.textBox as TextBoxData | undefined) : undefined;
  // The box as it was when the edit began: the text redrawn under the editor (a model change) does not move it.
  const held = useRef<{ key: number; box: TextBoxData } | null>(null);
  if (edit && box && held.current?.key !== edit.key) held.current = { key: edit.key, box };
  const can = !!edit && (edit.id ? !!box : viewIds.includes(edit.viewId));
  useEffect(() => { if (edit && can && edit.host == null) claimEdit(edit.key, me); }, [edit, can, me]);
  if (!edit || edit.host !== me) return null;
  const b = boxOfEdit(edit, held.current?.key === edit.key ? held.current.box : box);
  if (!b) return null;
  return <TextEditorBox key={edit.key} edit={edit} box={b} toScreen={toScreen} pxPerMetre={pxPerMetre} />;
}

function TextEditorBox({ edit, box, toScreen, pxPerMetre }: { edit: TextEdit; box: TextBoxData & { natural: boolean }; toScreen: ToScreen; pxPerMetre: number }) {
  const g = editorGeometry(box, toScreen, pxPerMetre);
  const wrap = useRef<HTMLDivElement>(null);
  // The box's width dragged (px on the screen) and the side; the left side's drag moves the box's left by `shift` px.
  const [drag, setDrag] = useState<{ side: 'left' | 'right'; widthPx: number; shift: number } | null>(null);
  const done = useRef(false);
  // The text style chosen in the editor (the whole text's) and its height, shown at once.
  const [style, setStyle] = useState<{ id: string | null; height: number | null } | null>(null);
  const initial = useMemo<PmNode>(() => docOfParas(edit.initialRich ?? parasOfText(edit.initial)), [edit]);
  const editor = useEditor({
    extensions: editorExtensions(box.height),
    content: initial,
    autofocus: 'end',
    editorProps: { attributes: { class: 'inplace-text-body', spellcheck: 'false', 'data-testid': 'inplace-text', 'aria-label': t('Text') } },
  });
  const result = (e: Editor | null): InPlaceResult | null => {
    if (!e) return null;
    const r: InPlaceResult = resultOfDoc(e.getJSON() as PmNode);
    if (style) r.textStyle = style.id;
    if (drag) {
      const width = drag.widthPx / (pxPerMetre * g.k);
      if (edit.id) { r.side = drag.side; r.to = sideMoved(box, drag.side, width); }
      else r.width = width;
    }
    return r;
  };
  const commit = () => { if (done.current) return; done.current = true; void finishEdit(edit.key, result(editor)); };
  const cancel = () => { if (done.current) return; done.current = true; void finishEdit(edit.key, null); };
  // The latest of both for the window's listeners.
  const latest = useRef({ commit, cancel });
  latest.current = { commit, cancel };
  useEffect(() => {
    const el = wrap.current;
    if (!el) return;
    setEditorKeys({ el, cancel: () => latest.current.cancel(), commit: () => latest.current.commit() });
    // A press outside the editor keeps what was typed, and does nothing else (no selection, no tool).
    const outside = (e: PointerEvent) => {
      if (e.target instanceof Node && el.contains(e.target)) return;
      if (e.target instanceof Element && e.target.closest('.inplace-text-keep')) return;
      e.preventDefault(); e.stopPropagation();
      latest.current.commit();
    };
    window.addEventListener('pointerdown', outside, true);
    return () => { window.removeEventListener('pointerdown', outside, true); setEditorKeys(null, el); };
  }, []);
  // Dragging a side: the width follows the pointer, at least a letter wide.
  const startDrag = (side: 'left' | 'right') => (e: React.PointerEvent) => {
    e.preventDefault(); e.stopPropagation();
    const body = wrap.current?.querySelector('.inplace-text-body') as HTMLElement | null;
    const w0 = drag?.widthPx ?? (g.widthPx ?? body?.getBoundingClientRect().width ?? 100);
    const shift0 = drag?.shift ?? 0;
    const x0 = e.clientX;
    const min = g.fontPx;
    const move = (ev: PointerEvent) => {
      const dx = ev.clientX - x0;
      const widthPx = Math.max(min, side === 'right' ? w0 + dx : w0 - dx);
      setDrag({ side, widthPx, shift: side === 'left' ? shift0 + (w0 - widthPx) : shift0 });
    };
    const up = () => { window.removeEventListener('pointermove', move); window.removeEventListener('pointerup', up); editor?.commands.focus(); };
    window.addEventListener('pointermove', move);
    window.addEventListener('pointerup', up);
  };
  const widthPx = drag?.widthPx ?? g.widthPx;
  // Another style's height: the words shown at it (the engine draws the style's font and look once kept).
  const restyled = style?.height && box.height ? style.height / box.height : 1;
  const css: React.CSSProperties = {
    left: g.left + (drag?.shift ?? 0), top: editorTop(g),
    fontSize: g.fontPx * restyled, lineHeight: `${g.lineHeightPx * restyled}px`, fontFamily: drawingFontFamily(g.font),
    fontWeight: g.bold ? 700 : 400, fontStyle: g.italic ? 'italic' : undefined, color: g.color, textAlign: g.align,
    ...(widthPx != null ? { width: widthPx } : {}),
  };
  return (
    <div ref={wrap} className={`inplace-text${widthPx == null ? ' natural' : ''}`} style={css}
      onKeyDown={(e) => e.stopPropagation()} onKeyUp={(e) => e.stopPropagation()} onPointerDown={(e) => e.stopPropagation()} onDoubleClick={(e) => e.stopPropagation()}
      onContextMenu={(e) => e.stopPropagation()} onWheel={(e) => e.stopPropagation()}>
      {editor && <TextToolbar editor={editor} onDone={commit} onCancel={cancel} height={style?.height ?? box.height} textStyle={style ? style.id : edit.initialStyle ?? null} onStyle={(id, height) => setStyle({ id, height })} />}
      <EditorContent editor={editor} />
      {edit.id && <span className="inplace-text-side left" title={t('Drag: the box\'s width; its lines wrap in it')} onPointerDown={startDrag('left')} />}
      <span className="inplace-text-side right" title={t('Drag: the box\'s width; its lines wrap in it')} onPointerDown={startDrag('right')} />
    </div>
  );
}
