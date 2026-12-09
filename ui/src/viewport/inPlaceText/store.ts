/**
 * A text edited on the drawing itself (forum topic 409, docs/plan-rich-text.md T1): a double-click on a text in a plan, a
 * section, an elevation, a drafting view or a sheet's paper (or Enter on a selected one) opens an editor over it, at its size;
 * the Text, Text box and Leader note tools open the same editor where the new text goes, instead of a box asking for its words.
 * Esc drops what was typed; Ctrl/⌘+Enter or a click outside keeps it, one undo step.
 *
 * The view that shows the text (PlanView, DrawingView) draws the editor (`InPlaceText`): the first one that finds the text's
 * box among its marks (or, for a new text, has its view) takes it. When none does in a moment (a text in no open view), the
 * words are asked for in Lapin's box as before, so nothing is ever left waiting.
 */

import { create } from 'zustand';
import type { Vec2 } from '../../platform/module';
import { execute, query, useSession } from '../../engine/session';
import { askText } from '../../shell/AskBox';
import { plainOf, type RichPara } from './richText';

/** What a text's mark tells of its box (the engine's Texts.BoxData): view metres, its lines' top left first. */
export interface TextBoxData {
  x: number; y: number; w: number; h: number; pitch: number; lines: number; angle: number; width: number | null;
  /** Its height on paper (mm), its font, weight, slant, colour and alignment. */
  height: number; font: string; bold: boolean; italic: boolean; color: string; align: 'left' | 'center' | 'right';
  /** The middles of its box's sides (its grips). */
  left: [number, number]; right: [number, number];
}

/** What a new text is written in on its view (`drafting.textDefaults`). */
export interface TextDefaults { mm: number; height: number; font: string; bold: boolean; italic: boolean; color: string }

/** A new text's place: its view, its point (its first line's baseline start), its box's width if drawn, its angle. */
export interface NewText { viewId: string; at: Vec2; width?: number; angle?: number; textStyle?: string; textHeight?: number }

/** What the editor gives back: the words (plain, lines by \n), their formatting (none: plain), the box's width if dragged. */
export interface InPlaceResult { text: string; rich?: RichPara[] | null; width?: number; side?: 'left' | 'right'; to?: [number, number]; /** The text style chosen in the editor (null: the default); absent: unchanged. */ textStyle?: string | null }

export interface TextEdit {
  /** Each edit its own (an editor drawn for an earlier one is not reused). */
  key: number;
  /** The text edited; null: a new one. */
  id: string | null;
  viewId: string;
  /** The words and their formatting as they were, and its style. */
  initial: string;
  initialRich: RichPara[] | null;
  initialStyle?: string | null;
  /** A new text's place and style. */
  fresh?: NewText & { defaults: TextDefaults };
  /** The view drawing the editor (null until one takes it). */
  host: number | null;
  /** A new text's answer (the tool waits for it). */
  resolve?: (r: InPlaceResult | null) => void;
}

export const useInPlaceText = create<{ edit: TextEdit | null }>(() => ({ edit: null }));

let edits = 0;
/** How long a view has to take an edit before the words are asked for in the box instead. */
export const CLAIM_MS = 400;

/** The rich text a node keeps, when it has one that still says its words (the engine's RichText.Of). */
export function richOf(props: Record<string, unknown>): RichPara[] | null {
  if (!Array.isArray(props.rich) || !props.rich.length) return null;
  const paras = props.rich as RichPara[];
  return plainOf(paras) === props.text ? paras : null;
}

/** Whether a node is a text edited in place. */
export const isEditableText = (n: { props: Record<string, unknown>; editable?: boolean } | undefined): boolean =>
  !!n && n.props.predefinedType === 'TEXT' && typeof n.props.text === 'string' && n.editable !== false;

/** Any edit under way given up (its tool told nothing was typed). */
function dropOpen(): void {
  const open = useInPlaceText.getState().edit;
  if (open) { useInPlaceText.setState({ edit: null }); open.resolve?.(null); }
}

/** When no view takes the edit in a moment, `fallback` runs instead. */
function claimOrElse(key: number, fallback: () => void): void {
  setTimeout(() => {
    const e = useInPlaceText.getState().edit;
    if (e && e.key === key && e.host == null) { useInPlaceText.setState({ edit: null }); fallback(); }
  }, CLAIM_MS);
}

