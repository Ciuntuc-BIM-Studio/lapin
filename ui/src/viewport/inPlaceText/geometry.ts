/** Where the in-place text editor goes on the screen and how large (forum topic 409), pure. */

import type { Vec2 } from '../../platform/module';
import { fontSizeOf } from '../drawingText';
import type { TextBoxData, TextEdit } from './store';

export type ToScreen = (p: Vec2) => { x: number; y: number };

/** The smallest a text is typed at on the screen (its font size, px): a smaller one is shown larger while it is edited. */
export const MIN_FONT_PX = 14;

/** Where the editor goes on the screen and how large: its lines' top left, its font, its line height and its box's width (px). */
export interface EditorGeometry { left: number; top: number; fontPx: number; lineHeightPx: number; widthPx: number | null; k: number; color: string; font: string; bold: boolean; italic: boolean; align: 'left' | 'center' | 'right' }

/**
 * The editor's place and size from the text's box (view metres) and the view's scale: its cap height `h` × px a metre is its
 * capitals' height, its font size that over the cap height; `k` enlarges what would be too small to type into.
 */
export function editorGeometry(b: { x: number; y: number; h: number; pitch: number; width: number | null; color: string; font: string; bold: boolean; italic: boolean; align: 'left' | 'center' | 'right' }, toScreen: ToScreen, pxPerMetre: number): EditorGeometry {
  const at = toScreen({ x: b.x, y: b.y });
  const font = fontSizeOf(b.h * pxPerMetre);
  const k = font > 0 && font < MIN_FONT_PX ? MIN_FONT_PX / font : 1;
  return {
    left: at.x, top: at.y, fontPx: font * k, lineHeightPx: b.pitch * pxPerMetre * k, k,
    widthPx: b.width != null ? b.width * pxPerMetre * k : null, color: b.color, font: b.font, bold: b.bold, italic: b.italic, align: b.align,
  };
}

/** The editor's box for an edit: the text's own box, or a new text's from its point and its style. */
export function boxOfEdit(edit: TextEdit, box: TextBoxData | undefined): (TextBoxData & { natural: boolean }) | null {
  if (box) return { ...box, natural: box.width == null };
  const f = edit.fresh;
  if (!f) return null;
  const a = ((f.angle ?? 0) * Math.PI) / 180;
  const h = f.defaults.height * f.defaults.mm;
  // A new text's point is its first line's baseline start: its top a height above it.
  const x = f.at.x - Math.sin(a) * h, y = f.at.y + Math.cos(a) * h;
  const width = f.width && f.width > 0 ? f.width : null;
  return {
    x, y, w: width ?? 0, h, pitch: h * 1.4, lines: 1, angle: f.angle ?? 0, width, height: f.defaults.height, font: f.defaults.font,
    bold: f.defaults.bold, italic: f.defaults.italic, color: f.defaults.color, align: 'left', left: [x, y], right: [x + (width ?? 0), y], natural: width == null,
  };
}

/** The width dragged (metres) as the engine takes it: the side moved and where it now is (view metres). */
export function sideMoved(box: TextBoxData, side: 'left' | 'right', width: number): [number, number] {
  const a = (box.angle * Math.PI) / 180;
  const u = { x: Math.cos(a), y: Math.sin(a) };
  const d = width - box.w;
  const p = side === 'right' ? box.right : box.left;
  const s = side === 'right' ? d : -d;
  return [p[0] + u.x * s, p[1] + u.y * s];
}

/**
 * The editor's top (px) for its first line's capitals to stand where the text's do: a CSS line box centres the font's ascent
 * and descent (Helvetica's and Arial's 0.905 and 0.212 em) in its height, the capitals 0.716 em over the baseline.
 */
export const editorTop = (g: EditorGeometry): number => g.top - (g.lineHeightPx - 1.117 * g.fontPx) / 2 - (0.905 - 0.716) * g.fontPx;