/** A text's words edited on the drawing (or, in no open view, in the box). True when it is a text that can be. */
export function editTextInPlace(id: string): boolean {
  const node = useSession.getState().nodes.get(id);
  if (!isEditableText(node) || typeof node!.props.viewId !== 'string') return false;
  dropOpen();
  const key = ++edits;
  const initial = String(node!.props.text);
  useInPlaceText.setState({ edit: { key, id, viewId: node!.props.viewId as string, initial, initialRich: richOf(node!.props), initialStyle: typeof node!.props.textStyle === 'string' ? node!.props.textStyle : null, host: null } });
  claimOrElse(key, () => {
    void askText('Text', 'What it says', initial).then((text) => {
      if (text != null && text.trim() && text !== initial) void execute('drafting.editText', { id, text });
    });
  });
  return true;
}

/** A new text's words typed where it goes (the Text tools); null when dropped or left empty. */
export async function askInPlace(t: NewText): Promise<InPlaceResult | null> {
  dropOpen();
  const defaults = await query<TextDefaults>('drafting.textDefaults', { viewId: t.viewId, ...(t.textStyle ? { textStyle: t.textStyle } : {}), ...(t.textHeight ? { textHeight: t.textHeight } : {}) });
  const key = ++edits;
  return new Promise((resolve) => {
    if (!defaults) {
      void askText('Text', 'What it says').then((text) => resolve(text?.trim() ? { text: text.trim() } : null));
      return;
    }
    useInPlaceText.setState({ edit: { key, id: null, viewId: t.viewId, initial: '', initialRich: null, initialStyle: t.textStyle ?? null, fresh: { ...t, defaults }, host: null, resolve } });
    claimOrElse(key, () => { void askText('Text', 'What it says').then((text) => resolve(text?.trim() ? { text: text.trim() } : null)); });
  });
}

/** A view takes the edit (the first that can draw it). */
export function claimEdit(key: number, host: number): void {
  const e = useInPlaceText.getState().edit;
  if (e && e.key === key && e.host == null) useInPlaceText.setState({ edit: { ...e, host } });
}

/**
 * The edit ended: kept (`result`) or dropped (null). A text's words go to the engine as one step (`drafting.editText`), only
 * when something changed; a new text's to its tool, which places it.
 */
export async function finishEdit(key: number, result: InPlaceResult | null): Promise<void> {
  const e = useInPlaceText.getState().edit;
  if (!e || e.key !== key) return;
  useInPlaceText.setState({ edit: null });
  if (!e.id) { e.resolve?.(result && result.text.trim() ? result : null); return; }
  if (!result || !result.text.trim()) return;
  const sameWords = result.text === e.initial && JSON.stringify(result.rich ?? null) === JSON.stringify(e.initialRich ?? null);
  const restyled = result.textStyle !== undefined && (result.textStyle ?? null) !== (e.initialStyle ?? null);
  if (sameWords && !result.side && !restyled) return;
  await execute('drafting.editText', {
    id: e.id, text: result.text,
    // The formatting when it has any; plain words take an old one off.
    ...(result.rich ? { rich: result.rich } : {}),
    ...(restyled ? { textStyle: result.textStyle ?? '' } : {}),
    ...(result.side && result.to ? { side: result.side, to: result.to } : {}),
  });
}

/**
 * Esc and Ctrl/⌘+Enter in the editor, read before every other key handler of the window (registered when this loads, with
 * the app's keys): Esc drops the edit, not the selection, a tool or an edit mode.
 */
let keyTarget: { el: HTMLElement; cancel: () => void; commit: () => void } | null = null;

/** The editor open now (null: none; `el` given, only if it is still that one). */
export function setEditorKeys(t: { el: HTMLElement; cancel: () => void; commit: () => void } | null, el?: HTMLElement): void {
  if (t || !el || keyTarget?.el === el) keyTarget = t;
}

if (typeof window !== 'undefined' && typeof window.addEventListener === 'function') {
  window.addEventListener('keydown', (e) => {
    if (!keyTarget || !(e.target instanceof Node) || !keyTarget.el.contains(e.target)) return;
    if ((e as KeyboardEvent & { isComposing?: boolean }).isComposing) return;
    if (e.key === 'Escape') { e.preventDefault(); e.stopImmediatePropagation(); keyTarget.cancel(); }
    else if (e.key === 'Enter' && (e.ctrlKey || e.metaKey)) { e.preventDefault(); e.stopImmediatePropagation(); keyTarget.commit(); }
  }, true);
}
